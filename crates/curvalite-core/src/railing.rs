//! Railings: guards along a path, and their styles. Where the middle of one runs is in
//! [`crate::railing_path`].

use crate::attached::Attachments;
use std::sync::LazyLock;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::attributes::{self, StyleAttributes};
use crate::edit::{Edit, changed};
use crate::model::{Alignment, Id, Model, check_place, check_place_at, check_scale, check_size};
use crate::plan::flat;
use crate::plan_visibility::PlanVisibility;
use crate::railing_path::{self, SAME, Space, moved_aside};
use crate::rebuild::Frame;
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};

/// The newest version of a saved railing that can be read.
pub(crate) const VERSION: u32 = 2;
/// The version of a railing whose style has no attributes of its own. An older Curva Lite can read it.
pub(crate) const PLAIN: u32 = 1;
/// The version of a railing that holds a panel or a thickness of a panel: 0.1.2 would lose them without a word.
pub(crate) const LATEST: u32 = VERSION + 1;

/// The starting railing style.
pub const RAILING_STYLE: &str = "Balusters";

const NO_RAILING: &str = "The railing is not in the model.";

/// What fills the space between the posts.
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Infill {
    /// Round upright bars.
    Balusters,
    /// Round bars along the path.
    Bars,
    /// A panel of glass between the posts.
    Glass,
    /// A panel of mesh or sheet between the posts.
    Mesh,
    /// One of a later version. Its name is kept, so that saving does not lose it.
    #[serde(untagged)]
    Other(String),
}

/// A railing style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct RailingStyle {
    /// Name. No other railing style in the file has it.
    pub name: String,
    /// Height of a railing that has none of its own, up to the top of its top rail.
    pub height: f64,
    /// Diameter of the top rail, or `None` without one.
    pub top_rail: Option<f64>,
    /// The most that posts are apart.
    pub post_spacing: f64,
    /// Width and depth of a post.
    pub post_size: f64,
    /// What is between the posts.
    pub infill: Infill,
    /// The space between two balusters or bars.
    pub clear_gap: f64,
    /// Diameter of a baluster or a bar.
    pub infill_diameter: f64,
    /// The space under the infill.
    pub bottom_gap: f64,
    /// Thickness of a glass or mesh panel. Only a style with such an infill uses it.
    #[serde(default = "panel", skip_serializing_if = "is_panel")]
    pub panel_thickness: f64,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// A Grasshopper definition in a file of 0.1.5 or older. A style that has one is refused.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::removed::Definition>,
    /// The parts of the style, when it is a list of its own: any number of rails, posts and balusters. Empty
    /// for a style that has one of each in the fixed fields above; [`RailingStyle::part_list`] reads both.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub parts: Vec<RailPart>,
}

/// What a part of a railing style is.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum PartKind {
    /// A rail along the path, at the top.
    Rail,
    /// An upright post.
    Post,
    /// A round upright bar between the posts.
    Baluster,
    /// A round bar along the path, between the posts.
    Bar,
    /// A glass panel between the posts. Its size is its thickness.
    Glass,
    /// A mesh panel between the posts. Its size is its thickness.
    Mesh,
}

impl PartKind {
    /// Whether it is the infill of a railing: balusters, bars, or a panel. A list has one kind of infill.
    pub fn is_infill(self) -> bool {
        matches!(
            self,
            PartKind::Baluster | PartKind::Bar | PartKind::Glass | PartKind::Mesh
        )
    }

    /// Whether it is a panel of glass or mesh, whose size is its thickness.
    pub fn is_panel(self) -> bool {
        matches!(self, PartKind::Glass | PartKind::Mesh)
    }
}

/// One part of a railing style that is a list. Its size is the diameter of a rail, a baluster or a bar, or the
/// width and depth of a post; its spacing is the most that posts are apart, or the gap between balusters and bars.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct RailPart {
    /// What it is.
    pub kind: PartKind,
    /// Its size, in metres.
    pub size: f64,
    /// Its spacing, in metres.
    pub spacing: f64,
    /// Its own name, shown in the style's list of parts. Empty for a part of a style with no list.
    #[serde(default, skip_serializing_if = "String::is_empty")]
    pub name: String,
    /// Where it sits across the path, in metres from the middle. Zero is the middle.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub location: f64,
    /// The name of its drawn profile, or `None` for the round or square one that its kind has.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub profile: Option<String>,
    /// Its own attributes: layer, material and the like. Plain unless the user set some.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// Its turn, in degrees, about its own axis. Zero is none.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub turn: f64,
    /// Its height, to its top, from the path. `None` is that of the railing; below 0.6 m or above 2.5 m OPO needs a lift
    /// that it cannot give, so the builder keeps it within that range.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub height: Option<f64>,
    /// The gap under the infill, in metres, from the floor to the bottom of the balusters or bars: OPO's gap under the
    /// infill. Posts and rails do not read it. A part of a style without a list starts with the gap of the style.
    #[serde(
        default = "start_bottom_gap",
        skip_serializing_if = "is_start_bottom_gap"
    )]
    pub bottom_gap: f64,
}

/// The gap under the infill that a part starts with.
const BOTTOM_GAP: f64 = 0.05;

fn start_bottom_gap() -> f64 {
    BOTTOM_GAP
}

fn is_start_bottom_gap(v: &f64) -> bool {
    (v - BOTTOM_GAP).abs() < 1e-12
}

fn is_zero(v: &f64) -> bool {
    *v == 0.0
}

/// The thickness of a panel that a style starts with.
const PANEL: f64 = 0.012;

fn panel() -> f64 {
    PANEL
}

fn is_panel(v: &f64) -> bool {
    (v - PANEL).abs() < 1e-12
}

static STARTING: LazyLock<[RailingStyle; 2]> = LazyLock::new(|| {
    let first = RailingStyle {
        name: RAILING_STYLE.into(),
        height: 1.0,
        top_rail: Some(0.05),
        post_spacing: 1.2,
        post_size: 0.05,
        infill: Infill::Balusters,
        clear_gap: 0.1,
        infill_diameter: 0.016,
        bottom_gap: 0.05,
        panel_thickness: PANEL,
        attributes: StyleAttributes::default(),
        grasshopper: None,
        parts: Vec::new(),
    };
    let bars = RailingStyle {
        name: "Horizontal bars".into(),
        infill: Infill::Bars,
        ..first.clone()
    };
    [first, bars]
});

/// The railing styles that a new file has.
pub fn starting_railing_styles() -> &'static [RailingStyle] {
    &*STARTING
}

impl RailingStyle {
    /// The parts of the style. A style with a list gives it; any other, as saved by 0.1.4 or before, gives the rail,
    /// the posts and the infill that its fixed values say, so that an old file is read as the same railing. Glass and
    /// mesh are panels, not parts, and are not in the list.
    pub fn part_list(&self) -> Vec<RailPart> {
        if !self.parts.is_empty() {
            return self.parts.clone();
        }
        let mut list = Vec::new();
        let plain = |kind, size, spacing| RailPart {
            kind,
            size,
            spacing,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: StyleAttributes::default(),
            height: None,
            turn: 0.0,
            bottom_gap: BOTTOM_GAP,
        };
        if let Some(diameter) = self.top_rail {
            list.push(plain(PartKind::Rail, diameter, 0.0));
        }
        list.push(plain(PartKind::Post, self.post_size, self.post_spacing));
        let infill = match self.infill {
            Infill::Balusters => Some(plain(
                PartKind::Baluster,
                self.infill_diameter,
                self.clear_gap,
            )),
            Infill::Bars => Some(plain(PartKind::Bar, self.infill_diameter, self.clear_gap)),
            Infill::Glass => Some(plain(PartKind::Glass, self.panel_thickness, 0.0)),
            Infill::Mesh => Some(plain(PartKind::Mesh, self.panel_thickness, 0.0)),
            _ => None,
        };
        if let Some(mut part) = infill {
            part.bottom_gap = self.bottom_gap;
            list.push(part);
        }
        list
    }

    /// Makes the list of parts from the fixed values, when the style has none yet, so that an edit keeps what the style had.
    fn make_list(&mut self) {
        if self.parts.is_empty() {
            self.parts = self.part_list();
        }
    }

    /// Adds a part of the kind at the end of the list, with the size and spacing that its fixed values give. Returns its number.
    pub fn add_part(&mut self, kind: PartKind) -> usize {
        self.make_list();
        let (size, spacing) = match kind {
            PartKind::Rail => (self.top_rail.unwrap_or(0.05), 0.0),
            PartKind::Post => (self.post_size, self.post_spacing),
            PartKind::Baluster | PartKind::Bar => (self.infill_diameter, self.clear_gap),
            PartKind::Glass | PartKind::Mesh => (self.panel_thickness, 0.0),
        };
        self.parts.push(RailPart {
            kind,
            size,
            spacing,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: StyleAttributes::default(),
            height: None,
            turn: 0.0,
            bottom_gap: if matches!(kind, PartKind::Baluster | PartKind::Bar) {
                self.bottom_gap
            } else {
                BOTTOM_GAP
            },
        });
        self.parts.len() - 1
    }

    /// Takes the part with this number out of the list. A style keeps at least one part, since an empty list would read
    /// as the fixed values again.
    pub fn remove_part(&mut self, index: usize) -> Result<RailPart> {
        self.make_list();
        if index >= self.parts.len() {
            return Err(Error::new("There is no part with that number."));
        }
        if self.parts.len() == 1 {
            return Err(Error::new("A railing style keeps at least one part."));
        }
        Ok(self.parts.remove(index))
    }

    /// Moves the part with this number one place up (towards the start of the list) or down. Returns its new number.
    pub fn move_part(&mut self, index: usize, up: bool) -> Result<usize> {
        self.make_list();
        if index >= self.parts.len() {
            return Err(Error::new("There is no part with that number."));
        }
        let to = if up {
            index.checked_sub(1)
        } else {
            Some(index + 1).filter(|&t| t < self.parts.len())
        };
        let Some(to) = to else {
            return Err(Error::new("The part is already at that end of the list."));
        };
        self.parts.swap(index, to);
        Ok(to)
    }

    /// Whether the style is a list of its own. 0.1.4 would not read such a list, so its railings need the next version.
    pub(crate) fn has_part_list(&self) -> bool {
        !self.parts.is_empty()
    }

    /// The width of its widest part.
    fn width(&self) -> f64 {
        if self.has_part_list() {
            return self.parts.iter().map(|p| p.size).fold(0.0, f64::max);
        }
        let rail = self.top_rail.unwrap_or(0.0);
        self.post_size.max(rail).max(self.infill_diameter)
    }
}

impl Style for RailingStyle {
    const VERSION: u32 = VERSION;
    const PLAIN: u32 = PLAIN;
    const LATEST: u32 = LATEST;
    const V015: u32 = crate::versions::RAILING_PARTS;
    const V016: u32 = crate::versions::RAILING_PART_GAP;

    fn needs_latest(&self) -> bool {
        matches!(self.infill, Infill::Glass | Infill::Mesh) || !is_panel(&self.panel_thickness)
    }
    const PART: &'static str = "values";

    // 0.1.4 would drop the list of parts without a word.
    fn needs_015(&self) -> bool {
        self.has_part_list()
    }

    /// A list needs the newer number when a part is glass or mesh, which 0.1.5 does not know as a list part, or when a part
    /// has a gap under the infill that differs from the start one, which 0.1.5 does not read. Otherwise it is saved as 0.1.5 saves it.
    fn needs_016(&self) -> bool {
        let gap = self
            .parts
            .iter()
            .any(|p| (p.bottom_gap - BOTTOM_GAP).abs() > 1e-12);
        let panel = self.parts.iter().any(|p| p.kind.is_panel());
        self.has_part_list() && (gap || panel)
    }

    fn of(&self) -> &'static str {
        "railing"
    }

    fn starting_like(&self) -> &'static [RailingStyle] {
        starting_railing_styles()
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

    /// OPO says how large each part can be. That needs its objects, so it is asked later.
    fn check(&self) -> Result<()> {
        crate::removed::refuse_removed(self.grasshopper.as_ref())?;
        check_name(&self.name)?;
        attributes::check(self)?;
        if let Infill::Other(name) = &self.infill {
            return Err(Error(format!(
                "This version of Curva Lite cannot make the infill “{name}”. Update Curva Lite, or \
                 choose balusters or horizontal bars."
            )));
        }
        check_size("The railing's height", Some(self.height))?;
        if self.has_part_list() {
            // A list of parts makes the railing: the fixed values that it replaces are not read, so they are not checked.
            // Balusters and horizontal bars may be together; a panel of glass or mesh is the only infill.
            let panel = self.parts.iter().any(|p| p.kind.is_panel());
            let infills = self.parts.iter().filter(|p| p.kind.is_infill()).count();
            if panel && infills > 1 {
                return Err(Error::new(
                    "A panel of glass or mesh is the only infill of a railing.",
                ));
            }
            for part in &self.parts {
                match part.kind {
                    PartKind::Rail => check_size("The diameter of the top rail", Some(part.size))?,
                    PartKind::Post => {
                        check_size("The size of a post", Some(part.size))?;
                        check_size("The distance between posts", Some(part.spacing))?;
                    }
                    PartKind::Glass | PartKind::Mesh => {
                        check_size("The thickness of the panel", Some(part.size))?;
                        if !(0.0..=0.2).contains(&part.bottom_gap) {
                            return Err(Error(format!(
                                "The gap under the infill must be between 0 and 200 mm. It is {:.0} mm.",
                                part.bottom_gap * 1e3
                            )));
                        }
                    }
                    PartKind::Baluster | PartKind::Bar => {
                        check_size("The diameter of the infill", Some(part.size))?;
                        check_spacing(
                            part.spacing,
                            "The distance between the centres of the balusters must be more than their diameter.",
                        )?;
                        if !(0.0..=0.2).contains(&part.bottom_gap) {
                            return Err(Error(format!(
                                "The gap under the infill must be between 0 and 200 mm. It is {:.0} mm.",
                                part.bottom_gap * 1e3
                            )));
                        }
                    }
                }
            }
            return Ok(());
        }
        check_size("The diameter of the top rail", self.top_rail)?;
        check_size("The distance between posts", Some(self.post_spacing))?;
        check_size("The size of a post", Some(self.post_size))?;
        if matches!(self.infill, Infill::Balusters | Infill::Bars) {
            check_spacing(
                self.clear_gap,
                "The distance between the centres of the balusters must be more than their diameter.",
            )?;
        } else {
            check_size("The gap", Some(self.clear_gap))?;
        }
        check_size("The diameter of the infill", Some(self.infill_diameter))?;
        check_size("The thickness of the panel", Some(self.panel_thickness))?;
        if !(self.bottom_gap.is_finite() && self.bottom_gap >= 0.0) {
            return Err(Error::new(
                "The gap under the infill cannot be less than zero.",
            ));
        }
        if self.infill == Infill::Balusters && self.top_rail.is_none() {
            return Err(Error::new(
                "Balusters hang from the top rail, so a railing with balusters needs one.",
            ));
        }
        Ok(())
    }
}

/// The settings of a railing.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct RailingSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// Whether it carries loads. Information only.
    pub load_bearing: bool,
    /// Its height. `None` is that of the style.
    pub height: Option<f64>,
    /// Which side of the railing lies on the path, looking along it.
    pub alignment: Alignment,
    /// How far it is moved to the left of that.
    pub alignment_offset: f64,
    /// Height of the lowest point of the path.
    pub elevation: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
}

impl Default for RailingSettings {
    fn default() -> Self {
        RailingSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: RAILING_STYLE.into(),
            load_bearing: false,
            height: None,
            alignment: Alignment::Centre,
            alignment_offset: 0.0,
            elevation: 0.0,
            link_to_level: true,
            plan_visibility: PlanVisibility::Projection,
        }
    }
}

fn one() -> f64 {
    1.0
}

/// A railing as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Railing {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// The points of its path. Their heights are measured from the elevation, so that of the
    /// lowest one is 0.
    pub path: Vec<Space>,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    pub settings: RailingSettings,
    /// Its style, so that it comes along to another file.
    pub style: RailingStyle,
    /// Solids that belong to it besides its own shape.
    #[serde(default, skip_serializing_if = "Attachments::is_empty")]
    pub solids: Attachments,
}

impl Railing {
    /// The points of its path, in the model. These are the points that a user drags.
    pub fn points(&self) -> Vec<Space> {
        let z = self.settings.elevation;
        self.path.iter().map(|p| [p[0], p[1], z + p[2]]).collect()
    }

    /// Give it another path. Its elevation is that of the lowest point.
    pub(crate) fn set_points(&mut self, points: &[Space]) {
        let lowest = points.iter().map(|p| p[2]).fold(f64::INFINITY, f64::min);
        self.settings.elevation = lowest;
        self.path = points.iter().map(|p| [p[0], p[1], p[2] - lowest]).collect();
    }

    /// Its height: its own, or that of its style.
    pub fn height(&self) -> f64 {
        let own = self.settings.height;
        own.unwrap_or(self.style.height * self.scale)
    }

    /// The length of its path.
    pub fn length(&self) -> f64 {
        railing_path::length(&self.path)
    }

    /// The line that its parts stand on: the path, moved sideways as its alignment says.
    pub(crate) fn middle(&self) -> Result<Vec<Space>> {
        let half = self.style.width() * self.scale / 2.0;
        let aside = match self.settings.alignment {
            Alignment::Left => -half,
            Alignment::Centre => 0.0,
            Alignment::Right => half,
        };
        moved_aside(&self.path, aside + self.settings.alignment_offset)
    }

    /// Where it stands: at the start of the line in its middle, x along the first stretch and z up.
    pub(crate) fn frame(&self, middle: &[Space]) -> Frame {
        let start = middle.first().copied().unwrap_or_default();
        let first = middle.get(1).and_then(|p| {
            let d = [p[0] - start[0], p[1] - start[1]];
            let length = d[0].hypot(d[1]);
            (length > SAME).then(|| [d[0] / length, d[1] / length])
        });
        let origin = [start[0], start[1], self.settings.elevation];
        Frame::upright(origin, first.unwrap_or([1.0, 0.0]))
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if crate::attached::too_new(self.version, crate::versions::reads::RAILING) {
            return Err(Error::new(crate::model::NEWER));
        }
        let s = &self.settings;
        if self.style.name != s.style {
            return Err(Error(format!(
                "There is no railing style named “{}”.",
                s.style
            )));
        }
        self.style.check()?;
        check_scale(self.scale)?;
        check_place_at(self.scale, self.path.as_flattened())?;
        check_place_at(self.scale, &[s.elevation, s.alignment_offset])?;
        check_size("The railing's height", s.height)?;
        self.middle().map(|_| ())
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        let s = &mut self.settings;
        let sizes = [&mut s.elevation, &mut s.alignment_offset];
        let all = sizes.into_iter().chain(&mut s.height);
        all.chain(self.path.as_flattened_mut())
            .for_each(|v| *v *= factor);
    }
}

impl Styled for Railing {
    type Style = RailingStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&RailingStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &RailingStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
    }
}

/// Apply an edit that is about railings or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let Model {
        railings,
        railing_styles: known,
        ..
    } = model;
    match edit {
        Edit::AddRailingStyle { style } => styles::add(known, style)?,
        Edit::ChangeRailingStyle { name, style } => {
            styles::change(known, railings.values_mut(), name, style)?;
        }
        Edit::DeleteRailingStyle { name } => styles::delete(known, railings.values(), name)?,
        Edit::AddRailing {
            id,
            points,
            settings,
        } => add(model, *id, points, settings)?,
        Edit::ChangeRailings { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        Edit::MoveRailingPoint { id, point, to } => {
            check_place(to)?;
            let railing = railing_mut(model, *id)?;
            let mut points = railing.points();
            let moved = points.get_mut(*point);
            *moved.ok_or_else(|| Error::new("The railing has no such point."))? = *to;
            railing.set_points(&points);
        }
        _ => {}
    }
    Ok(())
}

fn railing_mut(model: &mut Model, id: Id) -> Result<&mut Railing> {
    let railing = model.railings.get_mut(&id);
    railing.ok_or_else(|| Error::new(NO_RAILING))
}

fn add(model: &mut Model, id: Id, points: &[Space], settings: &Map<String, Json>) -> Result<()> {
    check_place(points.as_flattened())?;
    let settings = changed(&RailingSettings::default(), settings)?;
    let style = styles::find(&model.railing_styles, &settings.style)?.clone();
    // Clicking a point twice does not make a stretch.
    let mut points = points.to_vec();
    points.dedup_by(|a, b| {
        let apart = crate::plan::distance(flat(*a), flat(*b));
        apart < SAME && (a[2] - b[2]).abs() < SAME
    });
    if points.len() < 2 {
        return Err(Error::new(
            "The path of a railing needs at least two points.",
        ));
    }
    // The elevation of the settings is measured from where it is drawn.
    let above = settings.elevation;
    let mut railing = Railing {
        fields: Default::default(),
        version: VERSION,
        id,
        path: Vec::new(),
        scale: 1.0,
        settings,
        solids: Attachments::default(),
        style,
    };
    railing.set_points(&points);
    railing.settings.elevation += above;
    model.railings.insert(id, railing);
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let railing = railing_mut(model, id)?;
    railing.settings = changed(&railing.settings, settings)?;
    let name = railing.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(&model.railing_styles, &name)?.clone();
        railing_mut(model, id)?.set_style(&style);
    }
    Ok(())
}

/// The clear gap between balusters or bars must be more than zero: their spacing is measured between centres, so a
/// gap that is not more than zero would put the centres closer than the diameter.
fn check_spacing(gap: f64, message: &str) -> Result<()> {
    if gap.is_finite() && gap > 0.0 {
        Ok(())
    } else {
        Err(Error::new(message))
    }
}
