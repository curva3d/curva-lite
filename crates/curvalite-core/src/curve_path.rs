//! The arc of a curved wall: the distance along it, where a point is on it, its direction there,
//! and a point beside it. The arc runs from the wall's `start` through `through` to its `end`,
//! and the distance along it is counted from `start`. A straight wall is a line with the same
//! answers, so the hosting of doors can use these for both.

use std::f64::consts::TAU;

use opo_engine::{Body, Loop};

use crate::model::Wall;
use crate::plan::{Point, cross, dot, offset, sub};

/// An opening of a curved wall, bent along the arc. The opening is given in the wall's own frame,
/// where x is the distance along the arc and y is the offset to the left, as on a straight wall, so
/// its box is walked along the arc. The bent outline is a polygon with a step of a few centimetres,
/// which is far finer than the wall.
pub(crate) fn bend_opening(arc: &Arc, opening: &Body) -> Body {
    let (low, high) = crate::layers::extent(opening);
    let steps = (((high[0] - low[0]) / 0.05).ceil() as usize).max(1);
    let along = |s: usize| low[0] + (high[0] - low[0]) * s as f64 / steps as f64;
    let point = |x: f64, y: f64| {
        let p = offset(arc.point_at(x), arc.tangent_at(x), 0.0, y);
        [p[0], p[1], low[2]]
    };
    let mut outline: Vec<[f64; 3]> = (0..=steps).map(|s| point(along(s), low[1])).collect();
    outline.extend((0..=steps).rev().map(|s| point(along(s), high[1])));
    Body::Extrusion {
        outer: Loop::polygon(&outline),
        holes: Vec::new(),
        direction: [0.0, 0.0, high[2] - low[2]],
    }
}

/// An arc: its centre, its radius, the angle of its start, and how far it turns (signed).
#[derive(Clone, Copy, Debug)]
pub(crate) struct Arc {
    centre: Point,
    radius: f64,
    start_angle: f64,
    sweep: f64,
    start: Point,
    end: Point,
}

impl Arc {
    /// The arc from `start` through `through` to `end`, or `None` when the three points lie on a line.
    pub(crate) fn through(start: Point, through: Point, end: Point) -> Option<Arc> {
        let [ax, ay] = start;
        let [bx, by] = through;
        let [cx, cy] = end;
        let d = 2.0 * (ax * (by - cy) + bx * (cy - ay) + cx * (ay - by));
        if d.abs() < 1e-12 {
            return None;
        }
        let (sa, sb, sc) = (ax * ax + ay * ay, bx * bx + by * by, cx * cx + cy * cy);
        let centre = [
            (sa * (by - cy) + sb * (cy - ay) + sc * (ay - by)) / d,
            (sa * (cx - bx) + sb * (ax - cx) + sc * (bx - ax)) / d,
        ];
        let radius = (ax - centre[0]).hypot(ay - centre[1]);
        let angle = |p: Point| (p[1] - centre[1]).atan2(p[0] - centre[0]);
        let (a0, am, a1) = (angle(start), angle(through), angle(end));
        // Counter-clockwise when the through point is met first going counter-clockwise from start.
        let ccw = (am - a0).rem_euclid(TAU) < (a1 - a0).rem_euclid(TAU);
        let sweep = if ccw {
            (a1 - a0).rem_euclid(TAU)
        } else {
            -(a0 - a1).rem_euclid(TAU)
        };
        Some(Arc {
            centre,
            radius,
            start_angle: a0,
            sweep,
            start,
            end,
        })
    }

    /// Its length along the arc.
    pub(crate) fn length(&self) -> f64 {
        self.radius * self.sweep.abs()
    }

    /// The angle at a distance along it from the start.
    fn angle_at(&self, at: f64) -> f64 {
        self.start_angle + self.sweep.signum() * at / self.radius
    }

    /// The point on the arc at a distance along it from the start.
    pub(crate) fn point_at(&self, at: f64) -> Point {
        let a = self.angle_at(at);
        [
            self.centre[0] + self.radius * a.cos(),
            self.centre[1] + self.radius * a.sin(),
        ]
    }

    /// The direction of the arc at a distance along it, in the direction of travel from the start.
    pub(crate) fn tangent_at(&self, at: f64) -> Point {
        let a = self.angle_at(at);
        let sign = self.sweep.signum();
        [-sign * a.sin(), sign * a.cos()]
    }

    /// The point on the arc nearest to `p`, as its distance along the arc and its distance from `p`.
    /// A point beyond an end is at that end.
    pub(crate) fn nearest(&self, p: Point) -> (f64, f64) {
        let turned = (p[1] - self.centre[1]).atan2(p[0] - self.centre[0]) - self.start_angle;
        let t = (turned * self.sweep.signum()).rem_euclid(TAU);
        let length = self.length();
        if t <= self.sweep.abs() {
            let at = t * self.radius;
            return (at, dist(p, self.point_at(at)));
        }
        let (ds, de) = (dist(p, self.start), dist(p, self.end));
        if ds <= de { (0.0, ds) } else { (length, de) }
    }
}

fn dist(a: Point, b: Point) -> f64 {
    (a[0] - b[0]).hypot(a[1] - b[1])
}

impl Wall {
    /// The arc of a curved wall, or `None` for a straight one (or a curved one whose points lie on a line).
    pub(crate) fn arc(&self) -> Option<Arc> {
        Arc::through(self.start, self.through?, self.end)
    }

    /// The length of the wall along its line or its arc.
    pub fn path_length(&self) -> f64 {
        self.arc().map_or_else(|| self.length(), |a| a.length())
    }

    /// The point beside the centre line at a distance along it, `left` to the left of its direction.
    pub(crate) fn point_on(&self, at: f64, left: f64) -> Point {
        match self.arc() {
            Some(arc) => {
                let p = arc.point_at(at);
                offset(p, arc.tangent_at(at), 0.0, left)
            }
            None => offset(self.start, self.direction(), at, left),
        }
    }

    /// The direction of the wall at a distance along it.
    pub(crate) fn tangent_at(&self, at: f64) -> Point {
        match self.arc() {
            Some(arc) => arc.tangent_at(at),
            None => self.direction(),
        }
    }

    /// Where a point is along the wall, and how far it is from the wall's line or arc.
    pub(crate) fn nearest_on(&self, p: Point) -> (f64, f64) {
        match self.arc() {
            Some(arc) => arc.nearest(p),
            None => {
                let from = sub(p, self.start);
                (
                    dot(from, self.direction()),
                    cross(self.direction(), from).abs(),
                )
            }
        }
    }
}

impl Arc {
    /// The centre of its circle.
    pub(crate) fn centre(&self) -> Point {
        self.centre
    }

    /// The radius of its circle.
    pub(crate) fn radius(&self) -> f64 {
        self.radius
    }

    /// The middle of the arc of the circle of radius `r` about this centre, between two points on it,
    /// when both lie within the turn of this arc (none otherwise).
    fn piece_mid(&self, r: f64, a: Point, b: Point) -> Option<Point> {
        let sign = self.sweep.signum();
        let turn = |p: Point| {
            let angle = (p[1] - self.centre[1]).atan2(p[0] - self.centre[0]);
            ((angle - self.start_angle) * sign).rem_euclid(TAU)
        };
        let (ta, tb) = (turn(a), turn(b));
        let span = self.sweep.abs();
        if ta > span + 1e-9 || tb > span + 1e-9 {
            return None;
        }
        let angle = self.start_angle + sign * (ta + tb) / 2.0;
        Some([
            self.centre[0] + r * angle.cos(),
            self.centre[1] + r * angle.sin(),
        ])
    }
}

/// An arc by its start, a point on it and its end.
type ThreePoints = [[f64; 3]; 3];

/// The lines of a curved wall's layers that are arcs of it. A line between two layers is either a
/// cap across the wall (its ends at two radii) or a piece of a layer edge: an arc about the centre of
/// the wall's arc, whose two ends are at one radius. Such a line is returned as its start, the
/// middle of the arc between its ends, and its end, at the line's height. Any other line is kept.
pub(crate) fn split_arcs(
    arc: &Arc,
    lines: Vec<Vec<[f64; 3]>>,
) -> (Vec<Vec<[f64; 3]>>, Vec<ThreePoints>) {
    let c = arc.centre();
    let tol = 1e-6 * arc.radius().max(1.0);
    let (mut kept, mut arcs) = (Vec::new(), Vec::new());
    for line in lines {
        let [a, b] = match line.as_slice() {
            [a, b] => [*a, *b],
            _ => {
                kept.push(line);
                continue;
            }
        };
        let (ra, rb) = (dist([a[0], a[1]], c), dist([b[0], b[1]], c));
        let mid = if (ra - rb).abs() <= tol && ra > tol && a[2] == b[2] {
            arc.piece_mid(ra, [a[0], a[1]], [b[0], b[1]])
        } else {
            None
        };
        match mid {
            Some(m) => arcs.push([a, [m[0], m[1], a[2]], b]),
            None => kept.push(line),
        }
    }
    (kept, arcs)
}
