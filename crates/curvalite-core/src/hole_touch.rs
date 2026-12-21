//! A hole whose shape touches the edge of its wall in a single point cannot be made into a solid by Rhino: a circle that stands
//! on the floor, or an arch that reaches the ceiling or the end of the wall. Such a hole is made a tenth of a millimetre further
//! in, only where the wall is made. The record keeps what the user typed.

use crate::model::Door;
use crate::plan::Point;

/// How far in a hole that touches an edge in one point is moved: a tenth of a millimetre.
const LIFT: f64 = 1e-4;
/// Distances closer than this are the same.
const SAME: f64 = 1e-6;

/// How many corners of the shape are on a line.
fn on(shape: &[Point], at: impl Fn(&Point) -> f64) -> usize {
    shape.iter().filter(|p| at(p).abs() < SAME).count()
}

/// How far along the wall and up a hole is moved so that it does not touch the edge of the wall in one point. `along` is where
/// its middle is on the wall and `up` where its bottom is, both from the start and the bottom of the wall.
pub(crate) fn nudge(
    door: &Door,
    (length, height): (f64, f64),
    (along, up): (f64, f64),
) -> (f64, f64) {
    let Some(shape) = door.outline() else {
        return (0.0, 0.0);
    };
    let (width, tall) = door.size();
    let by = |low_edge: f64, high_edge: f64, low_touches: bool, high_touches: bool| {
        if low_edge.abs() < SAME && low_touches {
            LIFT
        } else if (high_edge).abs() < SAME && high_touches {
            -LIFT
        } else {
            0.0
        }
    };
    let across = by(
        along - width / 2.0,
        along + width / 2.0 - length,
        on(&shape, |p| p[0] + width / 2.0) == 1,
        on(&shape, |p| p[0] - width / 2.0) == 1,
    );
    let upwards = by(
        up,
        up + tall - height,
        on(&shape, |p| p[1]) == 1,
        on(&shape, |p| p[1] - tall) == 1,
    );
    (across, upwards)
}
