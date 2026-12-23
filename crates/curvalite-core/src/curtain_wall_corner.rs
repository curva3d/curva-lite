//! Curtain walls that end in one point: which of them share a corner.

use std::collections::BTreeMap;

use crate::curtain_wall::CurtainWall;
use crate::model::Id;
use crate::plan::{Point, add, cross, distance, dot, left_of, scale};

/// Ends that are closer together than this are in one point.
const SAME: f64 = 1e-6;

/// The turns that get a corner, in degrees. At sharper ones OPO's parts go far through each other.
const TURNS: [f64; 2] = [1.0, 90.0];

/// Where the neighbours of a curtain wall go: the one before its start and the one after its end.
pub(crate) type Neighbours = [Option<Point>; 2];

/// The curtain walls that share a corner with another one. The first ends where the second starts,
/// so the front of both is on the same side, and they differ in nothing but their lines.
pub(crate) fn corners(
    walls: &BTreeMap<Id, CurtainWall>,
    long_enough: impl Fn(&CurtainWall) -> bool,
) -> BTreeMap<Id, Neighbours> {
    let mut found: BTreeMap<Id, Neighbours> = BTreeMap::new();
    for first in walls.values() {
        let near = SAME * first.scale;
        let is_here = |p: Point| distance(p, first.end) < near;
        let others = walls.values().filter(|w| w.id != first.id);
        let mut others = others.filter(|w| is_here(w.start) || is_here(w.end));
        let (Some(second), None) = (others.next(), others.next()) else {
            continue;
        };
        if is_here(second.start)
            && are_alike(first, second)
            && long_enough(first)
            && long_enough(second)
        {
            found.entry(first.id).or_default()[1] = Some(second.direction());
            found.entry(second.id).or_default()[0] = Some(first.direction());
        }
    }
    found
}

fn are_alike(a: &CurtainWall, b: &CurtainWall) -> bool {
    let (s, t) = (&a.settings, &b.settings);
    let (from, to) = (a.direction(), b.direction());
    let turn = cross(from, to).atan2(dot(from, to)).to_degrees().abs();
    let same = |a: f64, b: f64| (a - b).abs() < SAME;
    (TURNS[0] - SAME..=TURNS[1] + SAME).contains(&turn)
        // Leaning walls do not meet on an upright mitre.
        && s.lean == 0.0
        && t.lean == 0.0
        && a.scale == b.scale
        && a.style == b.style
        && s.alignment == t.alignment
        && same(s.alignment_offset, t.alignment_offset)
        && same(s.elevation, t.elevation)
        && same(a.height(), b.height())
}

/// The corner of two lines that meet here, when both are moved this far to their left.
pub(crate) fn mitre(corner: Point, from: Point, to: Point, left: f64) -> Point {
    let way = add(left_of(from), left_of(to));
    add(corner, scale(way, left / (1.0 + dot(from, to))))
}
