//! Which walls join without a line between them.

mod common;

use common::{add_wall, id, session, styled};
use curvalite_core::{Edit, Id, Session};
use serde_json::json;

fn joined(edits: &[Edit]) -> Vec<[Id; 2]> {
    let mut s = session();
    s.apply(edits).unwrap();
    pairs(&s)
}

fn pairs(s: &Session) -> Vec<[Id; 2]> {
    s.joints().iter().map(|j| j.walls).collect()
}

#[test]
fn walls_of_one_style_join_at_corners_sides_and_crossings() {
    let first = || add_wall(1, [0.0, 0.0], [6.0, 0.0]);
    let others = [
        add_wall(2, [6.0, 0.0], [6.0, 3.0]),
        add_wall(2, [5.95, 0.08], [6.0, 3.0]),
        add_wall(2, [3.0, 0.1], [3.0, 3.0]),
        add_wall(2, [3.0, -3.0], [3.0, 3.0]),
        add_wall(2, [6.1, 0.0], [9.0, 0.0]),
    ];
    for other in others {
        assert_eq!(
            joined(&[first(), other.clone()]),
            [[id(1), id(2)]],
            "{other:?}"
        );
    }
}

#[test]
fn other_walls_do_not() {
    let first = || add_wall(1, [0.0, 0.0], [6.0, 0.0]);
    let others = [
        (
            "another style",
            styled(2, "Partition 100 mm", [3.0, 0.0], [3.0, 3.0]),
        ),
        ("side by side", add_wall(2, [0.0, 0.3], [6.0, 0.3])),
        ("too far away", add_wall(2, [3.0, 0.5], [3.0, 3.0])),
    ];
    for (why, other) in others {
        assert!(joined(&[first(), other]).is_empty(), "{why}");
    }
    // On top of each other.
    let mut s = session();
    s.apply(&[first(), add_wall(2, [0.0, 0.0], [6.0, 0.0])])
        .unwrap();
    assert_eq!(pairs(&s).len(), 1);
    let up: Edit = serde_json::from_value(
        json!({ "do": "change_walls", "ids": [id(2)], "settings": { "elevation": 2.7 } }),
    )
    .unwrap();
    s.apply(&[up]).unwrap();
    assert!(pairs(&s).is_empty());
}
