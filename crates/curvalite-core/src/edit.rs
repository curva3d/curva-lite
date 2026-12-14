//! The changes a user can make. Each edit changes the saved objects only; the shapes are
//! rebuilt afterwards.

use std::collections::BTreeSet;

use serde::de::DeserializeOwned;
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::area::Area;
use crate::hosting::DoorSide;
use crate::level_view::Band;
use crate::levels::LevelList;
use crate::member::{self, Member};
use crate::model::{
    Door, DoorKind, DoorSettings, End, Horizontal, Id, Model, Wall, WallSettings, check_place,
};
use crate::plan::{Point, add, dot, scale, sub, unit};
use crate::profile::{MemberKind, ProfileStyle};
use crate::section::{self, Section, SectionSettings};
use crate::slab::{self, Outline, Slab, SlabSettings};
use crate::styles::{self, SlabStyle, StyleList, Styled, WallStyle};
use crate::window::{self, WindowStyle};
use crate::{Error, Result, Transform, follow, hosting, transform};

/// One change to the model.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum Edit {
    /// Put back saved objects and take others away, exactly as given: undo and redo. For a
    /// paste or an import, `DrawLast` goes after it.
    Restore {
        /// Walls to add or replace.
        #[serde(default)]
        walls: Vec<Wall>,
        /// Doors to add or replace.
        #[serde(default)]
        doors: Vec<Door>,
        /// Section lines to add or replace.
        #[serde(default)]
        sections: Vec<Section>,
        /// Slabs to add or replace.
        #[serde(default)]
        slabs: Vec<Slab>,
        /// Columns and beams to add or replace.
        #[serde(default)]
        members: Vec<Member>,
        /// Objects to take away.
        #[serde(default)]
        removed: Vec<Id>,
        /// The wall styles of the file, or nothing to keep those of the model.
        #[serde(default)]
        styles: Option<StyleList>,
        /// The same for the slab styles.
        #[serde(default)]
        slab_styles: Option<StyleList<SlabStyle>>,
        /// The same for the column styles.
        #[serde(default)]
        column_styles: Option<StyleList<ProfileStyle>>,
        /// The same for the beam styles.
        #[serde(default)]
        beam_styles: Option<StyleList<ProfileStyle>>,
        /// The same for the window styles.
        #[serde(default)]
        window_styles: Option<StyleList<WindowStyle>>,
    },
    /// Make a new wall style.
    AddStyle {
        /// The style.
        style: WallStyle,
    },
    /// Give a wall style another name or other layers, and every wall that has it too.
    ChangeStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: WallStyle,
    },
    /// Delete a wall style that no wall has.
    DeleteStyle {
        /// Its name.
        name: String,
    },
    /// Draw a wall.
    AddWall {
        /// Id of the new wall.
        id: Id,
        /// Start of its line.
        start: Point,
        /// End of its line.
        end: Point,
        /// Settings.
        #[serde(default)]
        settings: WallSettings,
    },
    /// Place a door, an opening or a window: in the wall near the point, or standing free. In the
    /// other edits a door can be each of them too.
    AddDoor {
        /// Id of the new door.
        id: Id,
        /// What it is.
        #[serde(default)]
        kind: DoorKind,
        /// The point.
        at: [f64; 3],
        /// The direction of a door that stands free.
        #[serde(default)]
        direction: Option<Point>,
        /// A point on the side it opens to.
        #[serde(default)]
        opens_towards: Option<Point>,
        /// How near a wall's line the point must be, or nothing for automatic.
        #[serde(default)]
        snap: Option<f64>,
        /// The heights that the view shows, or nothing for all. A wall that it hides is not
        /// taken.
        #[serde(default)]
        seen: Option<Vec<Band>>,
        /// Walls that the view hides in another way than by their height.
        #[serde(default)]
        hidden: Vec<Id>,
        /// Settings.
        #[serde(default)]
        settings: DoorSettings,
    },
    /// Change some settings of walls; the settings that are not named stay.
    ChangeWalls {
        /// The walls.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Change some settings of doors; the settings that are not named stay.
    ChangeDoors {
        /// The doors.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a wall's end point: the wall stretches or turns.
    MoveWallEnd {
        /// The wall.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: Point,
    },
    /// Drag a wall's side arrow: the wall gets longer or shorter without turning.
    StretchWall {
        /// The wall.
        id: Id,
        /// Which end.
        end: End,
        /// The cursor point.
        to: Point,
    },
    /// Drag a wall's top arrow: the height changes.
    MoveWallTop {
        /// The wall.
        id: Id,
        /// The height of the cursor.
        z: f64,
    },
    /// Drag a wall's bottom arrow: the whole wall moves up or down.
    MoveWallBottom {
        /// The wall.
        id: Id,
        /// The height of the cursor.
        z: f64,
    },
    /// Drag a door: it slides along its wall, goes to another wall, or comes loose.
    MoveDoor {
        /// The door.
        id: Id,
        /// The cursor point.
        to: [f64; 3],
        /// Which part of its width is dragged, or nothing for the one at its insertion point.
        #[serde(default)]
        grip: Option<Horizontal>,
        /// How near a wall's line the point must be, or nothing for automatic.
        #[serde(default)]
        snap: Option<f64>,
        /// The heights that the view shows, or nothing for all. A wall that it hides is not
        /// taken.
        #[serde(default)]
        seen: Option<Vec<Band>>,
        /// Walls that the view hides in another way than by their height.
        #[serde(default)]
        hidden: Vec<Id>,
    },
    /// Drag one side of a door's hole. The opposite side stays.
    MoveDoorSide {
        /// The door.
        id: Id,
        /// Which side.
        side: DoorSide,
        /// The cursor point.
        to: [f64; 3],
    },
    /// Turn a door that stands free towards a point.
    TurnDoor {
        /// The door.
        id: Id,
        /// The point.
        towards: Point,
    },
    /// Make a door open to the side of a point.
    OpenDoor {
        /// The door.
        id: Id,
        /// The point.
        towards: Point,
    },
    /// Make a new window style.
    AddWindowStyle {
        /// The style.
        style: WindowStyle,
    },
    /// Give a window style another name or other values, and every window that has it too.
    ChangeWindowStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: WindowStyle,
    },
    /// Delete a window style that no window has.
    DeleteWindowStyle {
        /// Its name.
        name: String,
    },
    /// Make a new slab style.
    AddSlabStyle {
        /// The style.
        style: SlabStyle,
    },
    /// Give a slab style another name or other layers, and every slab that has it too.
    ChangeSlabStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: SlabStyle,
    },
    /// Delete a slab style that no slab has.
    DeleteSlabStyle {
        /// Its name.
        name: String,
    },
    /// Draw a slab.
    AddSlab {
        /// Id of the new slab.
        id: Id,
        /// Its boundary.
        outline: Outline,
        /// Settings.
        #[serde(default)]
        settings: SlabSettings,
    },
    /// Change some settings of slabs; the settings that are not named stay.
    ChangeSlabs {
        /// The slabs.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a corner of a slab.
    MoveSlabCorner {
        /// The slab.
        id: Id,
        /// 0 for the boundary, and from 1 for its holes.
        ring: usize,
        /// Which corner of it, from 0.
        corner: usize,
        /// Where to.
        to: Point,
    },
    /// Make a slab larger by these areas.
    AddToSlab {
        /// The slab.
        id: Id,
        /// The areas.
        areas: Vec<Area>,
    },
    /// Take these areas away from a slab.
    SubtractFromSlab {
        /// The slab.
        id: Id,
        /// The areas.
        areas: Vec<Area>,
    },
    /// Make a new column or beam style.
    AddProfileStyle {
        /// The style. It says what it is for.
        style: ProfileStyle,
    },
    /// Give a column or beam style another name or other sizes, and everything that has it too.
    ChangeProfileStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: ProfileStyle,
    },
    /// Delete a column or beam style that nothing has.
    DeleteProfileStyle {
        /// What it is for.
        of: MemberKind,
        /// Its name.
        name: String,
    },
    /// Draw a column or a beam.
    AddMember {
        /// Id of the new object.
        id: Id,
        /// What it is.
        kind: MemberKind,
        /// The point of a column, or where the line of a beam starts.
        start: [f64; 3],
        /// Where the line of a beam ends.
        #[serde(default)]
        end: Option<[f64; 3]>,
        /// The settings that are not the starting ones. The elevation is measured from the points.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of columns and beams; the settings that are not named stay.
    ChangeMembers {
        /// The columns and beams.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag an end of a beam, or a column by its point.
    MoveMemberEnd {
        /// The column or beam.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: [f64; 3],
    },
    /// Drag the arrow at an end of a beam or at the top of a column: it only gets longer or shorter.
    StretchMember {
        /// The column or beam.
        id: Id,
        /// Which end. The top of a column is its end.
        end: End,
        /// The cursor point.
        to: [f64; 3],
    },
    /// Draw a section line.
    AddSection {
        /// Id of the new section line.
        id: Id,
        /// Start of the line.
        start: Point,
        /// End of the line.
        end: Point,
        /// A point on the side to look to, as far from the line as you see. Without it, it looks
        /// to the left as far as the settings say.
        #[serde(default)]
        towards: Option<Point>,
        /// Settings. Without a reference it gets the next free one.
        #[serde(default)]
        settings: SectionSettings,
    },
    /// Change some settings of section lines; the settings that are not named stay.
    ChangeSections {
        /// The section lines.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag an end of a section line.
    MoveSectionEnd {
        /// The section line.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: Point,
    },
    /// Drag the depth of a section line. On the other side of the line, it looks to that side.
    MoveSectionDepth {
        /// The section line.
        id: Id,
        /// The cursor point.
        to: Point,
    },
    /// Turn the viewing direction of section lines around.
    ReverseSections {
        /// The section lines.
        ids: Vec<Id>,
    },
    /// Give restored section lines that are copies a reference of their own: the next free one.
    RenumberSections {
        /// The copies, in their order. Other objects are passed over.
        ids: Vec<Id>,
    },
    /// Move, rotate, mirror or scale objects.
    Transform {
        /// The objects.
        ids: Vec<Id>,
        /// How.
        by: Transform,
    },
    /// The file got another unit and kept its numbers, so everything about these objects is this
    /// many times larger: also what comes from their style.
    ChangeUnit {
        /// The objects.
        ids: Vec<Id>,
        /// The factor.
        factor: f64,
    },
    /// The levels of the file changed: the walls, doors and openings on them go along.
    FollowLevels {
        /// The levels as they were.
        before: LevelList,
        /// The levels now.
        after: LevelList,
    },
    /// Copy objects and transform the copies.
    Copy {
        /// Pairs of the id of an object and the id of its copy.
        ids: Vec<(Id, Id)>,
        /// How.
        by: Transform,
    },
    /// Make restored walls later than all others: they are copies, or came from another file
    /// with a drawing order of its own. Among themselves they keep their order.
    DrawLast {
        /// Pairs of the id of an original and the id of its copy. Doors are passed over.
        ids: Vec<(Id, Id)>,
    },
    /// Delete objects. The doors of a deleted wall go with it.
    Delete {
        /// The objects.
        ids: Vec<Id>,
    },
}

const NO_WALL: &str = "The wall is not in the model.";
const NO_DOOR: &str = "The door is not in the model.";

fn wall_mut(model: &mut Model, id: Id) -> Result<&mut Wall> {
    model.walls.get_mut(&id).ok_or_else(|| Error::new(NO_WALL))
}

fn door_mut(model: &mut Model, id: Id) -> Result<&mut Door> {
    model.doors.get_mut(&id).ok_or_else(|| Error::new(NO_DOOR))
}

/// Settings with some values replaced.
pub(crate) fn changed<T: Serialize + DeserializeOwned>(
    old: &T,
    new: &Map<String, Json>,
) -> Result<T> {
    let unusable = |e: serde_json::Error| Error(format!("A setting has an unusable value: {e}."));
    let mut all = serde_json::to_value(old).map_err(unusable)?;
    for (name, value) in new {
        match all.get_mut(name) {
            Some(slot) => *slot = value.clone(),
            None => return Err(Error(format!("There is no setting named “{name}”."))),
        }
    }
    serde_json::from_value(all).map_err(unusable)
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
        removed,
        styles,
        slab_styles,
        column_styles,
        beam_styles,
        window_styles,
    } = edit
    else {
        return Ok(());
    };
    for id in removed {
        model.walls.remove(id);
        model.doors.remove(id);
        model.slabs.remove(id);
        model.members.remove(id);
        model.sections.remove(id);
    }
    let sections = sections.iter().map(|s| (s.id, s.clone()));
    model.sections.extend(sections);
    model.slabs.extend(slabs.iter().map(|s| (s.id, s.clone())));
    let members = members.iter().map(|m| (m.id, m.clone()));
    model.members.extend(members);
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
    model.sections.retain(|id, _| !ids.contains(id));
    model
        .doors
        .retain(|id, d| !ids.contains(id) && !in_deleted(d));
}
