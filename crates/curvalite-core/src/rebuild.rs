//! Rebuilding shapes after an edit. Every shape remembers what it was made from, so only the
//! walls, doors and slabs whose own input changed are made again.
//!
//! A shape is made in its object's own frame: the start of the wall, the point of the door or the
//! first corner of the slab is the origin, x runs along it, y to its left and z up. Moving a whole
//! plan therefore changes frames and no shapes.
//!
//! It is also made in the sizes of its style, and its `scale` says how many times larger it is.
//! A file that gets another unit and keeps its numbers therefore changes no shapes either.

use std::collections::BTreeMap;
use std::sync::Arc;

use opo_engine::Body;
use rayon::prelude::*;
use serde::Serialize;

use crate::cleanup::{CleanLine, WallLine, are_joined, clean, neighbours};
use crate::hosting::middle_of_opening;
use crate::layers::without_openings;
use crate::model::{Door, DoorKind, End, Id, Model, Side, Wall};
use crate::opo::{DoorShape, DoorValues, Engine, SlabPlan, SlabShape, WallPlan, WallShape};
use crate::plan::{Point, dot, flat, left_of, offset, scale, sub};
use crate::slab::Slab;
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
    /// A point of this frame, in the model.
    pub(crate) fn in_model(&self, p: [f64; 3]) -> [f64; 3] {
        let at = offset(flat(self.origin), self.x_axis, p[0], p[1]);
        [at[0], at[1], self.origin[2] + p[2]]
    }

    /// A point in plan, seen from this frame by something that is `size` times larger.
    fn see(&self, p: Point, size: f64) -> Point {
        let d = sub(p, flat(self.origin));
        [dot(d, self.x_axis), dot(d, left_of(self.x_axis))].map(|v| round(v / size))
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
    /// How many times larger the door is than the wall.
    size: f64,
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
    /// How many times larger it is than its shape.
    pub scale: f64,
    input: WallInput,
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<WallShape>>,
}

/// A door with its shape.
#[derive(Debug, Clone)]
pub struct BuiltDoor {
    /// Where it stands.
    pub frame: Frame,
    /// How many times larger it is than its shape.
    pub scale: f64,
    values: DoorValues,
    /// Its shape, or why it could not be made.
    pub shape: Result<Arc<DoorShape>>,
    /// Whether it is in a wall.
    pub in_wall: bool,
}

/// A slab with its shape.
#[derive(Debug, Clone)]
pub struct BuiltSlab {
    /// Where it stands.
    pub frame: Frame,
    /// How many times larger it is than its shape.
    pub scale: f64,
    plan: SlabPlan,
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<SlabShape>>,
}

/// The shapes of a whole model.
#[derive(Debug, Clone, Default)]
pub struct Built {
    /// The walls.
    pub walls: BTreeMap<Id, BuiltWall>,
    /// The doors.
    pub doors: BTreeMap<Id, BuiltDoor>,
    /// The slabs.
    pub slabs: BTreeMap<Id, BuiltSlab>,
    /// Where walls of the same style join.
    pub joints: Vec<Joint>,
}

/// Two walls of the same style that join. No line is between them where they are cut or drawn.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Joint {
    /// The walls, in the order in which they were drawn.
    pub walls: [Id; 2],
    /// Edges of the two that are no further apart than this are the same.
    pub near: f64,
}

/// How near the edges of two walls are where they join, for walls of an ordinary size. OPO makes
/// them meet to a hundredth of a millimetre.
const SAME_EDGE: f64 = 1e-4;

impl BuiltWall {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltWall) -> bool {
        self.scale == other.scale && self.input == other.input
    }
}

impl BuiltDoor {
    /// Whether the two have the same solids.
    pub fn same_shape(&self, other: &BuiltDoor) -> bool {
        self.scale == other.scale && self.values == other.values
    }
}

impl BuiltSlab {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltSlab) -> bool {
        self.scale == other.scale && self.plan == other.plan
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
    let (inputs, joints) = wall_inputs(model)?;
    for (id, frame, input) in inputs {
        let scale = model.walls.get(&id).map_or(1.0, |w| w.scale);
        match old.walls.get(&id).filter(|w| w.input == input) {
            Some(w) => {
                let shape = w.shape.clone();
                walls.insert(
                    id,
                    BuiltWall {
                        frame,
                        scale,
                        input,
                        shape,
                    },
                );
            }
            None => changed.push((id, frame, scale, input)),
        }
    }
    let make = |(id, frame, scale, input): (Id, Frame, f64, WallInput)| {
        let shape = Arc::new(wall_shape(engine, &input));
        (
            id,
            BuiltWall {
                frame,
                scale,
                input,
                shape,
            },
        )
    };
    walls.par_extend(changed.into_par_iter().map(make));
    let slabs = model.slabs.par_iter();
    let slabs = slabs.map(|(id, s)| (*id, build_slab(engine, s, old.slabs.get(id))));
    Ok(Built {
        walls,
        doors,
        slabs: slabs.collect(),
        joints,
    })
}

fn build_slab(engine: &Engine, slab: &Slab, old: Option<&BuiltSlab>) -> BuiltSlab {
    let start = slab.area.boundary.first().copied().unwrap_or_default();
    let frame = Frame {
        origin: [start[0], start[1], slab.settings.elevation],
        x_axis: slab.direction(),
    };
    let layers = slab.style.layers.iter();
    let plan = SlabPlan {
        area: slab.area.mapped(|p| frame.see(p, slab.scale)),
        layers: layers.map(|l| (l.thickness, l.kind)).collect(),
        alignment: slab.settings.alignment,
    };
    let shape = match old.filter(|o| o.plan == plan) {
        Some(o) => o.shape.clone(),
        None => Arc::new(engine.slab_shape(&plan)),
    };
    BuiltSlab {
        frame,
        scale: slab.scale,
        plan,
        shape,
    }
}

type Inputs = Vec<(Id, Frame, WallInput)>;

/// What each wall's shape depends on, and which walls join.
fn wall_inputs(model: &Model) -> Result<(Inputs, Vec<Joint>)> {
    // Their order decides which wall runs through, here and in OPO.
    let walls = model.in_drawing_order();
    // Corners are found in the sizes of the smallest walls, as the distances that decide about
    // them are for walls of an ordinary size.
    let size = walls.iter().map(|w| w.scale).fold(f64::INFINITY, f64::min);
    let lines = walls
        .iter()
        .map(|w| Ok(WallLine::new(w)?.enlarged(1.0 / size)))
        .collect::<Result<Vec<_>>>()?;
    let mut cleaned = clean(&lines);
    let near = neighbours(&lines, &cleaned);
    let joints = joints(&walls, &cleaned, &near);
    for end in cleaned.iter_mut().flat_map(|l| &mut l.ends) {
        *end = scale(*end, size);
    }
    let mut openings = openings(model)?;
    let mut inputs = Vec::with_capacity(walls.len());
    for (i, wall) in walls.iter().enumerate() {
        let frame = Frame {
            origin: [wall.start[0], wall.start[1], wall.settings.elevation],
            x_axis: wall.direction(),
        };
        let mut plans = near[i]
            .iter()
            .map(|&j| wall_plan(walls[j], &cleaned[j], &frame, wall.scale))
            .collect::<Result<Vec<_>>>()?;
        // OPO has limits for a height. Those of a neighbour of another scale do not apply here, and
        // its height does not matter for the corner.
        let own = round(wall.height()? / wall.scale);
        for plan in plans.iter_mut().filter(|p| p.scale != 1.0) {
            plan.height = own;
        }
        let input = WallInput {
            which: near[i].iter().position(|&j| j == i).unwrap_or(0),
            walls: plans,
            openings: openings.remove(&wall.id).unwrap_or_default(),
        };
        inputs.push((wall.id, frame, input));
    }
    Ok((inputs, joints))
}

fn joints(walls: &[&Wall], cleaned: &[CleanLine], near: &[Vec<usize>]) -> Vec<Joint> {
    let pairs = near
        .iter()
        .enumerate()
        .flat_map(|(i, all)| all.iter().filter(move |j| **j > i).map(move |j| (i, *j)));
    pairs
        .filter(|&(i, j)| {
            walls[i].settings.style == walls[j].settings.style
                && are_joined(&cleaned[i], &cleaned[j])
        })
        .map(|(i, j)| Joint {
            walls: [walls[i].id, walls[j].id],
            near: SAME_EDGE * walls[i].scale.max(walls[j].scale),
        })
        .collect()
}

/// A wall as it is seen by one that is `size` times larger than its style.
fn wall_plan(wall: &Wall, line: &CleanLine, frame: &Frame, size: f64) -> Result<WallPlan> {
    Ok(WallPlan {
        line: line.ends.map(|p| frame.see(p, size)),
        layers: wall
            .style()?
            .layers
            .iter()
            .map(|l| (l.thickness, l.kind))
            .collect(),
        height: round(wall.height()? / size),
        scale: ratio(wall.scale, size),
    })
}

/// How many times larger one scale is than another, exactly 1 for the same.
fn ratio(a: f64, b: f64) -> f64 {
    let r = a / b;
    if (r - 1.0).abs() < 1e-9 { 1.0 } else { r }
}

/// The openings in each wall, in the wall's frame.
fn openings(model: &Model) -> Result<BTreeMap<Id, Vec<Opening>>> {
    let mut all: BTreeMap<Id, Vec<Opening>> = BTreeMap::new();
    for door in model.doors.values() {
        let Some((wall, at)) = host(model, door) else {
            continue;
        };
        let thickness = wall.thickness()?;
        let (along, up) = middle_of_opening(&door.settings);
        let middle = rules::middle_of_wall(&wall.settings, thickness);
        all.entry(wall.id).or_default().push(Opening {
            values: door_values(door, Some(thickness)),
            size: ratio(door.scale, wall.scale),
            at: [at + along, middle, up].map(|v| round(v / wall.scale)),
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

/// What OPO makes the door from.
fn door_values(door: &Door, wall: Option<f64>) -> DoorValues {
    let (angle, recess) = match door.kind {
        DoorKind::Door => (rules::opening_angle(&door.settings), None),
        DoorKind::Opening => (0.0, wall.and_then(|t| rules::recess(&door.settings, t))),
    };
    DoorValues {
        kind: door.kind,
        width: round(door.settings.width / door.scale),
        height: round(door.settings.height / door.scale),
        wall: wall.map(|t| round(t / door.scale)),
        angle,
        recess: recess.map(|(depth, side)| (round(depth / door.scale), side)),
    }
}

/// The wall's shape with its openings cut out. A door that cannot be made cuts nothing; the
/// door itself reports why.
fn wall_shape(engine: &Engine, input: &WallInput) -> Result<WallShape> {
    let mut shape = engine.wall_shape(&input.walls, input.which)?;
    let minus: Vec<Body> = input
        .openings
        .iter()
        .filter(|o| reaches(o, &input.walls[input.which]))
        .filter_map(|o| {
            let shape = engine.door_shape(o.values).ok()?;
            let body = shape.opening.as_ref()?;
            let ([x, y, z], k) = (o.at, o.size);
            Some(body.mapped(&|p: [f64; 3]| [p[0] * k + x, p[1] * k + y, p[2] * k + z]))
        })
        .collect();
    if !minus.is_empty() {
        shape.layer_lines = without_openings(shape.layer_lines, &minus);
        shape.solid = Body::Difference {
            from: Box::new(shape.solid),
            minus,
        };
    }
    Ok(shape)
}

/// Whether an opening reaches the wall at all: a raised door can be above it, and a wall can
/// be shortened past its door.
fn reaches(o: &Opening, wall: &WallPlan) -> bool {
    let [x, _, z] = o.at;
    // Corners can be a little longer than the line.
    let (half, corner) = (o.values.width * o.size / 2.0, wall.thickness());
    let [start, end] = wall.line.map(|p| p[0]);
    z < wall.height - 1e-6
        && z + o.values.height * o.size > 1e-6
        && x + half > start - corner
        && x - half < end + corner
}

fn build_door(engine: &Engine, model: &Model, door: &Door) -> Result<BuiltDoor> {
    let thickness = match host(model, door) {
        Some((wall, _)) => Some(wall.thickness()?),
        None => None,
    };
    let values = door_values(door, thickness);
    let shape = engine.door_shape(values);
    let depth = shape.as_ref().map_or(0.0, |s| s.depth * door.scale);
    let is_door = door.kind == DoorKind::Door;
    // An opening is drawn on the faces of its wall, so its place is the middle of the wall.
    let aside = thickness
        .filter(|_| is_door)
        .map_or(0.0, |t| rules::door_in_thickness(&door.settings, t, depth));
    let (along, up) = middle_of_opening(&door.settings);
    let origin = offset(door.place(), door.direction, along, aside);
    // A door with both its hinge and its side the other way round is the same door turned
    // half a turn. OPO cannot yet make the other two (opo-format/opo#48).
    let turned =
        is_door && (door.settings.opens_to, door.settings.hinge) == (Side::Right, End::End);
    Ok(BuiltDoor {
        frame: Frame {
            origin: [origin[0], origin[1], door.point[2] + up],
            x_axis: scale(door.direction, if turned { -1.0 } else { 1.0 }),
        },
        scale: door.scale,
        values,
        shape,
        in_wall: thickness.is_some(),
    })
}
