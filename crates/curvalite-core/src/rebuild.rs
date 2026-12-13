//! Rebuilding shapes after an edit. Every shape remembers what it was made from, so only the
//! walls and doors whose own input changed are made again.
//!
//! A shape is made in its object's own frame: the start of the wall or the point of the door
//! is the origin, x runs along it, y to its left and z up. Moving a whole plan therefore
//! changes frames and no shapes.

use std::collections::BTreeMap;
use std::sync::Arc;

use opo_engine::Body;
use rayon::prelude::*;
use serde::Serialize;

use crate::cleanup::{CleanLine, WallLine, clean, neighbours};
use crate::hosting::middle_of_opening;
use crate::model::{Door, End, Id, Model, Side, Wall};
use crate::opo::{DoorShape, DoorValues, Engine, WallPlan};
use crate::plan::{Point, dot, flat, left_of, offset, scale, sub};
use crate::{Result, rules};

/// Where an object stands.
#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
pub struct Frame {
    /// Its origin.
    pub origin: [f64; 3],
    /// The direction of its x axis. Its z axis is up.
    pub x_axis: Point,
}

impl Frame {
    /// A point in plan, seen from this frame.
    fn see(&self, p: Point) -> Point {
        let d = sub(p, flat(self.origin));
        [dot(d, self.x_axis), dot(d, left_of(self.x_axis))].map(round)
    }
}

/// Round to a millionth of a millimetre, so that moving everything together gives the same
/// numbers again.
fn round(v: f64) -> f64 {
    // Adding zero turns -0 into 0.
    (v * 1e9).round() / 1e9 + 0.0
}

/// An opening in a wall.
#[derive(Debug, Clone, Copy, PartialEq)]
struct Opening {
    values: DoorValues,
    /// The middle of its bottom, in the wall's frame.
    at: [f64; 3],
}

/// Everything a wall's shape depends on.
#[derive(Debug, Clone, PartialEq)]
struct WallInput {
    /// The walls that touch it, itself included.
    walls: Vec<WallPlan>,
    /// Which of them it is.
    which: usize,
    openings: Vec<Opening>,
}

/// A wall with its shape.
#[derive(Debug, Clone)]
pub struct BuiltWall {
    /// Where it stands.
    pub frame: Frame,
    input: WallInput,
    /// Its solid, or why it could not be made.
    pub solid: Arc<Result<Body>>,
}

/// A door with its shape.
#[derive(Debug, Clone)]
pub struct BuiltDoor {
    /// Where it stands.
    pub frame: Frame,
    values: DoorValues,
    /// Its shape, or why it could not be made.
    pub shape: Result<Arc<DoorShape>>,
    /// Whether it is in a wall.
    pub in_wall: bool,
}

/// The shapes of a whole model.
#[derive(Debug, Clone, Default)]
pub struct Built {
    /// The walls.
    pub walls: BTreeMap<Id, BuiltWall>,
    /// The doors.
    pub doors: BTreeMap<Id, BuiltDoor>,
}

impl BuiltWall {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltWall) -> bool {
        self.input == other.input
    }
}

impl BuiltDoor {
    /// Whether the two have the same solids.
    pub fn same_shape(&self, other: &BuiltDoor) -> bool {
        self.values == other.values
    }
}

/// Make the shapes of a model, reusing those of `old` that are still right.
pub fn rebuild(engine: &Engine, model: &Model, old: &Built) -> Result<Built> {
    let doors = model
        .doors
        .values()
        .map(|d| Ok((d.id, build_door(engine, model, d)?)))
        .collect::<Result<_>>()?;
    let (mut walls, mut changed) = (BTreeMap::new(), Vec::new());
    for (id, frame, input) in wall_inputs(model)? {
        match old.walls.get(&id).filter(|w| w.input == input) {
            Some(w) => {
                let solid = w.solid.clone();
                walls.insert(
                    id,
                    BuiltWall {
                        frame,
                        input,
                        solid,
                    },
                );
            }
            None => changed.push((id, frame, input)),
        }
    }
    let make = |(id, frame, input): (Id, Frame, WallInput)| {
        let solid = Arc::new(wall_solid(engine, &input));
        (
            id,
            BuiltWall {
                frame,
                input,
                solid,
            },
        )
    };
    walls.par_extend(changed.into_par_iter().map(make));
    Ok(Built { walls, doors })
}

/// What each wall's shape depends on.
fn wall_inputs(model: &Model) -> Result<Vec<(Id, Frame, WallInput)>> {
    let walls: Vec<&Wall> = model.walls.values().collect();
    let lines = walls
        .iter()
        .map(|w| WallLine::new(w))
        .collect::<Result<Vec<_>>>()?;
    let cleaned = clean(&lines);
    let near = neighbours(&lines, &cleaned);
    let mut openings = openings(model)?;
    let mut inputs = Vec::with_capacity(walls.len());
    for (i, wall) in walls.iter().enumerate() {
        let frame = Frame {
            origin: [wall.start[0], wall.start[1], wall.settings.elevation],
            x_axis: wall.direction(),
        };
        let plans = near[i]
            .iter()
            .map(|&j| wall_plan(walls[j], &cleaned[j], &frame))
            .collect::<Result<Vec<_>>>()?;
        let input = WallInput {
            which: near[i].iter().position(|&j| j == i).unwrap_or(0),
            walls: plans,
            openings: openings.remove(&wall.id).unwrap_or_default(),
        };
        inputs.push((wall.id, frame, input));
    }
    Ok(inputs)
}

fn wall_plan(wall: &Wall, line: &CleanLine, frame: &Frame) -> Result<WallPlan> {
    Ok(WallPlan {
        line: line.ends.map(|p| frame.see(p)),
        style: wall.style()?,
        height: round(wall.height()?),
    })
}

/// The openings in each wall, in the wall's frame.
fn openings(model: &Model) -> Result<BTreeMap<Id, Vec<Opening>>> {
    let mut all: BTreeMap<Id, Vec<Opening>> = BTreeMap::new();
    for door in model.doors.values() {
        let Some((wall, at)) = host(model, door) else {
            continue;
        };
        let thickness = wall.style()?.thickness();
        let (along, up) = middle_of_opening(&door.settings);
        let middle = rules::middle_of_wall(&wall.settings, thickness);
        all.entry(wall.id).or_default().push(Opening {
            values: door_values(door, Some(thickness)),
            at: [at + along, middle, up].map(round),
        });
    }
    Ok(all)
}

/// The wall a door is in, and where its insertion point is along it.
fn host<'a>(model: &'a Model, door: &Door) -> Option<(&'a Wall, f64)> {
    let host = door.host.as_ref()?;
    let wall = model.walls.get(&host.wall)?;
    Some((wall, host.at))
}

fn door_values(door: &Door, wall: Option<f64>) -> DoorValues {
    DoorValues {
        width: round(door.settings.width),
        height: round(door.settings.height),
        wall,
        angle: rules::opening_angle(&door.settings),
    }
}

/// The wall's solid with its openings cut out. A door that cannot be made cuts nothing; the
/// door itself reports why.
fn wall_solid(engine: &Engine, input: &WallInput) -> Result<Body> {
    let solid = engine.wall_solid(&input.walls, input.which)?;
    let minus: Vec<Body> = input
        .openings
        .iter()
        .filter(|o| reaches(o, &input.walls[input.which]))
        .filter_map(|o| {
            let shape = engine.door_shape(o.values).ok()?;
            let body = shape.opening.as_ref()?;
            let [x, y, z] = o.at;
            Some(body.mapped(&|p: [f64; 3]| [p[0] + x, p[1] + y, p[2] + z]))
        })
        .collect();
    Ok(if minus.is_empty() {
        solid
    } else {
        Body::Difference {
            from: Box::new(solid),
            minus,
        }
    })
}

/// Whether an opening reaches the wall at all: a raised door can be above it, and a wall can
/// be shortened past its door.
fn reaches(o: &Opening, wall: &WallPlan) -> bool {
    let [x, _, z] = o.at;
    // Corners can be a little longer than the line.
    let (half, corner) = (o.values.width / 2.0, wall.style.thickness());
    let [start, end] = wall.line.map(|p| p[0]);
    z < wall.height - 1e-6
        && z + o.values.height > 1e-6
        && x + half > start - corner
        && x - half < end + corner
}

fn build_door(engine: &Engine, model: &Model, door: &Door) -> Result<BuiltDoor> {
    let thickness = match host(model, door) {
        Some((wall, _)) => Some(wall.style()?.thickness()),
        None => None,
    };
    let values = door_values(door, thickness);
    let shape = engine.door_shape(values);
    let depth = shape.as_ref().map_or(0.0, |s| s.depth);
    let aside = thickness.map_or(0.0, |t| rules::door_in_thickness(&door.settings, t, depth));
    let (along, up) = middle_of_opening(&door.settings);
    let origin = offset(door.place(), door.direction, along, aside);
    // A door with both its hinge and its side the other way round is the same door turned
    // half a turn. OPO cannot yet make the other two (opo-format/opo#48).
    let turned = (door.settings.opens_to, door.settings.hinge) == (Side::Right, End::End);
    Ok(BuiltDoor {
        frame: Frame {
            origin: [origin[0], origin[1], door.point[2] + up],
            x_axis: scale(door.direction, if turned { -1.0 } else { 1.0 }),
        },
        values,
        shape,
        in_wall: thickness.is_some(),
    })
}
