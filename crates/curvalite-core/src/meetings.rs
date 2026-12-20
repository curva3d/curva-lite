//! How walls of different styles meet (docs/behaviour/03-layered-walls.md, "Where walls meet").
//!
//! Walls of one style meet in a mitre, which is what OPO does when nothing is said. Walls of
//! different styles meet with a butt: one runs through and the other stops against it, layer by
//! layer. OPO lets the wall that comes first in the list run through, so the list is put in the
//! order of the rule: a wall with a core before one without, then the thicker one, then the one
//! drawn first.

use opo_recipe::joins::{JoinKind, JoinOverride, WallEnd};

use crate::opo::WallPlan;
use crate::plan::nearest_on_segment;
use crate::styles::LayerKind;

/// The walls in the order OPO is given them, which of them is asked for, and where they butt.
pub(crate) struct Arranged {
    pub walls: Vec<WallPlan>,
    pub which: usize,
    pub overrides: Vec<JoinOverride>,
}

/// Puts the walls in the order of the rule and finds the ends that butt.
pub(crate) fn arrange(walls: &[WallPlan], which: usize) -> Arranged {
    let mut order: Vec<usize> = (0..walls.len()).collect();
    // A stable sort keeps the order of drawing for walls that rank the same, and walls of one
    // style always do.
    order.sort_by_key(|&i| {
        let w = &walls[i];
        (
            !has_core(w),
            std::cmp::Reverse((thickness(w) * 1e6).round() as i64),
        )
    });
    let sorted: Vec<WallPlan> = order.iter().map(|&i| walls[i].clone()).collect();
    let which = order.iter().position(|&i| i == which).unwrap_or(0);
    let overrides = butts(&sorted);
    Arranged {
        walls: sorted,
        which,
        overrides,
    }
}

/// Whether the middle layer of the wall is a core.
fn has_core(w: &WallPlan) -> bool {
    w.layers
        .get(w.layers.len() / 2)
        .is_some_and(|l| l.1 == LayerKind::Core)
}

fn thickness(w: &WallPlan) -> f64 {
    w.layers.iter().map(|l| l.0).sum::<f64>() * w.scale
}

/// A butt at each end of a wall that comes to a wall of another style at its own height.
fn butts(walls: &[WallPlan]) -> Vec<JoinOverride> {
    let mut ends = std::collections::BTreeSet::new();
    for (i, a) in walls.iter().enumerate() {
        for (j, b) in walls.iter().enumerate() {
            let same_style = a.layers == b.layers && a.scale == b.scale;
            if i == j || same_style || !overlap_in_height(a, b) {
                continue;
            }
            let near = (thickness(a) + thickness(b)) / 2.0 + 1e-3;
            for (at, point) in a.line.iter().enumerate() {
                if nearest_on_segment(*point, b.line[0], b.line[1]).1 <= near {
                    ends.insert((i, at));
                }
            }
        }
    }
    ends.into_iter()
        .map(|(wall, at)| JoinOverride {
            wall,
            end: if at == 0 {
                WallEnd::Start
            } else {
                WallEnd::End
            },
            kind: JoinKind::Butt,
        })
        .collect()
}

/// Whether the two walls stand at a common height.
fn overlap_in_height(a: &WallPlan, b: &WallPlan) -> bool {
    a.bottom < b.bottom + b.height && b.bottom < a.bottom + a.height
}
