//! Walls, slabs, columns, beams, stairs, curtain walls, spaces, furniture, doors and openings that go along when their level moves.

use crate::hosting;
use crate::levels::{Building, Level, LevelList, sum};
use crate::model::{Host, Id, Model};
use crate::profile::MemberKind;
use crate::{Error, Result};

/// Heights that are closer together than this are the same, unless the levels are very close too.
const SAME: f64 = 1e-6;

/// What a change does to the objects on one level.
struct Storey {
    /// Its elevation before the change, from zero in the model.
    bottom: f64,
    /// That of the next level of its kind in its building. The top level has none.
    top: Option<f64>,
    /// Where what belongs to it ends: the next higher elevation of any level of its building.
    reach: Option<f64>,
    /// How far it moved.
    by: f64,
    /// Its height after the change, when it had one before and the same level above it is still
    /// in the list.
    height: Option<f64>,
    /// Whether objects on it follow.
    linked: bool,
    /// How much two heights can differ and still be the same.
    same: f64,
}

/// Move what stands on the levels that moved, and give walls, columns, stairs and spaces that are exactly as high as
/// their level its new height. Doors and openings in a wall follow that wall afterwards, like after any
/// change.
pub(crate) fn follow_levels(
    model: &mut Model,
    before: &LevelList,
    after: &LevelList,
) -> Result<()> {
    let buildings: Vec<Vec<Storey>> = before.buildings.iter().map(|b| storeys(b, after)).collect();
    for wall in model.walls.values_mut() {
        if let Some(level) = level_of(&buildings, wall.settings.elevation)
            && wall.settings.link_to_level
        {
            let height = new_height(level, wall.settings.elevation, wall.height()?);
            wall.settings.height = height.or(wall.settings.height);
            wall.settings.elevation = sum(wall.settings.elevation, level.by);
        }
    }
    for wall in model.curtain_walls.values_mut() {
        let (bottom, height) = (wall.settings.elevation, wall.height());
        if let Some(level) = level_of(&buildings, bottom)
            && wall.settings.link_to_level
        {
            let height = new_height(level, bottom, height);
            wall.settings.height = height.or(wall.settings.height);
            wall.settings.elevation = sum(bottom, level.by);
        }
    }
    for member in model.members.values_mut() {
        let (bottom, height) = (member.settings.elevation, member.height());
        if let Some(level) = level_of(&buildings, bottom)
            && member.settings.link_to_level
        {
            if member.kind == MemberKind::Column {
                let height = new_height(level, bottom, height);
                member.settings.height = height.or(member.settings.height);
            }
            member.settings.elevation = sum(bottom, level.by);
        }
    }
    for stair in model.stairs.values_mut() {
        let s = &mut stair.settings;
        if let Some(level) = level_of(&buildings, s.elevation)
            && s.link_to_level
        {
            s.height = new_height(level, s.elevation, s.height).unwrap_or(s.height);
            s.elevation = sum(s.elevation, level.by);
        }
    }
    for space in model.spaces.values_mut() {
        let s = &mut space.settings;
        if let Some(level) = level_of(&buildings, s.elevation)
            && s.link_to_level
        {
            s.height = new_height(level, s.elevation, s.height).unwrap_or(s.height);
            s.elevation = sum(s.elevation, level.by);
        }
    }
    for railing in model.railings.values_mut() {
        let settings = &mut railing.settings;
        if let Some(level) = level_of(&buildings, settings.elevation)
            && settings.link_to_level
        {
            settings.elevation = sum(settings.elevation, level.by);
        }
    }
    // A slab belongs to the level where its boundary lies, whichever part of it that is.
    for slab in model.slabs.values_mut() {
        let settings = &mut slab.settings;
        if let Some(level) = level_of(&buildings, settings.elevation)
            && settings.link_to_level
        {
            settings.elevation = sum(settings.elevation, level.by);
        }
    }
    for roof in model.roofs.values_mut() {
        let settings = &mut roof.settings;
        if let Some(level) = level_of(&buildings, settings.elevation)
            && settings.link_to_level
        {
            settings.elevation = sum(settings.elevation, level.by);
        }
    }
    for object in model.furniture.values_mut() {
        if let Some(level) = level_of(&buildings, object.point[2])
            && object.settings.link_to_level
        {
            object.point[2] = sum(object.point[2], level.by);
        }
    }
    let Model { walls, doors, .. } = model;
    for door in doors.values_mut() {
        let is_in_wall = |h: &Host| walls.contains_key(&h.wall);
        if !door.settings.link_to_level || door.host.as_ref().is_some_and(is_in_wall) {
            continue;
        }
        let bottom = door.point[2] + hosting::middle_of_opening(door).1;
        if let Some(level) = level_of(&buildings, bottom) {
            door.point[2] = sum(door.point[2], level.by);
        }
    }
    Ok(())
}

/// The height for something that stands exactly on its level and is as high as that was.
fn new_height(level: &Storey, bottom: f64, height: f64) -> Option<f64> {
    let stands_on_it = (bottom - level.bottom).abs() <= level.same;
    if let (Some(top), Some(new)) = (level.top, level.height)
        && stands_on_it
        && (height - (top - level.bottom)).abs() <= level.same
        && (height - new).abs() > level.same
    {
        return Some(new);
    }
    None
}

/// The level that something with its base at this height belongs to: that of the first building
/// where it fits. Nothing that does not follow is in the answer.
fn level_of(buildings: &[Vec<Storey>], base: f64) -> Option<&Storey> {
    let fits =
        |s: &&Storey| base >= s.bottom - s.same && s.reach.is_none_or(|top| base < top - s.same);
    // Of the levels at one elevation, the one that moves and is linked counts, so nothing moves twice.
    let found = buildings.iter().find_map(|levels| {
        let fitting: Vec<&Storey> = levels.iter().filter(fits).collect();
        let moving = fitting.iter().find(|s| s.linked && s.by != 0.0);
        moving.or(fitting.last()).copied()
    });
    found.filter(|s| s.linked)
}

fn storeys(building: &Building, after: &LevelList) -> Vec<Storey> {
    let places = after.places();
    let now = |id: Id| places.iter().find(|p| p.id == id);
    let z = |level: &Level| sum(building.elevation, level.elevation);
    let nearest = SAME.min(building.smallest_gap() * 1e-3);
    let storey = |(i, level): (usize, &Level)| {
        let bottom = z(level);
        let above = building.next_above(i).map(|a| &building.levels[a]);
        // A level that is deleted moves nothing, and neither does one above it that is.
        let new = now(level.id);
        let keeps_top = above.is_some_and(|a| now(a.id).is_some());
        let same = nearest + bottom.abs() * 1e-12;
        let reach = building
            .levels
            .iter()
            .map(z)
            .filter(|h| *h > bottom + same)
            .min_by(f64::total_cmp);
        Storey {
            bottom,
            top: above.map(z),
            reach,
            by: new.map_or(0.0, |p| sum(p.z, -bottom)),
            height: new.and_then(|p| p.height).filter(|_| keeps_top),
            linked: level.linked,
            same,
        }
    };
    building.levels.iter().enumerate().map(storey).collect()
}

/// Whether the lists can be used: they come from outside.
pub(crate) fn check(lists: [&LevelList; 2]) -> Result<()> {
    if lists.iter().all(|l| l.is_usable()) {
        return Ok(());
    }
    Err(Error::new("The list of levels cannot be used."))
}
