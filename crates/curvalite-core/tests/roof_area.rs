//! Add and subtract boundary of a roof, as far as a roof of one rectangle allows (docs/behaviour/14).

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A roof of 10 by 6 m from the origin, and in a second file one turned by 30 degrees.
fn roof(along: [f64; 2], to: [f64; 2]) -> Session {
    let mut s = session();
    s.apply(&[edit(json!({
        "do": "add_roof", "id": id(1),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": to, "along": along }
    }))])
    .unwrap();
    s
}

fn area(corners: [[f64; 2]; 4]) -> Json {
    json!({ "boundary": corners, "holes": [] })
}

fn change(s: &mut Session, what: &str, corners: [[f64; 2]; 4]) -> Result<(), String> {
    s.apply(&[edit(
        json!({ "do": what, "ids": [id(1)], "areas": [area(corners)] }),
    )])
    .map(|_| ())
    .map_err(|e| e.0)
}

fn extent(s: &Session) -> (f64, f64) {
    let r = &s.model().roofs[&id(1)].area.boundary;
    let d = |a: [f64; 2], b: [f64; 2]| ((a[0] - b[0]).powi(2) + (a[1] - b[1]).powi(2)).sqrt();
    (d(r[0], r[1]), d(r[1], r[2]))
}

#[test]
fn an_area_that_makes_it_a_longer_rectangle_is_added() {
    let mut s = roof([1.0, 0.0], [10.0, 6.0]);
    change(
        &mut s,
        "add_to_roofs",
        [[8.0, 0.0], [14.0, 0.0], [14.0, 6.0], [8.0, 6.0]],
    )
    .unwrap();
    let (a, b) = extent(&s);
    assert!(
        (a - 14.0).abs() < 1e-6 && (b - 6.0).abs() < 1e-6,
        "{a} x {b}"
    );
    assert!(s.shapes(&[id(1)]).unwrap().roofs[0].solid.is_some());
}

#[test]
fn an_area_that_makes_an_l_is_refused_and_the_roof_stays() {
    let mut s = roof([1.0, 0.0], [10.0, 6.0]);
    let before = s.model().clone();
    let why = change(
        &mut s,
        "add_to_roofs",
        [[8.0, 0.0], [14.0, 0.0], [14.0, 3.0], [8.0, 3.0]],
    )
    .unwrap_err();
    assert!(why.contains("not be a rectangle"), "{why}");
    assert!(!why.contains("OPO"), "no engine named for the user: {why}");
    assert_eq!(*s.model(), before);
}

#[test]
fn a_strip_along_an_edge_is_taken_away_and_a_hole_is_refused() {
    let mut s = roof([1.0, 0.0], [10.0, 6.0]);
    change(
        &mut s,
        "subtract_from_roofs",
        [[7.0, -1.0], [11.0, -1.0], [11.0, 7.0], [7.0, 7.0]],
    )
    .unwrap();
    let (a, b) = extent(&s);
    assert!(
        (a - 7.0).abs() < 1e-6 && (b - 6.0).abs() < 1e-6,
        "{a} x {b}"
    );
    let why = change(
        &mut s,
        "subtract_from_roofs",
        [[2.0, 2.0], [4.0, 2.0], [4.0, 4.0], [2.0, 4.0]],
    )
    .unwrap_err();
    assert!(why.contains("not be a rectangle"), "{why}");
}

#[test]
fn an_area_that_changes_nothing_says_so() {
    let mut s = roof([1.0, 0.0], [10.0, 6.0]);
    let inside = change(
        &mut s,
        "add_to_roofs",
        [[2.0, 2.0], [4.0, 2.0], [4.0, 4.0], [2.0, 4.0]],
    )
    .unwrap_err();
    assert!(inside.contains("inside the roof"), "{inside}");
    let beside = change(
        &mut s,
        "subtract_from_roofs",
        [[20.0, 0.0], [24.0, 0.0], [24.0, 4.0], [20.0, 4.0]],
    )
    .unwrap_err();
    assert!(beside.contains("beside the roof"), "{beside}");
}

#[test]
fn a_turned_roof_takes_an_area_turned_the_same_way_and_keeps_its_direction() {
    let (c, s30) = (30f64.to_radians().cos(), 30f64.to_radians().sin());
    let along = [c, s30];
    let mut s = roof(along, [10.0 * c - 6.0 * s30, 10.0 * s30 + 6.0 * c]);
    let point = |a: f64, b: f64| [a * c - b * s30, a * s30 + b * c];
    let first = |s: &Session| {
        let r = &s.model().roofs[&id(1)].area.boundary;
        let l = ((r[1][0] - r[0][0]).powi(2) + (r[1][1] - r[0][1]).powi(2)).sqrt();
        [(r[1][0] - r[0][0]) / l, (r[1][1] - r[0][1]) / l]
    };
    let before = first(&s);
    change(
        &mut s,
        "add_to_roofs",
        [
            point(8.0, 0.0),
            point(13.0, 0.0),
            point(13.0, 6.0),
            point(8.0, 6.0),
        ],
    )
    .unwrap();
    let (a, b) = extent(&s);
    assert!(
        (a - 13.0).abs() < 1e-6 && (b - 6.0).abs() < 1e-6,
        "{a} x {b}"
    );
    let after = first(&s);
    assert!((before[0] - after[0]).abs() < 1e-9 && (before[1] - after[1]).abs() < 1e-9);
}

#[test]
fn an_edit_with_a_roof_area_comes_back_through_undo_as_one_step() {
    // The edit is one change of the model: applying it and putting back the record that was there is all undo does.
    let mut s = roof([1.0, 0.0], [10.0, 6.0]);
    let before = s.model().roofs[&id(1)].clone();
    change(
        &mut s,
        "add_to_roofs",
        [[8.0, 0.0], [14.0, 0.0], [14.0, 6.0], [8.0, 6.0]],
    )
    .unwrap();
    let json = serde_json::to_value(&before).unwrap();
    s.apply(&[edit(json!({ "do": "restore", "roofs": [json] }))])
        .unwrap();
    assert_eq!(s.model().roofs[&id(1)], before);
}
