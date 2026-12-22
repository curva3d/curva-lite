//! Many walls and a slab in one edit, on a computer with few cores. Working out how they meet shares its work out over threads
//! while other threads wait for it, so it must not need the ones that wait.
//!
//! This is a file of its own because the number of threads can be set only once in a program.

mod common;

use common::{id, session, styled};
use curvalite_core::Edit;
use serde_json::json;

const OUTSIDE: &str = "Outside wall 350 mm";

#[test]
fn walls_keep_their_corners_with_two_threads() {
    let pool = rayon::ThreadPoolBuilder::new().num_threads(2);
    pool.build_global().unwrap();
    let mut edits = Vec::new();
    for i in 0..6_u32 {
        let at = f64::from(i) * 4.0;
        let n = 2 * u128::from(i);
        edits.push(styled(1 + n, OUTSIDE, [at, 0.0], [at, 20.0]));
        edits.push(styled(2 + n, OUTSIDE, [0.0, at], [20.0, at]));
    }
    let boundary = [[-1.0, -1.0], [21.0, -1.0], [21.0, 21.0], [-1.0, 21.0]];
    let slab: Edit = serde_json::from_value(json!({
        "do": "add_slab", "id": id(50),
        "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
        "settings": { "elevation": 1.0 }
    }))
    .unwrap();
    edits.push(slab);
    let mut s = session();
    let changes = s.apply(&edits).unwrap();
    assert_eq!(changes.walls.len(), 12);
    let messages: Vec<String> = changes.problems.iter().map(|p| format!("{p:?}")).collect();
    assert!(messages.is_empty(), "{messages:?}");
}
