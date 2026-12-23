//! What each edit does to the saved objects.

use std::collections::BTreeSet;

use serde_json::{Map, Value as Json};

use crate::edit::{Edit, changed};
use crate::guide_edit::GuideEdit;
use crate::hole_edit;
use crate::model::{
    Door, DoorKind, DoorSettings, End, Horizontal, Id, Model, Vertical, Wall, check_place,
};
use crate::plan::{Point, distance, offset, unit};
use crate::styles::{self, Styled};
use crate::{
    Error, Result, curtain_host, curtain_wall, edit_tools, elevation_style, extend, follow,
    furniture, guide, guide_follow, hole, hosting, member, railing, rules, section, slab, space,
    stair, table, tag, tag_follow, transform, window,
};

/// Walls that lie closer than this are on the same line.
const SAME_PLACE: f64 = 1e-6;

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
    for id in new_ids(edit) {
        check_new(model, id)?;
    }
    let places = tag_follow::places(model, edit);
    let lying = crate::hole_fit::lying(model);
    match edit {
        Edit::ImportStyles { text, only } => {
            crate::style_transfer::import(model, text, only)?;
        }
        Edit::ScaleStyles { factor } => crate::style_scale::apply(model, *factor)?,
        Edit::AddStyle { .. }
        | Edit::ChangeStyle { .. }
        | Edit::DeleteStyle { .. }
        | Edit::AddWall { .. }
        | Edit::ChangeWalls { .. }
        | Edit::SetWallValues { .. }
        | Edit::MoveWallEnd { .. }
        | Edit::StretchWall { .. }
        | Edit::MoveWallTop { .. }
        | Edit::MoveWallBottom { .. } => apply_to_walls(model, edit)?,
        Edit::AddDoor { .. } | Edit::AddDoorFromCurve { .. } => add_door(model, edit)?,
        Edit::ChangeDoors { ids, settings } => change_doors(model, ids, settings)?,
        Edit::SetDoorValues { ids, values } => {
            for id in ids {
                crate::grasshopper::set_values(door_mut(model, *id)?, values)?;
            }
        }
        Edit::SetDoorCurtain { id, curtain } => {
            let door = door_mut(model, *id)?;
            if curtain.as_ref().is_some_and(|host| !host.at.is_finite()) {
                return Err(crate::Error::new(
                    "The door's place in its curtain wall is not a number.",
                ));
            }
            door.curtain = curtain.clone();
        }
        Edit::SetHoleBox { id, size, outline } => {
            let door = door_mut(model, *id)?;
            if size.iter().all(|s| s.is_finite() && *s > 0.0) && door.uses_grasshopper() {
                door.hole_box = Some(*size);
                // A curve whose sides cross, or without area, leaves the box.
                door.hole_shape = outline
                    .as_ref()
                    .and_then(|o| crate::hole::normalised(o).ok());
            }
        }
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
        | Edit::SetSlabLayer { .. }
        | Edit::AddToSlabs { .. }
        | Edit::SubtractFromSlabs { .. } => slab::apply(model, edit)?,
        Edit::AddMember { .. }
        | Edit::AddProfileStyle { .. }
        | Edit::ChangeProfileStyle { .. }
        | Edit::DeleteProfileStyle { .. }
        | Edit::ChangeMembers { .. }
        | Edit::SetMemberValues { .. }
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
        | Edit::SetRailingValues { .. }
        | Edit::MoveRailingPoint { .. } => railing::apply(model, edit)?,
        Edit::AddCurtainWall { .. }
        | Edit::AddCurtainWallStyle { .. }
        | Edit::ChangeCurtainWallStyle { .. }
        | Edit::DeleteCurtainWallStyle { .. }
        | Edit::ChangeCurtainWalls { .. }
        | Edit::MoveCurtainWallTop { .. }
        | Edit::SetCurtainWallCells { .. }
        | Edit::SetCurtainWallCellShapes { .. }
        | Edit::SetCurtainWallValues { .. }
        | Edit::MoveCurtainWallBottom { .. } => curtain_wall::apply(model, edit)?,
        Edit::MoveCurtainWallEnd { id, .. } | Edit::StretchCurtainWall { id, .. } => {
            curtain_wall::apply(model, edit)?;
            curtain_host::follow_path(model, *id);
        }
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
        Edit::AddTag { .. }
        | Edit::AddTagStyle { .. }
        | Edit::ChangeTagStyle { .. }
        | Edit::DeleteTagStyle { .. }
        | Edit::ChangeTags { .. } => tag::apply(model, edit)?,
        Edit::AddTable { .. }
        | Edit::ChangeTables { .. }
        | Edit::DeleteTables { .. }
        | Edit::AddTableStyle { .. }
        | Edit::ChangeTableStyle { .. }
        | Edit::DeleteTableStyle { .. } => table::apply(model, edit)?,
        Edit::AddOpeningElevationStyle { .. }
        | Edit::ChangeOpeningElevationStyle { .. }
        | Edit::DeleteOpeningElevationStyle { .. } => elevation_style::apply(model, edit)?,
        Edit::AddSection { .. }
        | Edit::ChangeSections { .. }
        | Edit::MoveSectionEnd { .. }
        | Edit::MoveSectionDepth { .. }
        | Edit::AddSectionJog { .. }
        | Edit::RemoveSectionJog { .. }
        | Edit::MoveSectionJog { .. }
        | Edit::MoveSectionText { .. }
        | Edit::SetSectionStyle { .. }
        | Edit::ReverseSections { .. }
        | Edit::RenumberSections { .. } => section::apply(model, edit)?,
        Edit::Guide(GuideEdit::MoveWithGuides { ids, by, free }) => {
            check_known(model, ids)?;
            guide_follow::move_with(model, ids, by, free)?;
        }
        Edit::Guide(edit) => guide::apply(model, edit)?,
        Edit::AddFurnitureStyle { .. }
        | Edit::ChangeFurnitureStyle { .. }
        | Edit::DeleteFurnitureStyle { .. }
        | Edit::AddFurniture { .. }
        | Edit::ChangeFurniture { .. }
        | Edit::SetFurnitureValues { .. } => furniture::apply(model, edit)?,
        Edit::AddOwnProfileStyle { .. }
        | Edit::ChangeOwnProfileStyle { .. }
        | Edit::DeleteOwnProfileStyle { .. } => {
            crate::own_profile::apply(model, edit)?;
        }
        Edit::Hole(edit) => hole_edit::apply(model, edit)?,
        Edit::Roof(edit) => crate::roof_edit::apply(model, edit)?,
        Edit::Field(edit) => crate::field_edit::apply(model, edit)?,
        Edit::Tool(edit) => edit_tools::apply(model, edit)?,
        Edit::Solids(edit) => crate::attached::apply(model, edit)?,
        Edit::Restore(_)
        | Edit::Transform { .. }
        | Edit::ChangeUnit { .. }
        | Edit::FollowLevels { .. }
        | Edit::Copy { .. }
        | Edit::DrawLast { .. }
        | Edit::Delete { .. } => apply_to_any(model, edit)?,
    }
    extend::follow(model);
    hosting::follow_walls(model);
    crate::slab_hole::settle(model);
    crate::roof_hole::settle(model);
    let moved = matches!(edit, Edit::Transform { .. } | Edit::Copy { .. });
    crate::hole_fit::check(model, &lying, moved)?;
    tag_follow::follow(model, &places, edit)?;
    model.set_versions();
    crate::attached::set_versions(model);
    Ok(())
}

/// The ids of the objects that an edit draws.
fn new_ids(edit: &Edit) -> Vec<Id> {
    match edit {
        Edit::AddWall { id, .. }
        | Edit::AddDoor { id, .. }
        | Edit::AddDoorFromCurve { id, .. }
        | Edit::AddSlab { id, .. }
        | Edit::AddMember { id, .. }
        | Edit::AddStair { id, .. }
        | Edit::AddRailing { id, .. }
        | Edit::AddCurtainWall { id, .. }
        | Edit::AddSpace { id, .. }
        | Edit::AddTag { id, .. }
        | Edit::AddFurniture { id, .. }
        | Edit::Guide(GuideEdit::AddGuide { id, .. })
        | Edit::AddSection { id, .. } => vec![*id],
        Edit::Guide(GuideEdit::AddGuideGrid { ids, .. }) => ids.clone(),
        Edit::Hole(edit) => hole_edit::new_ids(edit),
        Edit::Roof(crate::roof_edit::RoofEdit::AddRoof { id, .. }) => vec![*id],
        Edit::Tool(tool) => tool.new_ids(),
        _ => Vec::new(),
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
            refuse_double,
            settings,
        } => {
            let mut wall = Wall::new(*id, *start, *end);
            wall.settings = settings.clone();
            wall.set_style(model.style(&settings.style)?);
            if *refuse_double && model.walls.values().any(|w| fill_the_same(w, &wall)) {
                return Err(Error::new("There is a wall on this line already."));
            }
            model.draw(wall);
        }
        Edit::ChangeWalls { ids, settings } => change_walls(model, ids, settings)?,
        Edit::SetWallValues { ids, values } => {
            for id in ids {
                crate::grasshopper::set_values(wall_mut(model, *id)?, values)?;
            }
        }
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

/// Whether two walls would be the same solid, before they join others. Then one could not be seen.
fn fill_the_same(a: &Wall, b: &Wall) -> bool {
    let sizes = |w: &Wall| Some([w.thickness().ok()?, w.height().ok()?, w.settings.elevation]);
    let (Some(of_a), Some(of_b)) = (sizes(a), sizes(b)) else {
        return false;
    };
    // Along the middle of the wall, as another alignment can put it in the same place.
    let middle = |w: &Wall, thickness: f64| {
        let aside = rules::middle_of_wall(&w.settings, thickness);
        [w.start, w.end].map(|p| offset(p, w.direction(), 0.0, aside))
    };
    let ([a1, a2], [b1, b2]) = (middle(a, of_a[0]), middle(b, of_b[0]));
    let near = |a: Point, b: Point| distance(a, b) < SAME_PLACE;
    let same = (near(a1, b1) && near(a2, b2)) || (near(a1, b2) && near(a2, b1));
    same && (0..3).all(|i| (of_a[i] - of_b[i]).abs() < SAME_PLACE)
}

/// Apply an edit that is about objects of any kind.
fn apply_to_any(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::Restore(saved) => saved.restore(model)?,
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
            // One that lies in a slab goes to the place and keeps to slabs; no wall takes it.
            if door.slab.is_some() || door.roof.is_some() {
                door.point = [to[0], to[1], door.point[2]];
                return Ok(());
            }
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
    for id in ids {
        let mut door = model
            .doors
            .get(id)
            .cloned()
            .ok_or_else(|| Error::new(NO_DOOR))?;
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
            door.set_style(styles::find(&model.window_styles, &door.settings.style)?);
        }
        hole_edit::settle(&mut door, model, Some(settings))?;
        model.doors.insert(*id, door);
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

/// What a window made from a closed curve is placed by: the curve gives its place, its direction and its size.
struct Curved {
    shape: hole::FromCurve,
    settings: DoorSettings,
    /// The roof whose slope the curve lies in.
    roof: Option<Id>,
}

fn curved(
    model: &Model,
    kind: DoorKind,
    corners: &[[f64; 3]],
    settings: &DoorSettings,
) -> Result<Curved> {
    // A curve in the slope of a roof is neither level nor upright, and gives what lies in that slope.
    let (shape, roof) = match crate::roof_hole::from_curve(model, kind, &settings.style, corners) {
        Some((shape, roof)) => (shape, Some(roof)),
        None => (hole::from_curve(corners)?, None),
    };
    if kind == DoorKind::Door && !hole::is_rectangle(&shape.shape) {
        // OPO makes a door only as a rectangle (library 151).
        return Err(Error::new(
            "Doors of this shape wait for OPO. Use a rectangle, or make an opening or a window.",
        ));
    }
    let (width, height) = hole::size_of(&shape.shape);
    let settings = DoorSettings {
        width: Some(width),
        height: Some(height),
        horizontal_alignment: Horizontal::Centre,
        vertical_alignment: Vertical::Bottom,
        profile: None,
        ..settings.clone()
    };
    Ok(Curved {
        shape,
        settings,
        roof,
    })
}

fn add_door(model: &mut Model, edit: &Edit) -> Result<()> {
    let (id, kind, at, direction, opens_towards, snap, seen, hidden, settings, corners) = match edit
    {
        Edit::AddDoor {
            id,
            kind,
            at,
            direction,
            opens_towards,
            snap,
            seen,
            hidden,
            settings,
        } => (
            id,
            kind,
            *at,
            *direction,
            opens_towards,
            snap,
            seen,
            hidden,
            settings,
            None,
        ),
        Edit::AddDoorFromCurve {
            id,
            kind,
            corners,
            opens_towards,
            snap,
            seen,
            hidden,
            settings,
        } => (
            id,
            kind,
            [0.0; 3],
            None,
            opens_towards,
            snap,
            seen,
            hidden,
            settings,
            Some(corners),
        ),
        _ => return Ok(()),
    };
    let curve = corners
        .map(|c| curved(model, *kind, c, settings))
        .transpose()?;
    let (at, direction, settings) = match &curve {
        Some(c) => (c.shape.at, Some(c.shape.direction), &c.settings),
        None => (at, direction, settings),
    };
    // A level curve gives one that stands free.
    let level = curve.as_ref().is_some_and(|c| !c.shape.upright);
    let snap = if level { Some(-1.0) } else { *snap };
    check_place(&at)?;
    // The settings are about the door as it will stand, so a wall must not turn them round:
    // until the door has a wall or a direction it points the way of the wall it lands in.
    let seen = seen.as_deref();
    let edges = hosting::edges_for(model, settings);
    let found = hosting::find_wall(&model.walls, at, edges, snap, None, seen, hidden);
    let along = match found.and_then(|f| model.walls.get(&f.wall)) {
        Some(wall) if curve.is_none() => Some(wall.direction()),
        _ => direction.and_then(unit),
    };
    let mut door = Door::new(*id, *kind, at, along.unwrap_or([1.0, 0.0]));
    door.settings = settings.clone();
    if door.is_window() {
        door.set_style(styles::find(&model.window_styles, &settings.style)?);
    }
    hole_edit::settle(&mut door, model, None)?;
    let none = std::collections::BTreeMap::new();
    let walls = if door.goes_into_walls() {
        &model.walls
    } else {
        &none
    };
    hosting::place(walls, &mut door, at, snap, seen, hidden);
    // With no ordinary wall in reach, a door that is placed on a curtain wall joins it.
    if door.host.is_none() && door.goes_into_walls() {
        curtain_host::join_or_free(&model.curtain_walls, &mut door);
    }
    if let Some(c) = &curve {
        window::stand_by_curve(model, &mut door, &c.shape);
    }
    crate::slab_hole::lay(model, &mut door);
    if let Some(roof) = curve.as_ref().and_then(|c| c.roof) {
        door.roof = Some(crate::door::RoofHost { roof });
    } else {
        crate::roof_hole::lay(model, &mut door);
    }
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

/// Take objects away, with the doors in them and their tags.
pub(crate) fn delete(model: &mut Model, ids: &[Id]) {
    let mut gone: BTreeSet<Id> = ids.iter().copied().collect();
    let in_deleted = |d: &&Door| {
        d.host.as_ref().is_some_and(|h| gone.contains(&h.wall))
            || d.curtain
                .as_ref()
                .is_some_and(|h| gone.contains(&h.curtain_wall))
            || d.slab.as_ref().is_some_and(|h| gone.contains(&h.slab))
            || d.roof.as_ref().is_some_and(|h| gone.contains(&h.roof))
            || d.roof.as_ref().is_some_and(|h| gone.contains(&h.roof))
    };
    let doors: Vec<Id> = model
        .doors
        .values()
        .filter(in_deleted)
        .map(|d| d.id)
        .collect();
    gone.extend(doors);
    let tags = model.tags.values().filter(|t| gone.contains(&t.element));
    let tags: Vec<Id> = tags.map(|t| t.id).collect();
    gone.extend(tags);
    for id in &gone {
        model.remove(id);
    }
}
