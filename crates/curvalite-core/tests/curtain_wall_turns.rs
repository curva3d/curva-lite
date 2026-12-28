//! The turn of the mullion and transom profiles of a curtain wall style, saved with a newer record.

mod common;

use common::curtain::{add_style, curtain, made, own, record};
use serde_json::{Value as Json, json};

fn turns(mullion: f64, transom: f64) -> Json {
    json!({ "turns": { "mullion": mullion, "transom": transom } })
}

#[test]
fn a_turn_beyond_a_half_turn_is_refused_with_a_message() {
    let refused = own(6.0, 3.0, &turns(200.0, 0.0)).unwrap_err();
    assert!(refused.contains("mullions"), "{refused}");
}

#[test]
fn a_turned_profile_is_drawn_differently_from_an_untuned_one() {
    let plain = own(6.0, 3.0, &json!({})).unwrap();
    let turned = own(6.0, 3.0, &turns(90.0, 0.0)).unwrap();
    assert_ne!(
        format!("{:?}", plain.parts),
        format!("{:?}", turned.parts),
        "a 90 degree turn must change the mullions"
    );
}

#[test]
fn a_wall_with_a_turn_needs_the_newest_version_and_one_without_does_not() {
    let mut s = made(&[add_style("Turned", &turns(90.0, 0.0))]);
    s.apply(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "style": "Turned", "height": 3.0 }),
    )])
    .unwrap();
    assert_eq!(
        record(&s, 1).version,
        curvalite_core::versions::CURTAIN_WALL_TURNS
    );
    s.apply(&[curtain(
        2,
        [0.0, 4.0],
        [6.0, 4.0],
        &json!({ "height": 3.0 }),
    )])
    .unwrap();
    assert_eq!(record(&s, 2).version, 1);
}
