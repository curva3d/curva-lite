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
use rstar::{AABB, RTree, primitives::GeomWithData, primitives::Rectangle};
use serde::Serialize;

use crate::area::Area;
use crate::attributes::StyleAttributes;
use crate::cleanup::{CleanLine, WallLine, are_joined, clean, each, neighbours};
use crate::curtain_wall_view::{self, BuiltCurtainWall};
use crate::cuts::{Box3, Near, SlabCut, overlap};
use crate::door_style::DoorStyle;
use crate::hosting::middle_of_opening;
use crate::join::gave_up;
use crate::joints::beam_joints;
use crate::layers::without_openings;
use crate::member::Member;
use crate::model::{Door, DoorKind, End, Id, Model, Side, Wall};
use crate::opo::{DoorShape, DoorValues, Engine, Meet, SlabPlan, SlabShape, WallPlan, WallShape};
use crate::opo_profile::{MemberPlan, MemberShape};
use crate::opo_railing::{RailingPlan, RailingShape};
use crate::opo_stair::{StairPlan, StairShape};
use crate::opo_window::WindowPlan;
use crate::plan::{Point, dot, flat, left_of, offset, scale, sub};
use crate::railing::Railing;
use crate::roof_view::{BuiltRoof, build_roof};
use crate::slab::Slab;
use crate::slab_slope::SlabSlope;
use crate::stair::Stair;
use crate::stair_layout::Layout;
use crate::stair_spiral::{Course, Spiral};
use crate::styles::Layered;
use crate::top_cut::{self, TopCut};
use crate::{Result, rules};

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

    /// A point of the model, seen from this frame, which stands upright.
    pub(crate) fn local_of(&self, p: [f64; 3]) -> [f64; 3] {
        let [x, y] = self.see(flat(p), 1.0);
        [x, y, round(p[2] - self.origin[2])]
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
    /// The slabs that touch it.
    slabs: Vec<SlabCut>,
    /// The columns that stand in it, as solids in its frame.
    columns: Vec<Body>,
    /// The sloped slabs that touch it, which take their space from its finishes.
    slopes: Vec<crate::slope_cuts::SlopeNear>,
    /// What lies above the planes that cut its top, as solids in its frame.
    tops: Vec<Body>,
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
    pub(crate) plan: SlabPlan,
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
    pub(crate) plan: MemberPlan,
    /// The planes that cut its top, when it reaches a sloped thing.
    pub(crate) cuts: Vec<TopCut>,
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
    pub(crate) plan: Result<RailingPlan>,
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
        self.scale == other.scale
            && (Arc::ptr_eq(&self.shape, &other.shape) || *self.shape == *other.shape)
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
        self.scale == other.scale && self.plan == other.plan && self.cuts == other.cuts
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
        self.scale == other.scale
            && (Arc::ptr_eq(&self.shape, &other.shape) || *self.shape == *other.shape)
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
    let members: BTreeMap<Id, BuiltMember> = model
        .members
        .par_iter()
        .map(|(id, m)| (*id, build_member(engine, m, old.members.get(id))))
        .collect();
    let (mut inputs, mut joints, slab_near) = wall_inputs(model, &members)?;
    for (id, frame, input) in &mut inputs {
        input
            .tops
            .extend(engine.wall_top_cutters(model, &model.walls[id], frame));
    }
    // Comparing what each wall depends on takes long for many walls.
    let kept = each(
        inputs.iter().collect(),
        |_, (id, _, input): &(Id, Frame, WallInput)| {
            let old = old.walls.get(id).filter(|w| w.input == *input);
            old.map(|w| w.shape.clone())
        },
    );
    for ((id, frame, input), shape) in inputs.into_iter().zip(kept) {
        let scale = model.walls.get(&id).map_or(1.0, |w| w.scale);
        match shape {
            Some(shape) => {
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
    let roofs = roofs.map(|(id, r)| (*id, build_roof(engine, model, r, old.roofs.get(id))));
    let slabs = slabs.map(|(id, s)| {
        let near = slab_near.get(id).cloned().unwrap_or_default();
        (*id, build_slab(engine, model, s, old.slabs.get(id), near))
    });
    joints.extend(beam_joints(model, &members));
    joints.extend(crate::joints::slab_joints(model));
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
    let frame = member.frame();
    let cuts = member
        .extended
        .as_ref()
        .map(|x| x.cuts.clone())
        .unwrap_or_default();
    let shape = match old.filter(|o| o.plan == plan && o.cuts == cuts) {
        Some(o) => o.shape.clone(),
        None => Arc::new(engine.member_shape(&plan).map(|mut shape| {
            // A sloped top cuts the column down to its planes, in its frame.
            if !cuts.is_empty() {
                let minus = cuts
                    .iter()
                    .map(|c| {
                        top_cut::cutter(c, [member.start, member.start])
                            .mapped(&|q: [f64; 3]| frame.local_of(q))
                    })
                    .collect();
                shape.solid = Body::Difference {
                    from: Box::new(shape.solid),
                    minus,
                };
            }
            shape
        })),
    };
    BuiltMember {
        frame,
        scale: member.scale,
        plan,
        cuts,
        shape,
    }
}

fn build_stair(engine: &Engine, stair: &Stair, old: Option<&BuiltStair>) -> BuiltStair {
    let size = |v: f64| round(v / stair.scale);
    let first = stair.directions.first().copied().unwrap_or([1.0, 0.0]);
    let origin = [stair.start[0], stair.start[1], stair.settings.elevation];
    let frame = Frame::upright(origin, first);
    let local = |d: Point| [dot(d, first), dot(d, left_of(first))].map(round);
    let s = &stair.settings;
    let plan = stair.course().map(|course| StairPlan {
        steps: stair.steps(),
        height: size(s.height),
        slab: stair.style.slab_thickness,
        boards: stair.style.boards,
        balanced: stair.style.balanced,
        part_materials: stair.style.part_materials.clone(),
        curved_landings: stair.style.curved_landings,
        top: size(s.top_thickness),
        bottom: size(s.bottom_thickness),
        course: match course {
            Course::Flights(layout) => Course::Flights(Layout {
                start: [0.0, 0.0],
                directions: layout.directions.iter().map(|d| local(*d)).collect(),
                treads: layout.treads,
                flat: layout.flat.iter().map(|l| size(*l)).collect(),
                tread: size(layout.tread),
                width: size(layout.width),
                side: size(layout.side),
            }),
            Course::Spiral(spiral) => Course::Spiral(Spiral {
                centre: [0.0, 0.0],
                first: [1.0, 0.0],
                radius: size(spiral.radius),
                width: size(spiral.width),
                tread: size(spiral.tread),
                ..spiral
            }),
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
    let frame = railing.frame(middle.as_deref().unwrap_or_default());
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
        overrides: Vec::new(),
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

fn build_slab(
    engine: &Engine,
    model: &Model,
    slab: &Slab,
    old: Option<&BuiltSlab>,
    near: Near,
) -> BuiltSlab {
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
        slope: slab.cut_slope().map(|s| slope_in(s, &frame, slab.scale)),
        near,
        roofs: crate::roof_cuts::roofs_near(model, slab, &frame),
    };
    let shape = match old.filter(|o| o.plan == plan) {
        Some(o) => o.shape.clone(),
        None => Arc::new(slab_shape(engine, &plan)),
    };
    BuiltSlab {
        frame,
        scale: slab.scale,
        plan,
        shape,
    }
}

/// Which of many boxes touch one box, without looking at all of them.
struct Boxes<'a> {
    tree: RTree<GeomWithData<Rectangle<[f64; 2]>, usize>>,
    boxes: &'a [Box3],
}

impl<'a> Boxes<'a> {
    fn new(boxes: &'a [Box3]) -> Boxes<'a> {
        let flat = boxes.iter().enumerate().map(|(i, b)| {
            let corners = Rectangle::from_corners([b.0[0], b.0[1]], [b.1[0], b.1[1]]);
            GeomWithData::new(corners, i)
        });
        Boxes {
            tree: RTree::bulk_load(flat.collect()),
            boxes,
        }
    }

    /// The boxes that [`overlap`] this one, in their order.
    fn touching(&self, of: &Box3) -> Vec<usize> {
        // A little wider than what `overlap` allows, which then decides.
        let low = [of.0[0] - 1e-5, of.0[1] - 1e-5];
        let high = [of.1[0] + 1e-5, of.1[1] + 1e-5];
        let mut found: Vec<usize> = self
            .tree
            .locate_in_envelope_intersecting(&AABB::from_corners(low, high))
            .map(|g| g.data)
            .filter(|&i| overlap(&self.boxes[i], of))
            .collect();
        found.sort_unstable();
        found
    }
}

/// The columns that can cut walls, in the order of their ids.
struct Columns<'a> {
    all: Vec<&'a BuiltMember>,
    around: Vec<Box3>,
}

impl<'a> Columns<'a> {
    fn new(members: &'a BTreeMap<Id, BuiltMember>) -> Columns<'a> {
        let (all, around) = members
            .values()
            .filter(|m| m.plan.kind == crate::profile::MemberKind::Column && is_plain(m.scale))
            .filter(|m| m.shape.is_ok())
            .map(|m| {
                // As far as the profile can reach from the place of the column.
                let p = &m.plan;
                let reach =
                    p.profile.width.hypot(p.profile.depth) + p.offset[0].abs() + p.offset[1].abs();
                let at = m.frame.origin;
                let around = (
                    [at[0] - reach, at[1] - reach, at[2]],
                    [at[0] + reach, at[1] + reach, at[2] + p.length],
                );
                (m, around)
            })
            .unzip();
        Columns { all, around }
    }

    /// The solids of those that stand in a wall, in its frame.
    fn within(&self, index: &Boxes, frame: &Frame, wall: &Box3, plain: bool) -> Vec<Body> {
        if !plain || self.all.is_empty() {
            return Vec::new();
        }
        index
            .touching(wall)
            .into_iter()
            .filter_map(|i| {
                let m = self.all[i];
                let shape = m.shape.as_ref().as_ref().ok()?;
                let place = |q: [f64; 3]| frame.local_of(m.frame.in_model(q));
                Some(shape.solid.mapped(&place))
            })
            .collect()
    }
}

type Inputs = Vec<(Id, Frame, WallInput)>;

/// Whether a wall goes up to a slab and follows it: then neither takes anything from the other.
fn goes_up_to(wall: &Wall, slab: Id) -> bool {
    let x = wall.extended.as_ref();
    x.is_some_and(|x| x.follows && x.top.contains(&slab))
}

/// A sloped slab as a wall sees it, in its frame.
fn slope_near(slab: &Slab, pieces: &[Area], frame: &Frame) -> Option<crate::slope_cuts::SlopeNear> {
    slab.settings
        .slope
        .is_some()
        .then(|| slab_near(slab, pieces, frame))
}

/// A slab as a sloped slab near it sees it, in its frame: sloped, or level when it is not.
pub(crate) fn slab_near(
    slab: &Slab,
    pieces: &[Area],
    frame: &Frame,
) -> crate::slope_cuts::SlopeNear {
    let plan = SlabPlan {
        pieces: pieces
            .iter()
            .map(|a| a.mapped(|p| frame.see(p, 1.0)))
            .collect(),
        layers: slab.layers().collect(),
        alignment: slab.settings.alignment,
        is_split: true,
        slope: slab.cut_slope().map(|s| slope_in(s, frame, 1.0)),
        near: Default::default(),
        roofs: Vec::new(),
    };
    crate::slope_cuts::SlopeNear {
        plan,
        elevation: slab.settings.elevation - frame.origin[2],
        order: slab.order,
    }
}

/// The slope of a slab with its direction as a frame sees it.
fn slope_in(slope: SlabSlope, frame: &Frame, scale: f64) -> SlabSlope {
    let [o, to] = [[0.0, 0.0], slope.uphill()].map(|p| frame.see(p, scale));
    let direction = (to[1] - o[1]).atan2(to[0] - o[0]).to_degrees();
    SlabSlope { direction, ..slope }
}

/// What each wall's shape depends on, and which walls join.
fn wall_inputs(
    model: &Model,
    members: &BTreeMap<Id, BuiltMember>,
) -> Result<(Inputs, Vec<Joint>, BTreeMap<Id, Near>)> {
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
    // What each wall and each slab takes up, to find what touches what.
    let wall_boxes = walls
        .iter()
        .zip(&cleaned)
        .map(|(w, l)| wall_box(w, l))
        .collect::<Result<Vec<_>>>()?;
    // Slabs that were made first come first: they keep the space that they share with later ones.
    let mut slabs: Vec<&Slab> = model.slabs.values().filter(|s| is_plain(s.scale)).collect();
    slabs.sort_by_key(|s| (s.order, s.id));
    let slab_boxes: Vec<Box3> = slabs.iter().map(|s| slab_box(s)).collect();
    // With the holes of their openings, as what is cut must be the slab that is shown.
    let slab_pieces: Vec<Vec<Area>> = slabs
        .iter()
        .map(|s| crate::slab_hole::pieces_of(model, s))
        .collect();
    let slab_index = Boxes::new(&slab_boxes);
    let columns = Columns::new(members);
    let column_index = Boxes::new(&columns.around);
    let own_openings: Vec<Vec<Opening>> = walls
        .iter()
        .map(|w| openings.remove(&w.id).unwrap_or_default())
        .collect();
    // Each wall by itself. The results stay in the order of the walls, and so does the first error.
    let made = each(
        own_openings,
        |i, openings| -> Result<(Id, Frame, WallInput)> {
            let wall = walls[i];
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
            let touching = if is_plain(wall.scale) {
                slab_index
                    .touching(&wall_boxes[i])
                    .into_iter()
                    .filter(|&k| {
                        slabs[k].settings.slope.is_none() && !goes_up_to(wall, slabs[k].id)
                    })
                    .map(|k| slab_cut(slabs[k], &slab_pieces[k], &frame))
                    .collect()
            } else {
                Vec::new()
            };
            let slopes = if is_plain(wall.scale) {
                slab_index
                    .touching(&wall_boxes[i])
                    .into_iter()
                    .filter(|&k| !goes_up_to(wall, slabs[k].id))
                    .filter_map(|k| slope_near(slabs[k], &slab_pieces[k], &frame))
                    .collect()
            } else {
                Vec::new()
            };
            let input = WallInput {
                slopes,
                which: near[i].iter().position(|&j| j == i).unwrap_or(0),
                walls: plans,
                openings,
                slabs: touching,
                columns: columns.within(
                    &column_index,
                    &frame,
                    &wall_boxes[i],
                    is_plain(wall.scale),
                ),
                tops: if is_plain(wall.scale) {
                    wall.extended
                        .iter()
                        .flat_map(|x| x.cuts.iter())
                        .map(|c| {
                            top_cut::cutter(c, [wall.start, wall.end])
                                .mapped(&|q: [f64; 3]| frame.local_of(q))
                        })
                        .collect()
                } else {
                    Vec::new()
                },
                is_split: wall.style()?.is_split(),
            };
            Ok((wall.id, frame, input))
        },
    );
    for one in made {
        inputs.push(one?);
    }
    let wall_index = Boxes::new(&wall_boxes);
    // Each slab with the walls and the slabs that touch it.
    let mut around = BTreeMap::new();
    for (k, slab) in slabs.iter().enumerate() {
        let start = slab.area.boundary.first().copied().unwrap_or_default();
        let origin = [start[0], start[1], slab.settings.elevation];
        let frame = Frame::upright(origin, slab.direction());
        // Only the walls in it: how they end outside it does not change what is cut inside it.
        let mut touching = wall_index.touching(&slab_boxes[k]);
        touching.retain(|&i| is_plain(walls[i].scale) && !goes_up_to(walls[i], slab.id));
        // A box touches itself, so the slab is among them.
        let touching_slabs = slab_index.touching(&slab_boxes[k]);
        // Level slabs are cut in plan by OPO, and a sloped slab is not in its plan. So a sloped slab is cut by
        // every slab near it, and a level one only by the sloped slabs near it, from their solids.
        let sloped = slab.settings.slope.is_some();
        let slopes: Vec<usize> = touching_slabs
            .iter()
            .copied()
            .filter(|&m| m != k && (sloped || slabs[m].settings.slope.is_some()))
            .collect();
        let mut others = touching_slabs;
        others.retain(|&m| !sloped && slabs[m].settings.slope.is_none());
        if touching.is_empty() && others.len() < 2 && slopes.is_empty() {
            continue;
        }
        let near_walls = touching
            .iter()
            .map(|&j| wall_plan(walls[j], &cleaned[j], &frame, 1.0))
            .collect::<Result<Vec<_>>>()?;
        around.insert(
            slab.id,
            Near {
                walls: near_walls,
                slabs: others
                    .iter()
                    .map(|&m| slab_cut(slabs[m], &slab_pieces[m], &frame))
                    .collect(),
                own: others.iter().position(|&m| m == k).unwrap_or(0),
                slopes: slopes
                    .iter()
                    .map(|&m| slab_near(slabs[m], &slab_pieces[m], &frame))
                    .collect(),
                order: slab.order,
            },
        );
    }
    Ok((inputs, joints, around))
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
        through: wall.through.map(|p| frame.see(p, size)),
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
        DoorKind::Door => (
            rules::swing_angle(&door.settings),
            wall.and_then(|t| rules::recess(&door.settings, t)),
        ),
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
        slides_left: door.settings.opens_to == crate::model::Side::Left,
    }
}

/// The least and the most that OPO takes as the depth of a window frame.
const FOLLOWED_DEPTH: (f64, f64) = (0.03, 0.4);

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
    // A frame that follows the wall is as deep as it, as far as OPO makes a frame.
    if let Some(t) = wall.filter(|_| style.frame_follows) {
        style.frame_depth = round(t / door.scale).clamp(FOLLOWED_DEPTH.0, FOLLOWED_DEPTH.1);
    }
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
        aperture: door.settings.aperture,
    })
}

/// How the user gets another try at what was given up.
pub(crate) const TRY_AGAIN: &str = "To try again, change it, or save the file and open it again.";

/// The wall's shape with its openings cut out. A door that cannot be made cuts nothing; the
/// door itself reports why.
fn wall_shape(engine: &Engine, input: &WallInput) -> Result<WallShape> {
    // Where slabs meet the wall, its storey is joined twice: with the wraps for its shape, and without them
    // for what the slabs take. These are two joins of their own, so they run at the same time. Not while a
    // join that was left behind still runs: then one that does not end would be left behind twice.
    let at_once = !input.slabs.is_empty()
        && input.walls.iter().any(|w| !w.wraps.is_empty())
        && crate::join::JOINS.none_left();
    let (shape, ahead) = if at_once {
        let (shape, joined) = rayon::join(
            || engine.wall_shape(&input.walls, input.which),
            || engine.joined_for_cut(&input.walls, input.which),
        );
        (shape, Some(joined))
    } else {
        (engine.wall_shape(&input.walls, input.which), None)
    };
    let mut shape = shape?;
    // A wall whose joins were given up stays alone from here on.
    let alone = &input.walls[input.which..=input.which];
    let (mut walls, mut which) = (input.walls.as_slice(), input.which);
    if shape.uncut.is_some() {
        (walls, which) = (alone, 0);
    }
    if input.is_split {
        shape.parts = match engine.wall_layers(walls, which) {
            Err(e) if gave_up(&e) => {
                shape.uncut = Some(crate::opo::plain_ends(&e));
                (walls, which) = (alone, 0);
                engine.wall_layers(walls, which)?
            }
            made => made?,
        };
    }
    // Slabs take their space from it, and it from them (docs/behaviour/27). Where that fails, it stays whole.
    if !input.slabs.is_empty() {
        // A wall that is shown alone by now is cut alone.
        let joined = match ahead {
            Some(joined) if walls.len() == input.walls.len() => joined,
            _ => engine.joined_for_cut(walls, which),
        };
        match joined.and_then(|joined| engine.wall_cut(joined, &input.slabs)) {
            Ok(Some(cut)) => {
                (shape.solid, shape.parts) = (cut.solid, cut.parts);
                shape.is_cut = true;
            }
            Ok(None) => {}
            Err(e) => {
                let what = "This wall is shown uncut where slabs meet it.";
                shape.uncut.get_or_insert(format!("{what} {e} {TRY_AGAIN}"));
            }
        }
    }
    if !input.slopes.is_empty() {
        let cut = engine.cut_wall_by_slopes(&mut shape, &input.walls, input.which, &input.slopes);
        if let Err(e) = cut {
            let what = "This wall is shown uncut where sloped slabs meet it.";
            shape.uncut = Some(format!("{what} {e}"));
        }
    }
    // Columns take their space from every layer.
    if !input.columns.is_empty() {
        let mut cut_by_a_column = false;
        let mut take = |from: Body| {
            let here: Vec<Body> = input
                .columns
                .iter()
                .filter(|c| crate::wrap_openings::reaches(&from, c))
                .cloned()
                .collect();
            if here.is_empty() {
                from
            } else {
                cut_by_a_column = true;
                shape.holes.extend(here.iter().cloned());
                Body::Difference {
                    from: Box::new(from),
                    minus: here,
                }
            }
        };
        for part in &mut shape.parts {
            part.body = take(part.body.clone());
        }
        shape.solid = take(shape.solid.clone());
        shape.is_cut |= cut_by_a_column;
    }
    if !input.tops.is_empty() {
        let take = |from: &Body| Body::Difference {
            from: Box::new(from.clone()),
            minus: input.tops.clone(),
        };
        shape.parts.iter_mut().for_each(|p| p.body = take(&p.body));
        shape.solid = take(&shape.solid);
        shape.is_cut = true;
    }
    // The openings of a curved wall are placed along its arc.
    let wall = &input.walls[input.which];
    let arc = wall
        .through
        .and_then(|t| crate::curve_path::Arc::through(wall.line[0], t, wall.line[1]));
    let minus: Vec<Body> = input
        .openings
        .iter()
        .filter(|o| reaches(o, &input.walls[input.which]))
        .filter_map(|o| {
            let shape = engine.door_shape(&o.values).ok()?;
            let body = shape.opening.as_ref()?;
            let ([x, y, z], k) = (o.at, o.size);
            let placed = body.mapped(&|p: [f64; 3]| [p[0] * k + x, p[1] * k + y, p[2] * k + z]);
            Some(match &arc {
                Some(arc) => crate::curve_path::bend_opening(arc, &placed),
                None => placed,
            })
        })
        .collect();
    shape.holes.extend(minus.iter().cloned());
    if !minus.is_empty() {
        crate::wrap_openings::wrap_openings(&mut shape.parts, &input.walls[input.which], &minus);
        shape.layer_lines = without_openings(shape.layer_lines, &minus);
        shape.layer_arcs = crate::layers::arcs_without_openings(shape.layer_arcs, &minus);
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
    if door.slab.is_some() && door.kind == DoorKind::Opening {
        // It lies flat in a slab: only its edge is drawn, and the slab takes its hole when that is built.
        return Ok(BuiltDoor {
            frame: Frame::upright(door.point, door.direction),
            scale: door.scale,
            values: door_values(door, None),
            shape: Ok(crate::slab_hole::built(door)),
            in_wall: false,
        });
    }
    if let Some(built) = in_surface(engine, model, door) {
        return built;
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

/// A door or window that lies in a slab, or a door, window or opening in the slope of a roof. It is tilted with its surface, and a
/// door or window is as deep as that.
fn in_surface(engine: &Engine, model: &Model, door: &Door) -> Option<Result<BuiltDoor>> {
    let deep = match (&door.slab, &door.roof) {
        (Some(h), _) => model.slabs.get(&h.slab)?.thickness(),
        (_, Some(h)) => model.roofs.get(&h.roof)?.thickness(),
        _ => return None,
    };
    let thickness = (door.kind != DoorKind::Opening).then_some(deep);
    let values = door_values(door, thickness);
    let (shape, aside) = if thickness.is_some() {
        let shape = engine.door_shape(&values);
        let depth = shape.as_ref().map_or(0.0, |s| s.depth * door.scale);
        let aside = rules::door_in_thickness(&door.settings, deep, depth);
        (shape, aside)
    } else {
        (Ok(crate::roof_hole::built(door)), 0.0)
    };
    let frame = crate::roof_hole::frame(model, door, thickness, aside)?;
    Some(Ok(BuiltDoor {
        frame,
        scale: door.scale,
        values,
        shape,
        in_wall: thickness.is_some(),
    }))
}

/// The shape of a slab, after the walls and the slabs that touch it have taken their space
/// from it (docs/behaviour/27). Where that fails, the slab stays whole.
fn slab_shape(engine: &Engine, plan: &SlabPlan) -> Result<SlabShape> {
    let mut shape = engine.slab_shape(plan)?;
    if plan.slope.is_some() {
        if (!plan.near.walls.is_empty() || !plan.near.slopes.is_empty() || !plan.roofs.is_empty())
            && let Err(e) = engine.cut_sloped_slab(&mut shape, plan)
        {
            let what = "This slab is shown uncut where walls and other slabs meet it.";
            shape.uncut = Some(format!("{what} {e} {TRY_AGAIN}"));
        }
    } else {
        if !plan.near.is_empty() {
            let near = &plan.near;
            match engine.slab_cut(&near.walls, &near.slabs, near.own, &shape.solid) {
                Ok(Some(cut)) => {
                    (shape.solid, shape.parts) = (cut.solid, cut.parts);
                    shape.is_cut = true;
                }
                Ok(None) => {}
                Err(e) => {
                    let what = "This slab is shown uncut where walls and other slabs meet it.";
                    shape.uncut = Some(format!("{what} {e} {TRY_AGAIN}"));
                }
            }
        }
        if !plan.near.slopes.is_empty()
            && let Err(e) = engine.cut_by_slopes(&mut shape, plan)
        {
            let what = "This slab is shown uncut where sloped slabs meet it.";
            shape.uncut = Some(format!("{what} {e} {TRY_AGAIN}"));
        }
    }
    if plan.slope.is_none() && !plan.roofs.is_empty() {
        let own = crate::cuts::SlabCut {
            pieces: plan.pieces.clone(),
            layers: plan.layers.clone(),
            alignment: plan.alignment,
            elevation: 0.0,
            order: 0,
        };
        // Where this fails, the slab stays as the walls left it.
        engine.cut_by_roofs(&mut shape, &own, &plan.roofs).ok();
    }
    Ok(shape)
}

/// The box that a wall takes up in the model.
fn wall_box(wall: &Wall, line: &CleanLine) -> Result<Box3> {
    let reach = wall.thickness()?;
    let [a, b] = line.ends;
    let height = wall.height()?;
    let low = [
        a[0].min(b[0]) - reach,
        a[1].min(b[1]) - reach,
        wall.settings.elevation,
    ];
    let high = [
        a[0].max(b[0]) + reach,
        a[1].max(b[1]) + reach,
        wall.settings.elevation + height,
    ];
    Ok((low, high))
}

/// The box that a slab takes up in the model, with room above and below for its thickness.
pub(crate) fn slab_box(slab: &Slab) -> Box3 {
    let (mut low, mut high) = ([f64::INFINITY; 2], [f64::NEG_INFINITY; 2]);
    for p in slab.rings().flat_map(|r| r.iter()) {
        for i in 0..2 {
            low[i] = low[i].min(p[i]);
            high[i] = high[i].max(p[i]);
        }
    }
    let thick = slab.thickness();
    let z = slab.settings.elevation;
    // A sloped slab rises from its lowest point by as much as its outline spans along the slope, and its
    // thickness is measured square to the slope, so it is taller by its stretch.
    let (up, rise) = match slab.settings.slope {
        Some(s) => {
            let rises: Vec<f64> = slab
                .rings()
                .flat_map(|r| r.iter())
                .map(|p| s.rise([p[0], p[1]]))
                .collect();
            let low = rises.iter().copied().fold(f64::INFINITY, f64::min);
            let high = rises.iter().copied().fold(f64::NEG_INFINITY, f64::max);
            (
                thick * s.stretch(),
                if high >= low { high - low } else { 0.0 },
            )
        }
        None => (thick, 0.0),
    };
    ([low[0], low[1], z - up], [high[0], high[1], z + up + rise])
}

/// A slab, in these pieces, as something in a frame sees it. Only for objects of the size of their style.
pub(crate) fn slab_cut(slab: &Slab, pieces: &[Area], frame: &Frame) -> SlabCut {
    SlabCut {
        pieces: pieces
            .iter()
            .map(|a| a.mapped(|p| frame.see(p, 1.0)))
            .collect(),
        layers: slab.layers().collect(),
        alignment: slab.settings.alignment,
        elevation: round(slab.settings.elevation - frame.origin[2]),
        order: slab.order,
    }
}

/// Whether an object is of the size of its style, which is all that cuts and is cut.
fn is_plain(scale: f64) -> bool {
    (scale - 1.0).abs() < 1e-9
}
