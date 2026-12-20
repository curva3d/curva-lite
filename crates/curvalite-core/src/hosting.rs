//! Doors and the walls they are in: finding the wall for a point, and where the door goes. All
//! of it is the same for an opening, which is a door without a frame and a leaf.

use std::collections::BTreeMap;

use crate::level_view::Band;
use crate::model::{Door, DoorSettings, End, Horizontal, Host, Id, Model, Side, Vertical, Wall};
use crate::plan::{Point, cross, dot, flat, left_of, nearest_on_segment, offset, sub, unit};
use crate::{Error, Result, rules};

/// A wall that a door snaps into.
#[derive(Debug, Clone, Copy, PartialEq, serde::Serialize)]
pub struct Snap {
    /// The wall.
    pub wall: Id,
    /// Distance of the insertion point from the start of the wall's line.
    pub at: f64,
    /// Distance of the cursor point from the wall's line.
    pub distance: f64,
}

/// A side of a door's hole in its wall.
#[derive(Debug, Clone, Copy, PartialEq, Eq, serde::Serialize, serde::Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum DoorSide {
    /// The side towards the start of the wall.
    Start,
    /// The side towards the end of the wall.
    End,
    /// The top.
    Top,
    /// The bottom.
    Bottom,
}

/// Where the edges of something this wide are, along the wall from its insertion point.
fn edges(alignment: Horizontal, width: f64) -> (f64, f64) {
    match alignment {
        Horizontal::Left => (0.0, width),
        Horizontal::Centre => (-width / 2.0, width / 2.0),
        Horizontal::Right => (-width, 0.0),
    }
}

/// The same for a door as it is now.
pub fn edges_of(door: &Door) -> (f64, f64) {
    edges(door.settings.horizontal_alignment, door.size().0)
}

/// The same for one that still has to be placed.
pub(crate) fn edges_for(model: &Model, settings: &DoorSettings) -> (f64, f64) {
    edges(settings.horizontal_alignment, model.size_for(settings).0)
}

/// Whether part of a door at `at` is within the length of a wall.
fn is_along(wall: &Wall, (left, right): (f64, f64), at: f64) -> bool {
    at + right > 1e-6 && at + left < wall.length() - 1e-6
}

/// Where a point is along a wall's line, if a door there belongs in the wall: the point is
/// near the line, and the door is not completely past an end.
fn snap_to(
    wall: &Wall,
    point: [f64; 3],
    door: (f64, f64),
    snap: Option<f64>,
) -> Result<Option<Snap>> {
    let most = snap.unwrap_or(rules::snap_distance(wall.thickness()?));
    let from = sub(flat(point), wall.start);
    let at = dot(from, wall.direction());
    let distance = cross(wall.direction(), from).abs();
    let fits = distance <= most && is_along(wall, door, at);
    Ok(fits.then_some(Snap {
        wall: wall.id,
        at,
        distance,
    }))
}

/// The wall a door at this point belongs in. A door stays in its `current` wall for as long as
/// it can. Otherwise it is the nearest wall, and of walls above each other the one whose
/// height is nearest to the point.
/// `door` says where its edges are, along the wall from the point.
/// Walls without any height in `seen`, and those in `hidden`, are left out: the user cannot see them.
pub fn find_wall(
    walls: &BTreeMap<Id, Wall>,
    point: [f64; 3],
    door: (f64, f64),
    snap: Option<f64>,
    current: Option<Id>,
    seen: Option<&[Band]>,
    hidden: &[Id],
) -> Option<Snap> {
    let try_wall = |w: &Wall| snap_to(w, point, door, snap).ok().flatten();
    if let Some(found) = current.and_then(|id| walls.get(&id)).and_then(try_wall) {
        return Some(found);
    }
    let mut best: Option<(Snap, f64, f64)> = None;
    for wall in walls.values() {
        if hidden.contains(&wall.id) {
            continue;
        }
        let (Some(found), Ok(height)) = (try_wall(wall), wall.height()) else {
            continue;
        };
        let bottom = wall.settings.elevation;
        if seen.is_some_and(|bands| !bands.iter().any(|b| b.shows(bottom, bottom + height))) {
            continue;
        }
        let away = nearest_on_segment(flat(point), wall.start, wall.end).1;
        let above = (bottom - point[2]).max(point[2] - bottom - height).max(0.0);
        let better = best.is_none_or(|(_, a, h)| away < a - 1e-6 || (away < a + 1e-6 && above < h));
        if better {
            best = Some((found, away, above));
        }
    }
    best.map(|(s, _, _)| s)
}
/// Turn the door's settings half a turn, so that it looks the same when its direction is
/// reversed.
fn turn_half(s: &mut DoorSettings) {
    rules::mirror_door(s);
    s.hinge = other_end(s.hinge);
    s.horizontal_alignment = match s.horizontal_alignment {
        Horizontal::Left => Horizontal::Right,
        Horizontal::Centre => Horizontal::Centre,
        Horizontal::Right => Horizontal::Left,
    };
}

fn other_end(e: End) -> End {
    match e {
        End::Start => End::End,
        End::End => End::Start,
    }
}

/// Put a door at a point: into the wall there, or standing free when no wall is near. It keeps
/// opening to the same side of the room.
pub fn place(
    walls: &BTreeMap<Id, Wall>,
    door: &mut Door,
    point: [f64; 3],
    snap: Option<f64>,
    seen: Option<&[Band]>,
    hidden: &[Id],
) {
    let current = door.host.as_ref().map(|h| h.wall);
    let edges = edges_of(door);
    let Some(found) = find_wall(walls, point, edges, snap, current, seen, hidden) else {
        door.host = None;
        door.point = point;
        return;
    };
    let wall = &walls[&found.wall];
    if dot(door.direction, wall.direction()) < -1e-9 {
        turn_half(&mut door.settings);
    }
    door.host = Some(Host {
        wall: found.wall,
        at: found.at,
    });
    follow_wall(wall, door);
}

/// Place a door by another part of its width than the one at its insertion point.
pub fn place_by(door: &mut Door, grip: Horizontal, place: impl FnOnce(&mut Door)) {
    let (hinge, mut own) = (door.settings.hinge, door.settings.clone());
    door.settings.horizontal_alignment = grip;
    place(door);
    // In a wall that runs the other way, what was left is right.
    if door.settings.hinge != hinge {
        turn_half(&mut own);
    }
    let middle = middle_along(door);
    door.settings.horizontal_alignment = own.horizontal_alignment;
    let by = middle - middle_along(door);
    let point = offset(door.place(), door.direction, by, 0.0);
    (door.point[0], door.point[1]) = (point[0], point[1]);
    if let Some(host) = &mut door.host {
        host.at += by;
    }
}

/// Give a door in a wall its point and direction from that wall.
pub fn follow_wall(wall: &Wall, door: &mut Door) {
    let (Some(host), Ok(thickness)) = (&door.host, wall.thickness()) else {
        return;
    };
    let middle = rules::middle_of_wall(&wall.settings, thickness);
    let p = offset(wall.start, wall.direction(), host.at, middle);
    door.point = [p[0], p[1], wall.settings.elevation];
    door.direction = wall.direction();
}

/// Make every door in a wall follow it. A door whose wall is missing stays where it was.
pub fn follow_walls(model: &mut Model) {
    for door in model.doors.values_mut() {
        if let Some(wall) = door.host.as_ref().and_then(|h| model.walls.get(&h.wall)) {
            follow_wall(wall, door);
        }
    }
}

/// Make a door open towards a point.
pub fn open_towards(door: &mut Door, point: Point) {
    let side = cross(door.direction, sub(point, door.place()));
    if side.abs() > 1e-9 {
        door.settings.opens_to = if side > 0.0 { Side::Left } else { Side::Right };
    }
}

/// Turn a door that stands free towards a point.
pub fn turn_towards(door: &mut Door, point: Point) -> Result<()> {
    if door.host.is_some() {
        return Err(Error::new(
            "A door in a wall turns with its wall. Drag it clear of the wall first.",
        ));
    }
    if let Some(d) = unit(sub(point, door.place())) {
        door.direction = d;
    }
    Ok(())
}

/// Move one side of a door's hole to a point. The opposite side stays where it is, and so does
/// the part of the door that is at its insertion point.
pub fn move_side(door: &mut Door, side: DoorSide, to: [f64; 3]) -> Result<()> {
    let s = &door.settings;
    let (mut left, mut right) = edges_of(door);
    let (width, height) = door.size();
    let mut bottom = middle_of_opening(door).1;
    let mut top = bottom + height;
    let along = dot(sub(flat(to), door.place()), door.direction);
    let up = to[2] - door.point[2];
    match side {
        DoorSide::Start => left = along,
        DoorSide::End => right = along,
        DoorSide::Top => top = up,
        DoorSide::Bottom => bottom = up,
    }
    if right - left <= 1e-9 || top - bottom <= 1e-9 {
        return Err(Error(format!(
            "A side of the {} cannot go past the opposite side.",
            door.kind.name()
        )));
    }
    let moved = match s.horizontal_alignment {
        Horizontal::Left => left,
        Horizontal::Centre => (left + right) / 2.0,
        Horizontal::Right => right,
    };
    let elevation = match s.vertical_alignment {
        Vertical::Bottom => bottom,
        Vertical::Top => top,
    };
    let size = match side {
        DoorSide::Start | DoorSide::End => (right - left, height),
        DoorSide::Top | DoorSide::Bottom => (width, top - bottom),
    };
    door.set_size(size);
    door.settings.profile = None;
    door.settings.elevation = elevation;
    if let DoorSide::Start | DoorSide::End = side {
        let place = offset(door.place(), door.direction, moved, 0.0);
        (door.point[0], door.point[1]) = (place[0], place[1]);
        if let Some(host) = &mut door.host {
            host.at += moved;
        }
    }
    Ok(())
}

/// How far the middle of a door is along the wall from its insertion point.
pub fn middle_along(door: &Door) -> f64 {
    let (left, right) = edges_of(door);
    (left + right) / 2.0
}

/// The middle of the door's opening at its bottom, as distances from its point: along its
/// direction and up.
pub fn middle_of_opening(door: &Door) -> (f64, f64) {
    let s = &door.settings;
    let up = match s.vertical_alignment {
        Vertical::Bottom => s.elevation,
        Vertical::Top => s.elevation - door.size().1,
    };
    (middle_along(door), up)
}

/// The left, the centre and the right of the base of a door. Dragging one takes the door by it.
pub fn base_points(door: &Door) -> [[f64; 3]; 3] {
    let (middle, up) = middle_of_opening(door);
    let half = door.size().0 / 2.0;
    [-half, 0.0, half].map(|by| {
        let p = offset(door.place(), door.direction, middle + by, 0.0);
        [p[0], p[1], door.point[2] + up]
    })
}

/// The control point that shows the side a door opens to.
pub fn opening_side_point(door: &Door) -> [f64; 3] {
    let out = match door.settings.opens_to {
        Side::Left => door.size().0,
        Side::Right => -door.size().0,
    };
    let [_, p, _] = base_points(door);
    let left = left_of(door.direction);
    [p[0] + left[0] * out, p[1] + left[1] * out, p[2]]
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::model::DoorKind;

    fn walls(list: &[(u128, Point, Point)]) -> BTreeMap<Id, Wall> {
        list.iter()
            .map(|(n, a, b)| (Id::from_u128(*n), Wall::new(Id::from_u128(*n), *a, *b)))
            .collect()
    }

    fn door() -> Door {
        Door::new(Id::from_u128(9), DoorKind::Door, [0.0; 3], [1.0, 0.0])
    }

    fn find(w: &BTreeMap<Id, Wall>, p: [f64; 3], current: Option<u128>) -> Option<Snap> {
        let current = current.map(Id::from_u128);
        find_wall(w, p, edges_of(&door()), None, current, None, &[])
    }

    #[test]
    fn a_door_snaps_within_one_wall_thickness() {
        let w = walls(&[(1, [0.0, 0.0], [4.0, 0.0])]);
        assert_eq!(find(&w, [2.0, 0.3, 0.0], None).unwrap().at, 2.0);
        assert!(find(&w, [2.0, 0.31, 0.0], None).is_none());
    }

    #[test]
    fn a_door_snaps_to_the_nearest_wall_but_stays_in_its_own() {
        let w = walls(&[(1, [0.0, 0.0], [4.0, 0.0]), (2, [0.0, 0.5], [4.0, 0.5])]);
        assert_eq!(
            find(&w, [2.0, 0.28, 0.0], None).unwrap().wall,
            Id::from_u128(2)
        );
        assert_eq!(
            find(&w, [2.0, 0.28, 0.0], Some(1)).unwrap().wall,
            Id::from_u128(1)
        );
        assert_eq!(
            find(&w, [2.0, 0.4, 0.0], Some(1)).unwrap().wall,
            Id::from_u128(2)
        );
    }

    #[test]
    fn a_door_partly_past_the_end_stays_in_the_wall() {
        let w = walls(&[(1, [0.0, 0.0], [4.0, 0.0])]);
        assert_eq!(find(&w, [4.3, 0.0, 0.0], None).unwrap().at, 4.3);
        assert!(find(&w, [4.46, 0.0, 0.0], Some(1)).is_none());
        assert!(find(&w, [-0.46, 0.0, 0.0], Some(1)).is_none());
    }

    #[test]
    fn of_walls_above_each_other_the_height_decides() {
        let mut w = walls(&[(1, [0.0, 0.0], [4.0, 0.0]), (2, [0.0, 0.0], [4.0, 0.0])]);
        w.get_mut(&Id::from_u128(2)).unwrap().settings.elevation = 3.0;
        let at = |z| find(&w, [1.0, 0.0, z], None).unwrap().wall;
        assert_eq!(at(0.0), Id::from_u128(1));
        assert_eq!(at(3.5), Id::from_u128(2));
    }

    #[test]
    fn a_wall_that_the_view_hides_is_not_found() {
        let mut w = walls(&[(1, [0.0, 0.0], [4.0, 0.0]), (2, [0.0, 0.0], [4.0, 0.0])]);
        w.get_mut(&Id::from_u128(2)).unwrap().settings.elevation = 2.7;
        let seen = |z, low, high| {
            let bands = [Band { low, high }];
            let door = edges_of(&door());
            find_wall(&w, [1.0, 0.0, z], door, None, None, Some(&bands), &[]).map(|f| f.wall)
        };
        assert_eq!(seen(3.5, None, Some(2.7)), Some(Id::from_u128(1)));
        assert_eq!(seen(0.0, Some(2.7), None), Some(Id::from_u128(2)));
        assert_eq!(
            seen(3.5, None, Some(2.8)),
            Some(Id::from_u128(2)),
            "in part"
        );
        assert_eq!(seen(0.0, Some(6.0), None), None);
    }

    #[test]
    fn a_wall_that_is_hidden_in_another_way_is_not_found() {
        let w = walls(&[(1, [0.0, 0.0], [4.0, 0.0]), (2, [0.0, 0.1], [4.0, 0.1])]);
        let (one, two) = (Id::from_u128(1), Id::from_u128(2));
        let find = |hidden: &[Id], current| {
            let door = edges_of(&door());
            find_wall(&w, [1.0, 0.0, 0.0], door, None, current, None, hidden).map(|f| f.wall)
        };
        assert_eq!(find(&[], None), Some(one));
        assert_eq!(find(&[one], None), Some(two));
        assert_eq!(find(&[one, two], None), None);
        assert_eq!(
            find(&[one], Some(one)),
            Some(one),
            "a door stays in its wall"
        );
    }

    #[test]
    fn a_door_keeps_opening_to_the_same_side_of_the_room() {
        let w = walls(&[(1, [4.0, 0.0], [0.0, 0.0])]);
        let mut d = door();
        place(&w, &mut d, [2.0, 0.1, 0.0], None, None, &[]);
        // The wall runs the other way, so up in plan is now on its right.
        assert_eq!(d.settings.opens_to, Side::Right);
        assert_eq!(d.settings.hinge, End::End);
        assert!(opening_side_point(&d)[1] > 0.0);
    }

    #[test]
    fn the_opening_side_follows_the_point() {
        let mut d = door();
        open_towards(&mut d, [0.0, -1.0]);
        assert_eq!(d.settings.opens_to, Side::Right);
        open_towards(&mut d, [0.0, 1.0]);
        assert_eq!(d.settings.opens_to, Side::Left);
        turn_towards(&mut d, [0.0, 5.0]).unwrap();
        assert_eq!(d.direction, [0.0, 1.0]);
    }
}
