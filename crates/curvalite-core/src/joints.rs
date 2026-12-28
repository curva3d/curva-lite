//! Which beams join. Their ends are square, so a joint is only where no line is drawn.

use std::collections::BTreeMap;

use crate::model::{Id, Model};
use crate::preview::bounds;
use crate::profile::MemberKind;
use crate::rebuild::{BuiltMember, Joint, SAME_EDGE};

type Space = [f64; 3];

/// A beam as a box along its line.
struct Beam<'a> {
    id: Id,
    style: &'a str,
    scale: f64,
    /// The middle of its profile at both ends.
    axis: [Space; 2],
    /// Its directions, and how far it reaches along each from its middle.
    directions: [Space; 3],
    half: Space,
    /// The lowest and highest place in the model along each axis.
    reach: [Space; 2],
}

fn along(a: Space, b: Space) -> f64 {
    a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
}

/// Pairs of beams of the same style where the axis of one reaches into the other.
pub(crate) fn beam_joints(model: &Model, built: &BTreeMap<Id, BuiltMember>) -> Vec<Joint> {
    let beams = built.iter().filter_map(|(id, b)| beam(model, *id, b));
    let mut beams: Vec<Beam> = beams.collect();
    // In this order, only those that overlap along x have to be compared.
    beams.sort_by(|a, b| a.reach[0][0].total_cmp(&b.reach[0][0]));
    let mut joints = Vec::new();
    for (i, a) in beams.iter().enumerate() {
        for b in &beams[i + 1..] {
            let near = SAME_EDGE * a.scale.max(b.scale);
            if b.reach[0][0] > a.reach[1][0] + near {
                break;
            }
            if a.style == b.style && a.overlaps(b, near) && (a.enters(b, near) || b.enters(a, near))
            {
                let mut walls = [a.id, b.id];
                walls.sort();
                joints.push(Joint { walls, near });
            }
        }
    }
    joints.sort_by_key(|j| j.walls);
    joints
}

fn beam<'a>(model: &'a Model, id: Id, built: &BuiltMember) -> Option<Beam<'a>> {
    let member = model.members.get(&id)?;
    let shape = built.shape.as_ref().as_ref().ok()?;
    if member.kind != MemberKind::Beam {
        return None;
    }
    let [low, high] = bounds(&shape.solid)?.map(|p| p.map(|v| v * built.scale));
    let middle = [0, 1, 2].map(|i| f64::midpoint(low[i], high[i]));
    let half = [0, 1, 2].map(|i| (high[i] - low[i]) / 2.0);
    let directions = built.frame.directions();
    let place = |x: f64| built.frame.in_model([x, middle[1], middle[2]]);
    let centre = place(middle[0]);
    let far = |i: usize| {
        (0..3)
            .map(|d| directions[d][i].abs() * half[d])
            .sum::<f64>()
    };
    Some(Beam {
        id,
        style: &member.settings.style,
        scale: built.scale,
        axis: [place(low[0]), place(high[0])],
        directions,
        half,
        reach: [-1.0, 1.0].map(|way| [0, 1, 2].map(|i| centre[i] + way * far(i))),
    })
}

impl Beam<'_> {
    fn overlaps(&self, other: &Beam, near: f64) -> bool {
        (0..3).all(|i| {
            self.reach[0][i] <= other.reach[1][i] + near
                && other.reach[0][i] <= self.reach[1][i] + near
        })
    }

    /// Whether its axis touches or enters another beam.
    fn enters(&self, other: &Beam, near: f64) -> bool {
        let [p, q] = other.axis;
        let centre = [0, 1, 2].map(|i| f64::midpoint(p[i], q[i]));
        // The part of the axis, from 0 to 1, that is between each pair of sides.
        let (mut from, mut to) = (0.0_f64, 1.0_f64);
        for (way, half) in other.directions.iter().zip(other.half) {
            let away = |p: Space| along([0, 1, 2].map(|i| p[i] - centre[i]), *way);
            let (a, b) = (away(self.axis[0]), away(self.axis[1]));
            let limit = half + near;
            if (b - a).abs() > 1e-12 {
                let (p, q) = ((-limit - a) / (b - a), (limit - a) / (b - a));
                (from, to) = (from.max(p.min(q)), to.min(p.max(q)));
            } else if a.abs() > limit {
                return false;
            }
        }
        from <= to
    }
}

/// Pairs of level slabs of one style and height that share an edge in plan. Where their layers look the same, no line
/// is drawn between them (docs/behaviour/09 and 27).
pub(crate) fn slab_joints(model: &Model) -> Vec<Joint> {
    let slabs: Vec<&crate::slab::Slab> = model
        .slabs
        .values()
        .filter(|s| s.settings.slope.is_none())
        .collect();
    let mut joints = Vec::new();
    for (i, a) in slabs.iter().enumerate() {
        for b in &slabs[i + 1..] {
            let near = SAME_EDGE * a.scale.max(b.scale);
            let same_height = (a.settings.elevation - b.settings.elevation).abs() <= near;
            if a.settings.style == b.settings.style && same_height && shares_edge(a, b, near) {
                let mut walls = [a.id, b.id];
                walls.sort();
                joints.push(Joint { walls, near });
            }
        }
    }
    joints.sort_by_key(|j| j.walls);
    joints
}

/// Whether an edge of one slab lies along an edge of the other, overlapping by more than `near`.
fn shares_edge(a: &crate::slab::Slab, b: &crate::slab::Slab, near: f64) -> bool {
    a.pieces().any(|pa| {
        crate::area::edges(&pa.boundary).any(|[p, q]| {
            b.pieces().any(|pb| {
                crate::area::edges(&pb.boundary).any(|[r, s]| on_one_line(p, q, r, s, near))
            })
        })
    })
}

/// Whether two edges lie along one line, within `near`, and overlap by more than `near`.
fn on_one_line(p: [f64; 2], q: [f64; 2], r: [f64; 2], s: [f64; 2], near: f64) -> bool {
    let (dx, dy) = (q[0] - p[0], q[1] - p[1]);
    let len = dx.hypot(dy);
    if len <= near {
        return false;
    }
    let off = |x: [f64; 2]| ((x[0] - p[0]) * dy - (x[1] - p[1]) * dx).abs() / len;
    let along = |x: [f64; 2]| ((x[0] - p[0]) * dx + (x[1] - p[1]) * dy) / len;
    if off(r) > near || off(s) > near {
        return false;
    }
    let (lo, hi) = (
        along(r).min(along(s)).max(0.0),
        along(r).max(along(s)).min(len),
    );
    hi - lo > near
}
