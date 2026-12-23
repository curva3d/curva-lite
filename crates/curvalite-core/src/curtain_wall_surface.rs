//! Curtain walls from surfaces: where a rectangular surface stands, how high it is and how far it leans.
//! Other surfaces are refused with the reason, so that the user knows why one was skipped.

use serde::Serialize;

use crate::plan::{Point, distance, dot, left_of, scale, sub};
use crate::{Error, Result};

/// A corner of a surface: x, y and height, in metres.
pub type Corner = [f64; 3];

/// Closer than this, in metres, counts as the same place or the same height.
const SAME: f64 = 1e-6;

/// The line that a curtain wall stands on, and its height. The surface itself is not changed.
#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
pub struct SurfaceWall {
    /// Start of the bottom edge, in plan.
    pub start: Point,
    /// End of the bottom edge, in plan.
    pub end: Point,
    /// Height of the surface, measured along it.
    pub height: f64,
    /// How far it leans towards its front, in degrees.
    pub lean: f64,
}

/// Make a curtain wall of a rectangle with four corners and a level bottom edge, upright or leaning, in any order.
pub fn from_surface(corners: &[Corner]) -> Result<SurfaceWall> {
    let Ok(corners) = <[Corner; 4]>::try_from(corners) else {
        return Err(not_a_rectangle());
    };
    let mut sorted = corners;
    sorted.sort_by(|a, b| a[2].total_cmp(&b[2]));
    let (low, high) = (&sorted[..2], &sorted[2..]);
    let height = high[0][2] - low[0][2];
    if same_height(low) && same_height(high) && height <= SAME {
        return Err(Error::new(
            "A level surface cannot make a curtain wall. Choose an upright one.",
        ));
    }
    if !same_height(low) || !same_height(high) {
        return Err(not_rectangular());
    }
    // Each corner in plan.
    let plan = |c: &Corner| [c[0], c[1]];
    let bottom = [plan(&low[0]), plan(&low[1])];
    let top = [plan(&high[0]), plan(&high[1])];
    let bottom_edge = distance(bottom[0], bottom[1]);
    if bottom_edge <= SAME {
        return Err(not_rectangular());
    }
    let along = scale(sub(bottom[1], bottom[0]), 1.0 / bottom_edge);
    let right = scale(left_of(along), -1.0);
    // How far each top corner is along the bottom edge and out to its front.
    let seen = top.map(|t| [dot(sub(t, bottom[0]), along), dot(sub(t, bottom[0]), right)]);
    let ends = if seen[0][0] <= seen[1][0] {
        [seen[0], seen[1]]
    } else {
        [seen[1], seen[0]]
    };
    let out = ends[0][1];
    let fits = |found: f64, wanted: f64| (found - wanted).abs() <= SAME;
    if !fits(ends[0][0], 0.0) || !fits(ends[1][0], bottom_edge) || !fits(ends[1][1], out) {
        return Err(not_rectangular());
    }
    let lean = if out.abs() <= SAME {
        0.0
    } else {
        out.atan2(height).to_degrees()
    };
    Ok(SurfaceWall {
        start: bottom[0],
        end: bottom[1],
        height: height.hypot(if lean == 0.0 { 0.0 } else { out }),
        lean,
    })
}

fn same_height(pair: &[Corner]) -> bool {
    (pair[0][2] - pair[1][2]).abs() <= SAME
}

fn not_a_rectangle() -> Error {
    Error::new("Only a surface with four corners makes a curtain wall. This one is skipped.")
}

fn not_rectangular() -> Error {
    Error::new(
        "Only a rectangular surface with a level bottom edge makes a curtain wall. This one is skipped.",
    )
}
