//! Corner cleanup: which wall ends meet, and where. OPO joins walls whose lines already meet,
//! so this module lengthens or shortens a copy of each line until they do. The drawn lines
//! never change.
//!
//! An end joins when it is no further from another wall's drawn line than both cleanup radii
//! together:
//!
//! - **side**: the other wall runs past, so only this end moves;
//! - **corner**: an end of the other wall is equally near to this wall, so both ends move to
//!   the point where the lines cross.

use std::collections::{BTreeMap, BTreeSet};

use rayon::prelude::*;
use rstar::{AABB, RTree, primitives::GeomWithData, primitives::Rectangle};

use crate::model::Wall;
use crate::plan::{
    Point, add, cross, crossing, distance, dot, nearest_on_segment, offset, scale, sub,
};
use crate::{Result, rules};

/// How near ends must be for OPO to join them, with some room to spare (OPO allows 1 mm).
const MEET: f64 = 5e-4;
/// Third ends this near to a corner go exactly to it. OPO does that itself for ends up to 1 mm
/// apart. A little further away, they would run against a wall of the corner and leave slivers.
const SAME_CORNER: f64 = 1.5e-3;
/// The sine of the angle below which two walls meet sharply (30 degrees).
const SHARP: f64 = 0.5;
/// The shortest a wall may become.
const SHORTEST: f64 = 0.01;

/// What cleanup needs of a wall.
#[derive(Debug, Clone)]
pub struct WallLine {
    /// Start of the drawn line.
    pub start: Point,
    /// Direction of the drawn line.
    pub direction: Point,
    /// Length of the drawn line.
    pub length: f64,
    /// Distance from the line to the middle of the wall, positive to the left.
    pub middle: f64,
    /// Thickness.
    pub thickness: f64,
    /// Cleanup radius.
    pub radius: f64,
    /// Maximum extension.
    pub extension: f64,
    /// Bottom and top.
    pub heights: (f64, f64),
}

/// The middle line of a wall after cleanup.
#[derive(Debug, Clone, Copy, PartialEq)]
pub struct CleanLine {
    /// Its ends.
    pub ends: [Point; 2],
    /// How far the wall's corners may reach past its ends.
    pub reach: f64,
}

/// One end of a wall: its index and 0 for the start or 1 for the end.
type Node = (usize, usize);

/// An end that meets another wall's line.
#[derive(Debug, Clone, Copy)]
struct Meeting {
    other: usize,
    /// The distance this end moves outwards along its line.
    extension: f64,
    /// Where the other line is met, along that line.
    along: f64,
    /// The meeting point on the middle lines.
    point: Point,
}

impl WallLine {
    /// Read a wall.
    pub fn new(wall: &Wall) -> Result<WallLine> {
        let (s, thickness) = (&wall.settings, wall.thickness()?);
        Ok(WallLine {
            start: wall.start,
            direction: wall.direction(),
            length: wall.length(),
            middle: rules::middle_of_wall(s, thickness),
            thickness,
            radius: s.cleanup_radius.unwrap_or(thickness / 2.0),
            extension: s.maximum_extension,
            heights: (s.elevation, s.elevation + wall.height()?),
        })
    }

    /// The same wall, seen this many times larger.
    pub fn enlarged(self, by: f64) -> WallLine {
        WallLine {
            start: scale(self.start, by),
            direction: self.direction,
            length: self.length * by,
            middle: self.middle * by,
            thickness: self.thickness * by,
            radius: self.radius * by,
            extension: self.extension * by,
            heights: (self.heights.0 * by, self.heights.1 * by),
        }
    }

    /// An end of the drawn line.
    fn end(&self, e: usize) -> Point {
        add(self.start, scale(self.direction, self.along(e)))
    }

    fn along(&self, e: usize) -> f64 {
        if e == 0 { 0.0 } else { self.length }
    }

    /// The direction out of the wall at an end.
    fn outwards(&self, e: usize) -> Point {
        scale(self.direction, if e == 0 { -1.0 } else { 1.0 })
    }

    /// The middle line with no cleanup.
    fn middle_line(&self) -> [Point; 2] {
        [0.0, self.length].map(|a| offset(self.start, self.direction, a, self.middle))
    }

    fn distance_to(&self, p: Point) -> f64 {
        nearest_on_segment(p, self.start, self.end(1)).1
    }

    /// Whether an end may move outwards this far. Moving inwards may not use up the wall.
    fn allows(&self, extension: f64) -> bool {
        extension.abs() <= self.extension + 1e-9 && extension > SHORTEST - self.length
    }
}

/// Where the end `node` meets the line of wall `other`, if it may go there.
fn meeting(walls: &[WallLine], (i, e): Node, other: usize) -> Option<Meeting> {
    let (a, b) = (&walls[i], &walls[other]);
    let out = a.outwards(e);
    let (extension, along) = crossing(a.end(e), out, b.start, b.direction)?;
    if !a.allows(extension) {
        return None;
    }
    let shifted = |w: &WallLine, p: Point| offset(p, w.direction, 0.0, w.middle);
    let from = shifted(a, a.end(e));
    let (middle, _) = crossing(from, out, shifted(b, b.start), b.direction)?;
    // Walls folded back on each other meet far away when their line is not in the middle.
    if (middle - extension).abs() > 2.0 * (a.thickness + b.thickness) {
        return None;
    }
    Some(Meeting {
        other,
        extension,
        along,
        point: add(from, scale(out, middle)),
    })
}

/// Where two ends of walls in one line meet: halfway between them.
fn meeting_in_line(walls: &[WallLine], a: Node, b: Node) -> Option<Point> {
    let (wa, wb) = (&walls[a.0], &walls[b.0]);
    let (pa, pb) = (wa.end(a.1), wb.end(b.1));
    let (oa, ob) = (wa.outwards(a.1), wb.outwards(b.1));
    let gap = dot(sub(pb, pa), oa);
    let aside = cross(oa, sub(pb, pa)).abs();
    let middles = wa.middle_line()[a.1];
    let others = wb.middle_line()[b.1];
    let middle_aside = cross(oa, sub(others, middles)).abs();
    let fits = dot(oa, ob) < 0.0
        && aside <= MEET
        && middle_aside <= MEET
        && wa.allows(gap / 2.0)
        && wb.allows(gap / 2.0);
    fits.then(|| add(middles, scale(oa, gap / 2.0)))
}

/// The walls near each wall end, found quickly among many walls.
struct Nearby(RTree<GeomWithData<Rectangle<Point>, usize>>);

impl Nearby {
    fn new(lines: impl Iterator<Item = [Point; 2]>) -> Nearby {
        Nearby(RTree::bulk_load(
            lines
                .enumerate()
                .map(|(i, l)| GeomWithData::new(Rectangle::from_corners(l[0], l[1]), i))
                .collect(),
        ))
    }

    /// The lines whose box comes within `margin` of the box around `a` and `b`, in order.
    fn find(&self, [a, b]: [Point; 2], margin: f64) -> Vec<usize> {
        let low = [a[0].min(b[0]) - margin, a[1].min(b[1]) - margin];
        let high = [a[0].max(b[0]) + margin, a[1].max(b[1]) + margin];
        let mut found: Vec<usize> = self
            .0
            .locate_in_envelope_intersecting(&AABB::from_corners(low, high))
            .map(|g| g.data)
            .collect();
        found.sort_unstable();
        found
    }
}

/// What each end does: meets the side of a wall, or forms a corner with other ends.
#[derive(Default)]
struct Joins {
    sides: BTreeMap<Node, Meeting>,
    corners: BTreeMap<Node, BTreeSet<Node>>,
}

/// The end of `other` that forms a corner with `node`, if there is one.
fn corner_end(walls: &[WallLine], node: Node, other: usize, m: Option<Meeting>) -> Option<Node> {
    let w = &walls[other];
    let most = rules::joining_distance(w.radius, walls[node.0].radius);
    (0..2)
        .filter(|f| walls[node.0].distance_to(w.end(*f)) <= most)
        .filter_map(|f| match m {
            Some(m) => {
                let out = (m.along - w.along(f)) * if f == 0 { -1.0 } else { 1.0 };
                w.allows(out).then_some((out.abs(), (other, f)))
            }
            None => meeting_in_line(walls, node, (other, f))
                .map(|_| (distance(walls[node.0].end(node.1), w.end(f)), (other, f))),
        })
        .min_by(|a, b| a.0.total_cmp(&b.0))
        .map(|(_, n)| n)
}

/// Fewer walls than this are gone through on one core: handing them out takes longer than the work.
const ONE_CORE: usize = 512;

/// Each of the items made into something, in their order: on all cores when there are many.
pub(crate) fn each<I: Send, T: Send>(
    items: Vec<I>,
    make: impl Fn(usize, I) -> T + Sync + Send,
) -> Vec<T> {
    if items.len() < ONE_CORE {
        let made = items.into_iter().enumerate();
        made.map(|(i, item)| make(i, item)).collect()
    } else {
        let made = items.into_par_iter().enumerate();
        made.map(|(i, item)| make(i, item)).collect()
    }
}

/// What the two ends of one wall do: the ends it forms a corner with, and the side it meets.
type Ends = [(BTreeSet<Node>, Option<Meeting>); 2];

fn joins_of(walls: &[WallLine], nearby: &Nearby, i: usize, widest: f64) -> Ends {
    let w = &walls[i];
    [0, 1].map(|e| {
        let p = w.end(e);
        let mut corners = BTreeSet::new();
        let mut side: Option<Meeting> = None;
        for other in nearby.find([p, p], rules::joining_distance(w.radius, widest)) {
            let o = &walls[other];
            if other == i
                || !rules::join_in_height(w.heights, o.heights)
                || o.distance_to(p) > rules::joining_distance(w.radius, o.radius)
            {
                continue;
            }
            let m = meeting(walls, (i, e), other);
            if let Some(f) = corner_end(walls, (i, e), other, m) {
                corners.insert(f);
            } else if let Some(m) = m {
                let on_wall = m.along >= -MEET && m.along <= o.length + MEET;
                let nearer = side.is_none_or(|s| m.extension.abs() < s.extension.abs());
                if on_wall && nearer {
                    side = Some(m);
                }
            }
        }
        (corners, side)
    })
}

fn find_joins(walls: &[WallLine], nearby: &Nearby) -> Joins {
    let widest = walls.iter().map(|w| w.radius).fold(0.0, f64::max);
    // Each wall by itself.
    let all: Vec<usize> = (0..walls.len()).collect();
    let all = each(all, |_, i| joins_of(walls, nearby, i, widest));
    let mut joins = Joins::default();
    for (i, ends) in all.into_iter().enumerate() {
        for (e, (corners, side)) in ends.into_iter().enumerate() {
            if !corners.is_empty() {
                joins.corners.insert((i, e), corners);
            }
            if let Some(m) = side {
                joins.sides.insert((i, e), m);
            }
        }
    }
    joins
}

/// The ends that meet in one corner, each group in order. An end that meets a side is not in
/// a corner.
fn corner_groups(joins: &Joins) -> Vec<Vec<Node>> {
    let linked = |a: &Node, b: &Node| {
        joins.corners.get(b).is_some_and(|c| c.contains(a)) && !joins.sides.contains_key(b)
    };
    let mut seen = BTreeSet::new();
    let mut groups = Vec::new();
    for first in joins.corners.keys() {
        if joins.sides.contains_key(first) || !seen.insert(*first) {
            continue;
        }
        let mut group = vec![*first];
        let mut next = 0;
        while let Some(node) = group.get(next).copied() {
            next += 1;
            for other in &joins.corners[&node] {
                if linked(&node, other)
                    && !group.iter().any(|g| g.0 == other.0)
                    && seen.insert(*other)
                {
                    group.push(*other);
                }
            }
        }
        if group.len() > 1 {
            group.sort_unstable();
            groups.push(group);
        }
    }
    groups
}

/// Move the ends of a corner to one point. With three or more walls that do not all cross in
/// one point, two walls make the corner and the others run against one of them.
fn make_corner(walls: &[WallLine], group: &[Node], lines: &mut [CleanLine]) {
    let pairs = || {
        group
            .iter()
            .enumerate()
            .flat_map(|(k, a)| group[k + 1..].iter().map(move |b| (*a, *b)))
    };
    let angled = pairs().find_map(|(a, b)| Some((a, b, meeting(walls, a, b.0)?.point)));
    let Some((a, b, point)) =
        angled.or_else(|| pairs().find_map(|(a, b)| Some((a, b, meeting_in_line(walls, a, b)?))))
    else {
        return;
    };
    let mut joined = vec![a, b];
    for &(i, e) in group {
        if (i, e) == a || (i, e) == b {
            lines[i].ends[e] = point;
            continue;
        }
        let (w, from) = (&walls[i], walls[i].middle_line()[e]);
        let out = w.outwards(e);
        let onto = add(from, scale(out, dot(sub(point, from), out)));
        // The meeting point must be on the wall it runs against, not past the corner.
        let against = [a, b].iter().find_map(|n| {
            let m = meeting(walls, (i, e), n.0)?;
            let far = walls[n.0].middle_line()[1 - n.1];
            (nearest_on_segment(m.point, far, point).1 <= SAME_CORNER).then_some(m)
        });
        let against = against.map_or(from, |m| m.point);
        let same = |p: Point| distance(p, point) <= SAME_CORNER;
        if same(onto) || same(against) {
            lines[i].ends[e] = point;
            joined.push((i, e));
        } else {
            lines[i].ends[e] = against;
        }
    }
    for &(i, e) in &joined {
        let reach = joined
            .iter()
            .filter(|n| n.0 != i)
            .map(|&(j, f)| corner_reach(&walls[i], e, &walls[j], f))
            .fold(0.0, f64::max);
        lines[i].reach = lines[i].reach.max(reach);
    }
}

/// How far the outer point of a mitre is past the end of the middle line. OPO stops it at the
/// thickness of both walls together.
fn corner_reach(a: &WallLine, e: usize, b: &WallLine, f: usize) -> f64 {
    let (u, v) = (a.outwards(e), b.outwards(f));
    let half_angle = cross(u, v).abs().atan2(dot(u, v)) / 2.0;
    let most = a.thickness + b.thickness;
    (a.thickness / 2.0 / half_angle.tan().max(1e-9)).min(most)
}

/// Clean up the corners of all walls. The result has one line for each wall, in order.
pub fn clean(walls: &[WallLine]) -> Vec<CleanLine> {
    let mut lines: Vec<CleanLine> = walls
        .iter()
        .map(|w| CleanLine {
            ends: w.middle_line(),
            reach: 0.0,
        })
        .collect();
    let nearby = Nearby::new(walls.iter().map(|w| [w.start, w.end(1)]));
    let joins = find_joins(walls, &nearby);
    for group in corner_groups(&joins) {
        make_corner(walls, &group, &mut lines);
    }
    let corners = lines.clone();
    for (&(i, e), m) in &joins.sides {
        let [a, b] = corners[m.other].ends;
        if nearest_on_segment(m.point, a, b).1 <= MEET {
            lines[i].ends[e] = m.point;
            let (w, other) = (&walls[i], &walls[m.other]);
            // OPO runs the end on into the other wall. At a sharp angle it can come out again.
            if cross(w.direction, other.direction).abs() < SHARP {
                lines[i].reach = lines[i].reach.max(w.thickness + other.thickness);
            }
        }
    }
    for (w, line) in walls.iter().zip(&mut lines) {
        if dot(sub(line.ends[1], line.ends[0]), w.direction) < SHORTEST {
            line.ends = w.middle_line();
        }
    }
    lines
}

/// How far the tip of a corner of this wall can reach past the end of its middle line. Two walls
/// that meet at a sharp angle make a mitre whose tip goes a long way (a wall of half
/// thickness `h` at an angle of 26° with another one reaches over 4 `h`), and a wall that is
/// beside that tip is in its way although it does not touch either of the two. The tip never
/// goes past the length of a wall.
fn tips(walls: &[WallLine], lines: &[CleanLine], nearby: &Nearby) -> Vec<f64> {
    let widest = walls.iter().map(|w| w.thickness).fold(0.0, f64::max);
    let reach = lines.iter().map(|l| l.reach).fold(0.0, f64::max);
    each((0..walls.len()).collect(), |_, i: usize| {
        let (w, l) = (&walls[i], &lines[i]);
        let most = (w.thickness + widest) / 2.0 + l.reach + reach + MEET;
        let mut tip: f64 = 0.0;
        for j in nearby.find(l.ends, most).into_iter().filter(|&j| j != i) {
            let (o, m) = (&walls[j], &lines[j]);
            if !rules::join_in_height(w.heights, o.heights) {
                continue;
            }
            let touch = (w.thickness + o.thickness) / 2.0 + l.reach + m.reach + MEET;
            let ends = l
                .ends
                .iter()
                .flat_map(|&a| m.ends.iter().map(move |&b| crate::plan::distance(a, b)));
            if ends.fold(f64::MAX, f64::min) > touch {
                continue;
            }
            let (d, e) = (unit(l.ends), unit(m.ends));
            let sin = (d[0] * e[1] - d[1] * e[0]).abs();
            if sin < 1e-9 {
                continue;
            }
            // The tip lies at about half the sum of the thicknesses over the sine; twice that is safe.
            let bound = (w.thickness + o.thickness) / sin;
            tip = tip.max(bound.min(w.length));
        }
        tip
    })
}

fn unit(line: [Point; 2]) -> Point {
    let (dx, dy) = (line[1][0] - line[0][0], line[1][1] - line[0][1]);
    let length = dx.hypot(dy);
    if length == 0.0 {
        [1.0, 0.0]
    } else {
        [dx / length, dy / length]
    }
}

/// For each wall, the walls that may touch it and overlap it in height, itself included, in
/// order. A wall is near also when it lies in the way of the tip of a sharp corner.
pub fn neighbours(walls: &[WallLine], lines: &[CleanLine]) -> Vec<Vec<usize>> {
    let nearby = Nearby::new(lines.iter().map(|l| l.ends));
    let widest = walls.iter().map(|w| w.thickness).fold(0.0, f64::max);
    let reach = lines.iter().map(|l| l.reach).fold(0.0, f64::max);
    let tip = tips(walls, lines, &nearby);
    let longest = tip.iter().copied().fold(0.0, f64::max);
    each(
        walls.iter().zip(lines).collect(),
        |i, (w, l): (&WallLine, &CleanLine)| {
            let most = (w.thickness + widest) / 2.0 + l.reach + reach + tip[i] + longest + MEET;
            let mut near = nearby.find(l.ends, most);
            near.retain(|&j| {
                let o = &walls[j];
                let touch = (w.thickness + o.thickness) / 2.0
                    + l.reach
                    + lines[j].reach
                    + tip[i]
                    + tip[j]
                    + MEET;
                j == i
                    || rules::join_in_height(w.heights, o.heights)
                        && crate::plan::segment_distance(l.ends, lines[j].ends) <= touch
            });
            near
        },
    )
}

/// Whether cleanup joined two walls that overlap in height: their middle lines meet. Walls that
/// only lie against each other do not join.
pub fn are_joined(a: &CleanLine, b: &CleanLine) -> bool {
    crate::plan::segment_distance(a.ends, b.ends) <= SAME_CORNER
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::model::{Alignment, Id};

    fn wall(start: Point, end: Point) -> Wall {
        Wall::new(Id::nil(), start, end)
    }

    fn cleaned(walls: &[Wall]) -> Vec<[Point; 2]> {
        let lines: Vec<_> = walls.iter().map(|w| WallLine::new(w).unwrap()).collect();
        clean(&lines).iter().map(|l| l.ends).collect()
    }

    fn near(a: Point, b: Point) {
        assert!(distance(a, b) < 1e-9, "{a:?} is not {b:?}");
    }

    #[test]
    fn a_gap_within_the_radius_closes_to_a_corner() {
        let l = cleaned(&[wall([0.0, 0.0], [3.95, 0.0]), wall([4.0, 0.08], [4.0, 3.0])]);
        near(l[0][1], [4.0, 0.0]);
        near(l[1][0], [4.0, 0.0]);
        near(l[1][1], [4.0, 3.0]);
    }

    #[test]
    fn a_gap_beyond_the_radius_stays() {
        let walls = [wall([0.0, 0.0], [3.69, 0.0]), wall([4.0, -2.0], [4.0, 3.0])];
        near(cleaned(&walls)[0][1], [3.69, 0.0]);
        let mut wide = walls;
        wide[0].settings.cleanup_radius = Some(0.25);
        near(cleaned(&wide)[0][1], [4.0, 0.0]);
        wide[0].settings.maximum_extension = 0.1;
        near(cleaned(&wide)[0][1], [3.69, 0.0]);
    }

    #[test]
    fn an_end_against_a_side_moves_alone() {
        let l = cleaned(&[wall([0.0, 0.0], [4.0, 0.0]), wall([2.0, 0.1], [2.0, 3.0])]);
        near(l[0][0], [0.0, 0.0]);
        near(l[0][1], [4.0, 0.0]);
        near(l[1][0], [2.0, 0.0]);
    }

    #[test]
    fn walls_at_other_heights_do_not_join() {
        let mut walls = [wall([0.0, 0.0], [3.95, 0.0]), wall([4.0, 0.0], [4.0, 3.0])];
        walls[1].settings.elevation = 2.7;
        near(cleaned(&walls)[0][1], [3.95, 0.0]);
        walls[1].settings.elevation = 2.6;
        near(cleaned(&walls)[0][1], [4.0, 0.0]);
    }

    #[test]
    fn walls_in_one_line_meet_halfway() {
        let l = cleaned(&[wall([0.0, 0.0], [2.0, 0.0]), wall([2.1, 0.0], [4.0, 0.0])]);
        near(l[0][1], [2.05, 0.0]);
        near(l[1][0], [2.05, 0.0]);
    }

    #[test]
    fn aligned_walls_meet_on_their_middles() {
        let mut walls = [wall([0.0, 0.0], [4.0, 0.0]), wall([4.0, 0.0], [4.0, 3.0])];
        for w in &mut walls {
            w.settings.alignment = Alignment::Left;
        }
        // The walls lie to the right of their lines: below the first and beyond the second.
        let l = cleaned(&walls);
        near(l[0][1], [4.15, -0.15]);
        near(l[1][0], [4.15, -0.15]);
    }

    #[test]
    fn three_ends_meet_in_one_point() {
        let l = cleaned(&[
            wall([0.0, 0.0], [1.97, 0.0]),
            wall([2.05, 0.0], [4.0, 0.0]),
            wall([2.0, 0.05], [2.0, 3.0]),
        ]);
        for p in [l[0][1], l[1][0], l[2][0]] {
            near(p, [2.0, 0.0]);
        }
    }

    #[test]
    fn a_wall_shorter_than_the_radius_survives() {
        for l in cleaned(&[
            wall([0.0, 0.0], [0.05, 0.0]),
            wall([0.0, 0.0], [0.0, 3.0]),
            wall([0.05, 0.0], [0.05, 3.0]),
        ]) {
            assert!(distance(l[0], l[1]) >= SHORTEST);
        }
    }
}
