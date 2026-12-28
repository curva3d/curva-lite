//! Which objects lie on a guide, and what moving the guide does to them. Nothing is saved about
//! it: what lies on a guide when it moves goes along, also when the guide was drawn after it.

use std::collections::BTreeSet;

use serde::Deserialize;

use crate::apply::apply;
use crate::edit::Edit;
use crate::furniture::FurnitureKind;
use crate::guide::{Guide, Holds};
use crate::model::{End, Id, Model};
use crate::plan::{Point, flat, offset};
use crate::{Result, Transform, rules};

/// A plain Rhino object: the corners of its edges, in the model.
#[derive(Debug, Clone, PartialEq, Deserialize)]
pub struct PlainObject {
    /// Id.
    pub id: Id,
    /// Its corners.
    pub points: Vec<[f64; 3]>,
}

/// A point of an object that moves without the rest of it, so that the object is stretched.
#[derive(Debug, Clone, Copy, PartialEq)]
enum Grip {
    WallEnd(End),
    CurtainWallEnd(End),
    BeamEnd(End),
    SlabCorner(usize, usize),
    RoofCorner(usize),
    RailingPoint(usize),
}

/// What lies on guides that move.
#[derive(Debug, Default)]
struct Followers {
    /// What moves as a whole.
    whole: BTreeSet<Id>,
    /// Points that move alone, with where they are.
    grips: Vec<(Id, Grip, [f64; 3])>,
}

/// The guides that move, and that let what lies on them go along.
struct Moving<'a>(Vec<&'a Guide>);

impl<'a> Moving<'a> {
    fn new(model: &'a Model, ids: &[Id]) -> Moving<'a> {
        let guides = ids.iter().filter_map(|id| model.guides.get(id));
        Moving(guides.filter(|g| g.settings.enabled).collect())
    }

    /// Whether a point lies on one of the guides that hold this kind of object.
    fn holds(&self, kind: fn(&Holds) -> bool, p: Point) -> bool {
        self.0.iter().any(|g| {
            let (away, _) = g.nearest(p);
            kind(&g.style.holds) && away <= g.style.snap_radius * g.scale
        })
    }

    /// Which of the points lie on a guide.
    fn on(&self, kind: fn(&Holds) -> bool, points: &[Point]) -> Vec<bool> {
        points.iter().map(|p| self.holds(kind, *p)).collect()
    }
}

/// Whether all of an object goes along, some points of it, or nothing.
enum Lies {
    Whole,
    Ends(Vec<usize>),
}

/// All points on a guide is all of it; some is a stretch.
fn lies(on: &[bool]) -> Lies {
    if !on.is_empty() && on.iter().all(|o| *o) {
        Lies::Whole
    } else {
        Lies::Ends(
            on.iter()
                .enumerate()
                .filter(|o| *o.1)
                .map(|o| o.0)
                .collect(),
        )
    }
}

fn end(i: usize) -> End {
    if i == 0 { End::Start } else { End::End }
}

/// The objects that lie on the moving guides, except those that move anyway or were let go.
fn followers(model: &Model, ids: &[Id], free: &[Id]) -> Followers {
    let moving = Moving::new(model, ids);
    let mut out = Followers::default();
    if moving.0.is_empty() {
        return out;
    }
    let skip = |id: &Id| ids.contains(id) || free.contains(id);
    walls(model, &moving, &skip, &mut out);
    for wall in model.curtain_walls.values().filter(|w| !skip(&w.id)) {
        let on = moving.on(|h| h.curtain_walls, &[wall.start, wall.end]);
        let z = wall.settings.elevation;
        let grip = |i: usize| {
            (
                Grip::CurtainWallEnd(end(i)),
                lift([wall.start, wall.end][i], z),
            )
        };
        add(&mut out, wall.id, lies(&on), grip);
    }
    for member in model.members.values().filter(|m| !skip(&m.id)) {
        let ends = member.ends();
        if member.end.is_none() {
            if moving.holds(|h| h.columns, member.start) {
                out.whole.insert(member.id);
            }
            continue;
        }
        let on = moving.on(|h| h.beams, &ends.map(flat));
        add(&mut out, member.id, lies(&on), |i| {
            (Grip::BeamEnd(end(i)), ends[i])
        });
    }
    for stair in model.stairs.values().filter(|s| !skip(&s.id)) {
        // Its steps decide how long it is, so it is never stretched.
        let points: Vec<Point> = stair
            .points()
            .unwrap_or_default()
            .into_iter()
            .map(flat)
            .collect();
        if moving.on(|h| h.stairs, &points).contains(&true) {
            out.whole.insert(stair.id);
        }
    }
    for railing in model.railings.values().filter(|r| !skip(&r.id)) {
        let points = railing.points();
        let on = moving.on(
            |h| h.railings,
            &points.iter().map(|p| flat(*p)).collect::<Vec<_>>(),
        );
        add(&mut out, railing.id, lies(&on), |i| {
            (Grip::RailingPoint(i), points[i])
        });
    }
    point_objects(model, &moving, &skip, &mut out);
    spaces(model, &moving, &skip, &mut out);
    slabs(model, &moving, &skip, &mut out);
    roofs(model, &moving, &skip, &mut out);
    out
}

/// Furniture, elements and annotations stand on a point, so they go along as a whole.
fn point_objects(model: &Model, moving: &Moving, skip: &dyn Fn(&Id) -> bool, out: &mut Followers) {
    for item in model.furniture.values().filter(|f| !skip(&f.id)) {
        let holds: fn(&Holds) -> bool = match item.kind {
            FurnitureKind::Furniture => |h| h.furniture,
            FurnitureKind::Element => |h| h.elements,
            FurnitureKind::Annotation => |h| h.annotations,
        };
        if moving.holds(holds, flat(item.point)) {
            out.whole.insert(item.id);
        }
    }
}

/// A space with an outline of its own lies on a guide with a corner of its outline, and goes along as a whole. One that is
/// the room around a point follows its walls.
fn spaces(model: &Model, moving: &Moving, skip: &dyn Fn(&Id) -> bool, out: &mut Followers) {
    for space in model.spaces.values().filter(|s| !skip(&s.id)) {
        let (Some(area), None) = (&space.area, space.point) else {
            continue;
        };
        let corners: Vec<Point> = area.rings().flatten().copied().collect();
        if moving.on(|h| h.spaces, &corners).contains(&true) {
            out.whole.insert(space.id);
        }
    }
}

/// A wall lies on a guide with its path or with a side.
fn walls(model: &Model, moving: &Moving, skip: &dyn Fn(&Id) -> bool, out: &mut Followers) {
    for wall in model.walls.values().filter(|w| !skip(&w.id)) {
        let thickness = wall.thickness().unwrap_or(0.0);
        let middle = rules::middle_of_wall(&wall.settings, thickness);
        let (way, length) = (wall.direction(), wall.length());
        let mut on = [false; 2];
        for left in [0.0, middle + thickness / 2.0, middle - thickness / 2.0] {
            let line = [
                offset(wall.start, way, 0.0, left),
                offset(wall.start, way, length, left),
            ];
            let here = moving.on(|h| h.walls, &line);
            if here.iter().all(|o| *o) {
                on = [true; 2];
            }
            on = [on[0] || here[0], on[1] || here[1]];
        }
        let z = wall.settings.elevation;
        let grip = |i: usize| (Grip::WallEnd(end(i)), lift([wall.start, wall.end][i], z));
        add(out, wall.id, lies(&on), grip);
    }
}

/// A slab lies on a guide with an edge or a corner.
fn slabs(model: &Model, moving: &Moving, skip: &dyn Fn(&Id) -> bool, out: &mut Followers) {
    for slab in model.slabs.values().filter(|s| !skip(&s.id)) {
        let corners: Vec<(usize, usize, Point)> = slab
            .rings()
            .enumerate()
            .flat_map(|(r, ring)| ring.iter().enumerate().map(move |(c, p)| (r, c, *p)))
            .collect();
        let on = moving.on(
            |h| h.slabs,
            &corners.iter().map(|c| c.2).collect::<Vec<_>>(),
        );
        let z = slab.settings.elevation;
        let grip = |i: usize| {
            let (ring, corner, p) = corners[i];
            (Grip::SlabCorner(ring, corner), lift(p, z))
        };
        add(out, slab.id, lies(&on), grip);
    }
}

/// A roof lies on a guide with a corner of its rectangle.
fn roofs(model: &Model, moving: &Moving, skip: &dyn Fn(&Id) -> bool, out: &mut Followers) {
    // A roof over an L does not follow: its corners cannot be moved one after the other and keep its arms.
    let roofs = model
        .roofs
        .values()
        .filter(|r| !r.is_composite() && r.area.boundary.len() == 4);
    for roof in roofs.filter(|r| !skip(&r.id)) {
        let corners = &roof.area.boundary;
        let on = moving.on(|h| h.roofs, corners);
        let z = roof.settings.elevation;
        add(out, roof.id, lies(&on), |i| {
            (Grip::RoofCorner(i), lift(corners[i], z))
        });
    }
}

fn lift(p: Point, z: f64) -> [f64; 3] {
    [p[0], p[1], z]
}

fn add(out: &mut Followers, id: Id, lies: Lies, grip: impl Fn(usize) -> (Grip, [f64; 3])) {
    match lies {
        Lies::Whole => {
            out.whole.insert(id);
        }
        Lies::Ends(ends) => {
            out.grips.extend(ends.into_iter().map(|i| {
                let (grip, at) = grip(i);
                (id, grip, at)
            }));
        }
    }
}

/// The edit that moves one point of an object.
fn moved_point(id: Id, grip: Grip, at: [f64; 3], by: &Transform) -> Result<Edit> {
    let to = by.point(at)?;
    Ok(match grip {
        Grip::WallEnd(end) => Edit::MoveWallEnd {
            id,
            end,
            to: flat(to),
        },
        Grip::CurtainWallEnd(end) => Edit::MoveCurtainWallEnd {
            id,
            end,
            to: flat(to),
        },
        Grip::BeamEnd(end) => Edit::MoveMemberEnd { id, end, to },
        Grip::SlabCorner(ring, corner) => Edit::MoveSlabCorner {
            id,
            ring,
            corner,
            to: flat(to),
        },
        Grip::RailingPoint(point) => Edit::MoveRailingPoint { id, point, to },
        Grip::RoofCorner(corner) => Edit::Roof(crate::roof_edit::RoofEdit::MoveRoofCorner {
            id,
            ring: 0,
            corner,
            to: flat(to),
        }),
    })
}

/// Transform objects, and what lies on the guides among them: the whole object, or only the
/// points of it that lie on one.
pub(crate) fn move_with(model: &mut Model, ids: &[Id], by: &Transform, free: &[Id]) -> Result<()> {
    let followers = followers(model, ids, free);
    let mut all: Vec<Id> = ids.to_vec();
    all.extend(followers.whole);
    let mut edits = vec![Edit::Transform {
        ids: all,
        by: by.clone(),
    }];
    for (id, grip, at) in followers.grips {
        edits.push(moved_point(id, grip, at, by)?);
    }
    edits.iter().try_for_each(|e| apply(model, e))
}

impl Model {
    /// The plain Rhino objects that move with these guides: those with a corner on one.
    pub fn plain_on_guides(&self, guides: &[Id], objects: &[PlainObject], free: &[Id]) -> Vec<Id> {
        let moving = Moving::new(self, guides);
        let lies_on = |o: &&PlainObject| {
            let points: Vec<Point> = o.points.iter().map(|p| flat(*p)).collect();
            !free.contains(&o.id) && moving.on(|h| h.others, &points).contains(&true)
        };
        objects.iter().filter(lies_on).map(|o| o.id).collect()
    }
}
