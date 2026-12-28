//! A window's handle stands on its sash. With the frame of the glass left out there is no sash, so the handle goes too.

mod common;

use common::{id, session};
use curvalite_core::session::ChangedDoor;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A one-leaf window in a wall, its style changed by these values.
fn window_with(values: Json) -> Session {
    let mut s = session();
    s.apply(&[
        common::add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "style": "One leaf", "width": null, "height": null, "elevation": 0.9 }
        })),
    ])
    .unwrap();
    let mut style = json!(s.model().window_styles[0]);
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    let name = s.model().window_styles[0].name.clone();
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": name, "style": style }),
    )])
    .unwrap();
    s
}

fn shown(s: &Session) -> ChangedDoor {
    s.shapes(&[id(2)]).unwrap().doors.remove(0)
}

fn handles(d: &ChangedDoor) -> usize {
    // The handle is OPO's "Hardware" part.
    d.parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Hardware"))
        .count()
}

#[test]
fn a_handle_stays_on_a_sash_that_is_there() {
    let s = window_with(json!({ "handle": true, "glass_frame": true }));
    assert!(
        handles(&shown(&s)) > 0,
        "with its sash, the window has its handle"
    );
}

#[test]
fn a_handle_goes_with_its_sash_when_the_frame_of_the_glass_is_left_out() {
    let s = window_with(json!({ "handle": true, "glass_frame": false }));
    assert_eq!(
        handles(&shown(&s)),
        0,
        "with no sash there is no handle standing on the frame"
    );
}
