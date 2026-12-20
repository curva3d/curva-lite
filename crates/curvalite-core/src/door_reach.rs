//! A door or window that lies over the end of its wall also cuts the wall that goes on in the same line, such as the
//! other part of a wall that was split.

use crate::hosting::edges_of;
use crate::model::{Door, Model, Wall};
use crate::plan::{cross, dot, offset, sub};
use crate::rules;

const SAME_LINE: f64 = 1e-6;

/// The middle of a wall, at its start.
fn middle_start(wall: &Wall) -> Option<[f64; 2]> {
    let aside = rules::middle_of_wall(&wall.settings, wall.thickness().ok()?);
    Some(offset(wall.start, wall.direction(), 0.0, aside))
}

/// The walls beside the wall of a door that the door reaches, each with how far its start is along the wall of the door.
pub(crate) fn also_cut<'a>(model: &'a Model, door: &Door, host: &Wall) -> Vec<(&'a Wall, f64)> {
    let Some(at) = door.host.as_ref().map(|h| h.at) else {
        return Vec::new();
    };
    let (Some(origin), (left, right)) = (middle_start(host), edges_of(door)) else {
        return Vec::new();
    };
    let along = host.direction();
    let mut found = Vec::new();
    for other in model.walls.values().filter(|w| w.id != host.id) {
        let Some(start) = middle_start(other) else {
            continue;
        };
        let shift = dot(sub(start, origin), along);
        let same_line = cross(along, sub(start, origin)).abs() < SAME_LINE
            && dot(other.direction(), along) > 1.0 - 1e-9;
        let overlaps = at + right > shift + 1e-6 && at + left < shift + other.length() - 1e-6;
        if same_line && overlaps {
            found.push((other, shift));
        }
    }
    found
}
