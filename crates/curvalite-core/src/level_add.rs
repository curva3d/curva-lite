//! Several levels at once, copies of buildings and levels, and the boundary of a building.

use serde::Deserialize;

use crate::levels::{BOTTOM_OFFSET, Building, CUT, Level, LevelList, TOP_OFFSET, sum};
use crate::model::Id;
use crate::{Error, Result};

/// The most corners of a boundary.
const MOST_CORNERS: usize = 8;
/// The place for the number in a name.
const NUMBER: &str = "%<startNumber>%";
/// The place of the number as VisualARQ 3.2 writes it. The number has at least two digits there: `Level 00`.
const NUMBER_PADDED: &str = "%<number>%";
/// The most levels that one window adds.
const MOST_LEVELS: usize = 1000;

/// Which way new levels stack from the start elevation.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Direction {
    /// The first is the lowest.
    Up,
    /// The first is the highest.
    Down,
}

/// What the window for several levels says. The values start as in `docs/behaviour/36`.
#[derive(Debug, Clone, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct AddLevels {
    /// The building.
    pub building: Id,
    /// The level that these are sub-levels of, or none for levels.
    #[serde(default)]
    pub parent: Option<Id>,
    /// One id for each new level, so the number of levels is their count.
    pub ids: Vec<Id>,
    /// The text of the name, with `%<startNumber>%` where the number goes.
    pub name_format: String,
    /// The number of the first level.
    pub first_number: i64,
    /// The distance between them.
    pub height: f64,
    /// The cut plane height of each.
    pub cut_plane_height: f64,
    /// The top offset of each.
    pub top_offset: f64,
    /// The bottom offset of each.
    pub bottom_offset: f64,
    /// Up or down.
    pub direction: Direction,
    /// The elevation of the first, from its building.
    pub start_elevation: f64,
}

impl AddLevels {
    /// The starting values of the window, with the next free number.
    pub fn starting(building: Id, ids: Vec<Id>) -> AddLevels {
        AddLevels {
            building,
            parent: None,
            ids,
            name_format: format!("Level {NUMBER_PADDED}"),
            first_number: 0,
            height: 3.0,
            cut_plane_height: CUT,
            top_offset: TOP_OFFSET,
            bottom_offset: BOTTOM_OFFSET,
            direction: Direction::Up,
            start_elevation: 0.0,
        }
    }

    /// The names and elevations that this makes in a building, in the order of the numbers. The window
    /// shows them before OK.
    pub fn plan(&self, taken: &[String], count: usize) -> Vec<(String, f64)> {
        let name = |n: i64| {
            if self.name_format.contains(NUMBER_PADDED) {
                let padded = format!("{}{:02}", if n < 0 { "-" } else { "" }, n.abs());
                self.name_format.replace(NUMBER_PADDED, &padded)
            } else if self.name_format.contains(NUMBER) {
                self.name_format.replace(NUMBER, &n.to_string())
            } else {
                format!("{} {n}", self.name_format.trim_end())
            }
        };
        let mut used: Vec<String> = taken.iter().map(|t| t.to_lowercase()).collect();
        let step = if self.direction == Direction::Up {
            1
        } else {
            -1
        };
        let mut number = self.first_number;
        let mut made = Vec::new();
        while made.len() < count {
            let candidate = name(number);
            number += step;
            if used.contains(&candidate.to_lowercase()) {
                continue;
            }
            used.push(candidate.to_lowercase());
            let k = made.len() as f64;
            let elevation = match self.direction {
                Direction::Up => sum(self.start_elevation, k * self.height),
                Direction::Down => sum(self.start_elevation, -k * self.height),
            };
            made.push((candidate, elevation));
        }
        made
    }
}

/// Add the levels of the window.
pub(crate) fn add_levels(list: &mut LevelList, add: &AddLevels) -> Result<()> {
    if add.ids.is_empty() {
        return Err(Error::new("Add at least one level."));
    }
    if add.ids.len() > MOST_LEVELS {
        return Err(Error::new("That is too many levels at once."));
    }
    if !(add.height.is_finite() && add.height > 0.0) {
        return Err(Error::new("The height of a level must be more than zero."));
    }
    list.check_new(&add.ids)?;
    let mut sorted = add.ids.clone();
    sorted.sort_unstable();
    sorted.dedup();
    if sorted.len() != add.ids.len() {
        return Err(Error::new("The new levels need different ids."));
    }
    let building = list.building(add.building)?;
    let linked = match add.parent {
        Some(parent) => {
            building
                .levels
                .iter()
                .find(|l| l.id == parent)
                .ok_or_else(|| Error::new("This level is not in the list."))?
                .linked
        }
        None => true,
    };
    let taken: Vec<String> = building.levels.iter().map(|l| l.name.clone()).collect();
    for (id, (name, elevation)) in add.ids.iter().zip(add.plan(&taken, add.ids.len())) {
        building.levels.push(Level {
            id: *id,
            name,
            elevation,
            cut_plane_height: add.cut_plane_height,
            linked,
            top_offset: add.top_offset,
            bottom_offset: add.bottom_offset,
            parent: add.parent,
        });
    }
    Ok(())
}

fn take_ids(ids: &[Id], count: usize) -> Result<&[Id]> {
    ids.get(..count)
        .ok_or_else(|| Error::new("There are not enough ids for the copy."))
}

/// A copy of a building with the same levels and sub-levels, at the same elevation, named "… - Copy 01".
pub(crate) fn duplicate_building(list: &mut LevelList, id: Id, ids: &[Id]) -> Result<()> {
    let from = list.building(id)?.clone();
    let ids = take_ids(ids, 1 + from.levels.len())?;
    list.check_new(ids)?;
    let taken: Vec<String> = list.buildings.iter().map(|b| b.name.clone()).collect();
    // As tried in VisualARQ 3.2: `Building 01` gives `Building 01 - Copy 01`, then 02.
    let base = from
        .name
        .rsplit_once(" - Copy ")
        .map_or(from.name.as_str(), |(b, _)| b);
    let name = (1..)
        .map(|i| format!("{base} - Copy {i:02}"))
        .find(|n| !taken.iter().any(|t| t.to_lowercase() == n.to_lowercase()))
        .unwrap_or_default();
    let renamed = |old: Id| {
        let at = from.levels.iter().position(|l| l.id == old)?;
        ids.get(1 + at).copied()
    };
    let levels = from.levels.iter().enumerate().map(|(i, l)| Level {
        id: ids[1 + i],
        parent: l.parent.and_then(renamed),
        ..l.clone()
    });
    let copy = Building {
        id: ids[0],
        name,
        levels: levels.collect(),
        ..from
    };
    list.buildings.push(copy);
    Ok(())
}

/// A copy of a level and what is inside it, at the same elevation, named "… - Copy 01".
pub(crate) fn duplicate_level(list: &mut LevelList, id: Id, ids: &[Id]) -> Result<()> {
    let building = list.building_of(id)?;
    let inside = building.inside(id);
    let ids = take_ids(ids, 1 + inside.len())?.to_vec();
    list.check_new(&ids)?;
    let building = list.building_of(id)?;
    let mut copied = vec![id];
    copied.extend(inside);
    let mut made = Vec::new();
    for (new, old) in ids.iter().zip(&copied) {
        let Some(level) = building.levels.iter().find(|l| l.id == *old) else {
            continue;
        };
        let parent = if *old == id {
            level.parent
        } else {
            level
                .parent
                .and_then(|p| copied.iter().position(|c| *c == p))
                .map(|i| ids[i])
        };
        let name = if *old == id {
            copy_name(&level.name, building)
        } else {
            level.name.clone()
        };
        made.push(Level {
            id: *new,
            name,
            parent,
            ..level.clone()
        });
    }
    building.levels.extend(made);
    Ok(())
}

/// "Floor 2 - Copy 01", then 02 and so on.
fn copy_name(name: &str, building: &Building) -> String {
    let base = name.rsplit_once(" - Copy ").map_or(name, |(b, _)| b);
    (1..)
        .map(|i| format!("{base} - Copy {i:02}"))
        .find(|n| {
            !building
                .levels
                .iter()
                .any(|l| l.name.to_lowercase() == n.to_lowercase())
        })
        .unwrap_or_default()
}

/// A boundary that can be used: three to eight corners, convex, counter-clockwise. A clockwise one is
/// turned round.
pub(crate) fn checked_boundary(corners: &[[f64; 2]]) -> Result<Vec<[f64; 2]>> {
    if !(3..=MOST_CORNERS).contains(&corners.len()) {
        return Err(Error::new(
            "A boundary has three to eight corners. Pick a closed curve with at most 8 straight edges.",
        ));
    }
    if corners
        .iter()
        .any(|c| !(c[0].is_finite() && c[1].is_finite()))
    {
        return Err(Error::new("The boundary has a corner that cannot be used."));
    }
    let cross = |i: usize| {
        let (a, b, c) = (
            corners[i],
            corners[(i + 1) % corners.len()],
            corners[(i + 2) % corners.len()],
        );
        (b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0])
    };
    let turns: Vec<f64> = (0..corners.len()).map(cross).collect();
    let size = corners
        .iter()
        .flat_map(|c| [c[0].abs(), c[1].abs()])
        .fold(1e-9, f64::max);
    let tiny = size * size * 1e-12;
    let left = turns.iter().filter(|t| **t > tiny).count();
    let right = turns.iter().filter(|t| **t < -tiny).count();
    if left > 0 && right > 0 {
        return Err(Error::new(
            "A boundary cannot have an inner corner: every corner must turn the same way.",
        ));
    }
    if left + right < 3 {
        return Err(Error::new("The boundary has no area."));
    }
    let mut kept: Vec<[f64; 2]> = corners.to_vec();
    if right > 0 {
        kept.reverse();
    }
    Ok(kept)
}

/// A level that the window would make, for its list.
#[derive(Debug, Clone, PartialEq, serde::Serialize)]
pub struct PlannedLevel {
    /// Its name.
    pub name: String,
    /// Its elevation, from its building.
    pub elevation: f64,
    /// Whether a level of the building is at that elevation already. The window shows it in red.
    pub clashes: bool,
}

impl AddLevels {
    /// What the window would make in a list, without making it.
    pub fn planned(&self, list: &LevelList) -> Result<Vec<PlannedLevel>> {
        let building = list
            .buildings
            .iter()
            .find(|b| b.id == self.building)
            .ok_or_else(|| Error::new("This building is not in the list."))?;
        let taken: Vec<String> = building.levels.iter().map(|l| l.name.clone()).collect();
        let same = |e: f64| {
            building
                .levels
                .iter()
                .any(|l| (l.elevation - e).abs() < 1e-6)
        };
        Ok(self
            .plan(&taken, self.ids.len().min(MOST_LEVELS))
            .into_iter()
            .map(|(name, elevation)| PlannedLevel {
                name,
                elevation,
                clashes: same(elevation),
            })
            .collect())
    }
}
