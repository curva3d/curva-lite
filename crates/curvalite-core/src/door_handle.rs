//! The handle of a door: which side of the leaf it is on, and how far from the edge. OPO makes the lever and
//! takes its height and its backset; the plate under it is made as for windows (`window_handle`).

use opo_engine::Part;
use serde::{Deserialize, Serialize};

use crate::door_style::DoorStyle;
use crate::opo::HIDDEN_PART;
use crate::preview::bounds;
use crate::window_handle;

/// OPO's backset, from the edge of the leaf to the middle of the handle, may only be this much.
pub(crate) const BACKSET: (f64, f64) = (0.04, 0.1);
/// The gap between the leaf and the inner edge of the frame that OPO starts with.
const FIT_GAP: f64 = 0.005;

/// Which side of the leaf has a handle. The interior side is the one the door opens to.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum HandleSide {
    /// One on each side, as OPO makes it.
    #[default]
    Both,
    /// Only on the side that the door opens to.
    Interior,
    /// Only on the other side.
    Exterior,
}

impl HandleSide {
    pub(crate) fn is_both(&self) -> bool {
        *self == HandleSide::Both
    }
}

/// The distance from the edge of the leaf to the middle of the handle that a style asks for, or `None` for OPO's.
fn wanted(style: &DoorStyle) -> Option<f64> {
    style.handle_edge.map(|edge| edge + FIT_GAP)
}

/// The backset to give OPO: what the style asks for, as far as OPO allows.
pub(crate) fn backset(style: &DoorStyle) -> Option<f64> {
    wanted(style).map(|w| w.clamp(BACKSET.0, BACKSET.1))
}

/// What the height of the handle is measured from.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum HandleFrom {
    /// The floor, as OPO does: the height is that of the middle of the handle above the floor.
    #[default]
    Floor,
    /// The bottom of the leaf, going up by the height.
    Bottom,
    /// The middle of the leaf, going up by the height (down when it is less than zero).
    Middle,
    /// The top of the leaf, going down by the height.
    Top,
}

impl HandleFrom {
    pub(crate) fn is_floor(&self) -> bool {
        *self == HandleFrom::Floor
    }
}

/// The height that OPO is given: the style's own when it counts from the floor, else OPO's start, and the rest is moved by hand.
pub(crate) fn opo_height(style: &DoorStyle) -> f64 {
    if style.handle_from.is_floor() {
        style.handle_height
    } else {
        OPO_HEIGHT
    }
}

/// OPO's start height of a handle.
const OPO_HEIGHT: f64 = 1.0;

/// OPO's own backset, when a style does not ask for another.
const OPO_BACKSET: f64 = 0.055;

fn middle_of(b: [[f64; 3]; 2], axis: usize) -> f64 {
    (b[0][axis] + b[1][axis]) / 2.0
}

/// The parts of a door with its handle made as the style says. OPO's hardware has the hinges and, for each side
/// of the leaf, the lever, its rose and the key rose; the hinges stay as they are and the rest of each side is one
/// handle, so that it gets one plate. The interior side is the one that the leaf is on when it is closed.
pub(crate) fn made(parts: Vec<Part>, style: &DoorStyle) -> Vec<Part> {
    let is_hardware = |p: &Part| p.part.as_deref() == Some(HIDDEN_PART);
    let of = |name: &str| -> Vec<[[f64; 3]; 2]> {
        parts
            .iter()
            .filter(|p| p.part.as_deref() == Some(name))
            .filter_map(|p| bounds(&p.body))
            .collect()
    };
    let leaf = of("Leaf");
    let (Some(low), Some(high)) = (
        leaf.iter().map(|b| b[0][0]).reduce(f64::min),
        leaf.iter().map(|b| b[1][0]).reduce(f64::max),
    ) else {
        return parts;
    };
    let leaf_y = leaf.iter().map(|b| middle_of(*b, 1)).sum::<f64>() / leaf.len() as f64;
    let frame_y = {
        let frame = of("Frame");
        frame.iter().map(|b| middle_of(*b, 1)).sum::<f64>() / frame.len().max(1) as f64
    };
    let interior_is_up = leaf_y > frame_y;
    let (leaf_low, leaf_high) = parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Leaf"))
        .filter_map(|p| bounds(&p.body))
        .fold((f64::MAX, f64::MIN), |(l, h), b| {
            (l.min(b[0][2]), h.max(b[1][2]))
        });
    let near_end = |b: &[[f64; 3]; 2]| {
        let z = middle_of(*b, 2);
        z - leaf_low < 0.4 || leaf_high - z < 0.4
    };
    // The hinges are at the ends of the leaf, and the handles are on the other side of it.
    let hinge_x: Vec<f64> = parts
        .iter()
        .filter(|p| is_hardware(p))
        .filter_map(|p| bounds(&p.body))
        .filter(near_end)
        .map(|b| middle_of(b, 0))
        .collect();
    let hinge_side = hinge_x.iter().sum::<f64>() / hinge_x.len().max(1) as f64;
    let lock_side = if hinge_side > (low + high) / 2.0 {
        -1.0
    } else {
        1.0
    };
    let is_hinge = |p: &Part| {
        bounds(&p.body).is_some_and(|b| {
            near_end(&b) && (middle_of(b, 0) > (low + high) / 2.0) != (lock_side > 0.0)
        })
    };
    let (hardware, mut others): (Vec<Part>, Vec<Part>) = parts.into_iter().partition(is_hardware);
    let (hinges, handles): (Vec<Part>, Vec<Part>) = hardware.into_iter().partition(is_hinge);
    // Where the middle of the handle is wanted.
    let height = match style.handle_from {
        HandleFrom::Floor => style.handle_height,
        HandleFrom::Bottom => leaf_low + style.handle_height,
        HandleFrom::Middle => (leaf_low + leaf_high) / 2.0 + style.handle_height,
        HandleFrom::Top => leaf_high - style.handle_height,
    };
    let rise = height - opo_height(style);
    let mut sides: [Vec<Part>; 2] = [Vec::new(), Vec::new()];
    for part in handles {
        let up = bounds(&part.body).is_some_and(|b| middle_of(b, 1) > leaf_y);
        sides[usize::from(up)].push(part);
    }
    for (up, side) in sides.into_iter().enumerate() {
        let is_interior = (up == 1) == interior_is_up;
        let wanted_here = match style.handle_side {
            HandleSide::Both => true,
            HandleSide::Interior => is_interior,
            HandleSide::Exterior => !is_interior,
        };
        let Some(first) = side.first().cloned() else {
            continue;
        };
        if !wanted_here {
            continue;
        }
        let shift = match (wanted(style), backset(style)) {
            (Some(w), Some(b)) => (b - w) * lock_side,
            _ => 0.0,
        };
        let of = side
            .into_iter()
            .map(|p| p.body.mapped(&|q| [q[0] + shift, q[1], q[2] + rise]))
            .collect();
        others.push(Part {
            body: opo_engine::Body::Union { of },
            ..first
        });
    }
    let edge = if lock_side > 0.0 { high } else { low };
    let across = edge - lock_side * wanted(style).unwrap_or(OPO_BACKSET);
    let made = window_handle::made_at(others, &style.look, Some((across, height)), Some(leaf_y));
    made.into_iter().chain(hinges).collect()
}

/// The parts of a door with its leaf and its handles turned about the hinges until the leaf stands open this many
/// degrees. The leaf turns to the side that it is on when it is closed, which is where the swing in a plan is.
pub(crate) fn opened(parts: Vec<Part>, degrees: f64, hinge_at_low: Option<bool>) -> Vec<Part> {
    let is_hardware = |p: &Part| p.part.as_deref() == Some(HIDDEN_PART);
    let is_leaf = |p: &Part| p.part.as_deref() == Some("Leaf");
    let boxes = |keep: &dyn Fn(&Part) -> bool| -> Vec<[[f64; 3]; 2]> {
        parts
            .iter()
            .filter(|p| keep(p))
            .filter_map(|p| bounds(&p.body))
            .collect()
    };
    let leaf = boxes(&is_leaf);
    let frame = boxes(&|p: &Part| p.part.as_deref() == Some("Frame"));
    let (leaf_low, leaf_high) = leaf.iter().fold((f64::MAX, f64::MIN), |(l, h), b| {
        (l.min(b[0][2]), h.max(b[1][2]))
    });
    // The hinges are at the ends of the leaf, and the handle is between them.
    let hinge_shape = |b: &[[f64; 3]; 2]| {
        let z = middle_of(*b, 2);
        z - leaf_low < 0.4 || leaf_high - z < 0.4
    };
    let (Some(low), Some(high)) = (
        leaf.iter().map(|b| b[0][0]).reduce(f64::min),
        leaf.iter().map(|b| b[1][0]).reduce(f64::max),
    ) else {
        return parts;
    };
    let Some(hinge_at_low) = hinge_at_low else {
        return parts;
    };
    if degrees <= 0.0 {
        return parts;
    }
    let mean = |v: &[[[f64; 3]; 2]], axis: usize| {
        v.iter().map(|b| middle_of(*b, axis)).sum::<f64>() / v.len().max(1) as f64
    };
    let leaf_y = mean(&leaf, 1);
    let opens_up = leaf_y > mean(&frame, 1);
    let hinge = (if hinge_at_low { low } else { high }, leaf_y);
    // Turning by `phi` takes the free end, which is at `lock` from the hinge, to the side that the leaf opens to.
    let lock = if hinge_at_low { 1.0 } else { -1.0 };
    let phi = degrees.to_radians() * if opens_up { 1.0 } else { -1.0 } * lock;
    let (sin, cos) = phi.sin_cos();
    let turn = |q: [f64; 3]| {
        let (dx, dy) = (q[0] - hinge.0, q[1] - hinge.1);
        [
            hinge.0 + dx * cos - dy * sin,
            hinge.1 + dx * sin + dy * cos,
            q[2],
        ]
    };
    parts
        .into_iter()
        .map(|p| {
            let turns = is_leaf(&p)
                || (is_hardware(&p) && !bounds(&p.body).is_some_and(|b| hinge_shape(&b)));
            if turns {
                Part {
                    body: p.body.mapped(&turn),
                    ..p
                }
            } else {
                p
            }
        })
        .collect()
}

/// Whether the hinges of OPO's door, which are there before its hardware is left out, are at the low end of the leaf.
pub(crate) fn hinge_at_low(parts: &[Part]) -> Option<bool> {
    let ends = |keep: &dyn Fn(&[[f64; 3]; 2]) -> bool| -> Vec<f64> {
        parts
            .iter()
            .filter(|p| p.part.as_deref() == Some(HIDDEN_PART))
            .filter_map(|p| bounds(&p.body))
            .filter(|b| keep(b))
            .map(|b| middle_of(b, 0))
            .collect()
    };
    let leaf: Vec<[[f64; 3]; 2]> = parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Leaf"))
        .filter_map(|p| bounds(&p.body))
        .collect();
    let (floor, top) = leaf.iter().fold((f64::MAX, f64::MIN), |(l, h), b| {
        (l.min(b[0][2]), h.max(b[1][2]))
    });
    let hinges = ends(&|b| {
        let z = middle_of(*b, 2);
        z - floor < 0.4 || top - z < 0.4
    });
    let low = leaf.iter().map(|b| b[0][0]).reduce(f64::min)?;
    let high = leaf.iter().map(|b| b[1][0]).reduce(f64::max)?;
    let at = hinges.iter().sum::<f64>() / hinges.len().max(1) as f64;
    (!hinges.is_empty()).then_some(at < (low + high) / 2.0)
}
