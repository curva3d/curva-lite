//! What each edit does to the saved objects.

use std::collections::BTreeSet;

use serde_json::{Map, Value as Json};

use crate::edit::{Edit, changed};
use crate::model::{Door, End, Id, Model, Wall, check_place};
use crate::plan::{Point, add, dot, scale, sub, unit};
use crate::styles::{self, Styled};
use crate::{
    Error, Result, follow, hosting, member, railing, section, slab, stair, transform, window,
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
    match edit {
        Edit::Restore { .. } => restore(model, edit)?,
        Edit::AddStyle { style } => styles::add(&mut model.styles, style)?,
        Edit::ChangeStyle { name, style } => {
            styles::change(&mut model.styles, model.walls.values_mut(), name, style)?;
        }
        Edit::DeleteStyle { name } => {
            styles::delete(&mut model.styles, model.walls.values(), name)?;
        }
        Edit::AddWindowStyle { .. }
        | Edit::ChangeWindowStyle { .. }
        | Edit::DeleteWindowStyle { .. } => window::apply(model, edit)?,
        Edit::AddSlab { id, .. } => {
            check_new(model, *id)?;
            slab::apply(model, edit)?;
        }
        Edit::AddSlabStyle { .. }
        | Edit::ChangeSlabStyle { .. }
        | Edit::DeleteSlabStyle { .. }
        | Edit::ChangeSlabs { .. }
        | Edit::MoveSlabCorner { .. }
        | Edit::AddToSlab { .. }
        | Edit::SubtractFromSlab { .. } => slab::apply(model, edit)?,
        Edit::AddMember { id, .. } => {
            check_new(model, *id)?;
            member::apply(model, edit)?;
        }
        Edit::AddStair { id, .. } => {
            check_new(model, *id)?;
            stair::apply(model, edit)?;
        }
        Edit::AddStairStyle { .. }
        | Edit::ChangeStairStyle { .. }
        | Edit::DeleteStairStyle { .. }
        | Edit::ChangeStairs { .. }
        | Edit::MoveStairPoint { .. }
        | Edit::SubtractStair { .. } => stair::apply(model, edit)?,
        Edit::AddRailing { id, .. } => {
            check_new(model, *id)?;
            railing::apply(model, edit)?;
        }
        Edit::AddRailingStyle { .. }
        | Edit::ChangeRailingStyle { .. }
        | Edit::DeleteRailingStyle { .. }
        | Edit::ChangeRailings { .. }
        | Edit::MoveRailingPoint { .. } => railing::apply(model, edit)?,
        Edit::AddProfileStyle { .. }
        | Edit::ChangeProfileStyle { .. }
        | Edit::DeleteProfileStyle { .. }
        | Edit::ChangeMembers { .. }
        | Edit::MoveMemberEnd { .. }
        | Edit::StretchMember { .. } => member::apply(model, edit)?,
        Edit::AddWall {
            id,
            start,
            end,
            settings,
        } => {
            check_new(model, *id)?;
            let mut wall = Wall::new(*id, *start, *end);
            wall.settings = settings.clone();
            wall.set_style(model.style(&settings.style)?);
            model.draw(wall);
        }
        Edit::AddDoor { .. } => add_door(model, edit)?,
        Edit::ChangeWalls { ids, settings } => change_walls(model, ids, settings)?,
        Edit::ChangeDoors { ids, settings } => change_doors(model, ids, settings)?,
        Edit::MoveWallEnd { id, end, to } => transform::move_end(model, *id, index(*end), *to)?,
        Edit::StretchWall { id, end, to } => stretch(model, *id, *end, *to)?,
        Edit::MoveWallTop { id, z } => {
            let wall = wall_mut(model, *id)?;
            wall.settings.height = Some(z - wall.settings.elevation);
        }
        Edit::MoveWallBottom { id, z } => wall_mut(model, *id)?.settings.elevation = *z,
        Edit::MoveDoor { .. }
        | Edit::MoveDoorSide { .. }
        | Edit::TurnDoor { .. }
        | Edit::OpenDoor { .. } => move_door(model, edit)?,
        Edit::AddSection { id, .. } => {
            check_new(model, *id)?;
            section::apply(model, edit)?;
        }
        Edit::ChangeSections { .. }
        | Edit::MoveSectionEnd { .. }
        | Edit::MoveSectionDepth { .. }
        | Edit::ReverseSections { .. }
        | Edit::RenumberSections { .. } => section::apply(model, edit)?,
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
    }
    hosting::follow_walls(model);
    model.set_versions();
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
        removed,
        styles,
        slab_styles,
        column_styles,
        beam_styles,
        window_styles,
        stair_styles,
        railing_styles,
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
    model.walls.extend(walls.iter().map(|w| (w.id, w.clone())));
    model.doors.extend(doors.iter().map(|d| {
        let mut door = d.clone();
        door.direction = unit(door.direction).unwrap_or(door.direction);
        (door.id, door)
    }));
    if let Some(list) = styles {
        styles::restore(&mut model.styles, list)?;
    }
    if let Some(list) = slab_styles {
        styles::restore(&mut model.slab_styles, list)?;
    }
    if let Some(list) = column_styles {
        styles::restore(&mut model.column_styles, list)?;
    }
    if let Some(list) = beam_styles {
        styles::restore(&mut model.beam_styles, list)?;
    }
    if let Some(list) = window_styles {
        styles::restore(&mut model.window_styles, list)?;
    }
    if let Some(list) = stair_styles {
        styles::restore(&mut model.stair_styles, list)?;
    }
    if let Some(list) = railing_styles {
        styles::restore(&mut model.railing_styles, list)?;
    }
    model.adopt_styles();
    Ok(())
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
    check_new(model, *id)?;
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
    let out = wall.direction();
    let along = dot(sub(to, wall.start), out);
    let shortest = wall.shortest();
    let keeps = match end {
        End::Start => along <= wall.length() - shortest,
        End::End => along >= shortest,
    };
    if !keeps {
        return Err(Error::new(
            "The wall cannot be shortened past its other end.",
        ));
    }
    let point = add(wall.start, scale(out, along));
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
    model.sections.retain(|id, _| !ids.contains(id));
    model
        .doors
        .retain(|id, d| !ids.contains(id) && !in_deleted(d));
}
