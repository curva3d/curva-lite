//! A door, window or opening that lies in a slab and cuts it: where it is found, the area it takes from the slab, and how it follows the slab.
//!
//! The slab itself is not changed: its record keeps its own holes. The openings in it are taken off when it is built, so
//! that deleting or moving an opening gives the slab back as it was.

use std::sync::Arc;

use crate::area::{self, Area};
use crate::door::{Horizontal, Vertical};
use crate::extend::slab_faces;
use crate::model::{Door, Id, Model, SlabHost};
use crate::opo::DoorShape;
use crate::plan::{Point, add, left_of, scale as times, sub};
use crate::preview::Line;
use crate::slab::Slab;

/// How far from the faces of a slab a curve may be to lie in it: a millimetre.
const NEAR: f64 = 1e-3;

/// Whether a point in plan is on a piece of the slab, and not in one of its own holes.
fn covers(slab: &Slab, p: Point) -> bool {
    slab.pieces().any(|piece| {
        area::contains(&piece.boundary, p) && !piece.holes.iter().any(|h| area::contains(h, p))
    })
}

/// The heights of the faces of a slab at a point of the plan.
pub(crate) fn faces_at(slab: &Slab, p: Point) -> (f64, f64) {
    let (low, high) = slab_faces(slab);
    let Some(slope) = slab.settings.slope else {
        return (low, high);
    };
    let corners = slab.pieces().flat_map(|a| a.boundary.iter().copied());
    let rise = slope.rise(p) - slope.lowest(corners);
    // The thickness is square to the slope, so each face is further from the reference face from top to bottom.
    let at = slab.settings.elevation;
    let deeper = |z: f64| at + rise + (z - at) * slope.stretch();
    (deeper(low), deeper(high))
}

/// The slab that has a point of the plan on it, and whose faces are at this height. The first one by id when two do.
fn find(model: &Model, p: Point, z: f64) -> Option<&Slab> {
    model.slabs.values().find(|s| {
        let (low, high) = faces_at(s, p);
        z >= low - NEAR * s.scale && z <= high + NEAR * s.scale && covers(s, p)
    })
}

/// The middle of the hole in plan.
fn centre(door: &Door) -> Point {
    let (_, height) = door.size();
    add(door.place(), times(left_of(door.direction), height / 2.0))
}

/// The corners of the hole in the plan of the model.
pub(crate) fn ring(door: &Door) -> Vec<Point> {
    let (width, height) = door.size();
    let shape = door.outline().unwrap_or_else(|| {
        vec![
            [-width / 2.0, 0.0],
            [width / 2.0, 0.0],
            [width / 2.0, height],
            [-width / 2.0, height],
        ]
    });
    let (along, left) = (door.direction, left_of(door.direction));
    shape
        .iter()
        .map(|p| add(door.place(), add(times(along, p[0]), times(left, p[1]))))
        .collect()
}

/// The areas that the openings in a slab take from it.
pub(crate) fn holes_in(model: &Model, slab: Id) -> Vec<Area> {
    let hosted = |d: &&Door| d.slab.as_ref().is_some_and(|h| h.slab == slab);
    model
        .doors
        .values()
        .filter(hosted)
        .map(|d| Area {
            boundary: ring(d),
            holes: Vec::new(),
        })
        .collect()
}

/// The pieces of a slab with the openings in it taken off. Without any, or when they would leave nothing, its own pieces.
pub(crate) fn pieces_of(model: &Model, slab: &Slab) -> Vec<Area> {
    let own: Vec<Area> = slab.pieces().cloned().collect();
    let holes = holes_in(model, slab.id);
    if holes.is_empty() {
        return own;
    }
    let left = area::minus(&own, &holes, slab.scale).pieces;
    if left.is_empty() { own } else { left }
}

/// Put something that was just made into the slab it is on, when its style goes into slabs and no wall has it.
/// Its point is the middle of its hole until then, as a curve or a click gives it.
pub(crate) fn lay(model: &Model, door: &mut Door) {
    if door.host.is_some() || !door.goes_into_slabs() {
        return;
    }
    let Some(slab) = find(model, door.place(), door.point[2]) else {
        return;
    };
    crate::roof_hole::centred(door);
    let (_, height) = door.size();
    let base = sub(door.place(), times(left_of(door.direction), height / 2.0));
    door.point = [base[0], base[1], faces_at(slab, door.place()).1];
    lie(door);
    door.slab = Some(SlabHost { slab: slab.id });
}

/// What lies flat has no sill and no alignment: its point is the middle of the lower edge of its hole, on the slab.
fn lie(door: &mut Door) {
    door.settings.elevation = 0.0;
    door.settings.vertical_alignment = Vertical::Bottom;
    door.settings.horizontal_alignment = Horizontal::Centre;
}

/// Keep what lies in slabs right after an edit: one follows its slab up or down, one that was moved onto another slab
/// is in that one, and one that is on none, or whose slab is gone, stands free where it is.
pub(crate) fn settle(model: &mut Model) {
    let hosted: Vec<Id> = model
        .doors
        .values()
        .filter(|d| d.slab.is_some())
        .map(|d| d.id)
        .collect();
    for id in hosted {
        let door = &model.doors[&id];
        let at = centre(door);
        let own = door
            .slab
            .as_ref()
            .and_then(|h| model.slabs.get(&h.slab))
            .filter(|s| covers(s, at));
        let found = own.or_else(|| find(model, at, door.point[2]));
        let now = found.map(|s| (s.id, faces_at(s, at).1));
        let door = model.doors.get_mut(&id).expect("it was listed");
        match now {
            Some((slab, top)) => {
                door.slab = Some(SlabHost { slab });
                door.point[2] = top;
                lie(door);
            }
            None => door.slab = None,
        }
    }
}

/// The shape of an opening in a slab for the solids and lines that are drawn: only its edge, flat, in its own frame.
pub(crate) fn built(door: &Door) -> Arc<DoorShape> {
    let size = door.scale;
    let (along, left) = (door.direction, left_of(door.direction));
    let local = |p: Point| {
        let d = sub(p, door.place());
        [
            (d[0] * along[0] + d[1] * along[1]) / size,
            (d[0] * left[0] + d[1] * left[1]) / size,
            0.0,
        ]
    };
    let mut line: Line = ring(door).into_iter().map(local).collect();
    if let Some(first) = line.first().copied() {
        line.push(first);
    }
    Arc::new(DoorShape {
        outline: vec![line],
        ..DoorShape::default()
    })
}
