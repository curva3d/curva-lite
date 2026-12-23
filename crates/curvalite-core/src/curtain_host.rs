//! Doors and windows in a curtain wall: where they sit along it, when its path changes, and
//! whether a door dragged to a place joins a curtain wall there or is set free.

use std::collections::BTreeMap;

use crate::curtain_wall::CurtainWall;
use crate::door::CurtainHost;
use crate::hosting::edges_of;
use crate::model::{Door, Id, Model};
use crate::plan::{Point, cross, dot, offset, sub};

/// How far from a curtain wall's line a door can be and still join it.
const REACH: f64 = 0.3;

/// Whether part of something with these edges, at `at` along a line of `length`, is on the line.
fn is_along(length: f64, (left, right): (f64, f64), at: f64) -> bool {
    at + right > 1e-6 && at + left < length - 1e-6
}

/// Put a door on a curtain wall's line at `at`, at the wall's height and facing along it.
fn place_on(start: Point, direction: Point, z: f64, door: &mut Door, at: f64) {
    let p = offset(start, direction, at, 0.0);
    door.point = [p[0], p[1], z];
    door.direction = direction;
}

/// The curtain wall whose line is nearest to `place` and reaches the door's edges, if any.
pub(crate) fn find(
    walls: &BTreeMap<Id, CurtainWall>,
    place: Point,
    edges: (f64, f64),
) -> Option<CurtainHost> {
    let mut best: Option<(f64, CurtainHost)> = None;
    for wall in walls.values() {
        let length = wall.length();
        if length <= 1e-9 {
            continue;
        }
        let direction = wall.direction();
        let v = sub(place, wall.start);
        let at = dot(v, direction);
        let across = cross(direction, v).abs();
        if across > REACH || !is_along(length, edges, at) {
            continue;
        }
        if best.as_ref().is_none_or(|(d, _)| across < *d) {
            best = Some((
                across,
                CurtainHost {
                    curtain_wall: wall.id,
                    at,
                },
            ));
        }
    }
    best.map(|(_, host)| host)
}

/// A door that was dragged to where it is now: it joins the curtain wall it lands on, or is set
/// free of curtain walls. Its wall-host is for the caller to clear.
pub(crate) fn join_or_free(walls: &BTreeMap<Id, CurtainWall>, door: &mut Door) {
    let edges = edges_of(door);
    match find(walls, door.place(), edges) {
        Some(host) => {
            if let Some(wall) = walls.get(&host.curtain_wall) {
                place_on(
                    wall.start,
                    wall.direction(),
                    wall.settings.elevation,
                    door,
                    host.at,
                );
            }
            door.curtain = Some(host);
        }
        None => door.curtain = None,
    }
}

/// After a curtain wall's path has changed, re-measure the doors in it along the new line. A door
/// the wall no longer reaches is let go of, as a door is let go of by a wall it has left.
pub(crate) fn follow_path(model: &mut Model, wall_id: Id) {
    let Some(wall) = model.curtain_walls.get(&wall_id) else {
        return;
    };
    let (start, direction, length, z) = (
        wall.start,
        wall.direction(),
        wall.length(),
        wall.settings.elevation,
    );
    for door in model.doors.values_mut() {
        if door
            .curtain
            .as_ref()
            .is_none_or(|h| h.curtain_wall != wall_id)
        {
            continue;
        }
        let at = dot(sub(door.place(), start), direction);
        if !is_along(length, edges_of(door), at) {
            door.curtain = None;
            continue;
        }
        door.curtain = Some(CurtainHost {
            curtain_wall: wall_id,
            at,
        });
        place_on(start, direction, z, door, at);
    }
}

/// Whether a door or window at this point lies in a curtain wall, as it would when placed there.
pub(crate) fn lies_in(
    walls: &BTreeMap<Id, CurtainWall>,
    point: [f64; 3],
    edges: (f64, f64),
) -> bool {
    find(walls, [point[0], point[1]], edges).is_some()
}
