//! Section lines: a line in plan that stands for a vertical cut, which way it looks and how far
//! it sees. OPO has nothing for them, so they are a drawing object of Curva Lite itself.

use serde::{Deserialize, Serialize};

use crate::edit::{Edit, changed};
use crate::label::Text;
use crate::model::{End, Id, Model, Side, check_place_at, check_scale, check_size};
use crate::plan::{Point, dot, left_of, scale, sub, unit};
use crate::preview::Line;
use crate::rebuild::Frame;
use crate::section_style::{BlockMark, SectionStyle};
use crate::{Error, Result};

/// The newest version of a saved section line that can be read.
const VERSION: u32 = 2;
/// The version of one without anything new, which an older Curva Lite can read.
const PLAIN: u32 = 1;

const NO_SECTION: &str = "The section line is not in the model.";

/// The shortest section line.
const SHORTEST: f64 = 0.01;

/// What the references start with that Curva Lite gives.
const PREFIX: &str = "S";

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

fn is_unmoved(v: &[Point; 2]) -> bool {
    *v == [[0.0; 2]; 2]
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
    /// The points between its start and its end, where the line steps aside.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub jogs: Vec<Point>,
    /// The side of the line that it looks to.
    #[serde(default)]
    pub looks_to: Side,
    /// Its style, kept whole so that it travels to other files.
    #[serde(default = "SectionStyle::original")]
    pub style: SectionStyle,
    /// How far the text at the start and at the end were moved from their places, in the frame.
    #[serde(default, skip_serializing_if = "is_unmoved")]
    pub text_shift: [Point; 2],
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
    /// The points where the line steps aside.
    pub jogs: Vec<[f64; 3]>,
    /// Where the text at the start stands, to drag it.
    pub start_text: [f64; 3],
    /// Where the text at the end stands.
    pub end_text: [f64; 3],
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
    /// The texts at both ends, in the frame.
    pub texts: Vec<Text>,
    /// Closed outlines in the frame that are filled.
    pub fills: Vec<Line>,
    /// The blocks that stand at the ends.
    pub blocks: Vec<BlockMark>,
    /// Its style.
    pub style: SectionStyle,
    /// Control points.
    pub handles: SectionHandles,
    /// The direction it looks in.
    pub looks: Point,
    /// What limits the view of its first piece: the cut itself, how far it sees, and its two ends.
    pub limits: [Limit; 4],
    /// The same for each piece that shows anything, the first one first. A piece that runs in the
    /// viewing direction cuts nothing to see.
    pub pieces: Vec<[Limit; 4]>,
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
        unit(sub(self.path()[1], self.start)).unwrap_or([1.0, 0.0])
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
        let jogs = self.jogs.iter_mut().flatten();
        let shifts = self.text_shift.iter_mut().flatten();
        points
            .chain(jogs)
            .chain(shifts)
            .chain(lengths)
            .for_each(|v| *v *= factor);
    }

    /// Say which version of Curva Lite can read it. An older one would drop own values, jogs, moved texts and a
    /// chosen style, so one that has them is newer, and the older one leaves it alone.
    pub(crate) fn set_version(&mut self) {
        if self.version > VERSION {
            return;
        }
        let has_known_style =
            self.style == SectionStyle::original() || self.style == SectionStyle::default();
        let is_plain = self.fields.is_empty()
            && self.jogs.is_empty()
            && is_unmoved(&self.text_shift)
            && has_known_style;
        self.version = if is_plain { PLAIN } else { VERSION };
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > crate::versions::SECTION {
            return Err(Error::new(
                "This section line was made by a newer version of Curva Lite. Update Curva Lite \
                 to edit it.",
            ));
        }
        check_scale(self.scale)?;
        let s = &self.settings;
        let places = [self.start, self.end, [s.elevation, s.depth]];
        check_place_at(self.scale, places.as_flattened())?;
        check_place_at(self.scale, self.jogs.as_flattened())?;
        self.check_path()?;
        self.style.check()?;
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
            jogs,
            style,
        } => {
            let mut section = Section {
                fields: Default::default(),
                version: if jogs.is_empty() { 1 } else { VERSION },
                id: *id,
                start: *start,
                end: *end,
                jogs: jogs.clone(),
                looks_to: Side::Left,
                style: style.clone().unwrap_or_default(),
                text_shift: [[0.0; 2]; 2],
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
        Edit::AddSectionJog { id, near } => {
            let section = section_mut(model, *id)?;
            section.add_jog(*near)?;
        }
        Edit::RemoveSectionJog { id, near } => section_mut(model, *id)?.remove_jog(*near)?,
        Edit::MoveSectionJog { id, index, to } => section_mut(model, *id)?.move_jog(*index, *to)?,
        Edit::MoveSectionText { id, end, to } => section_mut(model, *id)?.move_text(*end, *to),
        Edit::SetSectionStyle { ids, style } => {
            style.check()?;
            for id in ids {
                section_mut(model, *id)?.style = style.clone();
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
