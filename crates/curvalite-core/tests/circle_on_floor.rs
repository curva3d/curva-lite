//! A circle that touches the bottom of its wall in one point: does OPO give the same wall for the same input every time?

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// The corners of a circle one unit wide and high, as the style window gives them.
fn circle() -> Json {
    let corners: Vec<Json> = (0..96)
        .map(|i| {
            let a = f64::from(i) * 360.0 / 96.0 * std::f64::consts::PI / 180.0;
            let round = |v: f64| (v * 1e9).round() / 1e9 + 0.0;
            json!([round(0.5 * a.cos()), round(0.5 + 0.5 * a.sin())])
        })
        .collect();
    json!(corners)
}

/// All that is drawn of the wall.
fn everything_of(s: &Session) -> String {
    let w = shape(s, 1);
    format!(
        "{:?} {:?} {:?} {}",
        w.solid, w.layer_lines, w.parts, w.length
    )
}

fn build(elevation: f64) -> (Session, String) {
    let mut s = session();
    let mut style = json!(s.model().opening_styles[0]);
    style["name"] = json!("Round");
    style["shape"] = circle();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({ "do": "add_opening_style", "style": style })),
    ])
    .unwrap();
    let mut settings = json!(DoorKind::Opening.starting_settings());
    settings["style"] = json!("Round");
    settings["elevation"] = json!(elevation);
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(2), "kind": "opening", "at": [2.0, 0.1, 0.0], "settings": settings }),
    )])
    .unwrap();
    let solid = everything_of(&s);
    (s, solid)
}

fn solids(elevation: f64) -> Vec<String> {
    (0..6).map(|_| build(elevation).1).collect()
}

#[test]
fn the_same_circle_on_the_floor_gives_the_same_wall_every_time() {
    let all = solids(0.0);
    assert!(
        all.iter().all(|s| s == &all[0]),
        "{} different walls out of {}",
        all.iter().collect::<std::collections::BTreeSet<_>>().len(),
        all.len()
    );
}

#[test]
fn the_same_circle_a_little_above_the_floor_gives_the_same_wall_every_time() {
    let all = solids(0.01);
    assert!(all.iter().all(|s| s == &all[0]));
}

#[test]
fn a_wall_built_again_from_its_records_is_the_wall_that_was_built_by_the_edits() {
    let (s, solid) = build(0.0);
    let mut again = session();
    let walls: Vec<_> = s.model().walls.values().cloned().collect();
    let doors: Vec<_> = s.model().doors.values().cloned().collect();
    again.load(walls, doors).unwrap();
    assert_eq!(everything_of(&again), solid);
}

/// What the edit that adds the opening answers is what is asked for afterwards: the block is written from the answer.
#[test]
fn the_answer_to_adding_the_circle_is_the_wall_that_is_asked_for_afterwards() {
    let mut s = session();
    let mut style = json!(s.model().opening_styles[0]);
    style["name"] = json!("Round");
    style["shape"] = circle();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({ "do": "add_opening_style", "style": style })),
    ])
    .unwrap();
    let mut settings = json!(DoorKind::Opening.starting_settings());
    settings["style"] = json!("Round");
    let answer = s
        .apply(&[edit(
            json!({ "do": "add_door", "id": id(2), "kind": "opening", "at": [2.0, 0.1, 0.0], "settings": settings }),
        )])
        .unwrap();
    let w = answer
        .walls
        .iter()
        .find(|w| w.record.id == id(1))
        .expect("the wall changed");
    let given = format!(
        "{:?} {:?} {:?} {}",
        w.solid, w.layer_lines, w.parts, w.length
    );
    assert_eq!(given, everything_of(&s));
}
