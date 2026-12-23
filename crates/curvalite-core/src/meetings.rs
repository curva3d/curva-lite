//! How walls of different styles meet (docs/behaviour/03-layered-walls.md, "Where walls meet").
//!
//! Walls of one style meet in a mitre, which is what OPO does when nothing is said. Walls of
//! different styles meet with a butt: one runs through and the other stops against it, layer by
//! layer. OPO lets the wall that comes first in the list run through, so the list is put in the
//! order of the rule: a wall with a core before one without, then the thicker one, then the one
//! drawn first.

use opo_recipe::joins::{JoinKind, JoinOverride, WallEnd};

use crate::joint_choice::{JoinSetting, permutation};
use crate::opo::WallPlan;
use crate::plan::nearest_on_segment;
use crate::styles::LayerKind;

/// The walls in the order OPO is given them, which of them is asked for, and where they butt.
pub(crate) struct Arranged {
    pub walls: Vec<WallPlan>,
    pub which: usize,
    pub overrides: Vec<JoinOverride>,
}

impl Arranged {
    /// Keeps only the walls at these places, given in order, and what was chosen for them.
    pub(crate) fn keep(&mut self, places: &[usize]) {
        let now = |was: usize| places.binary_search(&was).ok();
        self.overrides = self
            .overrides
            .iter()
            .filter_map(|o| {
                Some(JoinOverride {
                    wall: now(o.wall)?,
                    ..*o
                })
            })
            .collect();
        self.which = now(self.which).unwrap_or(0);
        self.walls = places.iter().map(|&i| self.walls[i].clone()).collect();
    }
}

/// Puts the walls in the order of the rule, changes it where the user chose another order for a corner, and finds the ends
/// that butt or are set to another kind.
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
    let chosen = choices(walls);
    for (members, _, n) in chosen.iter().filter(|c| c.2 > 1) {
        // The walls of the corner keep their places in the list, and take them in another order.
        let mut slots: Vec<usize> = members
            .iter()
            .filter_map(|m| order.iter().position(|o| o == m))
            .collect();
        slots.sort_unstable();
        let ranked: Vec<usize> = slots.iter().map(|&s| order[s]).collect();
        for (slot, p) in slots.iter().zip(permutation(ranked.len(), n - 1)) {
            order[*slot] = ranked[p];
        }
    }
    let sorted: Vec<WallPlan> = order.iter().map(|&i| walls[i].clone()).collect();
    let at = |original: usize| order.iter().position(|&i| i == original).unwrap_or(0);
    let which = at(which);
    let mut overrides = butts(&sorted);
    for (members, kind, _) in &chosen {
        let kind = match kind {
            JoinSetting::Automatic => continue,
            JoinSetting::None => JoinKind::None,
            JoinSetting::Mitre => JoinKind::Mitre,
            JoinSetting::Butt => JoinKind::Butt,
        };
        let members: Vec<usize> = members.iter().map(|&m| at(m)).collect();
        for &a in &members {
            for &b in members.iter().filter(|&&b| b != a) {
                for end in meeting_ends(&sorted[a], &sorted[b]) {
                    overrides.retain(|o| !(o.wall == a && o.end == end));
                    overrides.push(JoinOverride { wall: a, end, kind });
                }
            }
        }
    }
    Arranged {
        walls: sorted,
        which,
        overrides,
    }
}

/// The corners that the user chose a kind or an order for: the walls (as places in `walls`), the kind and the order.
fn choices(walls: &[WallPlan]) -> Vec<(Vec<usize>, JoinSetting, u32)> {
    let mut found: Vec<(Vec<usize>, JoinSetting, u32)> = Vec::new();
    for meet in walls.iter().flat_map(|w| &w.meets) {
        let mut members: Vec<usize> = walls
            .iter()
            .enumerate()
            .filter(|(_, w)| w.id.is_some_and(|id| meet.with.contains(&id)))
            .map(|(i, _)| i)
            .collect();
        members.sort_unstable();
        if members.len() > 1 && !found.iter().any(|f| f.0 == members) {
            found.push((members, meet.kind, meet.order));
        }
    }
    found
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

/// The ends of `a` that come to `b`.
fn meeting_ends(a: &WallPlan, b: &WallPlan) -> Vec<WallEnd> {
    let near = (thickness(a) + thickness(b)) / 2.0 + 1e-3;
    let ends = [(0, WallEnd::Start), (1, WallEnd::End)];
    ends.into_iter()
        .filter(|&(at, _)| nearest_on_segment(a.line[at], b.line[0], b.line[1]).1 <= near)
        .map(|(_, end)| end)
        .collect()
}

/// A butt at each end of a wall that comes to a wall of another style at its own height.
fn butts(walls: &[WallPlan]) -> Vec<JoinOverride> {
    let mut found: Vec<JoinOverride> = Vec::new();
    for (i, a) in walls.iter().enumerate() {
        for (j, b) in walls.iter().enumerate() {
            let same_style = a.layers == b.layers && a.scale == b.scale;
            if i == j || same_style || !overlap_in_height(a, b) {
                continue;
            }
            for end in meeting_ends(a, b) {
                if !found.iter().any(|o| o.wall == i && o.end == end) {
                    found.push(JoinOverride {
                        wall: i,
                        end,
                        kind: JoinKind::Butt,
                    });
                }
            }
        }
    }
    found
}

/// Whether the two walls stand at a common height.
fn overlap_in_height(a: &WallPlan, b: &WallPlan) -> bool {
    a.bottom < b.bottom + b.height && b.bottom < a.bottom + a.height
}
