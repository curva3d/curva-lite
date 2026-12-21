//! The lines between the layers of roofs on an upright plane, such as that of a section. The
//! planes of a roof slope, so a line runs along the slope and is not level.

use crate::Session;
use crate::drawing::{DrawingView, ObjectLines};
use crate::plan::{dot, sub};
use crate::preview::Line;

/// Planes that differ less than this are the same.
const SAME: f64 = 1e-6;

type Point3 = [f64; 3];

/// The plane of a ring, and where the section crosses the rings that lie in it, with the place along the section.
type Crossings = (([f64; 3], f64), Vec<(f64, Point3)>);

/// The plane of a closed outline as its unit normal and its distance, with the sign fixed.
fn plane_of(ring: &[Point3]) -> Option<([f64; 3], f64)> {
    let mut n = [0.0; 3];
    for (a, b) in ring.iter().zip(ring.iter().cycle().skip(1)) {
        n[0] += (a[1] - b[1]) * (a[2] + b[2]);
        n[1] += (a[2] - b[2]) * (a[0] + b[0]);
        n[2] += (a[0] - b[0]) * (a[1] + b[1]);
    }
    let length = n.iter().map(|v| v * v).sum::<f64>().sqrt();
    if length < SAME {
        return None;
    }
    let sign = n
        .iter()
        .find(|v| v.abs() > SAME)
        .map_or(1.0, |v| v.signum());
    let n = n.map(|v| v * sign / length);
    let d = ring
        .first()
        .map_or(0.0, |p| n[0] * p[0] + n[1] * p[1] + n[2] * p[2]);
    Some((n, d))
}

impl Session {
    /// Where the planes between the layers of roofs meet the plane of a section.
    pub fn sloped_layer_lines(&self, view: &DrawingView) -> Vec<ObjectLines> {
        let start = [view.origin[0], view.origin[1]];
        let flat = |v: Point3| [v[0], v[1]];
        let away = |p: Point3| dot(sub(flat(p), start), flat(view.cut.keeps));
        let along = |p: Point3| dot(sub(flat(p), start), flat(view.x_axis));
        let roofs = self.built().roofs.iter().filter_map(|(id, roof)| {
            let shape = roof.shape.as_ref().as_ref().ok()?;
            // The crossings of every ring of one plane, so that holes take their part away.
            let mut planes: Vec<Crossings> = Vec::new();
            for ring in &shape.layer_lines {
                let ring: Line = ring
                    .iter()
                    .map(|p| roof.frame.in_model(p.map(|v| v * roof.scale)))
                    .collect();
                let Some(plane) = plane_of(&ring) else {
                    continue;
                };
                let crossings = ring.windows(2).filter_map(|ends| {
                    let (a, b) = (away(ends[0]), away(ends[1]));
                    let t = ((a < 0.0) != (b < 0.0)).then(|| a / (a - b))?;
                    let at = |i: usize| ends[0][i] + t * (ends[1][i] - ends[0][i]);
                    let point = [at(0), at(1), at(2)];
                    Some((along(point), point))
                });
                let same = |p: &([f64; 3], f64)| {
                    p.1.is_finite()
                        && (p.1 - plane.1).abs() < SAME
                        && p.0.iter().zip(plane.0).all(|(a, b)| (a - b).abs() < SAME)
                };
                match planes.iter_mut().find(|p| same(&p.0)) {
                    Some((_, all)) => all.extend(crossings),
                    None => planes.push((plane, crossings.collect())),
                }
            }
            let mut lines = Vec::new();
            for (_, mut all) in planes {
                all.sort_by(|a, b| a.0.total_cmp(&b.0));
                lines.extend(all.as_chunks::<2>().0.iter().map(|s| vec![s[0].1, s[1].1]));
            }
            Some(ObjectLines { id: *id, lines })
        });
        roofs.collect()
    }
}
