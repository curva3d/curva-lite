//! The frame round the edge of a curtain wall style: on or off, and its profiles, saved with a newer record.

mod common;

use common::curtain::{add_style, curtain, made, own, record};
use common::session;
use serde_json::{Value as Json, json};

fn frame(on: bool, width: f64, depth: f64) -> Json {
    json!({ "frame": { "on": on, "top_and_bottom": { "width": width, "depth": depth }, "sides": { "width": width, "depth": depth } } })
}

/// The parts of a 6 m wall, all of them: the frame is among them.
fn parts(values: &Json) -> usize {
    own(6.0, 3.0, values).unwrap().parts.len()
}

#[test]
fn a_frame_round_the_edge_has_members_and_one_left_out_has_fewer() {
    let with = parts(&frame(true, 0.05, 0.15));
    let without = parts(&frame(false, 0.05, 0.15));
    assert_ne!(with, without, "the frame on and off give the same parts");
}

#[test]
fn a_profile_outside_what_opo_takes_is_refused_with_a_message() {
    let refused = own(6.0, 3.0, &frame(true, 0.5, 0.15)).unwrap_err();
    assert!(refused.contains("wide"), "{refused}");
}

#[test]
fn a_frame_is_saved_with_its_style_and_a_style_without_one_is_not() {
    let mut s = session();
    s.apply(&[add_style("Framed", &frame(true, 0.05, 0.15))])
        .unwrap();
    let saved = serde_json::to_value(
        s.model()
            .curtain_wall_styles
            .iter()
            .find(|st| st.name == "Framed")
            .unwrap(),
    )
    .unwrap();
    assert_eq!(saved["frame"]["sides"]["width"], json!(0.05));
    assert_eq!(saved["frame"]["top_and_bottom"]["width"], json!(0.05));
    let plain = serde_json::to_value(
        s.model()
            .curtain_wall_styles
            .iter()
            .find(|st| st.name == "Glass")
            .unwrap(),
    )
    .unwrap();
    assert!(plain.get("frame").is_none());
}

#[test]
fn a_wall_with_a_frame_needs_the_newer_version_and_a_plain_one_does_not() {
    let mut s = made(&[add_style("Framed", &frame(true, 0.05, 0.15))]);
    s.apply(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "style": "Framed", "height": 3.0 }),
    )])
    .unwrap();
    assert_eq!(
        record(&s, 1).version,
        curvalite_core::versions::CURTAIN_WALL_FRAME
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
