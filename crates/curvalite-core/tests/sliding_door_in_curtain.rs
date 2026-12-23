//! A sliding door in a curtain wall is saved as the version that 0.1.4 refuses, and opens again with its kind and its
//! curtain wall.

mod common;

use common::curtain::{curtain, edit, made, pieces, shape};
use common::id;
use curvalite_core::door::Door;
use curvalite_core::door_style::{OpeningKind, starting_door_styles};
use curvalite_core::versions::DOOR_CURTAIN;
use curvalite_core::{Edit, Session};
use serde_json::json;

/// The middles, along the wall, of its mullions in order.
fn mullions_of(s: &Session) -> Vec<f64> {
    let mut xs: Vec<f64> = pieces(&shape(s, 1))
        .iter()
        .filter(|p| p.material == "aluminium" && p.is_upright())
        .map(|p| (p.low[0] + p.high[0]) / 2.0)
        .collect();
    xs.sort_by(f64::total_cmp);
    xs.dedup_by(|a, b| (*a - *b).abs() < 1e-6);
    xs
}

/// A door 2.1 m high at `x` in curtain wall 1, with its curtain record.
fn door_in_wall(s: &mut Session, x: f64) {
    s.apply(&[
        edit(json!({ "do": "add_door", "id": id(20), "kind": "door", "at": [x, 0.0, 0.0] })),
        edit(json!({ "do": "change_doors", "ids": [id(20)], "settings": { "width": 0.9, "height": 2.1, "elevation": 0.0 } })),
        edit(json!({ "do": "set_door_curtain", "id": id(20), "curtain": { "curtain_wall": id(1), "at": x } })),
    ])
    .unwrap();
}

/// The style of the door, changed to a sliding one under the same name.
fn make_sliding(s: &mut Session) -> Edit {
    let name = s.model().doors[&id(20)].settings.style.clone();
    let mut style = serde_json::to_value(&starting_door_styles()[0]).unwrap();
    style["opening"] = json!("sliding");
    edit(json!({ "do": "change_door_style", "name": name, "style": style }))
}

#[test]
fn a_sliding_door_in_a_curtain_wall_is_saved_as_the_curtain_number_and_opens_again() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    let xs = mullions_of(&s);
    door_in_wall(&mut s, xs[1]);
    let sliding = make_sliding(&mut s);
    s.apply(&[sliding]).unwrap();

    let door: &Door = &s.model().doors[&id(20)];
    assert_eq!(
        door.door_style.as_ref().map(|d| d.opening),
        Some(OpeningKind::Sliding)
    );
    assert!(
        door.curtain.is_some(),
        "the door is still in its curtain wall"
    );
    assert_eq!(
        door.version, DOOR_CURTAIN,
        "0.1.4 refuses this number, so it cannot open it as a hinged door"
    );

    // It opens again with its kind and its curtain wall.
    let saved = serde_json::to_value(door).unwrap();
    let back: Door = serde_json::from_value(saved).unwrap();
    assert_eq!(
        back.door_style.as_ref().map(|d| d.opening),
        Some(OpeningKind::Sliding)
    );
    assert_eq!(back.curtain, door.curtain);
    assert!(shape(&s, 1).volume > 0.0);
}
