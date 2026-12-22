//! Plan and section drawings: what a drawing is of, which objects it shows, and when it is out of
//! date. The linework itself is made in Rhino. Drawings stand alone, as levels do: nothing in a
//! [`Session`] depends on them.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::opening_elevation::Elevation;
use crate::plan_cut::OwnCut;
use crate::plan_visibility::PlanVisibility;
use crate::stamp::Stamp;

use crate::cut::{CutLines, PlanText};
use crate::drawing_style::DrawingStyle;
use crate::guide_view::DrawnGuide;
use crate::levels::{LevelList, LevelPlace};
use crate::model::{Id, check_place, check_size};
use crate::plan::{Point, dot, sub};
use crate::preview::Line;
use crate::rebuild::Joint;
use crate::section::Section;
use crate::space_view::PlacedSpace;
use crate::tag_view::PlacedTag;
use crate::{Error, Result, Session};

/// The newest version of a saved drawing that can be read.
const VERSION: u32 = 2;
/// The version of a drawing with what the published 0.1.2 does not know: it refuses it and drops nothing.
const LATEST: u32 = VERSION + 1;

/// The smallest side of an area.
const SMALLEST: f64 = 0.01;

/// Places closer than this are the same.
const SAME: f64 = 1e-6;

/// What a drawing is.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum DrawingKind {
    /// A floor plan of a level.
    Plan,
    /// What a section line sees.
    Section,
    /// Doors or windows that are the same, seen from the front.
    OpeningElevation,
}

/// How far down a plan looks.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum ViewDepth {
    /// To the level itself.
    #[default]
    Level,
    /// To the level under it.
    LevelBelow,
    /// Everything under the cut.
    Unlimited,
    /// Only what is cut.
    NoProjection,
}

/// Which way a plan looks.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum PlanType {
    /// Down onto the floor.
    #[default]
    Floor,
    /// Up at the ceiling, from the cut of the level: a reflected ceiling plan.
    Ceiling,
}

fn yes() -> bool {
    true
}

/// The settings of a drawing.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct DrawingSettings {
    /// The text under it.
    pub title: String,
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// The level of a plan.
    pub level: Option<Id>,
    /// The section line of a section.
    pub section: Option<Id>,
    /// The height of the cut from the level, or `None` for that of the level.
    pub cut_plane_height: Option<f64>,
    /// How far down a plan looks.
    pub view_depth: ViewDepth,
    /// Whether the edge of the area of a plan is drawn.
    pub show_boundary: bool,
    /// Floor plan or ceiling plan.
    #[serde(skip_serializing_if = "is_floor")]
    pub plan_type: PlanType,
    /// Whether the drawing is made again by itself when what it is of changes.
    #[serde(skip_serializing_if = "is_false")]
    pub auto_update: bool,
    /// How many times the drawing is shown larger than the model: 1 is true size.
    #[serde(default = "one", skip_serializing_if = "is_one")]
    pub scale: f64,
    /// Whether a section shows what is behind the cut. Without it, only what is cut.
    #[serde(default = "yes", skip_serializing_if = "is_true")]
    pub show_projection: bool,
    /// The style of a plan or section drawing, whole. Without one nothing changes about the objects in it.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub drawing_style: Option<Box<DrawingStyle>>,
    /// How near two lines of the drawing must be to join, in metres, or none for the tolerance of the file.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub tolerance: Option<f64>,
    /// The angle in degrees under which two edges count as one, or none for the angle of the file.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub angle_tolerance: Option<f64>,
    /// Own fields of the drawing and their values, by field name. They show in its title as `%<parameters["Name"]>%`.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// How far the title lies from its place under the drawing, in metres of the drawing, or none.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub title_offset: Option<[f64; 2]>,
    /// The doors or windows of an opening elevation. It shows the first that is still in the model.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub openings: Vec<Id>,
    /// The style of an opening elevation, or nothing for the first.
    pub style: String,
}

impl Default for DrawingSettings {
    fn default() -> Self {
        DrawingSettings {
            title: String::new(),
            name: String::new(),
            description: String::new(),
            level: None,
            section: None,
            cut_plane_height: None,
            view_depth: ViewDepth::default(),
            show_boundary: false,
            plan_type: PlanType::Floor,
            auto_update: false,
            scale: 1.0,
            show_projection: true,
            drawing_style: None,
            tolerance: None,
            angle_tolerance: None,
            fields: Default::default(),
            title_offset: None,
            openings: Vec::new(),
            style: String::new(),
        }
    }
}

/// A drawing as it is saved. Where it lies is the place of its block.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Drawing {
    /// Version of the saved data.
    pub version: u32,
    /// What it is.
    pub kind: DrawingKind,
    /// Two opposite corners of the area of a plan, the lowest first.
    #[serde(default)]
    pub area: Option<[Point; 2]>,
    /// The corners of the area when it comes from a closed curve.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub outline: Option<Vec<Point>>,
    /// What it was made from, to see whether that changed.
    #[serde(default)]
    pub made_from: String,
    /// Settings.
    #[serde(default)]
    pub settings: DrawingSettings,
}

/// A change to a drawing.
#[derive(Debug, Clone, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum DrawingEdit {
    /// A new plan.
    NewPlan {
        /// Its level.
        level: Id,
        /// Two opposite corners of its area.
        corners: [Point; 2],
        /// The corners of a closed flat curve, when the area comes from one. The corners above are then
        /// ignored.
        #[serde(default)]
        outline: Option<Vec<Point>>,
        /// The settings that are not the starting ones.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// A new section.
    NewSection {
        /// Its section line.
        section: Id,
        /// The settings that are not the starting ones.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// A new opening elevation.
    NewOpeningElevation {
        /// The doors or windows that it is of.
        openings: Vec<Id>,
    },
    /// Change some settings; those that are not named stay.
    Change {
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a corner of the area of a plan.
    MoveCorner {
        /// Which: anticlockwise from the lowest.
        corner: usize,
        /// Where to, in the drawing: from its first corner.
        to: Point,
    },
}

/// An object that a drawing can show.
#[derive(Debug, Clone, Deserialize)]
pub struct Source {
    /// The object.
    pub id: Id,
    /// The lowest corner of its box.
    pub low: [f64; 3],
    /// The highest corner of its box.
    pub high: [f64; 3],
    /// A text that is another one when the object has another shape.
    pub shape: String,
}

/// A plane that limits what a drawing shows.
#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
pub struct Plane {
    /// A point on it.
    pub point: [f64; 3],
    /// The direction to what stays.
    pub keeps: [f64; 3],
}

/// How a drawing looks at the model.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct DrawingView {
    /// The place in the model of the drawing's own zero.
    pub origin: [f64; 3],
    /// The direction in the model of the drawing's x axis.
    pub x_axis: [f64; 3],
    /// The direction in the model of the drawing's y axis.
    pub y_axis: [f64; 3],
    /// The cut.
    pub cut: Plane,
    /// How far it sees, or `None` for everything.
    pub depth: Option<Plane>,
    /// Whether it shows anything besides what is cut.
    pub has_projection: bool,
    /// Its width.
    pub width: f64,
    /// Its height, or `None` when that depends on the model.
    pub height: Option<f64>,
    /// Where the next level starts. It is left out of what decides whether a drawing is up to date,
    /// so drawings of earlier versions stay so.
    #[serde(skip)]
    pub next_level: Option<f64>,
    /// Where the level of a plan is. It is left out for the same reason.
    #[serde(skip)]
    pub level: Option<f64>,
    /// The pieces of a section line with jogs, each with its four planes. Without jogs it is empty and
    /// `cut` and `depth` say it all.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub pieces: Vec<[Plane; 4]>,
    /// The corners of the area, in the model, when it comes from a curve.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub outline: Option<Vec<Point>>,
    /// Whether it looks up from the cut: a ceiling plan. It is still seen from above, as a plan.
    #[serde(skip_serializing_if = "is_false")]
    pub reflected: bool,
    /// The tolerance of the drawing in metres, when it has its own.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub tolerance: Option<f64>,
    /// Its angle tolerance in degrees, when it has its own.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub angle_tolerance: Option<f64>,
}

/// What a drawing shows now.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Content {
    /// The objects to draw.
    pub shown: Vec<Id>,
    /// Those of them that are cut.
    pub cut: Vec<Id>,
    /// What to draw besides the solids, in the model: the lines between the layers of walls and
    /// slabs that are cut, the swing of doors, and the cut line and the arrow of stairs.
    pub lines: Vec<ObjectLines>,
    /// The joints between walls or beams that it shows. No line is there.
    pub joints: Vec<Joint>,
    /// The lines of beams and stairs above the cut of a plan, in the model.
    pub overhead: Vec<ObjectLines>,
    /// The numbers of the steps of stairs that are cut, in the model.
    pub texts: Vec<PlanText>,
    /// The spaces on the level of a plan.
    pub spaces: Vec<PlacedSpace>,
    /// The tags of objects on the level of a plan.
    pub tags: Vec<PlacedTag>,
    /// The guides, in the model.
    pub guides: Vec<DrawnGuide>,
    /// What a plan cuts at a height of its own.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub own_cuts: Vec<OwnCut>,
    /// Whether the drawing was made from exactly this.
    pub is_current: bool,
}

/// Lines of one object, in the model.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ObjectLines {
    /// The object.
    pub id: Id,
    /// The lines.
    pub lines: Vec<Line>,
}

/// A drawing, and how to make it.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct DrawingPlan {
    /// What to save.
    pub drawing: Drawing,
    /// How far its zero moved in the drawing, because its first corner did.
    pub shift: Point,
    /// How it looks at the model, or `None` when it cannot be made.
    pub view: Option<DrawingView>,
    /// Why it cannot be made, for the user.
    pub lost: Option<String>,
    /// What it shows, when the objects are known.
    pub content: Option<Content>,
    /// What an opening elevation shows.
    pub elevation: Option<Elevation>,
}

impl Drawing {
    /// Check that its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > crate::versions::DRAWING {
            return Err(Error::new(
                "This drawing was made by a newer version of Curva Lite. Update Curva Lite to \
                 change it.",
            ));
        }
        if self.kind == DrawingKind::Plan {
            let Some([low, high]) = self.area else {
                return Err(Error::new("A plan drawing needs an area."));
            };
            check_place(&[low[0], low[1], high[0], high[1]])?;
            if high[0] - low[0] < SMALLEST || high[1] - low[1] < SMALLEST {
                return Err(Error::new("The area of the drawing is too small."));
            }
        }
        if let Some(points) = &self.outline {
            check_place(points.as_flattened())?;
            box_of(points)?;
        }
        if !(self.settings.scale.is_finite() && self.settings.scale > 0.0) {
            return Err(Error::new("The scale of a drawing must be more than zero."));
        }
        if let Some(style) = &self.settings.drawing_style {
            style.check()?;
        }
        check_size("The tolerance", self.settings.tolerance)?;
        if let Some(angle) = self.settings.angle_tolerance
            && !(angle.is_finite() && angle > 0.0 && angle <= 90.0)
        {
            return Err(Error::new(
                "The angle tolerance of a drawing is more than 0 and at most 90 degrees.",
            ));
        }
        if let Some(offset) = self.settings.title_offset
            && !(offset.iter().all(|v| v.is_finite() && v.abs() <= 1e7))
        {
            return Err(Error::new(
                "The place of the title is too far from the drawing.",
            ));
        }
        check_size("The cut plane height", self.settings.cut_plane_height)
    }

    /// The version that an older Curva Lite can still read: 2 when it has what that would get wrong.
    fn needed_version(&self) -> u32 {
        let is_ceiling = self.settings.plan_type == PlanType::Ceiling;
        let own = self.settings.scale != 1.0
            || !self.settings.show_projection
            || self.settings.drawing_style.is_some()
            || self.settings.auto_update;
        let tolerant = self.settings.tolerance.is_some() || self.settings.angle_tolerance.is_some();
        let new = !self.settings.fields.is_empty()
            || self.settings.title_offset.is_some()
            || self
                .settings
                .drawing_style
                .as_ref()
                .is_some_and(|s| s.needs_next());
        if new {
            crate::versions::DRAWING
        } else if tolerant {
            LATEST
        } else if self.outline.is_some() || is_ceiling || own {
            VERSION
        } else {
            1
        }
    }

    /// Make everything about it this many times larger, as after another unit.
    pub fn enlarge(&mut self, factor: f64) {
        let area = self.area.iter_mut().flatten().flatten();
        let outline = self.outline.iter_mut().flatten().flatten();
        area.chain(outline)
            .chain(&mut self.settings.cut_plane_height)
            // The absolute tolerance is a length and goes with the unit; the angle tolerance does not.
            .chain(&mut self.settings.tolerance)
            .for_each(|v| *v *= factor);
        if let Some(offset) = &mut self.settings.title_offset {
            offset.iter_mut().for_each(|v| *v *= factor);
        }
    }

    fn new(kind: DrawingKind, settings: DrawingSettings) -> Drawing {
        Drawing {
            version: 1,
            kind,
            area: None,
            outline: None,
            made_from: String::new(),
            settings,
        }
    }

    /// Drag a corner. The opposite one stays. Answers how far the first corner moved.
    fn move_corner(&mut self, corner: usize, to: Point) -> Result<Point> {
        if let (Some(points), Some([low, _])) = (&mut self.outline, self.area) {
            let point = points
                .get_mut(corner)
                .ok_or_else(|| Error::new("This drawing has no such point."))?;
            *point = [low[0] + to[0], low[1] + to[1]];
            let area = box_of(points)?;
            self.area = Some(area);
            return Ok(sub(area[0], low));
        }
        let (Some([low, high]), 0..=3) = (self.area, corner) else {
            return Err(Error::new("This drawing has no such corner."));
        };
        let opposite = match corner {
            0 => high,
            1 => [low[0], high[1]],
            2 => low,
            _ => [high[0], low[1]],
        };
        let area = between([low[0] + to[0], low[1] + to[1]], opposite);
        self.area = Some(area);
        Ok(sub(area[0], low))
    }
}

/// The box around the corners of an area that comes from a curve.
fn box_of(points: &[Point]) -> Result<[Point; 2]> {
    if points.len() < 3 {
        return Err(Error::new(
            "An area from a curve needs at least three corners.",
        ));
    }
    let low = points
        .iter()
        .fold([f64::MAX; 2], |m, p| [m[0].min(p[0]), m[1].min(p[1])]);
    let high = points
        .iter()
        .fold([f64::MIN; 2], |m, p| [m[0].max(p[0]), m[1].max(p[1])]);
    Ok([low, high])
}

fn between(a: Point, b: Point) -> [Point; 2] {
    [
        [a[0].min(b[0]), a[1].min(b[1])],
        [a[0].max(b[0]), a[1].max(b[1])],
    ]
}

impl LevelList {
    fn level_name(&self, id: Option<Id>) -> Option<&str> {
        let mut all = self.buildings.iter().flat_map(|b| &b.levels);
        all.find(|l| Some(l.id) == id).map(|l| l.name.as_str())
    }

    /// The level and the one under it in its building.
    fn level_and_below(&self, id: Option<Id>) -> Option<(LevelPlace, Option<LevelPlace>)> {
        let places = self.places();
        let place = |id: Id| places.iter().find(|p| p.id == id).cloned();
        self.buildings.iter().find_map(|b| {
            let at = b.levels.iter().position(|l| Some(l.id) == id)?;
            let below = at.checked_sub(1).and_then(|i| b.levels.get(i));
            Some((place(b.levels[at].id)?, below.and_then(|l| place(l.id))))
        })
    }
}

impl Session {
    /// A drawing after a change, with what it shows.
    ///
    /// `objects` are all that can be drawn. With `make`, the drawing is said to be made from them.
    pub fn drawing(
        &self,
        levels: &LevelList,
        drawing: Option<Drawing>,
        edit: Option<&DrawingEdit>,
        objects: Option<&[Source]>,
        make: bool,
    ) -> Result<DrawingPlan> {
        if let Some(saved) = &drawing {
            saved.check()?;
        }
        let (mut drawing, shift) = self.edited(levels, drawing, edit)?;
        drawing.check()?;
        if drawing.kind == DrawingKind::OpeningElevation {
            return Ok(self.opening_elevation(drawing, shift, make));
        }
        let (view, lost) = match self.view(levels, &drawing) {
            Ok(view) => (Some(view), None),
            Err(e) => (None, Some(e.0)),
        };
        let content = match (&view, objects) {
            (Some(view), Some(all)) => {
                let (mut content, stamp) = self.content(view, all);
                if make {
                    drawing.made_from.clone_from(&stamp);
                }
                content.is_current = drawing.made_from == stamp;
                Some(content)
            }
            _ => None,
        };
        Ok(DrawingPlan {
            drawing,
            shift,
            view,
            lost,
            content,
            elevation: None,
        })
    }

    fn edited(
        &self,
        levels: &LevelList,
        drawing: Option<Drawing>,
        edit: Option<&DrawingEdit>,
    ) -> Result<(Drawing, Point)> {
        let mut shift = [0.0, 0.0];
        let drawing = match (drawing, edit) {
            (
                None,
                Some(DrawingEdit::NewPlan {
                    level,
                    corners,
                    outline,
                    settings,
                }),
            ) => {
                let start = DrawingSettings {
                    title: levels.level_name(Some(*level)).unwrap_or_default().into(),
                    level: Some(*level),
                    // As much as a live floor plan shows, so that both agree.
                    view_depth: ViewDepth::Unlimited,
                    show_boundary: true,
                    ..DrawingSettings::default()
                };
                let mut made = Drawing::new(DrawingKind::Plan, changed(&start, settings)?);
                match outline {
                    Some(points) => {
                        made.area = Some(box_of(points)?);
                        made.outline = Some(points.clone());
                    }
                    None => made.area = Some(between(corners[0], corners[1])),
                }
                made
            }
            (None, Some(DrawingEdit::NewSection { section, settings })) => {
                let start = DrawingSettings {
                    title: self.reference(Some(*section)).unwrap_or_default(),
                    section: Some(*section),
                    ..DrawingSettings::default()
                };
                Drawing::new(DrawingKind::Section, changed(&start, settings)?)
            }
            (None, Some(DrawingEdit::NewOpeningElevation { openings })) => Drawing::new(
                DrawingKind::OpeningElevation,
                DrawingSettings {
                    openings: openings.clone(),
                    style: crate::elevation_style::ELEVATION_STYLE.to_string(),
                    ..DrawingSettings::default()
                },
            ),
            (Some(mut d), Some(DrawingEdit::Change { settings })) => {
                let before = d.settings.clone();
                d.settings = changed(&before, settings)?;
                self.follow_title(levels, &before, &mut d.settings);
                d
            }
            (Some(mut d), Some(DrawingEdit::MoveCorner { corner, to })) => {
                shift = d.move_corner(*corner, *to)?;
                d
            }
            (Some(d), None) => d,
            _ => return Err(Error::new("There is no drawing to change.")),
        };
        let mut drawing = drawing;
        drawing.version = drawing.version.max(drawing.needed_version());
        Ok((drawing, shift))
    }

    fn reference(&self, section: Option<Id>) -> Option<String> {
        let section = self.model().sections.get(&section?)?;
        let reference = section.settings.reference.trim();
        Some(format!("{reference} - {reference}'"))
    }

    /// With another level or section, a title that is still the name of the old one becomes that of
    /// the new one.
    fn follow_title(&self, levels: &LevelList, old: &DrawingSettings, new: &mut DrawingSettings) {
        let subject = |s: &DrawingSettings| {
            let level = levels.level_name(s.level).map(str::to_owned);
            level.or_else(|| self.reference(s.section))
        };
        if old.title == new.title
            && subject(old).is_some_and(|name| name == old.title)
            && let Some(name) = subject(new)
        {
            new.title = name;
        }
    }

    fn view(&self, levels: &LevelList, drawing: &Drawing) -> Result<DrawingView> {
        let s = &drawing.settings;
        let lost = |what: &str, other: &str| {
            let title = s.title.trim();
            Err(Error(format!(
                "The {what} of drawing “{title}” is not in the model any more, so the drawing \
                 stays as it is and cannot be updated. Choose another {other} in its properties."
            )))
        };
        let tolerant = |mut view: DrawingView| {
            view.tolerance = s.tolerance;
            view.angle_tolerance = s.angle_tolerance;
            view
        };
        match drawing.kind {
            DrawingKind::Plan => match (levels.level_and_below(s.level), drawing.area) {
                (Some((level, below)), Some(area)) => {
                    Ok(tolerant(plan_view(drawing, area, &level, below)))
                }
                _ => lost("level", "level"),
            },
            DrawingKind::Section => {
                let found = s.section.and_then(|id| self.model().sections.get(&id));
                found.map_or_else(
                    || lost("section line", "section"),
                    |l| Ok(tolerant(section_view(l, s.show_projection))),
                )
            }
            DrawingKind::OpeningElevation => Err(Error::new("An opening elevation is not a view.")),
        }
    }

    /// What a view shows, and a text that is another one when anything of that changes.
    fn content(&self, view: &DrawingView, all: &[Source]) -> (Content, String) {
        // Nothing of a space or a tag is drawn like a solid.
        let model = self.model();
        let is_flat = |id: &Id| model.spaces.contains_key(id) || model.tags.contains_key(id);
        // Only a plan leaves out what is hidden in plans.
        let is_hidden =
            |id: &Id| view.is_plan() && model.plan_visibility(id) == PlanVisibility::Hidden;
        let mut own = self.own_cuts_in(view);
        // What has a cut of its own is seen as if it stood where the plan cuts it there.
        let mut placed = all.to_vec();
        for o in &mut placed {
            if let Some(cut) = own.iter().find(|c| c.id == o.id) {
                (o.low[2], o.high[2]) = (o.low[2] + cut.shift, o.high[2] + cut.shift);
            }
        }
        let solid = placed
            .iter()
            .filter(|o| !is_flat(&o.id) && !is_hidden(&o.id));
        let mut shown: Vec<&Source> = solid.filter(|o| view.shows(o)).collect();
        shown.sort_by_key(|o| o.id);
        let cut: Vec<Id> = shown
            .iter()
            .filter(|o| view.cuts(o))
            .map(|o| o.id)
            .collect();
        let (lines, texts) = self.lines(view, &cut, &own);
        let is_drawn = |id: &Id| shown.iter().any(|o| o.id == *id);
        own.retain(|o| is_drawn(&o.id) || o.wall.is_some_and(|w| is_drawn(&w)));
        let mut stamp = Stamp::new();
        stamp.add(view);
        for object in &shown {
            stamp.add(&(object.id, &object.shape));
        }
        stamp.add(&lines);
        let shown: Vec<Id> = shown.iter().map(|o| o.id).collect();
        let joints = self.joints().iter();
        let joints: Vec<Joint> = joints
            .filter(|j| j.walls.iter().all(|w| shown.binary_search(w).is_ok()))
            .cloned()
            .collect();
        // Without any, the text is that of earlier versions, so their drawings stay up to date.
        if !joints.is_empty() {
            stamp.add(&joints);
        }
        let overhead = self.lines_above(view, all);
        if !overhead.is_empty() {
            stamp.add(&overhead);
        }
        if !texts.is_empty() {
            stamp.add(&texts);
        }
        if !own.is_empty() {
            stamp.add(&own);
        }
        let spaces = self.spaces_in(view, all);
        if !spaces.is_empty() {
            stamp.add(&spaces);
        }
        let tags = self.tags_in(view, all);
        if !tags.is_empty() {
            stamp.add(&tags);
        }
        let guides = self.guides_in(view);
        if !guides.is_empty() {
            stamp.add(&guides);
        }
        let content = Content {
            shown,
            cut,
            lines,
            joints,
            overhead,
            texts,
            spaces,
            tags,
            guides,
            own_cuts: own,
            is_current: false,
        };
        (content, stamp.text())
    }

    /// The spaces on the level of a plan, of the objects that can be drawn.
    fn spaces_in(&self, view: &DrawingView, all: &[Source]) -> Vec<PlacedSpace> {
        let mut spaces = self.placed_spaces();
        spaces.retain(|s| view.is_on_level(s.frame.origin[2]) && view.has(s.id, all));
        spaces
    }

    /// The tags of objects on the level of a plan, of those that can be drawn.
    fn tags_in(&self, view: &DrawingView, all: &[Source]) -> Vec<PlacedTag> {
        let mut tags = self.placed_tags(|base| view.is_on_level(base));
        tags.retain(|t| view.has(t.id, all));
        tags
    }

    /// The lines of beams and stairs above the cut of a plan, of the objects that can be drawn.
    fn lines_above(&self, view: &DrawingView, all: &[Source]) -> Vec<ObjectLines> {
        if !view.is_plan() {
            return Vec::new();
        }
        let mut beams = self.overhead(view.cut.point[2], view.next_level);
        let own = self.own_cuts_in(view);
        beams.retain(|b| own.iter().all(|o| o.id != b.id));
        beams.retain(|b| all.iter().any(|o| o.id == b.id && !view.is_beside(o)));
        beams
    }

    /// What a plan cuts at a height of its own.
    fn own_cuts_in(&self, view: &DrawingView) -> Vec<OwnCut> {
        if !view.is_plan() {
            return Vec::new();
        }
        self.own_cuts(view.cut.point[2], view.level, view.next_level)
    }

    /// The lines and the texts of the objects that are cut.
    fn lines(
        &self,
        view: &DrawingView,
        cut: &[Id],
        own: &[OwnCut],
    ) -> (Vec<ObjectLines>, Vec<PlanText>) {
        let mut texts = Vec::new();
        let mut lines = if view.is_plan() {
            let mut all = self.plan_lines(view.cut.point[2], own);
            all.retain(|l| cut.contains(&l.id));
            texts = all
                .iter_mut()
                .flat_map(|l| std::mem::take(&mut l.texts))
                .collect();
            let swings = own.iter().map(|o| ObjectLines {
                id: o.id,
                lines: o.lines.clone(),
            });
            all.into_iter().map(in_model).chain(swings).collect()
        } else {
            let mut lines = self.upright_layer_lines(view);
            lines.extend(self.level_layer_lines(view));
            lines.extend(self.sloped_layer_lines(view));
            lines
        };
        lines.retain(|l: &ObjectLines| cut.contains(&l.id) && !l.lines.is_empty());
        lines.sort_by_key(|l| l.id);
        (lines, texts)
    }
}

fn in_model(cut: CutLines) -> ObjectLines {
    let place = |line: Line| line.into_iter().map(|p| cut.frame.in_model(p)).collect();
    ObjectLines {
        id: cut.id,
        lines: cut.lines.into_iter().map(place).collect(),
    }
}

fn plan_view(
    drawing: &Drawing,
    [low, high]: [Point; 2],
    level: &LevelPlace,
    below: Option<LevelPlace>,
) -> DrawingView {
    let s = &drawing.settings;
    let cut = s.cut_plane_height.map_or(level.cut_z, |h| level.z + h);
    let ceiling = s.plan_type == PlanType::Ceiling;
    // A ceiling plan looks up: the depth is where the level above is, or the one after it.
    let next = level.height.map(|h| level.z + h);
    let depth = match (s.view_depth, ceiling) {
        (ViewDepth::Level, false) => Some(level.z),
        // Under the lowest level there is none to go down to.
        (ViewDepth::LevelBelow, false) => Some(below.map_or(level.z, |b| b.z)),
        (ViewDepth::Level, true) => next,
        (ViewDepth::LevelBelow, true) => next,
        (ViewDepth::Unlimited | ViewDepth::NoProjection, _) => None,
    };
    let up = if ceiling { 1.0 } else { -1.0 };
    DrawingView {
        origin: [low[0], low[1], 0.0],
        x_axis: [1.0, 0.0, 0.0],
        y_axis: [0.0, 1.0, 0.0],
        cut: Plane {
            point: [low[0], low[1], cut],
            keeps: [0.0, 0.0, up],
        },
        depth: depth.map(|z| Plane {
            point: [low[0], low[1], z],
            keeps: [0.0, 0.0, -up],
        }),
        has_projection: s.view_depth != ViewDepth::NoProjection,
        width: high[0] - low[0],
        height: Some(high[1] - low[1]),
        next_level: level.height.map(|h| level.z + h),
        level: Some(level.z),
        pieces: Vec::new(),
        outline: drawing.outline.clone(),
        reflected: ceiling,
        tolerance: None,
        angle_tolerance: None,
    }
}

fn section_view(line: &Section, show_projection: bool) -> DrawingView {
    let [cut, depth, ..] = line.limits();
    let looks = cut.keeps;
    // To the right for someone who looks in that direction.
    let right = [looks[1], -looks[0]];
    let path = line.path();
    let along = |p: &Point| dot(*p, right);
    let left_end = path
        .iter()
        .min_by(|a, b| along(a).total_cmp(&along(b)))
        .copied()
        .unwrap_or(line.start);
    let right_end = path
        .iter()
        .max_by(|a, b| along(a).total_cmp(&along(b)))
        .copied()
        .unwrap_or(line.end);
    let z = line.settings.elevation;
    let upright = |p: Point, keeps: Point| Plane {
        point: [p[0], p[1], z],
        keeps: [keeps[0], keeps[1], 0.0],
    };
    let pieces = line.pieces();
    DrawingView {
        origin: [left_end[0], left_end[1], z],
        x_axis: [right[0], right[1], 0.0],
        y_axis: [0.0, 0.0, 1.0],
        cut: upright(cut.point, cut.keeps),
        depth: Some(upright(depth.point, depth.keeps)),
        has_projection: show_projection,
        width: dot(sub(right_end, left_end), right),
        height: None,
        next_level: None,
        level: None,
        pieces: if line.jogs.is_empty() {
            Vec::new()
        } else {
            pieces
                .iter()
                .map(|p| p.map(|l| upright(l.point, l.keeps)))
                .collect()
        },
        outline: None,
        reflected: false,
        tolerance: None,
        angle_tolerance: None,
    }
}

impl Plane {
    /// How far a box reaches on the side that stays: from its nearest to its furthest corner. Less
    /// than zero is on the other side.
    fn reach(&self, o: &Source) -> (f64, f64) {
        reach(self.point, self.keeps, o)
    }
}

fn reach(from: [f64; 3], way: [f64; 3], o: &Source) -> (f64, f64) {
    (0..3).fold((0.0, 0.0), |(near, far), i| {
        let (a, b) = (
            way[i] * (o.low[i] - from[i]),
            way[i] * (o.high[i] - from[i]),
        );
        (near + a.min(b), far + a.max(b))
    })
}

impl DrawingView {
    pub(crate) fn is_plan(&self) -> bool {
        self.cut.keeps[2] != 0.0
    }

    /// Whether something that starts at this height is on the level of a plan.
    pub(crate) fn is_on_level(&self, z: f64) -> bool {
        let is_below_next = self.next_level.is_none_or(|n| z < n - SAME);
        self.level.is_some_and(|l| z > l - SAME) && is_below_next
    }

    /// Whether the area has some of this object.
    fn has(&self, id: Id, all: &[Source]) -> bool {
        all.iter().any(|o| o.id == id && !self.is_beside(o))
    }

    /// Whether the cut goes through an object. One that only touches it is not cut.
    fn cuts(&self, o: &Source) -> bool {
        if !self.pieces.is_empty() {
            return self.pieces.iter().any(|p| {
                let (near, far) = p[0].reach(o);
                Self::is_between_ends(p, o) && near < -SAME && far > SAME
            });
        }
        let (near, far) = self.cut.reach(o);
        near < -SAME && far > SAME
    }

    fn is_too_far(depth: Plane, o: &Source) -> bool {
        let (near, far) = depth.reach(o);
        far < SAME && (near < -SAME || far < -SAME)
    }

    /// Whether an object is not wholly past an end of a piece.
    fn is_between_ends(piece: &[Plane; 4], o: &Source) -> bool {
        piece[2..].iter().all(|end| end.reach(o).1 >= SAME)
    }

    /// Whether an object is wholly beside the area.
    fn is_beside(&self, o: &Source) -> bool {
        let beside = |size: Option<f64>, axis: [f64; 3]| {
            let (low, high) = reach(self.origin, axis, o);
            size.is_some_and(|size| {
                let is_flat = high - low < SAME;
                let edge = if is_flat { -SAME } else { SAME };
                high < edge || low > size - edge
            })
        };
        if self.outline_misses(o) {
            return true;
        }
        beside(Some(self.width), self.x_axis) || beside(self.height, self.y_axis)
    }

    /// Whether the area is a curve, and the box of the object is wholly outside it.
    fn outline_misses(&self, o: &Source) -> bool {
        use geo::{Intersects, LineString, Polygon, Rect, coord};
        let Some(points) = &self.outline else {
            return false;
        };
        let ring: Vec<_> = points.iter().map(|p| coord! { x: p[0], y: p[1] }).collect();
        let area = Polygon::new(LineString::from(ring), Vec::new());
        let flat = |i: usize| [o.low[i], o.high[i]];
        let (x, y) = (flat(0), flat(1));
        let rect = Rect::new(coord! { x: x[0], y: y[0] }, coord! { x: x[1], y: y[1] });
        !area.intersects(&rect)
    }

    /// Whether it shows an object: not one in front of the cut, past the depth or beside the area.
    /// One that only touches a limit is outside. Something flat that lies on the depth is inside:
    /// it belongs to the level that it lies on.
    fn shows(&self, o: &Source) -> bool {
        if self.is_beside(o) {
            return false;
        }
        if !self.has_projection {
            return self.cuts(o);
        }
        if !self.pieces.is_empty() {
            return self.pieces.iter().any(|p| {
                Self::is_between_ends(p, o) && p[0].reach(o).1 >= SAME && !Self::is_too_far(p[1], o)
            });
        }
        let in_front = self.cut.reach(o).1 < SAME;
        !in_front && !self.depth.is_some_and(|depth| Self::is_too_far(depth, o))
    }
}

fn one() -> f64 {
    1.0
}

fn is_one(v: &f64) -> bool {
    *v == 1.0
}

fn is_false(v: &bool) -> bool {
    !*v
}

fn is_true(v: &bool) -> bool {
    *v
}

fn is_floor(v: &PlanType) -> bool {
    *v == PlanType::Floor
}

/// Settings with some values replaced. The ones that are left out of the saved text when they have their
/// starting value can be set too.
fn changed(old: &DrawingSettings, new: &Map<String, Json>) -> Result<DrawingSettings> {
    let unusable = |e: serde_json::Error| Error(format!("A setting has an unusable value: {e}."));
    let mut all = serde_json::to_value(old).map_err(unusable)?;
    if let Some(map) = all.as_object_mut() {
        for (name, value) in [
            ("plan_type", serde_json::json!("floor")),
            ("auto_update", Json::Bool(false)),
            ("scale", serde_json::json!(1.0)),
            ("show_projection", Json::Bool(true)),
            ("drawing_style", Json::Null),
            ("tolerance", Json::Null),
            ("angle_tolerance", Json::Null),
            ("fields", serde_json::json!({})),
            ("title_offset", Json::Null),
        ] {
            map.entry(name).or_insert(value);
        }
        for (name, value) in new {
            match map.get_mut(name) {
                Some(slot) => *slot = value.clone(),
                None => return Err(Error(format!("There is no setting named “{name}”."))),
            }
        }
    }
    serde_json::from_value(all).map_err(unusable)
}
