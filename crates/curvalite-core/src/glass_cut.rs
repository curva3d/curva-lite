//! Glass panels with a door or window in them: each panel is cut to the outline of the opening.
//!
//! An opening inside a panel becomes a hole in the panel's extrusion. An opening that reaches the
//! panel's edge becomes a notch in its outline. OPO does not cut a panel that a hole lies inside
//! (opo-format/library#589), so this is done here. Remove it when that issue is fixed.

use geo::{Area, Coord, LineString, MultiPolygon, Polygon};
use opo_engine::{Body, Loop};
use opo_recipe::joins::difference_exact;

/// The glass of one panel, cut by the openings. Each opening is an outline in the wall's
/// elevation: metres along the wall, and up. A panel that no opening reaches is returned as it is.
pub(crate) fn cut_panel(body: &Body, openings: &[Vec<[f64; 2]>]) -> Vec<Body> {
    let Body::Extrusion {
        outer,
        holes,
        direction,
    } = body
    else {
        return vec![body.clone()];
    };
    let Some(corners) = flat_corners(outer, holes, *direction) else {
        return vec![body.clone()];
    };
    let y = corners[0][1];
    let panel = MultiPolygon(vec![Polygon::new(
        ring(corners.iter().map(|p| [p[0], p[2]])),
        Vec::new(),
    )]);
    let mut cut = panel.clone();
    for opening in openings {
        let hole = MultiPolygon(vec![Polygon::new(
            ring(opening.iter().copied()),
            Vec::new(),
        )]);
        cut = difference_exact(&cut, &hole);
    }
    if (cut.unsigned_area() - panel.unsigned_area()).abs() < 1e-12 {
        return vec![body.clone()];
    }
    cut.0
        .iter()
        .map(|poly| Body::Extrusion {
            outer: Loop::polygon(&lift(poly.exterior(), y)),
            holes: poly
                .interiors()
                .iter()
                .map(|r| Loop::polygon(&lift(r, y)))
                .collect(),
            direction: *direction,
        })
        .collect()
}

/// The corners of a flat panel, when it has no holes of its own, straight sides, and is extruded
/// across the wall: its corners share one `y`, and its direction is along `y`.
fn flat_corners(outer: &Loop, holes: &[Loop], direction: [f64; 3]) -> Option<Vec<[f64; 3]>> {
    if !holes.is_empty() || direction[0].abs() > 1e-9 || direction[2].abs() > 1e-9 {
        return None;
    }
    let corners: Vec<[f64; 3]> = outer
        .0
        .iter()
        .map(|c| (c.points.len() == 2).then(|| c.points[0]))
        .collect::<Option<_>>()?;
    let y = corners.first()?[1];
    corners
        .iter()
        .all(|p| (p[1] - y).abs() < 1e-9)
        .then_some(corners)
}

fn ring(points: impl Iterator<Item = [f64; 2]>) -> LineString<f64> {
    LineString(
        points
            .map(|p| Coord { x: p[0], y: p[1] })
            .collect::<Vec<_>>(),
    )
}

/// A ring of (x, z) points put back into the panel's plane at `y`.
fn lift(ring: &LineString<f64>, y: f64) -> Vec<[f64; 3]> {
    ring.0.iter().map(|c| [c.x, y, c.y]).collect()
}
