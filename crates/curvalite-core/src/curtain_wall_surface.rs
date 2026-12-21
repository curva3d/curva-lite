//! Curtain walls from surfaces: where an upright, rectangular surface stands, and how high it is.
//! Other surfaces are refused with the reason, so that the user knows why one was skipped.

use serde::Serialize;

use crate::plan::{Point, distance};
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
    /// Height of the surface.
    pub height: f64,
}

/// Make a curtain wall of an upright rectangle with four corners, in any order.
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
        return Err(not_upright());
    }
    // Each top corner must stand straight above a bottom corner, and the two edges must be the same length.
    let plan = |c: &Corner| [c[0], c[1]];
    let bottom = [plan(&low[0]), plan(&low[1])];
    let top = [plan(&high[0]), plan(&high[1])];
    let straight = |t: Point| bottom.iter().any(|b| distance(*b, t) <= SAME);
    let bottom_edge = distance(bottom[0], bottom[1]);
    let top_edge = distance(top[0], top[1]);
    if bottom_edge <= SAME
        || !straight(top[0])
        || !straight(top[1])
        || (bottom_edge - top_edge).abs() > SAME
    {
        return Err(not_upright());
    }
    let side_lengths_match = bottom
        .iter()
        .all(|b| top.iter().any(|t| distance(*b, *t) <= SAME));
    if !side_lengths_match {
        return Err(not_upright());
    }
    Ok(SurfaceWall {
        start: bottom[0],
        end: bottom[1],
        height,
    })
}

fn same_height(pair: &[Corner]) -> bool {
    (pair[0][2] - pair[1][2]).abs() <= SAME
}

fn not_a_rectangle() -> Error {
    Error::new("Only a surface with four corners makes a curtain wall. This one is skipped.")
}

fn not_upright() -> Error {
    Error::new(
        "Only an upright rectangular surface makes a curtain wall. A leaning or other surface is skipped.",
    )
}
