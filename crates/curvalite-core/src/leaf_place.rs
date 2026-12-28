//! Where the leaves of a door or a window stand in their frame: at the interior side, in the middle, or at the exterior
//! side (description 29). OPO makes them at the interior side, so the other two are the same parts moved across the frame.

use opo_engine::Part;

use crate::part_body::PartBody;
use serde::{Deserialize, Serialize};

use crate::preview::bounds;

/// Which side of the frame the leaves stand at.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum LeafPlace {
    /// Where OPO makes them, and where VisualARQ starts.
    #[default]
    Interior,
    /// Their middle is the middle of the frame.
    Centre,
    /// The other side of the frame: the mirror image of the interior place.
    Exterior,
}

impl LeafPlace {
    pub(crate) fn is_interior(&self) -> bool {
        *self == LeafPlace::Interior
    }
}

/// The middle of the parts with these names, across the frame.
fn middle(parts: &[Part], names: &[&str]) -> Option<f64> {
    let (low, high) = parts
        .iter()
        .filter(|p| p.part.as_deref().is_some_and(|n| names.contains(&n)))
        .filter_map(|p| bounds(&p.body))
        .fold((f64::MAX, f64::MIN), |(l, h), b| {
            (l.min(b[0][1]), h.max(b[1][1]))
        });
    (low <= high).then_some((low + high) / 2.0)
}

/// How far the leaves have to move across the frame, measured from the parts as OPO makes them. It does not matter which
/// way the door or window is turned: the offset is from where the leaf is to where the frame says.
pub(crate) fn offset(parts: &[Part], leaf: &[&str], place: LeafPlace) -> f64 {
    let (Some(at), frame) = (middle(parts, leaf), middle(parts, &["Frame"])) else {
        return 0.0;
    };
    let to_middle = frame.unwrap_or(0.0) - at;
    match place {
        LeafPlace::Interior => 0.0,
        LeafPlace::Centre => to_middle,
        LeafPlace::Exterior => 2.0 * to_middle,
    }
}

/// The same parts with those that have these names moved across the frame.
pub(crate) fn moved(parts: Vec<Part>, names: &[&str], by: f64) -> Vec<Part> {
    if by == 0.0 {
        return parts;
    }
    parts
        .into_iter()
        .map(|p| {
            if p.part.as_deref().is_some_and(|n| names.contains(&n)) {
                let body = p.body.mapped(&|[x, y, z]: [f64; 3]| [x, y + by, z]);
                p.with_body(body)
            } else {
                p
            }
        })
        .collect()
}
