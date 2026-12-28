//! The plan swing of a door's leaf stands on the leaf's side of the frame: at the interior it is on the interior (+y) side
//! of the frame's middle, and at the exterior on the other side. The style window's picture draws these same lines.

mod common;

use common::{add_door, id, session};
use curvalite_core::door_style::starting_door_styles;
use curvalite_core::{Edit, Session};
use serde_json::{Value, json};

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// The lowest and highest y of a door's swing in the style picture, with its leaves at `place`.
fn swing_span(place: &str) -> (f64, f64) {
    let s: Session = session();
    let starting = &starting_door_styles()[0];
    let mut style = serde_json::to_value(starting).unwrap();
    style["leaf_place"] = json!(place);
    let edits = [
        edit(json!({ "do": "change_door_style", "name": starting.name, "style": style })),
        add_door(2, [2.0, 0.0]),
    ];
    let preview = s.example(&edits).unwrap();
    let object = preview
        .objects
        .iter()
        .find(|o| o.id == id(2))
        .expect("the door in the picture");
    let ys = object.details.iter().flatten().map(|p| p[1]);
    let low = ys.clone().fold(f64::MAX, f64::min);
    let high = ys.fold(f64::MIN, f64::max);
    (low, high)
}

#[test]
fn the_swing_is_on_the_interior_side_with_the_leaf_at_the_interior() {
    let (low, high) = swing_span("interior");
    assert!(
        high > 0.0,
        "swing spans y {low} to {high}, expected on the interior (+y) side"
    );
}

#[test]
fn the_swing_is_on_the_exterior_side_with_the_leaf_at_the_exterior() {
    let (low, high) = swing_span("exterior");
    assert!(
        low < 0.0,
        "swing spans y {low} to {high}, expected on the exterior (-y) side"
    );
}
