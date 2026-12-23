//! A door's stop keeps its own name while the frame is on, when the style gives it attributes of its own. The stop is then
//! named Stop, not Frame, so its own colour is shown.

mod common;

use common::{add_door, add_wall, id, session};
use curvalite_core::door_style::starting_door_styles;
use curvalite_core::{Edit, Session};
use serde_json::{Value, json};

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A door in a wall, with the starting style changed to give its stop attributes of its own, and the frame on.
fn door_with_a_stop_of_its_own() -> Session {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    let name = s.model().doors[&id(2)].settings.style.clone();
    let mut style = serde_json::to_value(&starting_door_styles()[0]).unwrap();
    style["frame"] = json!(true);
    style["attributes"] = json!({ "parts": { "Stop": { "colour": { "own": "#ff0000" } } } });
    s.apply(&[edit(
        json!({ "do": "change_door_style", "name": name, "style": style }),
    )])
    .unwrap();
    s
}

#[test]
fn a_stop_with_attributes_of_its_own_stays_the_stop_while_the_frame_is_on() {
    let s = door_with_a_stop_of_its_own();
    let shape = s.shapes(&[id(2)]).unwrap().doors.remove(0);
    let names: Vec<&str> = shape
        .parts
        .iter()
        .filter_map(|p| p.part.as_deref())
        .collect();
    assert!(
        names.contains(&"Stop"),
        "the stop keeps its name, got {names:?}"
    );
}
