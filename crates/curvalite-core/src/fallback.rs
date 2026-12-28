//! The flat triangles of a cut solid's convex pieces, for Rhino to join into closed solids when its own
//! Boolean on the solid fails. Sent only with a cut solid, and never saved: the file keeps the cut as it is.
//! Temporary, until OPO has a closed polyhedron body (opo-format/opo-rs#369).

use opo_engine::{Body, Part};
use opo_recipe::convex::{Convex, from_body};

/// The convex pieces of a solid, each as its flat triangles.
pub type Triangles = Vec<Vec<[[f64; 3]; 3]>>;

/// The triangles of a cut solid (a difference, or a union with one), or None for a solid that is not cut.
pub fn of_solid(body: &Body) -> Option<Triangles> {
    if !is_cut(body) {
        return None;
    }
    Some(convex_of(body)?.iter().map(|c| c.triangles()).collect())
}

/// For each part of a cut slab, its triangles. None when there are no parts.
pub fn of_parts(parts: &[Part]) -> Option<Vec<Triangles>> {
    if parts.is_empty() {
        return None;
    }
    parts
        .iter()
        .map(|p| Some(convex_of(&p.body)?.iter().map(|c| c.triangles()).collect()))
        .collect()
}

fn is_cut(body: &Body) -> bool {
    match body {
        Body::Difference { .. } => true,
        Body::Union { of } => of.iter().any(is_cut),
        _ => false,
    }
}

/// The convex pieces of a body: a difference is taken piece by piece, as the core's cut does it.
fn convex_of(body: &Body) -> Option<Vec<Convex>> {
    match body {
        Body::Difference { from, minus } => {
            let mut left = convex_of(from)?;
            for cutter in minus {
                for one in convex_of(cutter)? {
                    left = left.iter().flat_map(|p| p.minus(&one)).collect();
                }
            }
            Some(left)
        }
        Body::Union { of } => {
            let mut all = Vec::new();
            for b in of {
                all.extend(convex_of(b)?);
            }
            Some(all)
        }
        other => from_body(other),
    }
}
