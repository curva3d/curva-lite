//! Stairs: straight flights joined by landings, and their styles. Where the flights lie is in
//! [`crate::stair_layout`].

use crate::attached::Attachments;
use std::collections::BTreeMap;
use std::sync::LazyLock;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json, json};

use crate::area::Area;
use crate::attributes::{self, StyleAttributes};
use crate::edit::{Edit, changed};
use crate::levels::LevelList;
use crate::model::{Alignment, Id, Model, check_place, check_place_at, check_scale, check_size};
use crate::plan::{Point, distance, flat};
use crate::plan_visibility::PlanVisibility;
use crate::slab::{self, SlabAlignment};
use crate::stair_layout::{Drawn, Layout, draw};
use crate::stair_spiral::{Course, Spiral, turning_angle};
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};

/// The newest version of a saved stair that can be read. In version 1 a stair without a number of steps
/// had the fewest that are comfortable; now it has 15.
pub(crate) const VERSION: u32 = 3;
/// The version of a stair whose style has no attributes of its own. An older Curva Lite can read it.
pub(crate) const PLAIN: u32 = 2;
/// The newest version of a saved list of stair styles that can be read.
const STYLES_VERSION: u32 = 2;

/// The starting stair style.
pub const STAIR_STYLE: &str = "Concrete 150 mm";

/// The height of a stair that has no level above it.
const HEIGHT: f64 = 3.0;

/// How long two risers and one tread are together in a comfortable stair.
const COMFORTABLE: [f64; 2] = [0.54, 0.70];

fn lowest() -> f64 {
    COMFORTABLE[0]
}

fn highest() -> f64 {
    COMFORTABLE[1]
}

/// The steps of a stair when the user gives no number, as long as their risers can be made.
const USUAL_STEPS: u32 = 15;

/// The lowest and highest riser that a stair of version 1 got when the user gave no number of steps.
const OLDER_RISER: [f64; 2] = [0.1, 0.3];

/// The lowest and highest riser that OPO makes.
const RISER: [f64; 2] = [0.05, 0.3];

/// Heights that are closer together than this are the same.
const SAME: f64 = 1e-6;

const NO_STAIR: &str = "The stair is not in the model.";

/// A stair style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct StairStyle {
    /// Name. No other stair style in the file has it.
    pub name: String,
    /// Thickness of the slab under the steps, square to its slope.
    pub slab_thickness: f64,
    /// Whether a plan shows the arrow that points up the stair.
    pub shows_arrow: bool,
    /// Whether a plan shows the number of each step.
    pub shows_numbers: bool,
    /// Whether the user wants to know about steps that are not comfortable.
    pub comfort_rule: bool,
    /// The lowest that two risers and one tread may be together, for the comfort rule.
    #[serde(default = "lowest")]
    pub comfort_lowest: f64,
    /// The highest.
    #[serde(default = "highest")]
    pub comfort_highest: f64,
    /// Treads and risers as boards of their own, without a slab under them. `None` is one slab with
    /// the steps on it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub boards: Option<Boards>,
    /// VisualARQ's Balanced type: no landing at a turn, the steps turn with it, and every step has
    /// the same going on the middle line. Off, the stair has landings.
    #[serde(default, skip_serializing_if = "is_false")]
    pub balanced: bool,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// The material of each part of a stair in this style, by the part's name as OPO gives it (`Treads`,
    /// `Risers`, `Flights`, `Corner steps`, `Landings`). A part without one keeps its own look.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub part_materials: BTreeMap<String, String>,
    /// Curved landing edges, as OPO draws them: at a corner of under 120° the inner and outer edges of the landing are
    /// arcs around one centre. Off, the landings are square, as before.
    #[serde(default, skip_serializing_if = "is_false")]
    pub curved_landings: bool,
    /// A Grasshopper definition in a file of 0.1.5 or older. A style that has one is refused.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::removed::Definition>,
}

/// The boards of a stair without a slab under its steps.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Boards {
    /// Thickness of a tread board. A landing is as thick.
    pub tread_thickness: f64,
    /// How far a tread sticks out over the riser below it.
    pub nosing: f64,
    /// Thickness of a riser board, or 0 for open steps.
    pub riser_thickness: f64,
}

static STARTING: LazyLock<[StairStyle; 1]> = LazyLock::new(|| {
    [StairStyle {
        name: STAIR_STYLE.into(),
        slab_thickness: 0.15,
        shows_arrow: true,
        shows_numbers: true,
        // VisualARQ starts with the rule off.
        comfort_rule: true,
        comfort_lowest: COMFORTABLE[0],
        comfort_highest: COMFORTABLE[1],
        boards: None,
        balanced: false,
        attributes: StyleAttributes::default(),
        part_materials: BTreeMap::new(),
        curved_landings: false,
        grasshopper: None,
    }]
});

fn is_false(value: &bool) -> bool {
    !*value
}

/// The stair styles that a new file has.
pub fn starting_stair_styles() -> &'static [StairStyle] {
    &*STARTING
}

impl StairStyle {
    /// The lowest and the highest sum of two risers and one tread that the comfort rule lets through.
    pub(crate) fn limits(&self) -> [f64; 2] {
        [self.comfort_lowest, self.comfort_highest]
    }
}

impl Style for StairStyle {
    const VERSION: u32 = STYLES_VERSION;
    const PLAIN: u32 = 1;
    const PART: &'static str = "values";

    fn needs_015(&self) -> bool {
        // 0.1.4 would make a slab and drop the boards without a word.
        self.boards.is_some()
    }

    fn needs_016(&self) -> bool {
        self.balanced || self.curved_landings || !self.part_materials.is_empty()
    }

    fn of(&self) -> &'static str {
        "stair"
    }

    fn starting_like(&self) -> &'static [StairStyle] {
        starting_stair_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn attributes(&self) -> &StyleAttributes {
        &self.attributes
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    /// OPO says how thick the slab can be. That needs its objects, so it is asked later.
    fn check(&self) -> Result<()> {
        crate::removed::refuse_removed(self.grasshopper.as_ref())?;
        check_name(&self.name)?;
        check_size("The lowest sum", Some(self.comfort_lowest))?;
        check_size("The highest sum", Some(self.comfort_highest))?;
        if self.comfort_lowest >= self.comfort_highest {
            return Err(Error::new(
                "The lowest sum has to be smaller than the highest.",
            ));
        }
        attributes::check(self)?;
        if let Some(boards) = self.boards {
            check_size(
                "The thickness of a tread board",
                Some(boards.tread_thickness),
            )?;
            if !(boards.nosing >= 0.0 && boards.riser_thickness >= 0.0) {
                return Err(Error::new(
                    "The nosing and the riser boards cannot be less than zero.",
                ));
            }
        }
        check_size("The thickness of the slab", Some(self.slab_thickness))?;
        Ok(())
    }
}

/// The settings of a stair.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct StairSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// From its foot to its top.
    pub height: f64,
    /// Width of every flight.
    pub width: f64,
    /// Which side of the stair lies on the points that the user gave, looking up.
    pub alignment: Alignment,
    /// The number of steps, which is also the number of risers: the last step is the floor at the
    /// top. `None` is 15, or the fewest that can be made when 15 cannot.
    pub steps: Option<u32>,
    /// Depth of a step.
    pub tread: f64,
    /// Height of the foot.
    pub elevation: f64,
    /// The number that the lowest step has in plans. The others count on from it.
    pub first_step: i32,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
    /// The flights that are flat landings, by number from 1, as text such as "2 3", so that the panel
    /// shows them. The lengths are kept with the stair; this is written from them.
    #[serde(default, skip_serializing_if = "String::is_empty")]
    pub flat_flights: String,
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
    /// The depth of the slab where the stair meets the floor above, or 0 for that of the style.
    #[serde(skip_serializing_if = "is_zero")]
    pub top_thickness: f64,
    /// The same where it meets the floor below.
    #[serde(skip_serializing_if = "is_zero")]
    pub bottom_thickness: f64,
    /// The radius of a spiral stair, from its centre to the middle of its steps. `None` for a
    /// stair of straight flights.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub radius: Option<f64>,
    /// Whether a spiral stair turns clockwise as it climbs.
    #[serde(skip_serializing_if = "std::ops::Not::not")]
    pub clockwise: bool,
}

impl Default for StairSettings {
    fn default() -> Self {
        StairSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: STAIR_STYLE.into(),
            height: HEIGHT,
            width: 1.0,
            alignment: Alignment::Centre,
            steps: None,
            tread: 0.25,
            elevation: 0.0,
            link_to_level: true,
            flat_flights: String::new(),
            plan_visibility: PlanVisibility::Overhead,
            first_step: 1,
            top_thickness: 0.0,
            bottom_thickness: 0.0,
            radius: None,
            clockwise: false,
        }
    }
}

fn is_zero(v: &f64) -> bool {
    *v == 0.0
}

impl StairSettings {
    /// The number of steps of a stair that is `scale` times larger than its style.
    pub(crate) fn count(&self, scale: f64) -> u32 {
        self.steps.unwrap_or_else(|| automatic(self.height / scale))
    }

    /// Why the steps are not comfortable, or nothing when they are.
    pub(crate) fn discomfort(&self, scale: f64, limits: [f64; 2]) -> Option<String> {
        let riser = self.height / f64::from(self.count(scale).max(1));
        let step = (2.0 * riser + self.tread) / scale;
        let [least, most] = limits;
        if (least - SAME..=most + SAME).contains(&step) {
            return None;
        }
        Some(format!(
            "Two risers and one tread are {:.0} mm together. In a comfortable stair that is {:.0} \
             to {:.0} mm.",
            step * 1e3,
            least * 1e3,
            most * 1e3
        ))
    }
}

/// The number of steps that version 1 gave a stair without one: the fewest that are comfortable.
fn older_automatic(height: f64, tread: f64) -> u32 {
    let [lowest, highest] = OLDER_RISER;
    let riser = ((COMFORTABLE[1] - tread) / 2.0).clamp(lowest, highest);
    fewest(height, riser)
}

/// The number of steps for a height, so that no stair is refused for its risers.
fn automatic(height: f64) -> u32 {
    let [lowest, highest] = RISER;
    let usual = height / f64::from(USUAL_STEPS);
    if (lowest - SAME..=highest + SAME).contains(&usual) {
        return USUAL_STEPS;
    }
    fewest(height, highest)
}

/// The fewest steps that are no higher than a riser.
fn fewest(height: f64, riser: f64) -> u32 {
    // Unusable sizes are refused later, so here they only must not do harm.
    let steps = (height / riser - 1e-9).ceil().clamp(2.0, 1e4);
    if steps.is_finite() { steps as u32 } else { 2 }
}

fn one() -> f64 {
    1.0
}

/// A stair as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Stair {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// The point at its foot.
    pub start: Point,
    /// The direction of each flight, from the foot up.
    pub directions: Vec<Point>,
    /// After how many treads each flight stops. The last flight has no number here: it takes the
    /// treads that are left.
    #[serde(default)]
    pub stops: Vec<u32>,
    /// The clicks that were in line with the flight before them. The steps run through them, so
    /// they change nothing in the shape; they are kept for a flight that is made flat later.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub in_line: Vec<Point>,
    /// For each flight, its length in metres when it is flat, or 0 when it has treads. Empty when
    /// no flight is flat. A flat flight keeps the length it was drawn over; its steps are shared
    /// out over the other flights.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub flat: Vec<f64>,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    pub settings: StairSettings,
    /// Its style, so that it comes along to another file.
    pub style: StairStyle,
    /// Solids that belong to it besides its own shape.
    #[serde(default, skip_serializing_if = "Attachments::is_empty")]
    pub solids: Attachments,
}

impl Stair {
    /// Whether it has what Curva Lite 0.1.0 does not know: a first step other than 1, or comfort limits other than the starting ones.
    pub(crate) fn needs_newest(&self) -> bool {
        self.settings.first_step != 1 || self.style.limits() != COMFORTABLE
    }

    /// This stair as it was saved, in the newest version, with the same steps.
    pub(crate) fn updated(mut self) -> Stair {
        if self.version < PLAIN {
            let (s, scale) = (&mut self.settings, self.scale);
            let older = || older_automatic(s.height / scale, s.tread / scale);
            s.steps = Some(s.steps.unwrap_or_else(older));
            self.version = PLAIN;
        }
        self
    }

    /// The number of steps, which is also that of its risers.
    pub fn steps(&self) -> u32 {
        self.settings.count(self.scale)
    }

    /// The height of one step.
    pub fn riser(&self) -> f64 {
        self.settings.height / f64::from(self.steps().max(1))
    }

    /// What the panel says about its steps, when the style wants that.
    pub fn note(&self) -> Option<String> {
        let wanted = self.style.comfort_rule;
        wanted
            .then(|| self.settings.discomfort(self.scale, self.style.limits()))
            .flatten()
    }

    /// Whether it has something that the published 0.1.4 would lose without a word.
    pub(crate) fn needs_015(&self) -> bool {
        let s = &self.settings;
        s.top_thickness != 0.0 || s.bottom_thickness != 0.0 || s.radius.is_some()
    }

    /// Whether it has clicks in line, or a flat flight. Those need `STAIR_FLAT`, so that an older build
    /// that reads `STAIR` does not drop them.
    pub(crate) fn has_flats(&self) -> bool {
        !self.in_line.is_empty() || self.flat.iter().any(|l| *l > 0.0)
    }

    /// The turning angle of a spiral stair, in degrees.
    pub fn angle(&self) -> Option<f64> {
        let s = &self.settings;
        Some(turning_angle(self.steps(), s.tread, s.radius?))
    }

    /// Where its flights lie, or its turn.
    pub(crate) fn course(&self) -> Result<Course> {
        let s = &self.settings;
        if let Some(radius) = s.radius {
            return Ok(Course::Spiral(Spiral {
                centre: self.start,
                first: self.directions.first().copied().unwrap_or([1.0, 0.0]),
                radius,
                width: s.width,
                steps: self.steps(),
                tread: s.tread,
                clockwise: s.clockwise,
            }));
        }
        Layout::new(
            self.start,
            &self.directions,
            &self.stops,
            self.steps(),
            [s.tread, s.width],
            s.alignment,
            &self.flat,
        )
        .map(Course::Flights)
    }

    /// The points that a user drags, at the height of its foot: where it starts, where it turns
    /// and where it ends.
    pub fn points(&self) -> Result<Vec<[f64; 3]>> {
        let z = self.settings.elevation;
        let points = self.course()?.points();
        Ok(points.into_iter().map(|[x, y]| [x, y, z]).collect())
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if crate::attached::too_new(self.version, crate::versions::reads::STAIR) {
            return Err(Error::new(crate::model::NEWER));
        }
        let s = &self.settings;
        if self.style.name != s.style {
            return Err(Error(format!(
                "There is no stair style named “{}”.",
                s.style
            )));
        }
        self.style.check()?;
        check_scale(self.scale)?;
        check_place_at(self.scale, &[self.start[0], self.start[1], s.elevation])?;
        check_size("The stair's height", Some(s.height))?;
        check_size("The stair's width", Some(s.width))?;
        check_size("The tread", Some(s.tread))?;
        check_place_at(self.scale, &[s.height, s.width, s.tread])?;
        for (what, size) in [
            ("The thickness of the slab at the top", s.top_thickness),
            (
                "The thickness of the slab at the bottom",
                s.bottom_thickness,
            ),
        ] {
            if !(size.is_finite() && size >= 0.0) {
                return Err(Error(format!("{what} cannot be less than zero.")));
            }
        }
        let has_floor_slab = s.top_thickness != 0.0 || s.bottom_thickness != 0.0;
        if has_floor_slab && (s.radius.is_some() || self.style.boards.is_some()) {
            return Err(Error::new(
                "Only straight flights on a slab can have a thickness at the floors.",
            ));
        }
        self.course()?.check()
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        let s = &mut self.settings;
        let sizes = [
            &mut s.height,
            &mut s.width,
            &mut s.tread,
            &mut s.elevation,
            &mut s.top_thickness,
            &mut s.bottom_thickness,
        ];
        let all = sizes.into_iter().chain(&mut self.start);
        let all = all.chain(&mut s.radius);
        all.for_each(|v| *v *= factor);
    }
}

impl Styled for Stair {
    type Style = StairStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&StairStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &StairStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
    }
}

/// What follows from the settings of a stair that the user draws.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct StairFacts {
    /// Its height.
    pub height: f64,
    /// The number of its steps.
    pub steps: u32,
    /// The height of one step.
    pub riser: f64,
    /// Why the steps are not comfortable, when the style wants to say so.
    pub note: Option<String>,
    /// The turning angle of a spiral stair, in degrees.
    pub angle: Option<f64>,
    /// Whether the clicks so far use all of its steps, so that the stair is finished.
    pub is_full: bool,
    /// Where the stair ends, when its steps run out before the last click, so that it ends before that point.
    pub ends_at: Option<[f64; 2]>,
}

impl Model {
    /// What follows from the settings of a stair, and from its points when some are there.
    pub fn stair_facts(
        &self,
        settings: &Map<String, Json>,
        start: [f64; 3],
        turns: &[Point],
        levels: Option<&LevelList>,
    ) -> Result<StairFacts> {
        let settings = starting(settings, start[2], levels)?;
        let style = styles::find(&self.stair_styles, &settings.style)?;
        let steps = settings.count(1.0);
        let wanted = style.comfort_rule;
        // Sizes that cannot be used are refused when the stair is drawn.
        let drawn = draw(flat(start), turns, None, &settings, style.slab_thickness).ok();
        let ends_at = drawn.as_ref().filter(|d| d.is_full).and_then(|d| {
            let flat_none = vec![0.0; d.directions.len()];
            let layout = Layout::new(
                flat(start),
                &d.directions,
                &d.stops,
                steps,
                [settings.tread, settings.width],
                settings.alignment,
                &flat_none,
            )
            .ok()?;
            let end = *layout.points().last()?;
            let last = *turns.last()?;
            // Only when the last click is well past the end: a click at the end is a normal finish.
            let gap = ((end[0] - last[0]).powi(2) + (end[1] - last[1]).powi(2)).sqrt();
            (gap > settings.tread).then_some(end)
        });
        Ok(StairFacts {
            ends_at,
            height: settings.height,
            steps,
            riser: settings.height / f64::from(steps.max(1)),
            note: wanted
                .then(|| settings.discomfort(1.0, style.limits()))
                .flatten(),
            angle: settings
                .radius
                .map(|r| turning_angle(steps, settings.tread, r)),
            is_full: drawn.is_some_and(|d| d.is_full),
        })
    }
}

/// The settings of a new stair on a construction plane at this height. Without a height of its own
/// it goes up to the next level.
fn starting(
    given: &Map<String, Json>,
    plane: f64,
    levels: Option<&LevelList>,
) -> Result<StairSettings> {
    let mut given = given.clone();
    // The turning angle of a new spiral stair gives its tread.
    let angle = given.remove("angle").and_then(|a| a.as_f64());
    if given.get("height").is_none_or(Json::is_null) {
        let above = given.get("elevation").and_then(Json::as_f64);
        let foot = plane + above.unwrap_or(0.0);
        let height = levels.and_then(|l| l.distance_up(foot)).unwrap_or(HEIGHT);
        given.insert("height".into(), json!(height));
    }
    let mut settings = changed(&StairSettings::default(), &given)?;
    settings.elevation += plane;
    if let (Some(angle), Some(radius)) = (angle, settings.radius) {
        let steps = f64::from(settings.count(1.0).max(1));
        settings.tread = angle.to_radians() * radius / steps;
    }
    Ok(settings)
}

/// Apply an edit that is about stairs or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let Model {
        stairs,
        stair_styles: known,
        ..
    } = model;
    match edit {
        Edit::AddStairStyle { style } => styles::add(known, style)?,
        Edit::ChangeStairStyle { name, style } => {
            styles::change(known, stairs.values_mut(), name, style)?;
        }
        Edit::DeleteStairStyle { name } => styles::delete(known, stairs.values(), name)?,
        Edit::AddStair { .. } => add(model, edit)?,
        Edit::ChangeStairs { ids, settings } => {
            if settings.get("height").is_some_and(Json::is_null) {
                return Err(Error::new("Type the height of the stair."));
            }
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        Edit::MoveStairPoint { id, point, to } => {
            check_place(to)?;
            let stair = stair_mut(model, *id)?;
            let (start, directions) = stair.course()?.turned(*point, *to)?;
            (stair.start, stair.directions) = (start, directions);
        }
        Edit::SubtractStair {
            id,
            stair,
            free_height,
        } => subtract(model, *id, *stair, *free_height)?,
        _ => {}
    }
    Ok(())
}

fn stair_mut(model: &mut Model, id: Id) -> Result<&mut Stair> {
    let stair = model.stairs.get_mut(&id);
    stair.ok_or_else(|| Error::new(NO_STAIR))
}

fn add(model: &mut Model, edit: &Edit) -> Result<()> {
    let Edit::AddStair {
        id,
        start,
        turns,
        towards,
        levels,
        settings,
    } = edit
    else {
        return Ok(());
    };
    check_place(start)?;
    check_place(turns.as_flattened())?;
    check_place(towards.as_ref().map_or(&[], |t| t))?;
    let mut settings = starting(settings, start[2], levels.as_ref())?;
    // These are named by number on a stair that is there already.
    settings.flat_flights.clear();
    check_size("The tread", Some(settings.tread))?;
    let style = styles::find(&model.stair_styles, &settings.style)?.clone();
    let foot = flat(*start);
    if settings.radius.is_some() && turns.first().is_some_and(|t| distance(*t, foot) < SAME) {
        return Err(Error::new(
            "The second point is at the centre. Click where the first step goes.",
        ));
    }
    let drawn = draw(foot, turns, *towards, &settings, style.slab_thickness)?;
    let Drawn {
        directions,
        stops,
        in_line,
        ..
    } = drawn;
    let flat = Vec::new();
    let stair = Stair {
        fields: Default::default(),
        version: VERSION,
        id: *id,
        start: foot,
        directions,
        stops,
        in_line,
        flat,
        scale: 1.0,
        settings,
        style,
        solids: Attachments::default(),
    };
    model.stairs.insert(*id, stair);
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let stair = stair_mut(model, id)?;
    let mut given = settings.clone();
    let flags = given.remove("flat");
    let numbers = given.remove("flat_flights");
    let settings = &of_spiral(stair, &given)?;
    stair.settings = changed(&stair.settings, settings)?;
    let flags = match (numbers, flags) {
        // Flight numbers from the panel, counted from 1: "2" or "2 3" or a list.
        (Some(numbers), _) => Some(flights_from_numbers(stair, &numbers)?),
        (None, Some(flags)) => Some(
            serde_json::from_value(flags)
                .map_err(|_| Error::new("Each flight is either flat (true) or not (false)."))?,
        ),
        (None, None) => None,
    };
    if let Some(flags) = flags {
        stair.flat = flat_lengths(stair, &flags)?;
    }
    // What the panel shows is written from the lengths, so it cannot disagree with the shape.
    stair.settings.flat_flights = stair
        .flat
        .iter()
        .enumerate()
        .filter(|(_, l)| **l > 0.0)
        .map(|(i, _)| (i + 1).to_string())
        .collect::<Vec<_>>()
        .join(" ");
    let name = stair.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(&model.stair_styles, &name)?.clone();
        stair_mut(model, id)?.set_style(&style);
    }
    Ok(())
}

/// The flags of the flights that the panel names by number, counted from 1. Text such as "2 3" or a list
/// of numbers both do. A number that is not a flight of this stair is refused.
fn flights_from_numbers(stair: &Stair, value: &Json) -> Result<Vec<bool>> {
    let count = stair.directions.len();
    let bad = || Error::new("A flat flight is named by its number, such as 2 or 2 3.");
    let numbers: Vec<u64> = match value {
        Json::Null => Vec::new(),
        Json::String(text) => text
            .split(|c: char| c == ',' || c.is_whitespace())
            .filter(|s| !s.is_empty())
            .map(|s| s.parse::<u64>().map_err(|_| bad()))
            .collect::<Result<_>>()?,
        Json::Number(n) => vec![n.as_u64().ok_or_else(bad)?],
        Json::Array(items) => items
            .iter()
            .map(|v| v.as_u64().ok_or_else(bad))
            .collect::<Result<_>>()?,
        _ => return Err(bad()),
    };
    let mut flags = vec![false; count];
    for n in numbers {
        if n == 0 || n > count as u64 {
            return Err(Error::new(format!("There is no flight {n} in this stair.")));
        }
        flags[(n - 1) as usize] = true;
    }
    Ok(flags)
}

/// The flat length of each flight for the flags given. A flight that becomes flat keeps the length
/// that it has now; one that stops being flat goes back to its treads.
fn flat_lengths(stair: &Stair, flags: &[bool]) -> Result<Vec<f64>> {
    if flags.len() != stair.directions.len() {
        return Err(Error::new(
            "Each flight is either flat (true) or not (false).",
        ));
    }
    let Course::Flights(now) = stair.course()? else {
        return Err(Error::new("A spiral stair has no flat flights."));
    };
    Ok(flags
        .iter()
        .enumerate()
        .map(|(i, flat)| if *flat { now.run(i) } else { 0.0 })
        .collect())
}

/// The changed values of a stair with what a spiral stair asks for: another radius keeps the angle,
/// and another angle or tread keeps the radius.
fn of_spiral(stair: &Stair, given: &Map<String, Json>) -> Result<Map<String, Json>> {
    let mut settings = given.clone();
    let angle = settings.remove("angle");
    let Some(radius) = stair.settings.radius else {
        if angle.is_some_and(|a| !a.is_null())
            || settings.get("radius").is_some_and(|r| !r.is_null())
        {
            return Err(Error::new(
                "A straight stair cannot become a spiral stair. Draw it again.",
            ));
        }
        return Ok(settings);
    };
    if settings.get("radius").is_some_and(Json::is_null) {
        return Err(Error::new(
            "A spiral stair cannot become a straight stair. Draw it again.",
        ));
    }
    let new_radius = settings.get("radius").and_then(Json::as_f64);
    let steps = settings.get("steps").and_then(Json::as_u64);
    let steps = steps.map_or(stair.steps(), |s| u32::try_from(s).unwrap_or(u32::MAX));
    if let Some(angle) = angle.and_then(|a| a.as_f64()) {
        if !(angle > 0.0 && angle <= 360.0) {
            return Err(Error::new(
                "The turning angle is more than 0° and at most 360°.",
            ));
        }
        let tread = angle.to_radians() * new_radius.unwrap_or(radius) / f64::from(steps.max(1));
        settings.insert("tread".into(), json!(tread));
    } else if let Some(new) = new_radius
        && !settings.contains_key("tread")
    {
        settings.insert("tread".into(), json!(stair.settings.tread * new / radius));
    }
    Ok(settings)
}

/// Cut the hole in a slab that keeps this height free above each step.
fn subtract(model: &mut Model, id: Id, stair: Id, free_height: f64) -> Result<()> {
    if !(free_height.is_finite() && free_height >= 0.0) {
        return Err(Error::new("The free height cannot be less than zero."));
    }
    let stair = model.stairs.get(&stair);
    let stair = stair.ok_or_else(|| Error::new(NO_STAIR))?;
    let slab = model.slabs.get(&id);
    let slab = slab.ok_or_else(|| Error::new(slab::NO_SLAB))?;
    let (z, thickness) = (slab.settings.elevation, slab.thickness());
    let bottom = match slab.settings.alignment {
        SlabAlignment::Top => z - thickness,
        SlabAlignment::Centre => z - thickness / 2.0,
        SlabAlignment::Bottom => z,
    };
    let foot = stair.settings.elevation;
    if bottom + thickness <= foot + SAME {
        return Err(Error::new("The slab is not above the stair."));
    }
    let free_steps = ((bottom - free_height - foot) / stair.riser() + SAME).floor();
    let areas = stair.course()?.area_above(free_steps);
    if areas.is_empty() {
        return Err(Error::new(
            "The stair has that free height under the slab already, so nothing was changed.",
        ));
    }
    if slab::has_hole(model, id, &areas)? {
        return Err(Error::new(
            "The slab has this hole already, so nothing was changed.",
        ));
    }
    if !slab::subtract(model, id, &areas)? {
        return Err(Error::new("The stair does not overlap the slab."));
    }
    Ok(())
}

/// The closed outline that a stair needs cleared above it, at the height of its top.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Clearance {
    /// The height of the top of the stair.
    pub z: f64,
    /// The outlines, each closed. Flights and landings that touch are one outline.
    pub outlines: Vec<Vec<Point>>,
}

impl Model {
    /// The outline of the hole that keeps `free_height` free above the steps of a stair, under a floor slab that is
    /// `slab_thickness` thick and has its top at the top of the stair. It is the hole that
    /// [`Edit::SubtractStair`] cuts.
    pub fn stair_clearance(
        &self,
        id: Id,
        free_height: f64,
        slab_thickness: f64,
    ) -> Result<Clearance> {
        for (what, size) in [
            ("The free height", free_height),
            ("The thickness of the slab", slab_thickness),
        ] {
            if !(size.is_finite() && size >= 0.0) {
                return Err(Error(format!("{what} cannot be less than zero.")));
            }
        }
        let stair = self.stairs.get(&id).ok_or_else(|| Error::new(NO_STAIR))?;
        let foot = stair.settings.elevation;
        let top = foot + stair.settings.height;
        let free_steps =
            ((top - slab_thickness - free_height - foot) / stair.riser() + SAME).floor();
        let areas = stair.course()?.area_above(free_steps);
        if areas.is_empty() {
            return Err(Error::new(
                "The stair has that free height above it already, so it needs no hole.",
            ));
        }
        let mut pieces: Vec<Area> = Vec::new();
        for area in areas {
            let joined = crate::area::plus(&pieces, std::slice::from_ref(&area), stair.scale);
            if joined.touched.first() == Some(&true) {
                pieces = joined.pieces;
            } else {
                pieces.push(area);
            }
        }
        Ok(Clearance {
            z: top,
            outlines: pieces.into_iter().map(|a| a.boundary).collect(),
        })
    }
}
