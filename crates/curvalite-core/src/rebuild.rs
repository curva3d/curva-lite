//! Rebuilding shapes after an edit. Every shape remembers what it was made from, so only the
//! objects whose own input changed are made again.
//!
//! A shape is made in its object's own frame: the start of the wall, the point of the door or the
//! first corner of the slab is the origin, x runs along it, y to its left and z up. Moving a whole
//! plan therefore changes frames and no shapes. The frame of a beam slopes and rolls with it.
//!
//! It is also made in the sizes of its style, and its `scale` says how many times larger it is.
//! A file that gets another unit and keeps its numbers therefore changes no shapes either.

use std::collections::BTreeMap;
use std::sync::Arc;

use opo_engine::Body;
use rayon::prelude::*;
use serde::Serialize;

use crate::attributes::StyleAttributes;
use crate::cleanup::{CleanLine, WallLine, are_joined, clean, neighbours};
use crate::curtain_wall_view::{self, BuiltCurtainWall};
use crate::door_style::DoorStyle;
use crate::hosting::middle_of_opening;
use crate::joints::beam_joints;
use crate::layers::without_openings;
use crate::member::Member;
use crate::model::{Door, DoorKind, End, Id, Model, Side, Wall};
use crate::opo::{DoorShape, DoorValues, Engine, Meet, SlabPlan, SlabShape, WallPlan, WallShape};
use crate::opo_profile::{MemberPlan, MemberShape};
use crate::opo_railing::{RailingPlan, RailingShape};
use crate::opo_stair::{StairPlan, StairShape};
use crate::opo_window::WindowPlan;
use crate::plan::{Point, dot, flat, left_of, offset, scale, sub, unit};
use crate::railing::Railing;
use crate::roof_view::{BuiltRoof, build_roof};
use crate::slab::Slab;
use crate::stair::Stair;
use crate::stair_layout::Layout;
use crate::styles::Layered;
use crate::{Error, Result, rules};

/// Where an object stands.
#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
pub struct Frame {
    /// Its origin.
    pub origin: [f64; 3],
    /// The direction of its x axis in plan. Its z axis is up.
    pub x_axis: Point,
    /// The directions of its x and y axes when it does not stand upright.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub axes: Option<[[f64; 3]; 2]>,
}

impl Frame {
    /// A frame whose z axis is up.
    pub(crate) fn upright(origin: [f64; 3], x_axis: Point) -> Frame {
        Frame {
            origin,
            x_axis,
            axes: None,
        }
    }

    /// Its three directions.
    pub(crate) fn directions(&self) -> [[f64; 3]; 3] {
        let ([x, y], [lx, ly]) = (self.x_axis, left_of(self.x_axis));
        let [x, y] = self.axes.unwrap_or([[x, y, 0.0], [lx, ly, 0.0]]);
        let z = [0, 1, 2].map(|i| {
            let (j, k) = ((i + 1) % 3, (i + 2) % 3);
            x[j] * y[k] - x[k] * y[j]
        });
        [x, y, z]
    }

    /// A point of this frame, in the model.
    pub(crate) fn in_model(&self, p: [f64; 3]) -> [f64; 3] {
        if self.axes.is_some() {
            let d = self.directions();
            let along = |i: usize| p[0] * d[0][i] + p[1] * d[1][i] + p[2] * d[2][i];
            return [0, 1, 2].map(|i| self.origin[i] + along(i));
        }
        let at = offset(flat(self.origin), self.x_axis, p[0], p[1]);
        [at[0], at[1], self.origin[2] + p[2]]
    }

    /// A point in plan, seen from this frame by something that is `size` times larger.
    pub(crate) fn see(&self, p: Point, size: f64) -> Point {
        let d = sub(p, flat(self.origin));
        [dot(d, self.x_axis), dot(d, left_of(self.x_axis))].map(|v| round(v / size))
    }
}

/// Round to a millionth of a millimetre, so that moving everything together gives the same
/// numbers again.
pub(crate) fn round(v: f64) -> f64 {
    // Adding zero turns -0 into 0.
    (v * 1e9).round() / 1e9 + 0.0
}

/// An opening in a wall.
#[derive(Debug, Clone, PartialEq)]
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
    /// Whether its layers look different, so that each is a solid of its own.
    is_split: bool,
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

/// A column or a beam with its shape.
#[derive(Debug, Clone)]
pub struct BuiltMember {
    /// Where it stands.
    pub frame: Frame,
    /// How many times larger it is than its shape.
    pub scale: f64,
    plan: MemberPlan,
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<MemberShape>>,
}

/// A stair with its shape.
#[derive(Debug, Clone)]
pub struct BuiltStair {
    /// Where it stands.
    pub frame: Frame,
    /// How many times larger it is than its shape.
    pub scale: f64,
    pub(crate) plan: Result<StairPlan>,
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<StairShape>>,
}

/// A railing with its shape.
#[derive(Debug, Clone)]
pub struct BuiltRailing {
    /// Where it stands.
    pub frame: Frame,
    /// How many times larger it is than its shape.
    pub scale: f64,
    plan: Result<RailingPlan>,
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<RailingShape>>,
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
    /// The roofs.
    pub roofs: BTreeMap<Id, BuiltRoof>,
    /// The columns and beams.
    pub members: BTreeMap<Id, BuiltMember>,
    /// The stairs.
    pub stairs: BTreeMap<Id, BuiltStair>,
    /// The railings.
    pub railings: BTreeMap<Id, BuiltRailing>,
    /// The curtain walls.
    pub curtain_walls: BTreeMap<Id, BuiltCurtainWall>,
    /// Where walls or beams of the same style join.
    pub joints: Vec<Joint>,
}

/// Two walls or two beams of the same style that join. No line is between them where they are cut
/// or drawn.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Joint {
    /// The walls, in the order in which they were drawn, or the beams.
    pub walls: [Id; 2],
    /// Edges of the two that are no further apart than this are the same.
    pub near: f64,
}

/// How near the edges of two walls are where they join, for walls of an ordinary size. OPO makes
/// them meet to a hundredth of a millimetre.
pub(crate) const SAME_EDGE: f64 = 1e-4;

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

impl BuiltMember {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltMember) -> bool {
        self.scale == other.scale && self.plan == other.plan
    }
}

impl BuiltStair {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltStair) -> bool {
        self.scale == other.scale && self.plan == other.plan
    }
}

impl BuiltRailing {
    /// Whether the two have the same solids.
    pub fn same_shape(&self, other: &BuiltRailing) -> bool {
        self.scale == other.scale && self.plan == other.plan
    }
}

impl BuiltSlab {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltSlab) -> bool {
        self.scale == other.scale && self.plan == other.plan
    }
}

/// Make the shapes of a model, reusing those of `old` that are still right. `fast` leaves out the
/// parts of objects that take too long to follow the cursor.
pub fn rebuild(engine: &Engine, model: &Model, old: &Built, fast: bool) -> Result<Built> {
    let doors = model
        .doors
        .values()
        .map(|d| Ok((d.id, build_door(engine, model, d)?)))
        .collect::<Result<_>>()?;
    let (mut walls, mut changed) = (BTreeMap::new(), Vec::new());
    let (inputs, mut joints) = wall_inputs(model)?;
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
    let roofs = model.roofs.par_iter();
    let roofs = roofs.map(|(id, r)| (*id, build_roof(engine, r, old.roofs.get(id))));
    let slabs = slabs.map(|(id, s)| (*id, build_slab(engine, model, s, old.slabs.get(id))));
    let members = model.members.par_iter();
    let members = members.map(|(id, m)| (*id, build_member(engine, m, old.members.get(id))));
    let members = members.collect();
    joints.extend(beam_joints(model, &members));
    let stairs = model.stairs.par_iter();
    let stairs = stairs.map(|(id, s)| (*id, build_stair(engine, s, old.stairs.get(id))));
    let railings = model.railings.par_iter();
    let railings = railings.map(|(id, r)| (*id, build_railing(engine, r, old.railings.get(id))));
    Ok(Built {
        walls,
        doors,
        slabs: slabs.collect(),
        roofs: roofs.collect(),
        members,
        stairs: stairs.collect(),
        railings: railings.collect(),
        curtain_walls: curtain_wall_view::build(engine, model, &old.curtain_walls, fast),
        joints,
    })
}

fn build_member(engine: &Engine, member: &Member, old: Option<&BuiltMember>) -> BuiltMember {
    let (s, size) = (&member.settings, |v: f64| round(v / member.scale));
    let profile = member.profile(size);
    let plan = MemberPlan {
        kind: member.kind,
        profile,
        alignment: s.alignment,
        offset: [size(s.horizontal_offset), size(s.vertical_offset)],
        mirrored: s.mirrored && member.style.own.is_none() && !profile.kind.is_symmetrical(),
        length: size(member.length()),
        coating: member
            .style
            .coating
            .filter(|_| member.kind == crate::profile::MemberKind::Column)
            .map(size),
        own: member.style.own.clone(),
    };
    let shape = match old.filter(|o| o.plan == plan) {
        _ if member.style.grasshopper.is_some() => {
            // Rhino runs the definition and makes this shape.
            Arc::new(Err(Error::new(
                "Rhino makes the shape of a Grasshopper style.",
            )))
        }
        Some(o) => o.shape.clone(),
        None => Arc::new(engine.member_shape(&plan)),
    };
    BuiltMember {
        frame: member.frame(),
        scale: member.scale,
        plan,
        shape,
    }
}

fn build_stair(engine: &Engine, stair: &Stair, old: Option<&BuiltStair>) -> BuiltStair {
    let size = |v: f64| round(v / stair.scale);
    let first = stair.directions.first().copied().unwrap_or([1.0, 0.0]);
    let origin = [stair.start[0], stair.start[1], stair.settings.elevation];
    let frame = Frame::upright(origin, first);
    let plan = stair.layout().map(|layout| StairPlan {
        steps: stair.steps(),
        height: size(stair.settings.height),
        slab: stair.style.slab_thickness,
        layout: Layout {
            start: [0.0, 0.0],
            directions: layout
                .directions
                .iter()
                .map(|d| [dot(*d, first), dot(*d, left_of(first))].map(round))
                .collect(),
            treads: layout.treads,
            tread: size(layout.tread),
            width: size(layout.width),
            side: size(layout.side),
        },
    });
    let shape = match old.filter(|o| o.plan == plan) {
        Some(o) => o.shape.clone(),
        None => Arc::new(
            plan.as_ref()
                .map_err(Clone::clone)
                .and_then(|p| engine.stair_shape(p)),
        ),
    };
    BuiltStair {
        frame,
        scale: stair.scale,
        plan,
        shape,
    }
}

fn build_railing(engine: &Engine, railing: &Railing, old: Option<&BuiltRailing>) -> BuiltRailing {
    let size = |v: f64| round(v / railing.scale);
    let middle = railing.middle();
    let line = middle.as_deref().unwrap_or_default();
    let start = line.first().copied().unwrap_or_default();
    let first = line.get(1).and_then(|p| unit(sub(flat(*p), flat(start))));
    let origin = [start[0], start[1], railing.settings.elevation];
    let frame = Frame::upright(origin, first.unwrap_or([1.0, 0.0]));
    let mut style = railing.style.clone();
    // None of these changes the shape.
    style.name.clear();
    style.height = 0.0;
    style.attributes = StyleAttributes::default();
    let seen = |p: &[f64; 3]| {
        let [x, y] = frame.see(flat(*p), railing.scale);
        [x, y, size(p[2])]
    };
    let plan = middle.as_ref().map_err(Clone::clone);
    let plan = plan.map(|line| RailingPlan {
        middle: line.iter().map(seen).collect(),
        height: size(railing.height()),
        style,
    });
    let shape = match old.filter(|o| o.plan == plan) {
        Some(o) => o.shape.clone(),
        None => Arc::new(
            plan.as_ref()
                .map_err(Clone::clone)
                .and_then(|p| engine.railing_shape(p)),
        ),
    };
    BuiltRailing {
        frame,
        scale: railing.scale,
        plan,
        shape,
    }
}

fn build_slab(engine: &Engine, model: &Model, slab: &Slab, old: Option<&BuiltSlab>) -> BuiltSlab {
    let start = slab.area.boundary.first().copied().unwrap_or_default();
    let origin = [start[0], start[1], slab.settings.elevation];
    let frame = Frame::upright(origin, slab.direction());
    let plan = SlabPlan {
        pieces: crate::slab_hole::pieces_of(model, slab)
            .iter()
            .map(|a| a.mapped(|p| frame.see(p, slab.scale)))
            .collect(),
        layers: slab.layers().collect(),
        alignment: slab.settings.alignment,
        is_split: slab.style.is_split(),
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
        let origin = [wall.start[0], wall.start[1], wall.settings.elevation];
        let frame = Frame::upright(origin, wall.direction());
        let mut plans = near[i]
            .iter()
            .map(|&j| wall_plan(walls[j], &cleaned[j], &frame, wall.scale))
            .collect::<Result<Vec<_>>>()?;
        // OPO has limits for a height. Those of a neighbour of another scale do not apply here, so
        // it is joined as if it were as high as this wall.
        let own = round(wall.height()? / wall.scale);
        for plan in plans.iter_mut().filter(|p| p.scale != 1.0) {
            (plan.bottom, plan.height) = (0.0, own);
        }
        let input = WallInput {
            which: near[i].iter().position(|&j| j == i).unwrap_or(0),
            walls: plans,
            openings: openings.remove(&wall.id).unwrap_or_default(),
            is_split: wall.style()?.is_split(),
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
pub(crate) fn wall_plan(
    wall: &Wall,
    line: &CleanLine,
    frame: &Frame,
    size: f64,
) -> Result<WallPlan> {
    let bottom = round((wall.settings.elevation - frame.origin[2]) / size);
    Ok(WallPlan {
        bottom,
        line: line.ends.map(|p| frame.see(p, size)),
        // The first layer of a style is on the right of the wall, and OPO's on the left.
        layers: wall
            .style()?
            .layers
            .iter()
            .rev()
            .map(|l| (l.thickness, l.kind))
            .collect(),
        wraps: wall.style()?.layers.iter().rev().map(|l| l.wrap).collect(),
        height: round(wall.height()? / size),
        scale: ratio(wall.scale, size),
        id: Some(wall.id),
        meets: wall
            .settings
            .joints
            .iter()
            .map(|c| Meet {
                with: c.walls.clone(),
                kind: c.kind,
                order: c.order,
            })
            .collect(),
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
        if door.settings.cut_depth == Some(0.0) {
            continue;
        }
        let thickness = wall.thickness()?;
        let (along, up) = middle_of_opening(door);
        // A hole that touches an edge of the wall in one point is a tenth of a millimetre further in.
        let (nudge_along, nudge_up) =
            crate::hole_touch::nudge(door, (wall.length(), wall.height()?), (at + along, up));
        let (along, up) = (along + nudge_along, up + nudge_up);
        let middle = rules::middle_of_wall(&wall.settings, thickness);
        all.entry(wall.id).or_default().push(Opening {
            values: door_values(door, Some(thickness)),
            size: ratio(door.scale, wall.scale),
            at: [at + along, middle, up].map(|v| round(v / wall.scale)),
        });
        // A wall that goes on in the same line is cut too: this door lies over the end of its own.
        for (other, shift) in crate::door_reach::also_cut(model, door, wall) {
            let thick = other.thickness()?;
            let middle = rules::middle_of_wall(&other.settings, thick);
            all.entry(other.id).or_default().push(Opening {
                values: door_values(door, Some(thick)),
                size: ratio(door.scale, other.scale),
                at: [at + along - shift, middle, up].map(|v| round(v / other.scale)),
            });
        }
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
pub(crate) fn door_values(door: &Door, wall: Option<f64>) -> DoorValues {
    // A door of the old look stays closed in the model, as older files drew it.
    let open = if door.kind == DoorKind::Door && door.door_style.is_some() {
        rules::open_degrees(&door.settings)
    } else {
        0.0
    };
    let (angle, recess) = match door.kind {
        DoorKind::Door => (rules::swing_angle(&door.settings), None),
        DoorKind::Opening => (0.0, wall.and_then(|t| rules::recess(&door.settings, t))),
        DoorKind::Window => (0.0, None),
    };
    let (width, height) = door.size();
    DoorValues {
        kind: door.kind,
        width: round(width / door.scale),
        height: round(height / door.scale),
        wall: wall.map(|t| round(t / door.scale)),
        angle,
        open,
        recess: recess.map(|(depth, side)| (round(depth / door.scale), side)),
        mirrored: rules::mirrored(door),
        window: window_plan(door, wall),
        plan: (door.kind == DoorKind::Door)
            .then(|| door.door_style().ok().map(DoorStyle::plan))
            .flatten(),
        outline: (door.kind == DoorKind::Opening)
            .then(|| door.outline())
            .flatten()
            .map(|o| {
                o.iter()
                    .map(|p| [round(p[0] / door.scale), round(p[1] / door.scale)])
                    .collect()
            }),
    }
}

/// What OPO makes a window from besides its size. Its window opens to one side, so that of the other
/// side is the same one turned half a turn, with its leaves in the other order.
pub(crate) fn window_plan(door: &Door, wall: Option<f64>) -> Option<WindowPlan> {
    let mut style = door.style.clone()?;
    let opens_left = door.settings.opens_to == Side::Left;
    if opens_left != (door.settings.hinge == End::End) {
        style.leaves.reverse();
        style.leaves.iter_mut().for_each(|l| *l = l.mirrored());
    }
    // None of these changes the shape.
    style.name.clear();
    style.attributes = StyleAttributes::default();
    (style.width, style.height) = (0.0, 0.0);
    style.shape = None;
    let faces = wall.map(|t| {
        let aside = rules::door_in_thickness(&door.settings, t, style.frame_depth * door.scale);
        let towards = if opens_left { -aside } else { aside };
        [t / 2.0 + towards, t / 2.0 - towards].map(|v| round(v / door.scale))
    });
    let turned = rules::is_turned(door);
    let outline = door.outline().map(|shape| {
        let k = door.scale;
        let shape: Vec<_> = shape
            .iter()
            .map(|p| [round(p[0] / k), round(p[1] / k)])
            .collect();
        shape
    });
    let recess = wall
        .and_then(|t| rules::recess(&door.settings, t))
        .map(|(depth, side)| (round(depth / door.scale), side));
    Some(WindowPlan {
        style,
        faces,
        outline,
        turned,
        recess,
    })
}

/// The wall's shape with its openings cut out. A door that cannot be made cuts nothing; the
/// door itself reports why.
fn wall_shape(engine: &Engine, input: &WallInput) -> Result<WallShape> {
    let mut shape = engine.wall_shape(&input.walls, input.which)?;
    if input.is_split {
        shape.parts = engine.wall_layers(&input.walls, input.which)?;
    }
    let minus: Vec<Body> = input
        .openings
        .iter()
        .filter(|o| reaches(o, &input.walls[input.which]))
        .filter_map(|o| {
            let shape = engine.door_shape(&o.values).ok()?;
            let body = shape.opening.as_ref()?;
            let ([x, y, z], k) = (o.at, o.size);
            Some(body.mapped(&|p: [f64; 3]| [p[0] * k + x, p[1] * k + y, p[2] * k + z]))
        })
        .collect();
    if !minus.is_empty() {
        crate::wrap_openings::wrap_openings(&mut shape.parts, &input.walls[input.which], &minus);
        shape.layer_lines = without_openings(shape.layer_lines, &minus);
        let cut = |from: Body| Body::Difference {
            from: Box::new(from),
            minus: minus.clone(),
        };
        for part in &mut shape.parts {
            let here: Vec<Body> = minus
                .iter()
                .filter(|m| crate::wrap_openings::reaches(&part.body, m))
                .cloned()
                .collect();
            if !here.is_empty() {
                part.body = Body::Difference {
                    from: Box::new(part.body.clone()),
                    minus: here,
                };
            }
        }
        shape.solid = cut(shape.solid);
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
    if door.slab.is_some() {
        // It lies flat in a slab: only its edge is drawn, and the slab takes its hole when that is built.
        return Ok(BuiltDoor {
            frame: Frame::upright(door.point, door.direction),
            scale: door.scale,
            values: door_values(door, None),
            shape: Ok(crate::slab_hole::built(door)),
            in_wall: false,
        });
    }
    let thickness = match host(model, door) {
        Some((wall, _)) => Some(wall.thickness()?),
        None => None,
    };
    let values = door_values(door, thickness);
    let shape = engine.door_shape(&values);
    let depth = shape.as_ref().map_or(0.0, |s| s.depth * door.scale);
    // An opening is drawn on the faces of its wall, so its place is the middle of the wall.
    let aside = thickness
        .filter(|_| door.kind != DoorKind::Opening)
        .map_or(0.0, |t| rules::door_in_thickness(&door.settings, t, depth));
    let (along, up) = middle_of_opening(door);
    let origin = offset(door.place(), door.direction, along, aside);
    let turned = rules::is_turned(door);
    Ok(BuiltDoor {
        frame: Frame::upright(
            [origin[0], origin[1], door.point[2] + up],
            scale(door.direction, if turned { -1.0 } else { 1.0 }),
        ),
        scale: door.scale,
        values,
        shape,
        in_wall: thickness.is_some(),
    })
}
