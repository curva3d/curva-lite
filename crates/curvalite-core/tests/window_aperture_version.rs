//! Only a window whose sash moves with its aperture is saved with the number that 0.1.4 refuses. Another looks the same in both.

mod common;

use common::*;
use curvalite_core::versions::DOOR_NEWEST;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn window_in_wall() -> Session {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "style": "One leaf", "width": null, "height": null, "elevation": 0.9 }
        })),
    ])
    .unwrap();
    s
}

#[test]
fn a_closed_window_keeps_its_number() {
    let s = window_in_wall();
    let window = &s.model().doors[&id(2)];
    assert!(
        window.version < DOOR_NEWEST,
        "a closed window is not raised to the number 0.1.4 refuses"
    );
}

#[test]
fn a_window_whose_sash_stays_where_it_is_can_still_be_read_by_0_1_4() {
    let mut s = window_in_wall();
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "aperture": 50.0 } }),
    )])
    .unwrap();
    let window = &s.model().doors[&id(2)];
    assert_eq!(window.settings.aperture, 50.0);
    assert!(window.version < DOOR_NEWEST);
    let shown = s.shapes(&[id(2)]).unwrap();
    assert_eq!(shown.doors[0].not_shown, ["aperture"]);
}

#[test]
fn an_awning_window_that_is_open_is_refused_by_0_1_4_and_drawn_open() {
    let mut s = window_in_wall();
    let mut style = json!(s.model().window_styles[0]);
    style["name"] = json!("Awning");
    style["opening"] = json!("awning");
    s.apply(&[
        edit(json!({ "do": "add_window_style", "style": style })),
        edit(json!({ "do": "change_doors", "ids": [id(2)], "settings": { "style": "Awning", "aperture": 50.0 } })),
    ])
    .unwrap();
    assert_eq!(s.model().doors[&id(2)].version, DOOR_NEWEST);
    let shown = s.shapes(&[id(2)]).unwrap();
    assert!(shown.doors[0].not_shown.is_empty());
}
