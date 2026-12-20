//! Buildings and their levels: the list that every file starts with, and every change to it.
//!
//! The list does not depend on walls and doors, so it is not part of a [`crate::Session`]. The
//! caller keeps it, and gives it with each change.

use std::cmp::Ordering;

use serde::{Deserialize, Serialize};
use serde_json::Value as Json;

use crate::model::Id;
use crate::{Error, Result};

/// Version of the saved list. A list with offsets, sub-levels or a boundary has version 2: an older
/// Curva Lite would lose them when it writes the list again, so it leaves such a list alone.
const VERSION: u32 = 2;
/// How far a new level is above the highest one.
const STOREY: f64 = 3.0;
/// The cut plane height of a new level.
pub(crate) const CUT: f64 = 1.4;
/// The top offset of a new level, as VisualARQ 3.2 has it.
pub(crate) const TOP_OFFSET: f64 = -0.35;
/// The bottom offset of a new level, as VisualARQ 3.2 has it.
pub(crate) const BOTTOM_OFFSET: f64 = -0.05;
/// How far a sub-level starts above its level, and where its cut plane is.
pub(crate) const SUB_RISE: f64 = 1.0;
/// Levels that are closer together than this are at the same elevation.
const LOWEST: f64 = 1e-3;
/// No elevation or cut plane is further away than this.
const FURTHEST: f64 = 1e5;
/// How much further a change can go than a list that is already past a limit.
const ROOM: f64 = 10.0;

/// The levels of a file, as they are saved in it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct LevelList {
    /// Version of the saved data.
    pub version: u32,
    /// How many of the file's units were in a metre when the list was written. The lengths are in
    /// metres. When the file now has another unit, its numbers stayed and the real sizes did not.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub unit: Option<f64>,
    /// The buildings, by name.
    pub buildings: Vec<Building>,
}

/// A building.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Building {
    /// Id.
    pub id: Id,
    /// Name.
    pub name: String,
    /// Elevation, from zero in the model.
    pub elevation: f64,
    /// Its levels and sub-levels, from the lowest to the highest.
    pub levels: Vec<Level>,
    /// The area that hiding a level works in: a convex polygon of at most 8 corners, counter-clockwise,
    /// from zero in the model, in metres. Without one, hiding works everywhere.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub boundary: Option<Vec<[f64; 2]>>,
}

/// A level of a building.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Level {
    /// Id.
    pub id: Id,
    /// Name.
    pub name: String,
    /// Elevation, from its building.
    pub elevation: f64,
    /// How far its cut plane is above it.
    pub cut_plane_height: f64,
    /// Whether the objects on it move along when its elevation changes.
    #[serde(default = "yes")]
    pub linked: bool,
    /// How far the upper limit of the level moves when levels are hidden. Negative is down. Files from
    /// before it have none.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub top_offset: f64,
    /// The same for the lower limit.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub bottom_offset: f64,
    /// The level that this is a sub-level of.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub parent: Option<Id>,
}

fn yes() -> bool {
    true
}

fn is_zero(v: &f64) -> bool {
    *v == 0.0
}

/// A change to the list. What a change leaves out stays.
#[derive(Debug, Clone, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum LevelEdit {
    /// A new building with one level.
    AddBuilding {
        /// The new building.
        id: Id,
        /// Its level.
        level: Id,
    },
    /// A new level above the highest one of a building.
    AddLevel {
        /// The new level.
        id: Id,
        /// The building.
        building: Id,
    },
    /// Another name or elevation for a building.
    ChangeBuilding {
        /// The building.
        id: Id,
        /// Its new name.
        name: Option<String>,
        /// Its new elevation.
        elevation: Option<f64>,
    },
    /// Another name or other sizes for a level.
    ChangeLevel {
        /// The level.
        id: Id,
        /// Its new name.
        name: Option<String>,
        /// Its new elevation, from its building.
        elevation: Option<f64>,
        /// The new distance to the next level: the levels above move.
        height: Option<f64>,
        /// Its new cut plane height.
        cut_plane_height: Option<f64>,
        /// Whether the objects on it follow it from now on. Its sub-levels get the same.
        linked: Option<bool>,
        /// Its new top offset.
        top_offset: Option<f64>,
        /// Its new bottom offset.
        bottom_offset: Option<f64>,
    },
    /// Several new levels or sub-levels at once.
    AddLevels(crate::level_add::AddLevels),
    /// A copy of a building with its levels.
    DuplicateBuilding {
        /// The building.
        id: Id,
        /// The new building, then one id for each level of it, from the lowest.
        ids: Vec<Id>,
    },
    /// A copy of a level, with its sub-levels, at the same elevation.
    DuplicateLevel {
        /// The level or sub-level.
        id: Id,
        /// The new level, then one id for each level inside it, from the lowest.
        ids: Vec<Id>,
    },
    /// A sub-level one metre above its level.
    AddSubLevel {
        /// The new sub-level.
        id: Id,
        /// The level or sub-level it is inside.
        parent: Id,
    },
    /// Set the boundary of a building, or take it away with `None`.
    SetBoundary {
        /// The building.
        id: Id,
        /// The corners in metres from zero.
        boundary: Option<Vec<[f64; 2]>>,
    },
    /// Take a building out of the list, with its levels.
    DeleteBuilding {
        /// The building.
        id: Id,
    },
    /// Take a level out of the list.
    DeleteLevel {
        /// The level.
        id: Id,
    },
}

/// Where a level is, and what follows from the levels around it.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct LevelPlace {
    /// The level.
    pub id: Id,
    /// The distance to the next level above. The top level has none.
    pub height: Option<f64>,
    /// Its elevation, from zero in the model.
    pub z: f64,
    /// Its cut plane, from zero in the model.
    pub cut_z: f64,
}

impl LevelList {
    /// The list of a new file. Its ids are the same in every file, so that a view can name a
    /// level before the list is saved.
    pub fn starting() -> LevelList {
        let building = Building::new(Id::from_u128(1), "Building".into(), Id::from_u128(2));
        LevelList {
            version: VERSION,
            unit: None,
            buildings: vec![building],
        }
    }

    /// The list that a file has. Damaged data and no data give the list of a new file.
    pub fn read(saved: &Json) -> Result<LevelList> {
        if let Some(version) = saved.get("version").and_then(Json::as_u64)
            && version > VERSION.into()
        {
            return Err(Error::new(
                "The levels of this file were made by a newer version of Curva Lite. They stay as \
                 they are. Update Curva Lite to see and change them.",
            ));
        }
        let read = LevelList::deserialize(saved).ok();
        Ok(read
            .filter(LevelList::is_usable)
            .map_or_else(LevelList::starting, LevelList::sorted))
    }

    /// How far the next level is above this height, in the first building that has one there. Of the
    /// levels that fit, the highest one counts, so a sub-level ends at the next level of any kind.
    pub(crate) fn distance_up(&self, z: f64) -> Option<f64> {
        let next = |l: &LevelPlace| l.height.map(|h| sum(l.z, h));
        self.buildings.iter().find_map(|b| {
            let places = b.places();
            let nearest = places
                .iter()
                .filter(|l| z >= l.z - 1e-6)
                .filter_map(next)
                .filter(|top| *top > z + 1e-6)
                .min_by(f64::total_cmp);
            nearest.map(|top| sum(top, -z))
        })
    }

    /// The level that this height belongs to, in the first building that has one there.
    pub(crate) fn floor_of(&self, z: f64) -> Option<f64> {
        self.place_of(z).map(|l| l.z)
    }

    /// The same, as the level itself. Where a sub-level lies inside a level, the sub-level.
    pub(crate) fn place_of(&self, z: f64) -> Option<LevelPlace> {
        let fits =
            |l: &&LevelPlace| z >= l.z - 1e-6 && l.height.is_none_or(|h| z < sum(l.z, h) - 1e-6);
        self.buildings.iter().find_map(|b| {
            let places = b.places();
            places
                .iter()
                .filter(fits)
                .max_by(|a, b| a.z.total_cmp(&b.z))
                .cloned()
        })
    }

    /// Whether an older Curva Lite could read this list without losing anything.
    fn is_plain(&self) -> bool {
        let plain = |l: &Level| l.top_offset == 0.0 && l.bottom_offset == 0.0 && l.parent.is_none();
        self.buildings
            .iter()
            .all(|b| b.boundary.is_none() && b.levels.iter().all(plain))
    }

    pub(crate) fn is_usable(&self) -> bool {
        let mut ids: Vec<Id> = self.buildings.iter().map(|b| b.id).collect();
        ids.extend(self.levels().map(|(_, l)| l.id));
        let count = ids.len();
        ids.sort_unstable();
        ids.dedup();
        !self.buildings.is_empty()
            && ids.len() == count
            && self
                .buildings
                .iter()
                .all(|b| b.check(&Limits::NONE).is_ok())
    }

    /// The real sizes in a file that has `unit` units in a metre, where the numbers of the list
    /// stayed since it was written. `written` is the unit of a list that does not say its own.
    pub fn in_unit(mut self, written: f64, unit: f64) -> LevelList {
        let from = self.unit.filter(|u| u.is_finite() && *u > 0.0);
        let by = from.unwrap_or(written) / unit;
        self.unit = Some(unit);
        if !by.is_finite() || by <= 0.0 || (by - 1.0).abs() < 1e-9 {
            return self;
        }
        let enlarge = |v: &mut f64| *v = round(*v * by, *v * by);
        for building in &mut self.buildings {
            enlarge(&mut building.elevation);
            for corner in building.boundary.iter_mut().flatten() {
                enlarge(&mut corner[0]);
                enlarge(&mut corner[1]);
            }
            for level in &mut building.levels {
                enlarge(&mut level.elevation);
                enlarge(&mut level.cut_plane_height);
                enlarge(&mut level.top_offset);
                enlarge(&mut level.bottom_offset);
            }
        }
        self
    }

    /// What the user must know about a list that another unit brought past a limit. It keeps every
    /// level and can still be changed.
    pub fn note(&self) -> Option<String> {
        let is_within = |b: &Building| b.check(&Limits::USUAL).is_ok();
        (!self.buildings.iter().all(is_within)).then(|| {
            format!(
                "The file's unit puts levels closer together than {} mm or further away than {} km. \
                 They all stay, with the same numbers. Check the unit of the file.",
                LOWEST * 1e3,
                FURTHEST / 1e3
            )
        })
    }

    /// The limits for a change. A list that is past the usual ones can still be changed.
    fn limits(&self) -> Limits {
        let gaps = self.buildings.iter().map(Building::smallest_gap);
        let closest = gaps.fold(f64::INFINITY, f64::min);
        let own = self.buildings.iter().map(|b| b.elevation);
        let levels = self.levels();
        let distances = own.chain(levels.flat_map(|(_, l)| [l.elevation, l.cut_plane_height]));
        let furthest = distances.map(f64::abs).fold(0.0, f64::max);
        let mut limits = Limits::USUAL;
        if is_closer(closest, LOWEST) {
            limits.lowest = closest / ROOM;
        }
        if furthest > FURTHEST {
            limits.furthest = furthest * ROOM;
        }
        limits
    }

    /// Change the list. When the change is refused, the list stays as it was.
    pub fn apply(&self, edit: &LevelEdit) -> Result<LevelList> {
        let (mut next, limits) = (self.clone(), self.limits());
        next.change(edit, &limits)?;
        next.buildings.iter().try_for_each(|b| b.check(&limits))?;
        let mut next = next.sorted();
        next.version = if next.is_plain() { 1 } else { VERSION };
        Ok(next)
    }

    fn change(&mut self, edit: &LevelEdit, limits: &Limits) -> Result<()> {
        match edit {
            LevelEdit::AddBuilding { id, level } => {
                self.check_new(&[*id, *level])?;
                let name = free_name("Building", 1, self.buildings.iter().map(|b| &b.name));
                self.buildings.push(Building::new(*id, name, *level));
            }
            LevelEdit::AddLevel { id, building } => {
                self.check_new(&[*id])?;
                let building = self.building(*building)?;
                let was_empty = building.levels.is_empty();
                building.add_level(*id);
                if was_empty {
                    // A building with no level left gets `Level 00`, as tried in VisualARQ 3.2.
                    building.levels[0].name = "Level 00".to_owned();
                }
            }
            LevelEdit::ChangeBuilding {
                id,
                name,
                elevation,
            } => {
                let building = self.building(*id)?;
                set(&mut building.name, name.as_ref().map(|n| n.trim().into()));
                set(&mut building.elevation, *elevation);
            }
            LevelEdit::ChangeLevel {
                id,
                name,
                elevation,
                height,
                cut_plane_height,
                linked,
                top_offset,
                bottom_offset,
            } => {
                let building = self.building_of(*id)?;
                if let Some(height) = height {
                    building.set_height(*id, *height, limits)?;
                }
                if let Some(level) = building.levels.iter_mut().find(|l| l.id == *id) {
                    set(&mut level.name, name.as_ref().map(|n| n.trim().into()));
                    set(&mut level.elevation, *elevation);
                    set(&mut level.cut_plane_height, *cut_plane_height);
                    set(&mut level.top_offset, *top_offset);
                    set(&mut level.bottom_offset, *bottom_offset);
                    set(&mut level.linked, *linked);
                }
                if let Some(linked) = linked {
                    building.link_inside(*id, *linked);
                }
            }
            LevelEdit::DeleteBuilding { id } => {
                self.building(*id)?;
                if self.buildings.len() == 1 {
                    return Err(Error::new("The last building cannot be deleted."));
                }
                self.buildings.retain(|b| b.id != *id);
            }
            LevelEdit::DeleteLevel { id } => {
                let building = self.building_of(*id)?;
                if building
                    .levels
                    .iter()
                    .filter(|l| l.parent.is_none())
                    .count()
                    == 1
                    && building
                        .levels
                        .iter()
                        .any(|l| l.id == *id && l.parent.is_none())
                {
                    return Err(Error::new(
                        "The last level of a building cannot be deleted. Delete the building \
                         instead.",
                    ));
                }
                let doomed = building.inside(*id);
                building
                    .levels
                    .retain(|l| l.id != *id && !doomed.contains(&l.id));
            }
            LevelEdit::AddLevels(add) => crate::level_add::add_levels(self, add)?,
            LevelEdit::DuplicateBuilding { id, ids } => {
                crate::level_add::duplicate_building(self, *id, ids)?
            }
            LevelEdit::DuplicateLevel { id, ids } => {
                crate::level_add::duplicate_level(self, *id, ids)?
            }
            LevelEdit::AddSubLevel { id, parent } => {
                self.check_new(&[*id])?;
                self.building_of(*parent)?.add_sub_level(*id, *parent);
            }
            LevelEdit::SetBoundary { id, boundary } => {
                let boundary = boundary
                    .as_deref()
                    .map(crate::level_add::checked_boundary)
                    .transpose()?;
                self.building(*id)?.boundary = boundary;
            }
        }
        Ok(())
    }

    /// Where every level is.
    pub fn places(&self) -> Vec<LevelPlace> {
        self.buildings.iter().flat_map(Building::places).collect()
    }

    pub(crate) fn levels(&self) -> impl Iterator<Item = (&Building, &Level)> {
        self.buildings
            .iter()
            .flat_map(|b| b.levels.iter().map(move |l| (b, l)))
    }

    pub(crate) fn building(&mut self, id: Id) -> Result<&mut Building> {
        self.buildings
            .iter_mut()
            .find(|b| b.id == id)
            .ok_or_else(|| Error::new("This building is not in the list."))
    }

    pub(crate) fn building_of(&mut self, level: Id) -> Result<&mut Building> {
        self.buildings
            .iter_mut()
            .find(|b| b.levels.iter().any(|l| l.id == level))
            .ok_or_else(|| Error::new("This level is not in the list."))
    }

    pub(crate) fn check_new(&self, ids: &[Id]) -> Result<()> {
        let known = |id: &Id| {
            self.buildings.iter().any(|b| b.id == *id) || self.levels().any(|(_, l)| l.id == *id)
        };
        if ids.iter().any(known) {
            return Err(Error::new("This id is in the list already."));
        }
        Ok(())
    }

    fn sorted(mut self) -> LevelList {
        for building in &mut self.buildings {
            building.levels.sort_by(|a, b| {
                let rank = |l: &Level| l.parent.is_some();
                a.elevation
                    .total_cmp(&b.elevation)
                    .then(rank(a).cmp(&rank(b)))
            });
        }
        self.buildings.sort_by(by_name);
        self
    }
}

impl Building {
    fn new(id: Id, name: String, level: Id) -> Building {
        let mut building = Building {
            id,
            name,
            elevation: 0.0,
            levels: Vec::new(),
            boundary: None,
        };
        building.add_level(level);
        building
    }

    /// Add a level above the highest one, or the first at the building's own elevation.
    fn add_level(&mut self, id: Id) {
        let mains = || self.levels.iter().filter(|l| l.parent.is_none());
        let highest = mains().map(|l| l.elevation).max_by(f64::total_cmp);
        let first = mains().count() + 1;
        let level = Level {
            id,
            name: free_name("Floor", first, self.levels.iter().map(|l| &l.name)),
            elevation: highest.map_or(0.0, |h| sum(h, STOREY)),
            cut_plane_height: CUT,
            linked: true,
            top_offset: TOP_OFFSET,
            bottom_offset: BOTTOM_OFFSET,
            parent: None,
        };
        self.levels.push(level);
    }

    /// A sub-level one metre above its level, with its cut plane there, no offsets, and the switch of
    /// its level.
    pub(crate) fn add_sub_level(&mut self, id: Id, parent: Id) {
        let above = self.levels.iter().find(|l| l.id == parent);
        let (elevation, linked) =
            above.map_or((0.0, true), |l| (sum(l.elevation, SUB_RISE), l.linked));
        let name = free_name("Sub-level", 1, self.levels.iter().map(|l| &l.name));
        self.levels.push(Level {
            id,
            name,
            elevation,
            cut_plane_height: SUB_RISE,
            linked,
            top_offset: 0.0,
            bottom_offset: 0.0,
            parent: Some(parent),
        });
    }

    /// The ids of every level inside this one, and inside those.
    pub(crate) fn inside(&self, level: Id) -> Vec<Id> {
        let mut found = vec![level];
        let mut at = 0;
        while at < found.len() {
            let of = found[at];
            found.extend(
                self.levels
                    .iter()
                    .filter(|l| l.parent == Some(of))
                    .map(|l| l.id),
            );
            at += 1;
        }
        found.remove(0);
        found
    }

    /// Give the levels inside one the same link switch.
    fn link_inside(&mut self, level: Id, linked: bool) {
        let inside = self.inside(level);
        for l in self.levels.iter_mut().filter(|l| inside.contains(&l.id)) {
            l.linked = linked;
        }
    }

    /// The elevation of the level above this one that is of the same kind: the next main level for a
    /// main level, the next level of any kind for a sub-level.
    pub(crate) fn next_above(&self, at: usize) -> Option<usize> {
        let is_main = self.levels[at].parent.is_none();
        (at + 1..self.levels.len()).find(|i| !is_main || self.levels[*i].parent.is_none())
    }

    /// Where every level is.
    pub(crate) fn places(&self) -> Vec<LevelPlace> {
        let place = |i: usize, l: &Level| {
            let z = sum(self.elevation, l.elevation);
            LevelPlace {
                id: l.id,
                height: self
                    .next_above(i)
                    .map(|above| sum(self.levels[above].elevation, -l.elevation)),
                z,
                cut_z: sum(z, l.cut_plane_height),
            }
        };
        self.levels
            .iter()
            .enumerate()
            .map(|(i, l)| place(i, l))
            .collect()
    }

    /// Move the levels above one, so that it gets this height.
    fn set_height(&mut self, level: Id, height: f64, limits: &Limits) -> Result<()> {
        let Some(at) = self.levels.iter().position(|l| l.id == level) else {
            return Err(Error::new("This level is not in the list."));
        };
        let Some(next) = self.next_above(at) else {
            return Err(Error::new(
                "The top level has no height. Add a level above it first.",
            ));
        };
        if !(height.is_finite() && height >= limits.lowest) {
            return Err(Error::new("A level's height must be more than zero."));
        }
        let by = sum(
            sum(self.levels[at].elevation, height),
            -self.levels[next].elevation,
        );
        let from = self.levels[next].elevation;
        for (i, l) in self.levels.iter_mut().enumerate() {
            if i > at && l.elevation >= from - 1e-9 {
                l.elevation = sum(l.elevation, by);
            }
        }
        Ok(())
    }

    /// The smallest distance between two levels that are not at the same elevation, or infinity.
    pub(crate) fn smallest_gap(&self) -> f64 {
        let mut heights: Vec<f64> = self.levels.iter().map(|l| l.elevation).collect();
        heights.sort_by(f64::total_cmp);
        let furthest = heights.iter().map(|h| h.abs()).fold(0.0, f64::max);
        let same = furthest * 1e-12;
        let gaps = heights
            .windows(2)
            .map(|w| w[1] - w[0])
            .filter(|g| *g > same);
        gaps.fold(f64::INFINITY, f64::min)
    }

    fn check(&self, limits: &Limits) -> Result<()> {
        if self.name.trim().is_empty() {
            return Err(Error::new("A building needs a name."));
        }
        limits.check(self.elevation)?;
        self.levels.iter().try_for_each(|l| l.check(limits))?;
        if is_closer(self.smallest_gap(), limits.lowest) {
            return Err(Error(format!(
                "Two levels of “{}” cannot be closer together than {} mm.",
                self.name,
                limits.lowest * 1e3
            )));
        }
        if self.levels.is_empty() {
            return Err(Error::new("A building needs at least one level."));
        }
        Ok(())
    }
}

impl Level {
    fn check(&self, limits: &Limits) -> Result<()> {
        if self.name.trim().is_empty() {
            return Err(Error::new("A level needs a name."));
        }
        limits.check(self.elevation)?;
        limits.check(self.cut_plane_height)?;
        limits.check(self.top_offset)?;
        limits.check(self.bottom_offset)?;
        if self.cut_plane_height <= 0.0 {
            return Err(Error::new(
                "The cut plane height must be more than zero: the cut plane is above its level.",
            ));
        }
        Ok(())
    }
}

/// How close together and how far away levels can be.
struct Limits {
    lowest: f64,
    furthest: f64,
}

impl Limits {
    /// Those for what a user types.
    const USUAL: Limits = Limits {
        lowest: LOWEST,
        furthest: FURTHEST,
    };
    /// Those for a file: another unit can have brought its levels anywhere.
    const NONE: Limits = Limits {
        lowest: 0.0,
        furthest: f64::MAX,
    };

    fn check(&self, value: f64) -> Result<()> {
        if value.is_finite() && value.abs() <= self.furthest {
            return Ok(());
        }
        Err(Error(format!(
            "An elevation or a height cannot be more than {} km.",
            self.furthest / 1e3
        )))
    }
}

/// Whether a distance is less than a limit, allowing for rounding.
fn is_closer(gap: f64, limit: f64) -> bool {
    gap < limit * (1.0 - 1e-6)
}

fn set<T>(value: &mut T, new: Option<T>) {
    if let Some(new) = new {
        *value = new;
    }
}

/// Capitals do not matter. Buildings with the same name keep their order.
fn by_name(a: &Building, b: &Building) -> Ordering {
    a.name.to_lowercase().cmp(&b.name.to_lowercase())
}

/// Typed heights are added up and must stay round.
pub(crate) fn sum(a: f64, b: f64) -> f64 {
    round(a + b, a.abs().max(b.abs()))
}

/// Round to 13 digits of `size`. Another unit can make levels very small or large, so a fixed number
/// of decimals does not do.
fn round(v: f64, size: f64) -> f64 {
    if size == 0.0 || !size.is_finite() {
        return v;
    }
    let decimals = 12 - size.abs().log10().floor() as i32;
    let step = 10f64.powi(decimals.abs());
    // Adding zero turns -0 into 0.
    if decimals >= 0 {
        (v * step).round() / step + 0.0
    } else {
        (v / step).round() * step
    }
}

/// A name that is not taken: the first number after `name` that is free. The first building has
/// no number.
fn free_name<'a>(
    name: &str,
    first: usize,
    taken: impl Iterator<Item = &'a String> + Clone,
) -> String {
    let is_free = |n: &String| !taken.clone().any(|t| t.to_lowercase() == n.to_lowercase());
    (first..)
        .map(|i| match (name, i) {
            ("Building", 1) => name.to_owned(),
            _ => format!("{name} {i}"),
        })
        .find(is_free)
        .unwrap_or_default()
}
