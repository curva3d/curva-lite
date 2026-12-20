//! Opening elevations: drawings of doors and windows seen from the front, with their sizes, for a door and window
//! schedule. Doors and windows that look the same share one, and its reference is their tag. What a drawing shows is
//! worked out in `opening_drawing`.

use std::collections::{BTreeMap, BTreeSet};

use serde::Serialize;

use crate::Session;
use crate::drawing::{Drawing, DrawingPlan};
use crate::elevation_style::ElevationStyle;
use crate::model::{Door, DoorKind, Id};
pub use crate::opening_drawing::{Elevation, ElevationLine, LineKind};
use crate::opening_drawing::{Look, drawn};
use crate::plan::Point;
use crate::stamp::Stamp;
use crate::styles;
use crate::table_rows::natural;

/// Between two drawings that are placed side by side.
const GAP: f64 = 0.5;

/// Doors or windows that share one opening elevation.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct OpeningGroup {
    /// All of them. The drawing shows the first.
    pub openings: Vec<Id>,
    /// Their tag, which the drawing shows under it.
    pub reference: String,
    /// Those that have no tag yet, and get the reference as theirs.
    pub untagged: Vec<Id>,
    /// Where the zero of its drawing goes: how far along the line on which the drawings are placed.
    pub at: f64,
}

/// What a new opening elevation needs.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct OpeningGroups {
    /// The drawings to make, doors first, each kind by reference.
    pub groups: Vec<OpeningGroup>,
    /// The doors and windows that no tag object shows yet, so that the plan shows the references too.
    pub without_tag: Vec<Id>,
}

/// The tag of a door or window without spaces around it.
fn tag_of(door: &Door) -> &str {
    door.settings.tag.trim()
}

/// Those that look alike, split by the tag that they have. Those without one join the first tag.
fn split(doors: Vec<&Door>) -> Vec<(Option<String>, Vec<&Door>)> {
    let mut tagged: BTreeMap<String, Vec<&Door>> = BTreeMap::new();
    let mut untagged = Vec::new();
    for door in doors {
        match tag_of(door) {
            "" => untagged.push(door),
            tag => tagged.entry(tag.to_owned()).or_default().push(door),
        }
    }
    let mut groups: Vec<(Option<String>, Vec<&Door>)> =
        tagged.into_iter().map(|(t, d)| (Some(t), d)).collect();
    groups.sort_by(|a, b| natural(a.0.as_deref().unwrap_or(""), b.0.as_deref().unwrap_or("")));
    match groups.first_mut() {
        Some(first) => first.1.extend(untagged),
        None => groups.push((None, untagged)),
    }
    groups
}

/// The first reference such as `D1` that no door or window has yet.
fn free(prefix: &str, taken: &mut BTreeSet<String>) -> String {
    let made = (1..)
        .map(|n| format!("{prefix}{n}"))
        .find(|r| !taken.contains(&r.to_lowercase()))
        .unwrap_or_default();
    taken.insert(made.to_lowercase());
    made
}

fn order(kind: DoorKind) -> u8 {
    match kind {
        DoorKind::Door => 0,
        DoorKind::Window => 1,
        DoorKind::Opening => 2,
    }
}

impl Session {
    /// The style of an opening elevation: its own, or the first one when it has none or the file lost it.
    fn elevation_style<'a>(model: &'a crate::Model, name: &str) -> &'a ElevationStyle {
        let known = &model.opening_elevation_styles;
        styles::find(known, name).unwrap_or(&known[0])
    }

    /// How doors and windows share opening elevations, and where those go side by side. Other objects are left out.
    pub fn opening_groups(&self, ids: &[Id]) -> OpeningGroups {
        let state = self.state();
        let model = &state.model;
        let wanted: BTreeSet<&Id> = ids.iter().collect();
        let doors = wanted.into_iter().filter_map(|id| model.doors.get(id));
        let mut alike: BTreeMap<(u8, String), Vec<&Door>> = BTreeMap::new();
        for door in doors.filter(|d| d.kind != DoorKind::Opening) {
            let look = Look::of(door);
            alike
                .entry((order(look.kind()), look.key()))
                .or_default()
                .push(door);
        }
        let all = model.doors.values().map(|d| tag_of(d).to_lowercase());
        let mut taken: BTreeSet<String> = all.filter(|t| !t.is_empty()).collect();
        let mut groups = Vec::new();
        for ((kind, _), doors) in alike {
            for (tag, doors) in split(doors) {
                let prefix = if kind == 0 { "D" } else { "W" };
                let reference = tag.unwrap_or_else(|| free(prefix, &mut taken));
                let untagged = doors.iter().filter(|d| tag_of(d).is_empty()).map(|d| d.id);
                let group = OpeningGroup {
                    openings: doors.iter().map(|d| d.id).collect(),
                    reference,
                    untagged: untagged.collect(),
                    at: 0.0,
                };
                groups.push((kind, group));
            }
        }
        groups.sort_by(|a, b| {
            a.0.cmp(&b.0)
                .then_with(|| natural(&a.1.reference, &b.1.reference))
        });
        let mut groups: Vec<OpeningGroup> = groups.into_iter().map(|(_, g)| g).collect();
        let mut end = 0.0;
        for group in &mut groups {
            let first = &model.doors[&group.openings[0]];
            let [left, right] = drawn(
                first,
                &group.reference,
                &model.tag_styles,
                &state.format,
                &model.opening_elevation_styles[0],
            )
            .reach();
            group.at = end - left;
            end = group.at + right + GAP;
        }
        let shown: BTreeSet<Id> = model.tags.values().map(|t| t.element).collect();
        let all = groups.iter().flat_map(|g| &g.openings);
        let without_tag = all.filter(|id| !shown.contains(id)).copied().collect();
        OpeningGroups {
            groups,
            without_tag,
        }
    }

    /// An opening elevation and what it shows: the first of its doors and windows that is still in the model.
    pub(crate) fn opening_elevation(
        &self,
        mut drawing: Drawing,
        shift: Point,
        make: bool,
    ) -> DrawingPlan {
        let state = self.state();
        let model = &state.model;
        let doors = drawing
            .settings
            .openings
            .iter()
            .filter_map(|id| model.doors.get(id));
        let Some(door) = doors.into_iter().find(|d| d.kind != DoorKind::Opening) else {
            let title = drawing.settings.title.trim().to_owned();
            return DrawingPlan {
                drawing,
                shift,
                view: None,
                lost: Some(format!(
                    "The doors and windows of drawing “{title}” are not in the model any more, so the drawing stays \
                     as it is and cannot be updated."
                )),
                content: None,
                elevation: None,
            };
        };
        let style = Self::elevation_style(model, &drawing.settings.style);
        let mut elevation = drawn(door, tag_of(door), &model.tag_styles, &state.format, style);
        let mut stamp = Stamp::new();
        // Which of them is drawn does not matter when they look the same.
        let e = &elevation;
        stamp.add(&(&e.lines, &e.texts, &e.reference.frame, &e.reference.drawn));
        let stamp = stamp.text();
        if make {
            drawing.made_from.clone_from(&stamp);
        }
        elevation.is_current = drawing.made_from == stamp;
        DrawingPlan {
            drawing,
            shift,
            view: None,
            lost: None,
            content: None,
            elevation: Some(elevation),
        }
    }
}
