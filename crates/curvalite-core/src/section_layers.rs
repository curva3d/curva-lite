//! The lines between the layers of walls and slabs on an upright plane, such as that of a section.

use crate::Session;
use crate::drawing::{DrawingView, ObjectLines};
use crate::plan::{Point, dot, offset, sub, unit};
use crate::preview::Line;

/// Heights closer than this are the same.
const SAME: f64 = 1e-6;

/// Where a plane through `start` that looks in `looks` crosses an arc through three points, in plan. A
/// crossing counts only where it is on the arc itself, not on the rest of its circle. A plane that
/// touches the circle crosses it once; one that misses it crosses it nowhere.
fn arc_crossings(three: [[f64; 3]; 3], start: Point, looks: Point) -> Vec<Point> {
    let flat = |p: [f64; 3]| [p[0], p[1]];
    let Some(arc) = crate::curve_path::Arc::through(flat(three[0]), flat(three[1]), flat(three[2]))
    else {
        return Vec::new();
    };
    let Some(n) = unit(looks) else {
        return Vec::new();
    };
    let (centre, radius) = (arc.centre(), arc.radius());
    let d = dot(sub(centre, start), n);
    if d.abs() > radius {
        return Vec::new();
    }
    let half = (radius * radius - d * d).sqrt();
    let foot = offset(centre, n, -d, 0.0);
    let mut found = Vec::new();
    for left in [half, -half] {
        let p = offset(foot, n, 0.0, left);
        // On the arc, not on the rest of its circle: its distance from the arc is nothing.
        if arc.nearest(p).1 <= 1e-6 * radius.max(1.0)
            && !found
                .iter()
                .any(|q: &Point| (q[0] - p[0]).hypot(q[1] - p[1]) < 1e-9)
        {
            found.push(p);
        }
    }
    found
}

impl Session {
    /// Where the planes between the layers of walls meet the plane of a section.
    pub(crate) fn upright_layer_lines(&self, view: &DrawingView) -> Vec<ObjectLines> {
        self.wall_layers_at(
            [view.origin[0], view.origin[1]],
            [view.cut.keeps[0], view.cut.keeps[1]],
        )
    }

    /// Where the planes between the layers of walls meet an upright plane through `start` that
    /// looks in `looks`: an upright line each, as high as the wall. Openings do not interrupt
    /// them.
    pub fn wall_layers_at(&self, start: Point, looks: Point) -> Vec<ObjectLines> {
        let away = |p: [f64; 3]| dot(sub([p[0], p[1]], start), looks);
        let walls = self.built().walls.iter().filter_map(|(id, wall)| {
            let shape = wall.shape.as_ref().as_ref().ok()?;
            let mut lines = Vec::new();
            let all = shape.layers.iter();
            for (range, line) in all.flat_map(|r| r.lines.iter().map(move |l| (r, l))) {
                let [low, high] =
                    [range.bottom, range.top].map(|z| wall.frame.origin[2] + z * wall.scale);
                let line: Line = line
                    .iter()
                    .map(|p| wall.frame.in_model(p.map(|v| v * wall.scale)))
                    .collect();
                for ends in line.windows(2) {
                    let (a, b) = (away(ends[0]), away(ends[1]));
                    if (a < 0.0) == (b < 0.0) {
                        continue;
                    }
                    let t = a / (a - b);
                    let at = |i: usize| ends[0][i] + t * (ends[1][i] - ends[0][i]);
                    let (x, y) = (at(0), at(1));
                    lines.push(vec![[x, y, low], [x, y, high]]);
                }
            }
            // A curved wall's layers are arcs: each place where the plane crosses one is a line too.
            for (range, arc) in shape
                .layers
                .iter()
                .flat_map(|r| r.arcs.iter().map(move |a| (r, a)))
            {
                let [low, high] =
                    [range.bottom, range.top].map(|z| wall.frame.origin[2] + z * wall.scale);
                let three = arc.map(|p| wall.frame.in_model(p.map(|v| v * wall.scale)));
                for [x, y] in arc_crossings(three, start, looks) {
                    lines.push(vec![[x, y, low], [x, y, high]]);
                }
            }
            (!lines.is_empty()).then_some(ObjectLines { id: *id, lines })
        });
        walls.collect()
    }

    /// Where the planes between the layers of slabs meet the plane of a section: level lines, not
    /// in the holes.
    pub(crate) fn level_layer_lines(&self, view: &DrawingView) -> Vec<ObjectLines> {
        let start = [view.origin[0], view.origin[1]];
        let flat = |v: [f64; 3]| [v[0], v[1]];
        let away = |p: [f64; 3]| dot(sub(flat(p), start), flat(view.cut.keeps));
        let slabs = self.built().slabs.iter().filter_map(|(id, slab)| {
            let shape = slab.shape.as_ref().as_ref().ok()?;
            // The places along the section where it goes in or out, by the height of the layers.
            let mut sides: Vec<(f64, Vec<f64>)> = Vec::new();
            for ring in &shape.layer_lines {
                let ring: Line = ring
                    .iter()
                    .map(|p| slab.frame.in_model(p.map(|v| v * slab.scale)))
                    .collect();
                let Some(z) = ring.first().map(|p| p[2]) else {
                    continue;
                };
                let crossings = ring.windows(2).filter_map(|ends| {
                    let (a, b) = (away(ends[0]), away(ends[1]));
                    let t = ((a < 0.0) != (b < 0.0)).then(|| a / (a - b))?;
                    let along = |p| dot(sub(flat(p), start), flat(view.x_axis));
                    Some(along(ends[0]) + t * (along(ends[1]) - along(ends[0])))
                });
                match sides.iter_mut().find(|s| (s.0 - z).abs() < SAME) {
                    Some((_, all)) => all.extend(crossings),
                    None => sides.push((z, crossings.collect())),
                }
            }
            let mut lines = Vec::new();
            for (z, mut all) in sides {
                all.sort_by(f64::total_cmp);
                let at = |x: f64| [0, 1].map(|i| start[i] + view.x_axis[i] * x);
                let point = |x: f64| [at(x)[0], at(x)[1], z];
                lines.extend(
                    all.as_chunks::<2>()
                        .0
                        .iter()
                        .map(|s| vec![point(s[0]), point(s[1])]),
                );
            }
            Some(ObjectLines { id: *id, lines })
        });
        slabs.collect()
    }
}
