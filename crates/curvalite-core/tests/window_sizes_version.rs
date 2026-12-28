//! The published 0.1.4 already reads and keeps window styles with named sizes (its WindowStyle has them, with tests and the
//! Rhino window). So a window of such a style must stay at a number that 0.1.4 reads, and not be refused by it.

mod common;

use common::{id, session};
use curvalite_core::Edit;
use curvalite_core::Session;
use serde_json::{Value, json};

/// The highest door number that 0.1.4 reads.
const DOOR_014: u32 = 9;

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A one-leaf window in a wall.
fn window() -> Session {
    let mut s = session();
    s.apply(&[
        common::add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "style": "One leaf", "width": null, "height": null, "elevation": 0.9 }
        })),
    ])
    .unwrap();
    s
}

fn version(s: &Session) -> u32 {
    s.model().doors[&id(2)].version
}

#[test]
fn a_window_without_sizes_keeps_the_number_0_1_4_reads() {
    let s = window();
    assert!(
        version(&s) <= DOOR_014,
        "a plain window is read by 0.1.4, version {}",
        version(&s)
    );
}

#[test]
fn a_window_style_with_named_sizes_stays_readable_by_0_1_4() {
    let mut s = window();
    let name = s.model().window_styles[0].name.clone();
    let mut style = json!(s.model().window_styles[0]);
    style["sizes"] = json!([{ "name": "Small", "width": 0.6, "height": 1.0 }]);
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": name, "style": style }),
    )])
    .unwrap();
    assert!(
        version(&s) <= DOOR_014,
        "a window of a style with sizes is read by 0.1.4, version {}",
        version(&s)
    );
}
