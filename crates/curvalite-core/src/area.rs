//! Areas in plan with straight edges and holes: what can be one, and adding and subtracting them.

use geo::{
    Area as _, BooleanOps, Centroid, Contains, InteriorPoint, LineString, MultiPolygon, Polygon,
};
use rstar::{AABB, RTree, primitives::GeomWithData, primitives::Rectangle};
use serde::{Deserialize, Serialize};

use crate::model::check_place_at;
use crate::plan::{Point, add, distance, nearest_on_segment, scale, segment_distance, sub};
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
            return Err(Error(format!("The {what} needs at least three corners.")));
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

    /// This area with others added. They must become one whole.
    pub(crate) fn plus(&self, others: &[Area], size: f64) -> Result<Area> {
        let (parts, grown) = self.combined(others, size, |a, b| a.union(b));
        match <[Area; 1]>::try_from(parts) {
            Ok([area]) if grown => Ok(area),
            Ok(_) => Err(Error::new("The curve lies inside the slab already.")),
            Err(_) => Err(Error::new(
                "The curve does not overlap the slab or share an edge with it, so it would be a \
                 loose piece.",
            )),
        }
    }

    /// This area with others taken away. One whole must be left. `what` the others are is for the
    /// user.
    pub(crate) fn minus(&self, others: &[Area], size: f64, what: &str) -> Result<Area> {
        let (parts, shrunk) = self.combined(others, size, |a, b| a.difference(b));
        if !shrunk {
            return Err(Error(format!("{what} does not overlap the slab.")));
        }
        let loose = parts.len() > 1;
        match <[Area; 1]>::try_from(parts) {
            Ok([area]) => Ok(area),
            Err(_) if loose => Err(Error::new(
                "That would break the slab into loose pieces, so nothing was changed.",
            )),
            Err(_) => Err(Error::new(
                "That would leave nothing of the slab, so nothing was changed.",
            )),
        }
    }

    /// The parts that an operation leaves, and whether it changed anything.
    fn combined(
        &self,
        others: &[Area],
        size: f64,
        with: impl Fn(&MultiPolygon, &MultiPolygon) -> MultiPolygon,
    ) -> (Vec<Area>, bool) {
        let near = SAME * size;
        // Near zero the library is most exact.
        let Some(&origin) = self.boundary.first() else {
            return (Vec::new(), false);
        };
        let mut own = self.mapped(|p| sub(p, origin));
        let mut others: Vec<Area> = others
            .iter()
            .map(|o| o.mapped(|p| sub(p, origin)))
            .collect();
        let known: Vec<Point> = own.rings().flatten().copied().collect();
        for other in &mut others {
            meet(&mut own, other, near);
        }
        let corners: Vec<Point> = std::iter::once(&own)
            .chain(&others)
            .flat_map(Area::rings)
            .flatten()
            .copied()
            .collect();
        let start = MultiPolygon(vec![polygon(&own)]);
        let end = others.iter().fold(start.clone(), |all, o| {
            with(&all, &MultiPolygon(vec![polygon(o)]))
        });
        let edge: f64 = others.iter().flat_map(Area::rings).map(perimeter).sum();
        let is_changed = (end.unsigned_area() - start.unsigned_area()).abs() > near * edge;
        let is_real = |r: &Ring| ring_area(r) > near * perimeter(r);
        let parts = end.0.iter().map(|p| {
            let ring = |l: &LineString| {
                // The library calculates in whole steps, so corners come back a little moved.
                let exact = |q: Point| {
                    let mut near_q = corners.iter().filter(|c| distance(**c, q) < near / 10.0);
                    near_q.next().copied().unwrap_or(q)
                };
                let mut ring: Ring = l.coords().skip(1).map(|c| exact([c.x, c.y])).collect();
                tidy(&mut ring, size);
                ring
            };
            Area {
                boundary: started_as(ring(p.exterior()), &known),
                holes: p.interiors().iter().map(ring).filter(is_real).collect(),
            }
        });
        let parts = parts.filter(|a| is_real(&a.boundary));
        let parts = parts.map(|a| a.mapped(|p| add(p, origin))).collect();
        (parts, is_changed)
    }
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
