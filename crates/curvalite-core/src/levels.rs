//! Buildings and their levels: the list that every file starts with, and every change to it.
//!
//! The list does not depend on walls and doors, so it is not part of a [`crate::Session`]. The
//! caller keeps it, and gives it with each change.

use std::cmp::Ordering;

use serde::{Deserialize, Serialize};
use serde_json::Value as Json;

use crate::model::Id;
use crate::{Error, Result};

/// Version of the saved list.
const VERSION: u32 = 1;
/// How far a new level is above the highest one.
const STOREY: f64 = 3.0;
/// The cut plane height of a new level.
const CUT: f64 = 1.4;
/// Levels that are closer together than this are at the same elevation.
const LOWEST: f64 = 1e-3;
/// No elevation or cut plane is further away than this.
const FURTHEST: f64 = 1e5;

/// The levels of a file, as they are saved in it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct LevelList {
    /// Version of the saved data.
    pub version: u32,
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
    /// Its levels, from the lowest to the highest.
    pub levels: Vec<Level>,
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

    fn is_usable(&self) -> bool {
        let mut ids: Vec<Id> = self.buildings.iter().map(|b| b.id).collect();
        ids.extend(self.levels().map(|(_, l)| l.id));
        let count = ids.len();
        ids.sort_unstable();
        ids.dedup();
        !self.buildings.is_empty()
            && ids.len() == count
            && self.buildings.iter().all(|b| b.check().is_ok())
    }

    /// Change the list. When the change is refused, the list stays as it was.
    pub fn apply(&self, edit: &LevelEdit) -> Result<LevelList> {
        let mut next = self.clone();
        next.change(edit)?;
        next.buildings.iter().try_for_each(Building::check)?;
        Ok(next.sorted())
    }

    fn change(&mut self, edit: &LevelEdit) -> Result<()> {
        match edit {
            LevelEdit::AddBuilding { id, level } => {
                self.check_new(&[*id, *level])?;
                let name = free_name("Building", 1, self.buildings.iter().map(|b| &b.name));
                self.buildings.push(Building::new(*id, name, *level));
            }
            LevelEdit::AddLevel { id, building } => {
                self.check_new(&[*id])?;
                self.building(*building)?.add_level(*id);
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
            } => {
                let building = self.building_of(*id)?;
                if let Some(height) = height {
                    building.set_height(*id, *height)?;
                }
                if let Some(level) = building.levels.iter_mut().find(|l| l.id == *id) {
                    set(&mut level.name, name.as_ref().map(|n| n.trim().into()));
                    set(&mut level.elevation, *elevation);
                    set(&mut level.cut_plane_height, *cut_plane_height);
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
                if building.levels.len() == 1 {
                    return Err(Error::new(
                        "The last level of a building cannot be deleted. Delete the building \
                         instead.",
                    ));
                }
                building.levels.retain(|l| l.id != *id);
            }
        }
        Ok(())
    }

    /// Where every level is.
    pub fn places(&self) -> Vec<LevelPlace> {
        let place = |b: &Building, i: usize, l: &Level| {
            let z = b.elevation + l.elevation;
            LevelPlace {
                id: l.id,
                height: b
                    .levels
                    .get(i + 1)
                    .map(|above| round(above.elevation - l.elevation)),
                z: round(z),
                cut_z: round(z + l.cut_plane_height),
            }
        };
        self.buildings
            .iter()
            .flat_map(|b| {
                b.levels
                    .iter()
                    .enumerate()
                    .map(move |(i, l)| place(b, i, l))
            })
            .collect()
    }

    fn levels(&self) -> impl Iterator<Item = (&Building, &Level)> {
        self.buildings
            .iter()
            .flat_map(|b| b.levels.iter().map(move |l| (b, l)))
    }

    fn building(&mut self, id: Id) -> Result<&mut Building> {
        self.buildings
            .iter_mut()
            .find(|b| b.id == id)
            .ok_or_else(|| Error::new("This building is not in the list."))
    }

    fn building_of(&mut self, level: Id) -> Result<&mut Building> {
        self.buildings
            .iter_mut()
            .find(|b| b.levels.iter().any(|l| l.id == level))
            .ok_or_else(|| Error::new("This level is not in the list."))
    }

    fn check_new(&self, ids: &[Id]) -> Result<()> {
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
            building
                .levels
                .sort_by(|a, b| a.elevation.total_cmp(&b.elevation));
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
        };
        building.add_level(level);
        building
    }

    /// Add a level above the highest one, or the first at the building's own elevation.
    fn add_level(&mut self, id: Id) {
        let highest = self
            .levels
            .iter()
            .map(|l| l.elevation)
            .max_by(f64::total_cmp);
        let first = self.levels.len() + 1;
        self.levels.push(Level {
            id,
            name: free_name("Floor", first, self.levels.iter().map(|l| &l.name)),
            elevation: highest.map_or(0.0, |h| round(h + STOREY)),
            cut_plane_height: CUT,
        });
    }

    /// Move the levels above one, so that it gets this height.
    fn set_height(&mut self, level: Id, height: f64) -> Result<()> {
        let Some(at) = self.levels.iter().position(|l| l.id == level) else {
            return Err(Error::new("This level is not in the list."));
        };
        let (below, above) = self.levels.split_at_mut(at + 1);
        let (Some(level), Some(next)) = (below.last(), above.first()) else {
            return Err(Error::new(
                "The top level has no height. Add a level above it first.",
            ));
        };
        if !(height.is_finite() && height >= LOWEST) {
            return Err(Error::new("A level's height must be more than zero."));
        }
        let by = level.elevation + height - next.elevation;
        for level in above {
            level.elevation = round(level.elevation + by);
        }
        Ok(())
    }

    fn check(&self) -> Result<()> {
        if self.name.trim().is_empty() {
            return Err(Error::new("A building needs a name."));
        }
        check_distance(self.elevation)?;
        self.levels.iter().try_for_each(Level::check)?;
        let mut heights: Vec<f64> = self.levels.iter().map(|l| l.elevation).collect();
        heights.sort_by(f64::total_cmp);
        if heights.windows(2).any(|w| w[1] - w[0] < LOWEST - 1e-9) {
            return Err(Error(format!(
                "Two levels of “{}” cannot have the same elevation.",
                self.name
            )));
        }
        if heights.is_empty() {
            return Err(Error::new("A building needs at least one level."));
        }
        Ok(())
    }
}

impl Level {
    fn check(&self) -> Result<()> {
        if self.name.trim().is_empty() {
            return Err(Error::new("A level needs a name."));
        }
        check_distance(self.elevation)?;
        check_distance(self.cut_plane_height)?;
        if self.cut_plane_height <= 0.0 {
            return Err(Error::new(
                "The cut plane height must be more than zero: the cut plane is above its level.",
            ));
        }
        Ok(())
    }
}

fn check_distance(value: f64) -> Result<()> {
    if value.is_finite() && value.abs() <= FURTHEST {
        return Ok(());
    }
    Err(Error(format!(
        "An elevation or a height cannot be more than {} km.",
        FURTHEST / 1e3
    )))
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

/// Round to a millionth of a millimetre: typed heights are added up and must stay round.
fn round(v: f64) -> f64 {
    (v * 1e9).round() / 1e9 + 0.0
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
