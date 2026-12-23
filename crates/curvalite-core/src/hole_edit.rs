//! The edits of door and opening styles, of arrays of doors, windows and openings in a wall, and
//! of doors and openings made from curves.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::door_style::DoorStyle;
use crate::hole::{self, NamedSize, find_size};
use crate::hosting;
use crate::model::{Door, DoorKind, Id, Model};
use crate::opening_style::OpeningStyle;
use crate::styles::{self, Style};
use crate::{Error, Result};

/// How many copies there are in one direction, and how far apart they are.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Row {
    /// How many there are, counting the one that is there already.
    pub count: usize,
    /// The distance between two next to each other: along the wall, or upwards.
    pub distance: f64,
}

/// One change to door and opening styles, or to openings.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum HoleEdit {
    /// Make a new door style.
    AddDoorStyle {
        /// The style.
        style: DoorStyle,
    },
    /// Give a door style another name or other values, and every door that has it too.
    ChangeDoorStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: DoorStyle,
    },
    /// Delete a door style that no door has.
    DeleteDoorStyle {
        /// Its name.
        name: String,
    },
    /// Make a new opening style.
    AddOpeningStyle {
        /// The style.
        style: OpeningStyle,
    },
    /// Give an opening style another name or other values, and every opening that has it too.
    ChangeOpeningStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: OpeningStyle,
    },
    /// Delete an opening style that no opening has.
    DeleteOpeningStyle {
        /// Its name.
        name: String,
    },
    /// Copy doors, windows or openings of one wall along that wall and upwards.
    ArrayOpenings {
        /// The doors, windows and openings.
        ids: Vec<Id>,
        /// The ids of the copies, used in order.
        new_ids: Vec<Id>,
        /// Along the wall.
        along: Row,
        /// Upwards.
        up: Row,
    },
}

/// The ids that an edit draws.
pub(crate) fn new_ids(edit: &HoleEdit) -> Vec<Id> {
    match edit {
        HoleEdit::ArrayOpenings { new_ids, .. } => new_ids.clone(),
        _ => Vec::new(),
    }
}

/// A style with a shape has it where it belongs: its lowest edge on zero, its middle at zero.
fn fitted(style: &OpeningStyle) -> OpeningStyle {
    let mut style = style.clone();
    if let Some(shape) = &style.shape
        && let Ok(shape) = hole::normalised(shape)
    {
        style.shape = Some(shape);
    }
    style
}

/// Apply an edit.
pub(crate) fn apply(model: &mut Model, edit: &HoleEdit) -> Result<()> {
    match edit {
        HoleEdit::AddDoorStyle { style } => styles::add(&mut model.door_styles, style),
        HoleEdit::AddOpeningStyle { style } => {
            styles::add(&mut model.opening_styles, &fitted(style))
        }
        HoleEdit::ChangeDoorStyle { name, style } => {
            let doors = model
                .doors
                .values_mut()
                .filter(|d| d.kind == DoorKind::Door);
            let set = |d: &mut Door, s: &DoorStyle| {
                d.set_door_style(s);
                d.follow_sizes(&s.sizes);
            };
            change(&mut model.door_styles, doors, name, style, set)
        }
        HoleEdit::ChangeOpeningStyle { name, style } => {
            let doors = model
                .doors
                .values_mut()
                .filter(|d| d.kind == DoorKind::Opening);
            let set = |d: &mut Door, s: &OpeningStyle| {
                d.set_opening_style(s);
                d.follow_sizes(&s.sizes);
            };
            change(&mut model.opening_styles, doors, name, &fitted(style), set)
        }
        HoleEdit::DeleteDoorStyle { name } => {
            let doors = model.doors.values().filter(|d| d.kind == DoorKind::Door);
            delete(&mut model.door_styles, doors, name)
        }
        HoleEdit::DeleteOpeningStyle { name } => {
            let doors = model.doors.values().filter(|d| d.kind == DoorKind::Opening);
            delete(&mut model.opening_styles, doors, name)
        }
        HoleEdit::ArrayOpenings {
            ids,
            new_ids,
            along,
            up,
        } => array(model, ids, new_ids, *along, *up),
    }
}

fn change<'a, S: Style>(
    styles: &mut [S],
    doors: impl Iterator<Item = &'a mut Door>,
    name: &str,
    style: &S,
    set: impl Fn(&mut Door, &S),
) -> Result<()> {
    let style = styles::tidied(style)?;
    styles::find(styles, name)?;
    if style.name() != name {
        styles::check_not_first(styles, name)?;
        if style.name().to_lowercase() != name.to_lowercase() {
            styles::check_new_name(styles, style.name())?;
        }
    }
    for old in styles.iter_mut().filter(|s| s.name() == name) {
        *old = style.clone();
    }
    for door in doors.filter(|d| d.settings.style == name) {
        set(door, &style);
    }
    Ok(())
}

fn delete<'a, S: Style>(
    styles: &mut Vec<S>,
    mut doors: impl Iterator<Item = &'a Door>,
    name: &str,
) -> Result<()> {
    styles::find(styles, name)?;
    styles::check_not_first(styles, name)?;
    if doors.any(|d| d.settings.style == name) {
        return Err(Error(format!(
            "“{name}” cannot be deleted, because a {} uses it.",
            styles::of(styles)
        )));
    }
    styles.retain(|s| s.name() != name);
    Ok(())
}

impl Door {
    /// Make its size that of the size in `sizes` that it is named after. A size that is gone leaves
    /// the door with the numbers it has: it is then `Other`.
    pub(crate) fn follow_sizes(&mut self, sizes: &[NamedSize]) {
        let found = self
            .settings
            .profile
            .as_deref()
            .and_then(|n| find_size(sizes, n).ok());
        match found {
            Some(size) => {
                (self.settings.width, self.settings.height) = (Some(size.width), Some(size.height));
            }
            None => self.settings.profile = None,
        }
    }

    fn sizes(&self, model: &Model) -> Option<Vec<NamedSize>> {
        match self.kind {
            DoorKind::Door => Some(
                styles::find(&model.door_styles, &self.settings.style)
                    .ok()?
                    .sizes
                    .clone(),
            ),
            DoorKind::Opening => Some(
                styles::find(&model.opening_styles, &self.settings.style)
                    .ok()?
                    .sizes
                    .clone(),
            ),
            // The window has a copy of its style, which says what sizes it can take.
            DoorKind::Window => self.style.as_ref().map(|s| s.all_sizes()),
        }
    }
}

/// Take the style that the settings of a door name, and the size that they say. `keys` are the
/// settings that the user changed, or `None` for a new door.
pub(crate) fn settle(
    door: &mut Door,
    model: &Model,
    keys: Option<&Map<String, Json>>,
) -> Result<()> {
    let named = |k: &str| keys.is_none_or(|keys| keys.contains_key(k));
    match door.kind {
        DoorKind::Door if named("style") => {
            let style = styles::find(&model.door_styles, &door.settings.style)?.clone();
            door.set_door_style(&style);
        }
        DoorKind::Opening if named("style") => {
            // Settings made for a door carry its style name; an opening then has the starting style.
            if keys.is_none()
                && door.settings.style == crate::styles::DOOR_STYLE
                && !styles::has(&model.opening_styles, &door.settings.style)
            {
                door.settings.style = crate::opening_style::OPENING_STYLE.to_string();
            }
            let style = styles::find(&model.opening_styles, &door.settings.style)?.clone();
            door.set_opening_style(&style);
        }
        _ => {}
    }
    let Some(sizes) = door.sizes(model) else {
        return Ok(());
    };
    if keys.is_none() {
        // A new one: the numbers it comes with win. When they are not those of its size, it is `Other`.
        let same = |a: Option<f64>, b: f64| a.is_some_and(|a| (a - b).abs() < 1e-9);
        let own = door
            .settings
            .profile
            .as_deref()
            .and_then(|n| find_size(&sizes, n).ok());
        // A new window that names a size and has no numbers of its own takes the numbers of that size.
        if let Some(size) = own.filter(|_| {
            door.is_window() && door.settings.width.is_none() && door.settings.height.is_none()
        }) {
            (door.settings.width, door.settings.height) = (Some(size.width), Some(size.height));
        }
        if own.is_none_or(|s| {
            !(same(door.settings.width, s.width) && same(door.settings.height, s.height))
        }) {
            door.settings.profile = None;
        }
    } else if named("profile") {
        if let Some(n) = door.settings.profile.clone() {
            let size = find_size(&sizes, &n)?;
            (door.settings.width, door.settings.height) = (Some(size.width), Some(size.height));
        }
    } else if keys.is_some_and(|k| k.contains_key("width") || k.contains_key("height")) {
        door.settings.profile = None;
    } else if let Some(first) = sizes.first() {
        // Another style: the size of that name stays, or the first one of the style comes.
        if door.settings.profile.is_some()
            && find_size(&sizes, door.settings.profile.as_deref().unwrap_or("")).is_err()
        {
            // A window keeps its numbers: it is `Other` then.
            door.settings.profile = (door.kind != DoorKind::Window).then(|| first.name.clone());
        }
        door.follow_sizes(&sizes);
    }
    Ok(())
}

/// Copy doors, windows or openings along their wall and upwards.
fn array(model: &mut Model, ids: &[Id], new_ids: &[Id], along: Row, up: Row) -> Result<()> {
    if ids.is_empty() {
        return Err(Error::new("Select doors, windows or openings."));
    }
    if along.count == 0 || up.count == 0 {
        return Err(Error::new("The number of copies must be at least 1."));
    }
    let originals: Vec<Door> = ids
        .iter()
        .map(|id| {
            model
                .doors
                .get(id)
                .cloned()
                .ok_or_else(|| Error::new("The door is not in the model."))
        })
        .collect::<Result<_>>()?;
    let wall = originals[0].host.as_ref().map(|h| h.wall);
    if wall.is_none()
        || originals
            .iter()
            .any(|d| d.host.as_ref().map(|h| h.wall) != wall)
    {
        return Err(Error::new(
            "Select doors, windows or openings that are all in the same wall.",
        ));
    }
    let length = wall
        .and_then(|w| model.walls.get(&w))
        .map_or(0.0, crate::model::Wall::length);
    let wanted = (along.count * up.count - 1) * originals.len();
    if new_ids.len() < wanted {
        return Err(Error::new("The copies need more ids."));
    }
    let mut fresh = new_ids.iter();
    for row in 0..up.count {
        for column in 0..along.count {
            if row == 0 && column == 0 {
                continue;
            }
            for original in &originals {
                let mut copy = original.clone();
                copy.id = *fresh
                    .next()
                    .ok_or_else(|| Error::new("The copies need more ids."))?;
                let by = column as f64 * along.distance;
                let (left, right) = hosting::edges_of(&copy);
                if let Some(host) = &mut copy.host {
                    host.at += by;
                    if host.at + right <= 1e-6 || host.at + left >= length - 1e-6 {
                        return Err(Error::new("A copy would be past the end of the wall."));
                    }
                }
                copy.settings.elevation += row as f64 * up.distance;
                model.doors.insert(copy.id, copy);
            }
        }
    }
    Ok(())
}

/// Make the styles of doors and openings that came in styles of this model: where one here has
/// the same name but other values, theirs gets a number after its name.
pub(crate) fn adopt_styles(model: &mut Model) {
    let Model {
        doors,
        door_styles,
        opening_styles,
        ..
    } = model;
    for door in doors
        .values_mut()
        .filter(|d| d.version <= crate::versions::reads::DOOR)
    {
        match door.kind {
            DoorKind::Door => {
                let own = door.door_style.clone().filter(|s| s.check().is_ok());
                if let Some(style) = own {
                    door.set_door_style(&styles::adopt(door_styles, style));
                }
            }
            DoorKind::Opening => {
                let own = door.opening_style.clone().filter(|s| s.check().is_ok());
                if let Some(style) = own {
                    door.set_opening_style(&styles::adopt(opening_styles, style));
                }
            }
            DoorKind::Window => {}
        }
    }
}

impl Door {
    /// Whether its style goes into slabs: what is put in one lies in it and cuts it. Off as styles start.
    pub(crate) fn goes_into_slabs(&self) -> bool {
        match self.kind {
            DoorKind::Door => self.door_style().is_ok_and(|s| s.goes_into.slabs),
            DoorKind::Opening => self.opening_style().is_ok_and(|s| s.goes_into.slabs),
            DoorKind::Window => self.style.as_ref().is_some_and(|s| s.goes_into.slabs),
        }
    }

    /// Whether its style goes into walls: if not, it stands free wherever it is put.
    pub(crate) fn goes_into_walls(&self) -> bool {
        match self.kind {
            DoorKind::Door => self.door_style().is_ok_and(|s| s.goes_into.walls),
            DoorKind::Opening => self.opening_style().is_ok_and(|s| s.goes_into.walls),
            DoorKind::Window => self.style.as_ref().is_none_or(|s| s.goes_into.walls),
        }
    }

    /// Whether its style goes into roofs: one that is put in a slope lies in it and cuts it. Off as styles start.
    pub(crate) fn goes_into_roofs(&self) -> bool {
        match self.kind {
            DoorKind::Door => self.door_style().is_ok_and(|s| s.goes_into.roofs),
            DoorKind::Opening => self.opening_style().is_ok_and(|s| s.goes_into.roofs),
            DoorKind::Window => self.style.as_ref().is_some_and(|s| s.goes_into.roofs),
        }
    }
}
