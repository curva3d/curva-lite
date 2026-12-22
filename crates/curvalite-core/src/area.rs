//! Areas in plan with straight edges and holes: what can be one, and adding and subtracting them.

use geo::{
    Area as _, BooleanOps, Centroid, Contains, InteriorPoint, LineString, MultiPolygon, Polygon,
};
use rstar::{AABB, RTree, primitives::GeomWithData, primitives::Rectangle};
use serde::{Deserialize, Serialize};

use crate::model::check_place_at;
use crate::plan::{
    Point, add, cross, distance, left_of, nearest_on_segment, scale, segment_distance, sub, unit,
};
use crate::{Error, Result};

/// Corners closer than this are the same, and edges closer than this touch: a tenth of a
/// millimetre, for an object of an ordinary size.
pub(crate) const SAME: f64 = 1e-4;
/// A point that is no further than this from the line between its neighbours is not a corner.
const STRAIGHT: f64 = 1e-6;
/// The smallest area: a square centimetre.
pub(crate) const SMALLEST: f64 = 1e-4;

/// Corners joined by straight edges. The last one joins the first.
pub type Ring = Vec<Point>;

/// An area with holes.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
pub struct Area {
    /// Its outer edge.
    pub boundary: Ring,
    /// The edges of its holes.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub holes: Vec<Ring>,
}

impl Area {
    /// Its outer edge and those of its holes.
    pub fn rings(&self) -> impl Iterator<Item = &Ring> {
        std::iter::once(&self.boundary).chain(&self.holes)
    }

    /// The same, to change them.
    pub fn rings_mut(&mut self) -> impl Iterator<Item = &mut Ring> {
        std::iter::once(&mut self.boundary).chain(&mut self.holes)
    }

    /// Every edge moved by a function of its corners.
    pub(crate) fn mapped(&self, to: impl Fn(Point) -> Point) -> Area {
        let mut area = self.clone();
        area.rings_mut().flatten().for_each(|p| *p = to(*p));
        area
    }

    /// The same area without points that are not corners. `size` is how many times larger than
    /// ordinary it is.
    pub(crate) fn tidied(&self, size: f64) -> Area {
        let mut area = self.clone();
        area.rings_mut().for_each(|r| tidy(r, size));
        area
    }

    /// Whether it is one whole area, whose edges do not cross or touch. `what` is the outer edge,
    /// for the user.
    pub(crate) fn check(&self, what: &str, size: f64) -> Result<()> {
        let all: Vec<f64> = self.rings().flatten().flatten().copied().collect();
        check_place_at(size, &all)?;
        if self.rings().any(|r| r.len() < 3) {
            return Err(Error(format!(
                "The {what} needs at least three corners that are not in one line, seen from above."
            )));
        }
        self.check_edges(what, size)?;
        for (i, hole) in self.holes.iter().enumerate() {
            if !contains(&self.boundary, hole[0]) {
                return Err(Error(format!("A hole must lie inside the {what}.")));
            }
            let others = self.holes.iter().enumerate().filter(|(j, _)| *j != i);
            if others.into_iter().any(|(_, h)| contains(h, hole[0])) {
                return Err(Error::new("A hole cannot lie in another hole."));
            }
        }
        if ring_area(&self.boundary) < SMALLEST * size * size {
            return Err(Error(format!("The {what} is too small.")));
        }
        Ok(())
    }

    fn check_edges(&self, what: &str, size: f64) -> Result<()> {
        let near = SAME * size;
        let edges: Vec<(usize, usize, [Point; 2])> = self
            .rings()
            .enumerate()
            .flat_map(|(r, ring)| edges(ring).enumerate().map(move |(i, e)| (r, i, e)))
            .collect();
        let tree = RTree::bulk_load(
            edges
                .iter()
                .enumerate()
                .map(|(i, e)| GeomWithData::new(Rectangle::from_corners(e.2[0], e.2[1]), i))
                .collect(),
        );
        let lengths: Vec<usize> = self.rings().map(Vec::len).collect();
        for (n, (ring, i, edge)) in edges.iter().enumerate() {
            let low = [0, 1].map(|k| edge[0][k].min(edge[1][k]) - near);
            let high = [0, 1].map(|k| edge[0][k].max(edge[1][k]) + near);
            let around = tree.locate_in_envelope_intersecting(&AABB::from_corners(low, high));
            for (other, j, next) in around.filter(|o| o.data > n).map(|o| &edges[o.data]) {
                let apart = (j + lengths[*ring] - i) % lengths[*ring];
                let touch = match apart {
                    _ if ring != other => segment_distance(*edge, *next) < near,
                    1 => folds(*edge, *next, near),
                    a if a + 1 == lengths[*ring] => folds(*next, *edge, near),
                    _ => segment_distance(*edge, *next) < near,
                };
                if touch {
                    return Err(Error(match (*ring, *other) {
                        (0, 0) => format!("The {what} crosses or touches itself."),
                        (0, _) => format!("A hole crosses or touches the {what}."),
                        (a, b) if a == b => "A hole crosses or touches itself.".into(),
                        _ => "Two holes cross or touch each other.".into(),
                    }));
                }
            }
        }
        Ok(())
    }
}

/// What adding areas to the pieces of an object, or taking them away, leaves of it.
pub(crate) struct Combined {
    /// The pieces that are left. They are the ones from before when nothing changed.
    pub(crate) pieces: Vec<Area>,
    /// Which of the areas touched the object.
    pub(crate) touched: Vec<bool>,
}

/// The pieces with areas added. An area touches when it overlaps a piece or shares an edge with it,
/// directly or through another area. One that does not touch changes nothing. `size` is how many
/// times larger than ordinary everything is.
pub(crate) fn plus(pieces: &[Area], others: &[Area], size: f64) -> Combined {
    let near = SAME * size;
    let Some(ready) = Ready::new(pieces, others, near) else {
        return unchanged(pieces, others);
    };
    let all = ready
        .others
        .iter()
        .fold(ready.own.clone(), |all, o| all.union(o));
    let is_ours = |part: &Polygon| overlaps(&ready.own, &MultiPolygon(vec![part.clone()]), near);
    let kept = MultiPolygon(all.0.into_iter().filter(is_ours).collect());
    let touched = ready.others.iter().map(|o| overlaps(&kept, o, near));
    let touched: Vec<bool> = touched.collect();
    // Each by itself, so that the edges of one do not hide what another adds.
    let adds = |(other, touches): (&MultiPolygon, &bool)| {
        *touches && other.difference(&ready.own).unsigned_area() > near * length(other)
    };
    if !ready.others.iter().zip(&touched).any(adds) {
        return Combined {
            touched,
            ..unchanged(pieces, others)
        };
    }
    Combined {
        pieces: ready.read(&kept, size),
        touched,
    }
}

/// The pieces with areas taken away. An area touches when it overlaps a piece.
pub(crate) fn minus(pieces: &[Area], others: &[Area], size: f64) -> Combined {
    let near = SAME * size;
    let Some(ready) = Ready::new(pieces, others, near) else {
        return unchanged(pieces, others);
    };
    let touched = ready.others.iter().map(|o| overlaps(&ready.own, o, near));
    let touched: Vec<bool> = touched.collect();
    if !touched.contains(&true) {
        return unchanged(pieces, others);
    }
    let taken = ready.others.iter().zip(&touched).filter(|(_, t)| **t);
    let left = taken.fold(ready.own.clone(), |all, (o, _)| all.difference(o));
    Combined {
        pieces: ready.read(&left, size),
        touched,
    }
}

/// Whether pieces of one object lie over each other.
pub(crate) fn any_overlap(pieces: &[Area], size: f64) -> bool {
    let Some(&origin) = pieces.first().and_then(|p| p.boundary.first()) else {
        return false;
    };
    let all: Vec<MultiPolygon> = pieces.iter().map(|p| around_zero(p, origin)).collect();
    let mut pairs = (1..all.len()).flat_map(|b| (0..b).map(move |a| (a, b)));
    pairs.any(|(a, b)| overlaps(&all[a], &all[b], SAME * size))
}

fn unchanged(pieces: &[Area], others: &[Area]) -> Combined {
    Combined {
        pieces: pieces.to_vec(),
        touched: vec![false; others.len()],
    }
}

/// Whether two shapes have more in common than the sliver that two touching edges can leave.
fn overlaps(a: &MultiPolygon, b: &MultiPolygon, near: f64) -> bool {
    a.intersection(b).unsigned_area() > near * length(a).min(length(b))
}

/// The length of all edges.
fn length(of: &MultiPolygon) -> f64 {
    let rings = of.0.iter();
    let rings = rings.flat_map(|p| std::iter::once(p.exterior()).chain(p.interiors()));
    let edges = rings.flat_map(LineString::lines);
    edges
        .map(|l| distance([l.start.x, l.start.y], [l.end.x, l.end.y]))
        .sum()
}

fn around_zero(area: &Area, origin: Point) -> MultiPolygon {
    MultiPolygon(vec![polygon(&area.mapped(|p| sub(p, origin)))])
}

/// Pieces and other areas, as the library needs them.
struct Ready {
    /// What is the zero of all the rest. Near zero the library is most exact.
    origin: Point,
    own: MultiPolygon,
    others: Vec<MultiPolygon>,
    /// The corners that the pieces had.
    known: Vec<Point>,
    /// The corners of everything.
    corners: Vec<Point>,
}

impl Ready {
    fn new(pieces: &[Area], others: &[Area], near: f64) -> Option<Ready> {
        let origin = *pieces.first()?.boundary.first()?;
        let moved = |a: &Area| a.mapped(|p| sub(p, origin));
        let mut own: Vec<Area> = pieces.iter().map(moved).collect();
        let mut others: Vec<Area> = others.iter().map(moved).collect();
        let known = own
            .iter()
            .flat_map(Area::rings)
            .flatten()
            .copied()
            .collect();
        for other in &mut others {
            for piece in &mut own {
                meet(piece, other, near);
            }
        }
        let all = own.iter().chain(&others).flat_map(Area::rings);
        let corners = all.flatten().copied().collect();
        Some(Ready {
            origin,
            own: MultiPolygon(own.iter().map(polygon).collect()),
            others: others
                .iter()
                .map(|o| MultiPolygon(vec![polygon(o)]))
                .collect(),
            known,
            corners,
        })
    }

    /// What an operation left, with the piece that has the first known corner first, so that an
    /// object that only changes at one side keeps its place.
    fn read(&self, left: &MultiPolygon, size: f64) -> Vec<Area> {
        let near = SAME * size;
        let is_real = |r: &Ring| ring_area(r) > near * perimeter(r);
        let ring = |l: &LineString| {
            // The library calculates in whole steps, so corners come back a little moved.
            let exact = |q: Point| {
                let mut near_q = self
                    .corners
                    .iter()
                    .filter(|c| distance(**c, q) < near / 10.0);
                near_q.next().copied().unwrap_or(q)
            };
            let mut ring: Ring = l.coords().skip(1).map(|c| exact([c.x, c.y])).collect();
            tidy(&mut ring, size);
            ring
        };
        let parts = left.0.iter().map(|p| Area {
            boundary: started_as(ring(p.exterior()), &self.known),
            holes: p.interiors().iter().map(ring).filter(is_real).collect(),
        });
        // A crumb that is too small to be an object counts as nothing.
        let parts = parts.filter(|a| is_real(&a.boundary) && a.size() >= SMALLEST * size * size);
        let mut parts: Vec<Area> = parts.collect();
        let place = |a: &Area| {
            let first = a.boundary.first();
            let at = self.known.iter().position(|k| Some(k) == first);
            at.unwrap_or(usize::MAX)
        };
        parts.sort_by_key(place);
        parts
            .iter()
            .map(|a| apart(a, size).mapped(|p| add(p, self.origin)))
            .collect()
    }
}

/// The area with its holes a hair's breadth away from its outer edge and from each other, where they meet in
/// a point. No solid can be made with such a point, as nothing there holds the two sides together.
fn apart(area: &Area, size: f64) -> Area {
    let near = SAME * size;
    let mut made = area.clone();
    for i in 0..made.holes.len() {
        let others: Vec<Ring> = std::iter::once(&made.boundary)
            .chain(&made.holes[..i])
            .cloned()
            .collect();
        // At a sharp angle the edges next to the point are near too, so it has to go further.
        for step in [0.0, 2.0, 4.0, 8.0, 16.0, 32.0] {
            let moved = moved_away(&area.holes[i], &others, near, step * near);
            let touches = others.iter().any(|o| {
                let sides = || edges(o);
                edges(&moved).any(|e| sides().any(|s| segment_distance(e, s) < near))
            });
            made.holes[i] = moved;
            if !touches {
                break;
            }
        }
    }
    made
}

/// A hole with the points where it meets one of the rings moved into the hole, which gets that much smaller.
fn moved_away(hole: &Ring, others: &[Ring], near: f64, by: f64) -> Ring {
    if by == 0.0 {
        return hole.clone();
    }
    let corners: Vec<Point> = others.iter().flatten().copied().collect();
    // A corner of the other can lie on an edge of the hole.
    let hole = with_points(hole, &corners, near);
    let meets = |p: Point| {
        let mut sides = others.iter().flat_map(|o| edges(o));
        sides.any(|[a, b]| nearest_on_segment(p, a, b).1 < near)
    };
    let n = hole.len();
    let place = |i: usize| {
        let p = hole[i];
        let way = |a: Point, b: Point| unit(sub(b, a)).map(left_of).unwrap_or_default();
        let inwards = add(way(hole[(i + n - 1) % n], p), way(p, hole[(i + 1) % n]));
        let Some(inwards) = unit(inwards).filter(|_| meets(p)) else {
            return p;
        };
        // The left is inside when the ring runs against the clock.
        add(p, scale(inwards, if turns_left(&hole) { by } else { -by }))
    };
    (0..n).map(place).collect()
}

/// Whether a ring runs against the clock.
fn turns_left(ring: &Ring) -> bool {
    let origin = ring[0];
    edges(ring)
        .map(|[a, b]| cross(sub(a, origin), sub(b, origin)))
        .sum::<f64>()
        > 0.0
}

/// The ring from the first of the known corners that it still has, so that a slab that only
/// changes at one side keeps its place.
fn started_as(mut ring: Ring, known: &[Point]) -> Ring {
    if let Some(at) = known.iter().find_map(|k| ring.iter().position(|p| p == k)) {
        ring.rotate_left(at);
    }
    ring
}

/// Let two areas that nearly touch have the same corners there, so that no sliver is left between
/// them.
fn meet(own: &mut Area, other: &mut Area, near: f64) {
    let corners: Vec<Point> = own.rings().flatten().copied().collect();
    let sides: Vec<[Point; 2]> = own.rings().flat_map(|r| edges(r)).collect();
    for p in other.rings_mut().flatten() {
        let same = corners.iter().find(|c| distance(**c, *p) <= near);
        let on = || {
            let mut on = sides
                .iter()
                .map(|[a, b]| (a, b, nearest_on_segment(*p, *a, *b)));
            let (a, b, (t, _)) = on.find(|(_, _, (_, away))| *away <= near)?;
            Some(add(*a, scale(sub(*b, *a), t)))
        };
        *p = same.copied().or_else(on).unwrap_or(*p);
    }
    let theirs: Vec<Point> = other.rings().flatten().copied().collect();
    own.rings_mut()
        .for_each(|r| *r = with_points(r, &theirs, near));
    other
        .rings_mut()
        .for_each(|r| *r = with_points(r, &corners, near));
}

/// The ring with these points added where they lie on an edge.
fn with_points(ring: &[Point], points: &[Point], near: f64) -> Ring {
    let mut all = Ring::new();
    for [a, b] in edges(ring) {
        all.push(a);
        let mut on: Vec<(f64, Point)> = points
            .iter()
            .filter(|p| distance(**p, a) > near && distance(**p, b) > near)
            .map(|p| (nearest_on_segment(*p, a, b), *p))
            .filter(|((_, away), _)| *away <= near)
            .map(|((t, _), p)| (t, p))
            .collect();
        on.sort_by(|x, y| x.0.total_cmp(&y.0));
        all.extend(on.into_iter().map(|(_, p)| p));
    }
    all
}

/// Whether an edge runs back over the one before it.
fn folds(first: [Point; 2], next: [Point; 2], near: f64) -> bool {
    nearest_on_segment(next[1], first[0], first[1]).1 < near
        || nearest_on_segment(first[0], next[0], next[1]).1 < near
}

pub(crate) fn tidy(ring: &mut Ring, size: f64) {
    // A closed curve repeats its first point at its end.
    ring.dedup_by(|b, a| distance(*a, *b) < SAME * size);
    while ring.len() > 1 && distance(ring[0], ring[ring.len() - 1]) < SAME * size {
        ring.pop();
    }
    let mut i = 0;
    while ring.len() > 2 && i < ring.len() {
        let n = ring.len();
        let (before, after) = (ring[(i + n - 1) % n], ring[(i + 1) % n]);
        if nearest_on_segment(ring[i], before, after).1 < STRAIGHT * size {
            ring.remove(i);
            i = i.saturating_sub(1);
        } else {
            i += 1;
        }
    }
}

pub(crate) fn edges(ring: &[Point]) -> impl Iterator<Item = [Point; 2]> + '_ {
    let next = ring.iter().cycle().skip(1);
    ring.iter().zip(next).map(|(a, b)| [*a, *b])
}

pub(crate) fn perimeter(ring: &Ring) -> f64 {
    edges(ring).map(|[a, b]| distance(a, b)).sum()
}

pub(crate) fn line(ring: &Ring) -> LineString {
    ring.iter().map(|p| (p[0], p[1])).collect()
}

pub(crate) fn polygon(area: &Area) -> Polygon {
    Polygon::new(line(&area.boundary), area.holes.iter().map(line).collect())
}

/// Rings with those that lie over or along each other made one, so that nothing is taken away twice. What a ring of them closes in
/// is taken away with them.
pub(crate) fn merged(rings: Vec<Ring>) -> Vec<Ring> {
    let as_polygon = |r: &Ring| MultiPolygon(vec![Polygon::new(line(r), Vec::new())]);
    let all = rings.iter().map(as_polygon).reduce(|a, b| a.union(&b));
    let outer = |p: &Polygon| {
        let mut ring: Ring = p.exterior().coords().map(|c| [c.x, c.y]).collect();
        ring.pop();
        ring
    };
    match all {
        Some(all) if rings.len() > 1 => all.0.iter().map(outer).collect(),
        _ => rings,
    }
}

pub(crate) fn ring_area(ring: &Ring) -> f64 {
    let Some(&origin) = ring.first() else {
        return 0.0;
    };
    let near_zero: Ring = ring.iter().map(|p| sub(*p, origin)).collect();
    Polygon::new(line(&near_zero), Vec::new()).unsigned_area()
}

/// Whether a point is inside a ring. It is not on its edge.
pub(crate) fn contains(ring: &[Point], p: Point) -> bool {
    let crosses = |[a, b]: &[Point; 2]| {
        (a[1] > p[1]) != (b[1] > p[1])
            && p[0] < a[0] + (p[1] - a[1]) / (b[1] - a[1]) * (b[0] - a[0])
    };
    edges(ring).filter(crosses).count() % 2 == 1
}

/// The rectangle between two opposite corners, along a direction of length 1.
pub(crate) fn rectangle(from: Point, to: Point, along: Point) -> Ring {
    let way = scale(along, crate::plan::dot(sub(to, from), along));
    vec![from, add(from, way), to, sub(to, way)]
}

/// A point in an area, as near to its middle as a point that is surely in it can be.
pub(crate) fn inside(area: &Area) -> Option<Point> {
    let origin = *area.boundary.first()?;
    let near_zero = polygon(&area.mapped(|p| sub(p, origin)));
    let middle = near_zero.centroid().filter(|c| near_zero.contains(c));
    let point = middle.or_else(|| near_zero.interior_point())?;
    Some(add([point.x(), point.y()], origin))
}

/// Whether pieces of two objects share space, and not only an edge or a corner.
pub(crate) fn lie_over(pieces: &[Area], others: &[Area]) -> bool {
    minus(pieces, others, 1.0).touched.contains(&true)
}
