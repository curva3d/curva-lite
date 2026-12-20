//! Section lines: a line in plan that stands for a vertical cut, which way it looks and how far
//! it sees. OPO has nothing for them, so they are a drawing object of Curva Lite itself.

use serde::{Deserialize, Serialize};

use crate::edit::{Edit, changed};
use crate::label::Text;
use crate::model::{End, Id, Model, Side, check_place_at, check_scale, check_size};
use crate::plan::{Point, add, distance, dot, left_of, scale, sub, unit};
use crate::preview::Line;
use crate::rebuild::Frame;
use crate::{Error, Result};

/// The newest version of a saved section line that can be read.
const VERSION: u32 = 2;
/// The version of one without own fields, which an older Curva Lite can read.
const PLAIN: u32 = 1;

const NO_SECTION: &str = "The section line is not in the model.";

/// The shortest section line.
const SHORTEST: f64 = 0.01;

/// What the references start with that Curva Lite gives.
const PREFIX: &str = "S";

/// How far the arrow at an end reaches, its head included.
const ARROW: f64 = 0.6;
/// The length of the head of an arrow.
const HEAD: f64 = 0.25;
/// Half the width of the head.
const HALF_HEAD: f64 = 0.1;
/// The height of the reference.
const TEXT: f64 = 0.25;
/// How far the middle of the reference is behind the line.
const TEXT_AWAY: f64 = 0.3;

/// The settings of a section line.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct SectionSettings {
    /// The text at its ends.
    pub reference: String,
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// The height of the line itself. It does not change the cut.
    pub elevation: f64,
    /// How far it sees.
    pub depth: f64,
}

impl Default for SectionSettings {
    fn default() -> Self {
        SectionSettings {
            reference: String::new(),
            name: String::new(),
            description: String::new(),
            elevation: 0.0,
            depth: 5.0,
        }
    }
}

fn version() -> u32 {
    PLAIN
}

fn one() -> f64 {
    1.0
}

fn is_one(v: &f64) -> bool {
    *v == 1.0
}

/// A section line as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Section {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Start of the line.
    pub start: Point,
    /// End of the line.
    pub end: Point,
    /// The side of the line that it looks to.
    #[serde(default)]
    pub looks_to: Side,
    /// How many times larger its arrows and text are. It is not 1 after the file got another unit
    /// and kept its numbers.
    #[serde(default = "one", skip_serializing_if = "is_one")]
    pub scale: f64,
    /// Settings.
    #[serde(default)]
    pub settings: SectionSettings,
}

/// The points a user drags on a section line, in the world.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct SectionHandles {
    /// The start of the line.
    pub start: [f64; 3],
    /// The end of the line.
    pub end: [f64; 3],
    /// How far it sees.
    pub depth: [f64; 3],
    /// The tip of the arrow at the start, which turns it around.
    pub turn: [f64; 3],
}

/// An upright plane that limits what a section shows.
#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
pub struct Limit {
    /// A point on it.
    pub point: Point,
    /// The direction to what stays.
    pub keeps: Point,
}

/// A section line that changed: what to save and what to draw.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ChangedSection {
    /// What to save.
    pub record: Section,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed.
    pub shape_changed: bool,
    /// It is this many times larger than its lines and texts say.
    pub scale: f64,
    /// The line and the arrows, in the frame.
    pub lines: Vec<Line>,
    /// The reference at both ends, in the frame.
    pub texts: Vec<Text>,
    /// Control points.
    pub handles: SectionHandles,
    /// The direction it looks in.
    pub looks: Point,
    /// What limits the view: the cut itself, how far it sees, and its two ends.
    pub limits: [Limit; 4],
}

/// The section lines of a model for a list.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct SectionList {
    /// By reference, with S2 before S10.
    pub order: Vec<Id>,
    /// The reference for a new one.
    pub next: String,
}

impl Section {
    /// Its direction, from start to end.
    pub fn direction(&self) -> Point {
        unit(sub(self.end, self.start)).unwrap_or([1.0, 0.0])
    }

    /// The direction it looks in.
    pub fn looks(&self) -> Point {
        let left = left_of(self.direction());
        match self.looks_to {
            Side::Left => left,
            Side::Right => scale(left, -1.0),
        }
    }

    /// Look the other way.
    pub fn reverse(&mut self) {
        self.looks_to = match self.looks_to {
            Side::Left => Side::Right,
            Side::Right => Side::Left,
        };
    }

    /// Look towards a point and see as far as it is from the line.
    pub(crate) fn look_at(&mut self, point: Point) -> Result<()> {
        let far = dot(sub(point, self.start), left_of(self.direction()));
        if far.abs() < SHORTEST * self.scale {
            return Err(Error::new(
                "Choose a point beside the section line: its distance is how far you see.",
            ));
        }
        self.looks_to = if far > 0.0 { Side::Left } else { Side::Right };
        self.settings.depth = far.abs();
        Ok(())
    }

    /// Put one of its ends somewhere else.
    pub(crate) fn move_end(&mut self, end: End, to: Point) {
        match end {
            End::Start => self.start = to,
            End::End => self.end = to,
        }
    }

    /// Make everything about it this many times larger.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        let s = &mut self.settings;
        let lengths = [&mut s.elevation, &mut s.depth];
        let points = self.start.iter_mut().chain(&mut self.end);
        points.chain(lengths).for_each(|v| *v *= factor);
    }

    /// Say which version of Curva Lite can read it: one with own values is newer, so that an older one
    /// leaves it alone instead of dropping them.
    pub(crate) fn set_version(&mut self) {
        if self.version <= VERSION {
            self.version = if self.fields.is_empty() {
                PLAIN
            } else {
                VERSION
            };
        }
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > VERSION {
            return Err(Error::new(
                "This section line was made by a newer version of Curva Lite. Update Curva Lite \
                 to edit it.",
            ));
        }
        check_scale(self.scale)?;
        let s = &self.settings;
        let places = [self.start, self.end, [s.elevation, s.depth]];
        check_place_at(self.scale, places.as_flattened())?;
        if distance(self.start, self.end) < SHORTEST * self.scale {
            return Err(Error::new("The section line is too short."));
        }
        if s.reference.trim().is_empty() {
            return Err(Error::new("A section line needs a reference."));
        }
        check_size("The depth", Some(s.depth))
    }

    /// Where it stands: at its start, along its line.
    pub(crate) fn frame(&self) -> Frame {
        let origin = [self.start[0], self.start[1], self.settings.elevation];
        Frame::upright(origin, self.direction())
    }

    /// Its length in the size of its arrows. It is rounded, so that a section that only moved keeps
    /// its shape.
    fn length(&self) -> f64 {
        (distance(self.start, self.end) / self.scale * 1e9).round() / 1e9
    }

    /// 1 when it looks to the left, and -1 to the right.
    fn side(&self) -> f64 {
        if self.looks_to == Side::Left {
            1.0
        } else {
            -1.0
        }
    }

    /// The line and its arrows, in the frame.
    pub(crate) fn lines(&self) -> Vec<Line> {
        let (length, side) = (self.length(), self.side());
        let mut lines = vec![vec![[0.0; 3], [length, 0.0, 0.0]]];
        for x in [0.0, length] {
            let neck = side * (ARROW - HEAD);
            let (left, right) = ([x - HALF_HEAD, neck, 0.0], [x + HALF_HEAD, neck, 0.0]);
            lines.push(vec![[x, 0.0, 0.0], [x, neck, 0.0]]);
            lines.push(vec![left, [x, side * ARROW, 0.0], right, left]);
        }
        lines
    }

    /// The edge of what it sees, in the frame.
    pub(crate) fn area(&self) -> Line {
        let (length, far) = (
            self.length(),
            self.side() * self.settings.depth / self.scale,
        );
        vec![
            [0.0; 3],
            [0.0, far, 0.0],
            [length, far, 0.0],
            [length, 0.0, 0.0],
        ]
    }

    /// The reference at both ends, behind the line.
    pub(crate) fn texts(&self) -> Vec<Text> {
        let way = self.direction();
        let turned = way[0] < -1e-6 || (way[0] < 1e-6 && way[1] < 0.0);
        let text = |x: f64| Text {
            text: self.settings.reference.trim().to_owned(),
            at: [x, -self.side() * TEXT_AWAY, 0.0],
            height: TEXT,
            turned,
        };
        vec![text(0.0), text(self.length())]
    }

    /// The same shape, wherever it stands.
    fn same_shape(&self, other: &Section) -> bool {
        self.scale == other.scale && self.lines() == other.lines() && self.texts() == other.texts()
    }

    fn handles(&self) -> SectionHandles {
        let at = |p: Point| [p[0], p[1], self.settings.elevation];
        let middle = scale(add(self.start, self.end), 0.5);
        let looks = self.looks();
        SectionHandles {
            start: at(self.start),
            end: at(self.end),
            depth: at(add(middle, scale(looks, self.settings.depth))),
            turn: at(add(self.start, scale(looks, ARROW * self.scale))),
        }
    }

    /// What limits the view, so that only what is between them is seen.
    pub(crate) fn limits(&self) -> [Limit; 4] {
        let (along, looks) = (self.direction(), self.looks());
        let limit = |point, keeps| Limit { point, keeps };
        let far = add(self.start, scale(looks, self.settings.depth));
        [
            limit(self.start, looks),
            limit(far, scale(looks, -1.0)),
            limit(self.start, along),
            limit(self.end, scale(along, -1.0)),
        ]
    }

    /// What to save and draw, after it was `before`.
    pub(crate) fn changed(&self, before: Option<&Section>) -> ChangedSection {
        ChangedSection {
            record: self.clone(),
            frame: self.frame(),
            shape_changed: !before.is_some_and(|b| b.same_shape(self)),
            scale: self.scale,
            lines: self.lines(),
            texts: self.texts(),
            handles: self.handles(),
            looks: self.looks(),
            limits: self.limits(),
        }
    }
}

impl Model {
    /// The first of S1, S2 and so on that no section line has.
    pub fn next_reference(&self) -> String {
        let used = |name: &str| {
            let mut all = self.sections.values();
            all.any(|s| s.settings.reference.trim().eq_ignore_ascii_case(name))
        };
        // One more than there are always has one that is free.
        (1..=self.sections.len() + 1)
            .map(|n| format!("{PREFIX}{n}"))
            .find(|name| !used(name))
            .unwrap_or_default()
    }

    /// Give copies a reference of their own, in this order. One that no other has stays.
    pub(crate) fn renumber(&mut self, ids: &[Id]) {
        for id in ids {
            self.renumber_guide(id);
            let Some(section) = self.sections.get(id) else {
                continue;
            };
            let name = section.settings.reference.trim().to_lowercase();
            let same = |s: &&Section| s.settings.reference.trim().to_lowercase() == name;
            if self.sections.values().filter(same).count() < 2 {
                continue;
            }
            let next = self.next_reference();
            if let Some(section) = self.sections.get_mut(id) {
                section.settings.reference = next;
            }
        }
    }

    /// The section lines by reference, and the reference for a new one.
    pub fn section_list(&self) -> SectionList {
        let mut all: Vec<&Section> = self.sections.values().collect();
        all.sort_by_cached_key(|s| (sorting(&s.settings.reference), s.id));
        SectionList {
            order: all.iter().map(|s| s.id).collect(),
            next: self.next_reference(),
        }
    }
}

/// A reference as it is sorted: the text, then the number at its end.
fn sorting(reference: &str) -> (String, u64, String) {
    let text = reference.trim().to_lowercase();
    let front = text.trim_end_matches(|c: char| c.is_ascii_digit());
    let number = text[front.len()..].parse().unwrap_or(0);
    (front.to_owned(), number, text.clone())
}

fn section_mut(model: &mut Model, id: Id) -> Result<&mut Section> {
    let section = model.sections.get_mut(&id);
    section.ok_or_else(|| Error::new(NO_SECTION))
}

/// Apply an edit that is about section lines.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::AddSection {
            id,
            start,
            end,
            towards,
            settings,
        } => {
            let mut section = Section {
                fields: Default::default(),
                version: 1,
                id: *id,
                start: *start,
                end: *end,
                looks_to: Side::Left,
                scale: 1.0,
                settings: settings.clone(),
            };
            if section.settings.reference.trim().is_empty() {
                section.settings.reference = model.next_reference();
            }
            if let Some(point) = towards {
                section.look_at(*point)?;
            }
            model.sections.insert(*id, section);
        }
        Edit::ChangeSections { ids, settings } => {
            for id in ids {
                let section = section_mut(model, *id)?;
                section.settings = changed(&section.settings, settings)?;
            }
        }
        Edit::MoveSectionEnd { id, end, to } => section_mut(model, *id)?.move_end(*end, *to),
        Edit::MoveSectionDepth { id, to } => section_mut(model, *id)?.look_at(*to)?,
        Edit::ReverseSections { ids } => {
            for id in ids {
                section_mut(model, *id)?.reverse();
            }
        }
        Edit::RenumberSections { ids } => model.renumber(ids),
        _ => {}
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn numbers_are_sorted_as_numbers() {
        let mut all = ["S10", "s2", "A", "S1", "Detail 3"];
        all.sort_by_key(|r| sorting(r));
        assert_eq!(all, ["A", "Detail 3", "S1", "s2", "S10"]);
    }
}
