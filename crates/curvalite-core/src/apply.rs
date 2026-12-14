//! What each edit does to the saved objects.

use std::collections::BTreeSet;

use serde_json::{Map, Value as Json};

use crate::edit::{Edit, changed};
use crate::model::{Door, End, Id, Model, Wall, check_place};
use crate::plan::{Point, unit};
use crate::styles::{self, Style, StyleList, Styled};
use crate::{
    Error, Result, curtain_wall, follow, hosting, member, railing, rules, section, slab, space,
    stair, transform, window,
};

const NO_WALL: &str = "The wall is not in the model.";
const NO_DOOR: &str = "The door is not in the model.";

fn wall_mut(model: &mut Model, id: Id) -> Result<&mut Wall> {
    model.walls.get_mut(&id).ok_or_else(|| Error::new(NO_WALL))
}

fn door_mut(model: &mut Model, id: Id) -> Result<&mut Door> {
    model.doors.get_mut(&id).ok_or_else(|| Error::new(NO_DOOR))
}

/// Apply one edit to the saved objects.
pub fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    if let Some(id) = new_id(edit) {
        check_new(model, id)?;
    }
    match edit {
        Edit::AddStyle { .. }
        | Edit::ChangeStyle { .. }
        | Edit::DeleteStyle { .. }
        | Edit::AddWall { .. }
        | Edit::ChangeWalls { .. }
        | Edit::MoveWallEnd { .. }
        | Edit::StretchWall { .. }
        | Edit::MoveWallTop { .. }
        | Edit::MoveWallBottom { .. } => apply_to_walls(model, edit)?,
        Edit::AddDoor { .. } => add_door(model, edit)?,
        Edit::ChangeDoors { ids, settings } => change_doors(model, ids, settings)?,
        Edit::MoveDoor { .. }
        | Edit::MoveDoorSide { .. }
        | Edit::TurnDoor { .. }
        | Edit::OpenDoor { .. } => move_door(model, edit)?,
        Edit::AddWindowStyle { .. }
        | Edit::ChangeWindowStyle { .. }
        | Edit::DeleteWindowStyle { .. } => window::apply(model, edit)?,
        Edit::AddSlab { .. }
        | Edit::AddSlabStyle { .. }
        | Edit::ChangeSlabStyle { .. }
        | Edit::DeleteSlabStyle { .. }
        | Edit::ChangeSlabs { .. }
        | Edit::MoveSlabCorner { .. }
        | Edit::AddToSlab { .. }
        | Edit::SubtractFromSlab { .. } => slab::apply(model, edit)?,
        Edit::AddMember { .. }
        | Edit::AddProfileStyle { .. }
        | Edit::ChangeProfileStyle { .. }
        | Edit::DeleteProfileStyle { .. }
        | Edit::ChangeMembers { .. }
        | Edit::MoveMemberEnd { .. }
        | Edit::StretchMember { .. } => member::apply(model, edit)?,
        Edit::AddStair { .. }
        | Edit::AddStairStyle { .. }
        | Edit::ChangeStairStyle { .. }
        | Edit::DeleteStairStyle { .. }
        | Edit::ChangeStairs { .. }
        | Edit::MoveStairPoint { .. }
        | Edit::SubtractStair { .. } => stair::apply(model, edit)?,
        Edit::AddRailing { .. }
        | Edit::AddRailingStyle { .. }
        | Edit::ChangeRailingStyle { .. }
        | Edit::DeleteRailingStyle { .. }
        | Edit::ChangeRailings { .. }
        | Edit::MoveRailingPoint { .. } => railing::apply(model, edit)?,
        Edit::AddCurtainWall { .. }
        | Edit::AddCurtainWallStyle { .. }
        | Edit::ChangeCurtainWallStyle { .. }
        | Edit::DeleteCurtainWallStyle { .. }
        | Edit::ChangeCurtainWalls { .. }
        | Edit::MoveCurtainWallEnd { .. }
        | Edit::StretchCurtainWall { .. }
        | Edit::MoveCurtainWallTop { .. }
        | Edit::MoveCurtainWallBottom { .. } => curtain_wall::apply(model, edit)?,
        Edit::AddSpace { .. }
        | Edit::AddSpaceStyle { .. }
        | Edit::ChangeSpaceStyle { .. }
        | Edit::DeleteSpaceStyle { .. }
        | Edit::ChangeSpaces { .. }
        | Edit::MoveSpacePoint { .. }
        | Edit::MoveSpaceLabel { .. }
        | Edit::MoveSpaceCorner { .. }
        | Edit::SetSpaceOutline { .. }
        | Edit::UpdateSpaces { .. } => space::apply(model, edit)?,
        Edit::AddSection { .. }
        | Edit::ChangeSections { .. }
        | Edit::MoveSectionEnd { .. }
        | Edit::MoveSectionDepth { .. }
        | Edit::ReverseSections { .. }
        | Edit::RenumberSections { .. } => section::apply(model, edit)?,
        Edit::Restore { .. }
        | Edit::Transform { .. }
        | Edit::ChangeUnit { .. }
        | Edit::FollowLevels { .. }
        | Edit::Copy { .. }
        | Edit::DrawLast { .. }
        | Edit::Delete { .. } => apply_to_any(model, edit)?,
    }
    hosting::follow_walls(model);
    model.set_versions();
    Ok(())
}

/// The id of the object that an edit draws.
fn new_id(edit: &Edit) -> Option<Id> {
    match edit {
        Edit::AddWall { id, .. }
        | Edit::AddDoor { id, .. }
        | Edit::AddSlab { id, .. }
        | Edit::AddMember { id, .. }
        | Edit::AddStair { id, .. }
        | Edit::AddRailing { id, .. }
        | Edit::AddCurtainWall { id, .. }
        | Edit::AddSpace { id, .. }
        | Edit::AddSection { id, .. } => Some(*id),
        _ => None,
    }
}

/// Apply an edit that is about walls or their styles.
fn apply_to_walls(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::AddStyle { style } => styles::add(&mut model.styles, style)?,
        Edit::ChangeStyle { name, style } => {
            styles::change(&mut model.styles, model.walls.values_mut(), name, style)?;
        }
        Edit::DeleteStyle { name } => {
            styles::delete(&mut model.styles, model.walls.values(), name)?;
        }
        Edit::AddWall {
            id,
            start,
            end,
            settings,
        } => {
            let mut wall = Wall::new(*id, *start, *end);
            wall.settings = settings.clone();
            wall.set_style(model.style(&settings.style)?);
            model.draw(wall);
        }
        Edit::ChangeWalls { ids, settings } => change_walls(model, ids, settings)?,
        Edit::MoveWallEnd { id, end, to } => transform::move_end(model, *id, index(*end), *to)?,
        Edit::StretchWall { id, end, to } => stretch(model, *id, *end, *to)?,
        Edit::MoveWallTop { id, z } => {
            let wall = wall_mut(model, *id)?;
            wall.settings.height = Some(z - wall.settings.elevation);
        }
        Edit::MoveWallBottom { id, z } => wall_mut(model, *id)?.settings.elevation = *z,
        _ => {}
    }
    Ok(())
}

/// Apply an edit that is about objects of any kind.
fn apply_to_any(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::Restore { .. } => restore(model, edit)?,
        Edit::Transform { ids, by } => {
            check_known(model, ids)?;
            transform::transform(model, &ids.iter().copied().collect(), by)?;
        }
        Edit::ChangeUnit { ids, factor } => {
            check_known(model, ids)?;
            transform::change_unit(model, ids, *factor)?;
        }
        Edit::FollowLevels { before, after } => {
            follow::check([before, after])?;
            follow::follow_levels(model, before, after)?;
        }
        Edit::Copy { ids, by } => transform::copy(model, ids, by)?,
        Edit::DrawLast { ids } => {
            check_known(model, &ids.iter().map(|c| c.1).collect::<Vec<_>>())?;
            model.draw_last(ids);
        }
        Edit::Delete { ids } => delete(model, ids),
        _ => {}
    }
    Ok(())
}

fn move_door(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::MoveDoor {
            id,
            to,
            grip,
            snap,
            seen,
            hidden,
        } => {
            check_place(to)?;
            let Model { walls, doors, .. } = model;
            let door = doors.get_mut(id).ok_or_else(|| Error::new(NO_DOOR))?;
            // A part of its width is given at its base, and its own point is under that.
            let by_base = grip.is_some();
            let grip = grip.unwrap_or(door.settings.horizontal_alignment);
            hosting::place_by(door, grip, |door| {
                hosting::place(walls, door, *to, *snap, seen.as_deref(), hidden);
            });
            if by_base && door.host.is_none() {
                door.point[2] -= hosting::middle_of_opening(door).1;
            }
        }
        Edit::MoveDoorSide { id, side, to } => {
            check_place(to)?;
            hosting::move_side(door_mut(model, *id)?, *side, *to)?;
        }
        Edit::TurnDoor { id, towards } => {
            hosting::turn_towards(door_mut(model, *id)?, *towards)?;
        }
        Edit::OpenDoor { id, towards } => hosting::open_towards(door_mut(model, *id)?, *towards),
        _ => {}
    }
    Ok(())
}

fn change_walls(model: &mut Model, ids: &[Id], settings: &Map<String, Json>) -> Result<()> {
    for id in ids {
        let mut wall = wall_mut(model, *id)?.clone();
        wall.settings = changed(&wall.settings, settings)?;
        if settings.contains_key("style") {
            wall.set_style(model.style(&wall.settings.style)?);
        }
        model.walls.insert(*id, wall);
    }
    Ok(())
}

fn change_doors(model: &mut Model, ids: &[Id], settings: &Map<String, Json>) -> Result<()> {
    let Model {
        doors,
        window_styles,
        ..
    } = model;
    for id in ids {
        let door = doors.get_mut(id).ok_or_else(|| Error::new(NO_DOOR))?;
        if let Some(name) = settings.keys().find(|name| !door.kind.has(name)) {
            return Err(Error(format!(
                "{} has no setting named “{name}”.",
                door.kind.one().replacen('a', "A", 1)
            )));
        }
        let old = door.size();
        let new = changed(&door.settings, settings)?;
        door.made_for((new.width.unwrap_or(old.0), new.height.unwrap_or(old.1)));
        door.settings = new;
        if door.is_window() && settings.contains_key("style") {
            door.set_style(styles::find(window_styles, &door.settings.style)?);
        }
    }
    Ok(())
}

fn index(end: End) -> usize {
    match end {
        End::Start => 0,
        End::End => 1,
    }
}

fn check_new(model: &Model, id: Id) -> Result<()> {
    if model.has(&id) {
        return Err(Error::new("The new object has the id of another object."));
    }
    Ok(())
}

fn check_known(model: &Model, ids: &[Id]) -> Result<()> {
    if ids.iter().all(|id| model.has(id)) {
        Ok(())
    } else {
        Err(Error::new("An object is not in the model."))
    }
}

fn restore(model: &mut Model, edit: &Edit) -> Result<()> {
    let Edit::Restore {
        walls,
        doors,
        sections,
        slabs,
        members,
        stairs,
        railings,
        curtain_walls,
        spaces,
        removed,
        styles,
        slab_styles,
        column_styles,
        beam_styles,
        window_styles,
        stair_styles,
        railing_styles,
        curtain_wall_styles,
        space_styles,
    } = edit
    else {
        return Ok(());
    };
    for id in removed {
        model.walls.remove(id);
        model.doors.remove(id);
        model.slabs.remove(id);
        model.members.remove(id);
        model.stairs.remove(id);
        model.railings.remove(id);
        model.curtain_walls.remove(id);
        model.spaces.remove(id);
        model.sections.remove(id);
    }
    let sections = sections.iter().map(|s| (s.id, s.clone()));
    model.sections.extend(sections);
    model.slabs.extend(slabs.iter().map(|s| (s.id, s.clone())));
    let members = members.iter().map(|m| (m.id, m.clone()));
    model.members.extend(members);
    model
        .stairs
        .extend(stairs.iter().map(|s| (s.id, s.clone())));
    let railings = railings.iter().map(|r| (r.id, r.clone()));
    model.railings.extend(railings);
    let others = curtain_walls.iter().map(|w| (w.id, w.clone()));
    model.curtain_walls.extend(others);
    let spaces = spaces.iter().map(|s| (s.id, s.clone()));
    model.spaces.extend(spaces);
    model.walls.extend(walls.iter().map(|w| (w.id, w.clone())));
    model.doors.extend(doors.iter().map(|d| {
        let mut door = d.clone();
        door.direction = unit(door.direction).unwrap_or(door.direction);
        (door.id, door)
    }));
    put_back(&mut model.styles, styles.as_ref())?;
    put_back(&mut model.slab_styles, slab_styles.as_ref())?;
    put_back(&mut model.column_styles, column_styles.as_ref())?;
    put_back(&mut model.beam_styles, beam_styles.as_ref())?;
    put_back(&mut model.window_styles, window_styles.as_ref())?;
    put_back(&mut model.stair_styles, stair_styles.as_ref())?;
    put_back(&mut model.railing_styles, railing_styles.as_ref())?;
    put_back(&mut model.curtain_wall_styles, curtain_wall_styles.as_ref())?;
    put_back(&mut model.space_styles, space_styles.as_ref())?;
    model.adopt_styles();
    Ok(())
}

fn put_back<S: Style>(known: &mut Vec<S>, list: Option<&StyleList<S>>) -> Result<()> {
    list.map_or(Ok(()), |list| styles::restore(known, list))
}

fn add_door(model: &mut Model, edit: &Edit) -> Result<()> {
    let Edit::AddDoor {
        id,
        kind,
        at,
        direction,
        opens_towards,
        snap,
        seen,
        hidden,
        settings,
    } = edit
    else {
        return Ok(());
    };
    check_place(at)?;
    // The settings are about the door as it will stand, so a wall must not turn them round:
    // until the door has a wall or a direction it points the way of the wall it lands in.
    let seen = seen.as_deref();
    let edges = hosting::edges_for(model, settings);
    let found = hosting::find_wall(&model.walls, *at, edges, *snap, None, seen, hidden);
    let along = match found.and_then(|f| model.walls.get(&f.wall)) {
        Some(wall) => Some(wall.direction()),
        None => direction.and_then(unit),
    };
    let mut door = Door::new(*id, *kind, *at, along.unwrap_or([1.0, 0.0]));
    door.settings = settings.clone();
    if door.is_window() {
        door.set_style(styles::find(&model.window_styles, &settings.style)?);
    }
    hosting::place(&model.walls, &mut door, *at, *snap, seen, hidden);
    if let Some(p) = opens_towards {
        hosting::open_towards(&mut door, *p);
    }
    model.doors.insert(*id, door);
    Ok(())
}

fn stretch(model: &mut Model, id: Id, end: End, to: Point) -> Result<()> {
    let wall = wall_mut(model, id)?;
    let point = rules::stretched([wall.start, wall.end], end, to, wall.shortest());
    let point =
        point.ok_or_else(|| Error::new("The wall cannot be shortened past its other end."))?;
    transform::move_end(model, id, index(end), point)
}

/// Deleting a wall deletes its doors too.
fn delete(model: &mut Model, ids: &[Id]) {
    let ids: BTreeSet<Id> = ids.iter().copied().collect();
    let in_deleted = |d: &Door| d.host.as_ref().is_some_and(|h| ids.contains(&h.wall));
    model.walls.retain(|id, _| !ids.contains(id));
    model.slabs.retain(|id, _| !ids.contains(id));
    model.members.retain(|id, _| !ids.contains(id));
    model.stairs.retain(|id, _| !ids.contains(id));
    model.railings.retain(|id, _| !ids.contains(id));
    model.curtain_walls.retain(|id, _| !ids.contains(id));
    model.spaces.retain(|id, _| !ids.contains(id));
    model.sections.retain(|id, _| !ids.contains(id));
    model
        .doors
        .retain(|id, d| !ids.contains(id) && !in_deleted(d));
}
