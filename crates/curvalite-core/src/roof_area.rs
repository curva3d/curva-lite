//! Add and subtract areas of a roof (docs/behaviour/14). Our roof is one rectangle, so the result is used only where it
//! is still a rectangle in the direction of the roof; other outlines wait for the engine (`target/opo-roofs.md`).

use geo::{Area as _, BooleanOps, Coord, LineString, MultiPolygon, Polygon};

use crate::area::{Area, Ring};
use crate::model::{Id, Model};
use crate::plan::{Point, dot, left_of, scale, sub};
use crate::roof::EdgeSlope;
use crate::{Error, Result};

/// How far a corner can be from the edge of the rectangle that it is on, in metres, for an ordinary roof.
const SAME: f64 = 1e-4;

const NOT_A_RECTANGLE: &str = "The roof would not be a rectangle any more. Other outlines are not possible yet, so the roof stays as it is.";

fn polygon(ring: &Ring) -> Polygon<f64> {
    let line: Vec<Coord<f64>> = ring.iter().map(|p| Coord { x: p[0], y: p[1] }).collect();
    Polygon::new(LineString::from(line), Vec::new())
}

/// Add the areas to a roof, or take them away. The roof changes only when what is left is a rectangle.
pub(crate) fn change(model: &mut Model, id: Id, areas: &[Area], is_added: bool) -> Result<()> {
    let roof = model
        .roofs
        .get(&id)
        .ok_or_else(|| Error::new("There is no such roof."))?;
    if roof.is_composite() {
        return Err(Error::new(
            "A roof made from surfaces keeps its surfaces, so its outline cannot be changed.",
        ));
    }
    let size = roof.scale;
    let shape = roof.area.boundary.clone();
    let origin = shape.first().copied().unwrap_or_default();
    // The corners go round the way they did, whichever way that is.
    let d = roof.direction();
    let side = shape
        .get(3)
        .map_or(1.0, |p| dot(sub(*p, origin), left_of(d)));
    let e = scale(left_of(d), if side < 0.0 { -1.0 } else { 1.0 });
    let before = polygon(&shape).unsigned_area();
    let mut multi = MultiPolygon(vec![polygon(&shape)]);
    for area in areas {
        area.tidied(size).check("curve", size)?;
        let other = MultiPolygon(vec![polygon(&area.boundary)]);
        multi = if is_added {
            multi.union(&other)
        } else {
            multi.difference(&other)
        };
    }
    if (multi.unsigned_area() - before).abs() < 1e-9 * size * size {
        return Err(Error::new(if is_added {
            "The curve is inside the roof already, so nothing changed."
        } else {
            "The curve is beside the roof, so nothing changed."
        }));
    }
    let [only] = &multi.0[..] else {
        return Err(Error::new(NOT_A_RECTANGLE));
    };
    if !only.interiors().is_empty() {
        return Err(Error::new(NOT_A_RECTANGLE));
    }
    // Points on a straight edge are no corners, as a turned roof gives some after the union.
    let mut ring: Ring = only.exterior().coords().map(|c| [c.x, c.y]).collect();
    ring.pop();
    let ring = Area {
        boundary: ring,
        holes: Vec::new(),
    }
    .tidied(size)
    .boundary;
    // Corners as distances along the first edge and across it.
    let corners: Vec<[f64; 2]> = ring
        .iter()
        .map(|c| {
            let p = sub(*c, origin);
            [dot(p, d), dot(p, e)]
        })
        .collect();
    let low = corners
        .iter()
        .fold([f64::MAX; 2], |m, c| [m[0].min(c[0]), m[1].min(c[1])]);
    let high = corners
        .iter()
        .fold([f64::MIN; 2], |m, c| [m[0].max(c[0]), m[1].max(c[1])]);
    let near = SAME * size;
    let on_edge = |c: &[f64; 2]| {
        (0..2).all(|i| (c[i] - low[i]).abs() < near || (c[i] - high[i]).abs() < near)
    };
    if corners.len() != 4 || !corners.iter().all(on_edge) {
        return Err(Error::new(NOT_A_RECTANGLE));
    }
    let at = |a: f64, b: f64| -> Point {
        [
            origin[0] + d[0] * a + e[0] * b,
            origin[1] + d[1] * a + e[1] * b,
        ]
    };
    let ring = vec![
        at(low[0], low[1]),
        at(high[0], low[1]),
        at(high[0], high[1]),
        at(low[0], high[1]),
    ];
    let roof = model
        .roofs
        .get_mut(&id)
        .ok_or_else(|| Error::new("There is no such roof."))?;
    roof.area = Area {
        boundary: ring,
        holes: Vec::new(),
    }
    .tidied(size);
    roof.check()?;
    Ok(())
}

/// Signed area of a ring: positive when it runs counter-clockwise.
fn signed_area(ring: &Ring) -> f64 {
    let n = ring.len();
    (0..n)
        .map(|i| ring[i][0] * ring[(i + 1) % n][1] - ring[(i + 1) % n][0] * ring[i][1])
        .sum::<f64>()
        / 2.0
}

/// A ring of the roof with its holes, as a polygon with its courtyards.
fn with_holes(area: &Area) -> Polygon<f64> {
    let holes = area
        .holes
        .iter()
        .map(|h| {
            LineString::from(
                h.iter()
                    .map(|p| Coord { x: p[0], y: p[1] })
                    .collect::<Vec<_>>(),
            )
        })
        .collect();
    Polygon::new(
        LineString::from(
            area.boundary
                .iter()
                .map(|p| Coord { x: p[0], y: p[1] })
                .collect::<Vec<_>>(),
        ),
        holes,
    )
}

/// Subtract a closed boundary from a roof, as VisualARQ's Subtract Boundary does: what it covers is taken away, so a boundary inside
/// the outline makes a courtyard, and one across the outline cuts it. With `is_added`, the boundary is added instead, which fills
/// a courtyard that it covers. The roof stays one piece with its courtyards.
pub(crate) fn boundary(model: &mut Model, id: Id, boundary: &Ring, is_added: bool) -> Result<()> {
    let roof = model
        .roofs
        .get(&id)
        .ok_or_else(|| Error::new("There is no such roof."))?;
    if roof.is_composite() {
        return Err(Error::new(
            "A roof made from surfaces keeps its surfaces, so its outline cannot be changed.",
        ));
    }
    let size = roof.scale;
    let before = with_holes(&roof.area).unsigned_area();
    let other = Area {
        boundary: boundary.clone(),
        holes: Vec::new(),
    };
    other.tidied(size).check("curve", size)?;
    let cover = MultiPolygon(vec![polygon(&other.boundary)]);
    let whole = MultiPolygon(vec![with_holes(&roof.area)]);
    let multi = if is_added {
        whole.union(&cover)
    } else {
        whole.difference(&cover)
    };
    if (multi.unsigned_area() - before).abs() < 1e-9 * size * size {
        return Err(Error::new(if is_added {
            "The boundary is inside the roof already, so nothing changed."
        } else {
            "The boundary is beside the roof, so nothing changed."
        }));
    }
    let [only] = &multi.0[..] else {
        return Err(Error::new(
            "Subtracting this boundary would leave the roof in pieces, so the roof stays as it is.",
        ));
    };
    let ring = |l: &LineString<f64>| -> Ring {
        let mut r: Ring = l.coords().map(|c| [c.x, c.y]).collect();
        r.pop();
        r
    };
    let mut new = Area {
        boundary: ring(only.exterior()),
        holes: only.interiors().iter().map(ring).collect(),
    }
    .tidied(size);
    // The engine hands the outline back counter-clockwise. Keep the way the roof's outline ran before, as `change` does.
    if signed_area(&roof.area.boundary) * signed_area(&new.boundary) < 0.0 {
        new.boundary.reverse();
    }
    // An edge's slope is numbered by its place in the outline, which the new outline may start from elsewhere. Carry
    // each slope to the edge with the same two corners, and let an edge that is gone have the roof's slope.
    let n_old = roof.area.boundary.len();
    let old: Vec<(Point, Point, f64)> = (0..n_old)
        .filter_map(|i| {
            let angle = roof
                .settings
                .edge_slopes
                .iter()
                .find(|e| e.edge == i + 1)?
                .angle;
            Some((
                roof.area.boundary[i],
                roof.area.boundary[(i + 1) % n_old],
                angle,
            ))
        })
        .collect();
    let n = new.boundary.len();
    // The engine rounds the corners it hands back, by a few billionths of a metre.
    let same =
        |a: Point, b: Point| (a[0] - b[0]).abs() < 1e-6 * size && (a[1] - b[1]).abs() < 1e-6 * size;
    let edge_slopes: Vec<EdgeSlope> = (0..n)
        .filter_map(|i| {
            let (p, q) = (new.boundary[i], new.boundary[(i + 1) % n]);
            // The new outline may also turn the other way round, so an edge matches in either direction.
            let (_, _, angle) = old
                .iter()
                .find(|(a, b, _)| (same(*a, p) && same(*b, q)) || (same(*a, q) && same(*b, p)))?;
            Some(EdgeSlope {
                edge: i + 1,
                angle: *angle,
            })
        })
        .collect();
    let roof = model
        .roofs
        .get_mut(&id)
        .ok_or_else(|| Error::new("There is no such roof."))?;
    roof.area = new;
    roof.settings.edge_slopes = edge_slopes;
    Ok(())
}
