//! Guides along curves: their shape, their labels, what lies on them, and what moving them does.

mod common;

use common::curtain::edit;
use common::*;
use curvalite_core::plan::Point;
use curvalite_core::saved::Saved;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const GUIDE: u128 = 100;

/// A quarter of a circle of radius 10 around the origin, from (10, 0) to (0, 10).
fn quarter() -> Vec<Point> {
    (0..=20)
        .map(|i| {
            let a = f64::from(i) / 20.0 * std::f64::consts::FRAC_PI_2;
            [10.0 * a.cos(), 10.0 * a.sin()]
        })
        .collect()
}

fn add_curved(n: u128, path: &[Point], settings: &Json) -> Edit {
    edit(json!({
        "do": "add_guide", "id": id(n), "start": path[0], "end": path[path.len() - 1],
        "path": path, "settings": settings
    }))
}

fn with_curve() -> Session {
    let mut s = session();
    s.apply(&[add_curved(GUIDE, &quarter(), &json!({}))])
        .unwrap();
    s
}

fn member(n: u128, kind: &str, start: [f64; 3], end: Option<[f64; 3]>) -> Edit {
    edit(json!({ "do": "add_member", "id": id(n), "kind": kind, "start": start, "end": end }))
}

fn near(a: &[f64], b: &[f64]) -> bool {
    a.len() == b.len() && a.iter().zip(b).all(|(a, b)| (a - b).abs() < 1e-9)
}

fn shape(s: &Session) -> curvalite_core::guide_view::ChangedGuide {
    s.shapes(&[id(GUIDE)]).unwrap().guides.remove(0)
}

#[test]
fn a_curved_guide_keeps_its_points_and_a_straight_one_saves_none() {
    let s = with_curve();
    let guide = &s.model().guides[&id(GUIDE)];
    assert!(guide.is_curved());
    assert_eq!(guide.path.len(), 21);
    assert!(near(&guide.start, &[10.0, 0.0]) && near(&guide.end, &[0.0, 10.0]));
    // Its length is that of the quarter circle, a little less because of the corners.
    assert!((guide.length() - 5.0 * std::f64::consts::PI).abs() < 0.02);
    let mut straight = session();
    straight
        .apply(&[edit(
            json!({ "do": "add_guide", "id": id(1), "start": [0.0, 0.0], "end": [4.0, 0.0] }),
        )])
        .unwrap();
    let saved = serde_json::to_value(&straight.model().guides[&id(1)]).unwrap();
    assert!(
        saved.get("path").is_none(),
        "a straight guide is saved as before"
    );
    assert!(serde_json::to_value(guide).unwrap().get("path").is_some());
}

#[test]
fn its_line_follows_the_curve_in_its_frame() {
    let s = with_curve();
    let line = &shape(&s).lines[0];
    assert_eq!(line.len(), 21);
    assert!(near(&line[0], &[0.0, 0.0, 0.0]));
    // The frame runs from the start to the end, so the last point lies on its x axis at the length of the chord.
    let chord = (200.0_f64).sqrt();
    assert!(near(&line[20], &[chord, 0.0, 0.0]));
    // The middle bulges to one side by the height of the arc.
    assert!(line[10][1].abs() > 1.0);
}

#[test]
fn its_labels_lie_beyond_its_ends_where_the_curve_runs() {
    let s = with_curve();
    let labels = shape(&s).labels;
    assert_eq!(labels.len(), 2);
    // Horizontal text keeps its direction, as with straight guides. The first label is beyond the start, away from the curve.
    let flat = labels[0].frame.origin;
    assert!(flat[0] < 0.0, "beyond the start along the chord");
    let mut along = with_curve();
    along
        .apply(&[edit(json!({ "do": "change_guides", "ids": [id(GUIDE)], "settings": { "text_direction": "along" } }))])
        .unwrap();
    let labels = shape(&along).labels;
    // At the start the curve runs up; its text is never upside down, so it runs the same way as there.
    let [x, y] = labels[0].frame.x_axis;
    assert!((x * x + y * y - 1.0).abs() < 1e-9);
    assert_ne!(
        labels[0].frame.x_axis, labels[1].frame.x_axis,
        "the curve turns between its ends"
    );
}

#[test]
fn a_closed_curve_has_one_label_at_its_start() {
    let circle: Vec<Point> = (0..=24)
        .map(|i| {
            let a = f64::from(i % 24) / 24.0 * std::f64::consts::TAU;
            [3.0 * a.cos(), 3.0 * a.sin()]
        })
        .collect();
    let mut s = session();
    s.apply(&[add_curved(GUIDE, &circle, &json!({}))]).unwrap();
    assert!(s.model().guides[&id(GUIDE)].is_closed());
    assert_eq!(shape(&s).labels.len(), 1);
}

#[test]
fn a_guide_that_is_too_short_or_has_a_broken_curve_is_refused() {
    let mut s = session();
    let tiny: Vec<Point> = vec![[0.0, 0.0], [0.0, 0.0001], [0.0001, 0.0]];
    assert!(s.apply(&[add_curved(GUIDE, &tiny, &json!({}))]).is_err());
    let two = json!({ "do": "add_guide", "id": id(GUIDE), "start": [0.0, 0.0], "end": [1.0, 0.0], "path": [[0.0, 0.0], [1.0, 0.0]] });
    assert!(
        s.apply(&[edit(two)]).is_err(),
        "a curve needs at least three points"
    );
}

#[test]
fn objects_on_a_curved_guide_go_along_when_it_moves() {
    let mut s = with_curve();
    s.apply(&[
        member(1, "column", [0.0, 10.0, 0.0], None),
        member(2, "column", [7.0, 7.0, 0.0], None),
        member(3, "column", [5.0, 0.0, 0.0], None),
    ])
    .unwrap();
    let on = quarter()[10];
    s.apply(&[member(4, "column", [on[0], on[1], 0.0], None)])
        .unwrap();
    let by = json!({ "kind": "move", "by": [2.0, 0.0, 0.0] });
    s.apply(&[edit(
        json!({ "do": "move_with_guides", "ids": [id(GUIDE)], "by": by, "free": [] }),
    )])
    .unwrap();
    let at = |n| s.model().members[&id(n)].start;
    assert!(near(&at(1), &[2.0, 10.0]), "the end of the curve");
    assert!(
        near(&at(4), &[on[0] + 2.0, on[1]]),
        "a point in the middle of it"
    );
    assert!(near(&at(3), &[5.0, 0.0]), "beside the curve it stays");
    assert!(
        near(&at(2), &[7.0, 7.0]),
        "a point that is 0.07 from the curve stays"
    );
    assert!(near(&s.model().guides[&id(GUIDE)].path[0], &[12.0, 0.0]));
}

#[test]
fn turning_or_mirroring_a_curved_guide_turns_its_curve() {
    let mut s = with_curve();
    let by = json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [1.0, 1.0] });
    s.apply(&[edit(
        json!({ "do": "transform", "ids": [id(GUIDE)], "by": by }),
    )])
    .unwrap();
    let guide = &s.model().guides[&id(GUIDE)];
    assert!(near(&guide.start, &[0.0, 10.0]) && near(&guide.end, &[10.0, 0.0]));
    assert!(near(&guide.path[0], &[0.0, 10.0]) && near(&guide.path[20], &[10.0, 0.0]));
}

#[test]
fn the_end_of_a_curved_guide_cannot_be_dragged_alone() {
    let mut s = with_curve();
    let drag =
        edit(json!({ "do": "move_guide_end", "id": id(GUIDE), "end": "end", "to": [0.0, 12.0] }));
    let message = s.apply(&[drag]).unwrap_err().to_string();
    assert!(message.contains("curved guide"), "{message}");
}

#[test]
fn a_curved_guide_is_not_seen_from_aside_and_comes_back_from_a_file() {
    let s = with_curve();
    assert!(s.model().seen_guides([0.0, 1.0], None).is_empty());
    assert!(s.model().seen_guides([1.0, 0.0], None).is_empty());
    let mut other = session();
    let file = Saved {
        guides: s.model().guides.values().cloned().collect(),
        ..Saved::default()
    };
    other.load_all(&Edit::Restore(Box::new(file))).unwrap();
    assert_eq!(other.model().guides, s.model().guides);
}

#[test]
fn another_unit_makes_the_curve_larger_too() {
    let mut s = with_curve();
    s.apply(&[edit(
        json!({ "do": "change_unit", "ids": [id(GUIDE)], "factor": 1000.0 }),
    )])
    .unwrap();
    let guide = &s.model().guides[&id(GUIDE)];
    assert!(near(&guide.path[0], &[10_000.0, 0.0]));
    assert!(near(&guide.start, &guide.path[0]));
}
