//! How the walls at one corner meet, as the user chose it (docs/behaviour/26-curved-walls.md,
//! "The kind of joint"). The choice belongs to the corner, that is to the set of walls, so it
//! is kept in each of them and found again when the walls are moved apart and come back.

use serde::{Deserialize, Serialize};

use crate::model::Id;

/// The kind of joint.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum JoinSetting {
    /// A mitre between walls of the same style and a butt between walls of different styles.
    #[default]
    Automatic,
    /// Not joined.
    None,
    /// Cut along the line between the crossings of the faces.
    Mitre,
    /// One runs through, the other stops at its face.
    Butt,
}

/// The kind and the sort order of the joint of some walls.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct JoinChoice {
    /// The walls that meet, itself included, in any order.
    pub walls: Vec<Id>,
    /// The kind.
    #[serde(default)]
    pub kind: JoinSetting,
    /// The sort order, from 1: which of the orders of the walls decides who runs through.
    #[serde(default = "first")]
    pub order: u32,
}

fn first() -> u32 {
    1
}

/// The `n`th (from 0) order of `count` places, in the order of a dictionary: 0 is 0, 1, 2 ..., then 0, 2, 1 ...
pub fn permutation(count: usize, n: u32) -> Vec<usize> {
    let mut left: Vec<usize> = (0..count).collect();
    let total: u32 = (1..=count as u32).product();
    let mut rest = n % total.max(1);
    let mut out = Vec::with_capacity(count);
    for places in (1..=count).rev() {
        let size: u32 = (1..places as u32).product();
        let at = (rest / size.max(1)) as usize;
        rest %= size.max(1);
        out.push(left.remove(at));
    }
    out
}
