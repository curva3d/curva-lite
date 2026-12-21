//! What a floor plan shows besides the solids: the layers of walls and the swing of doors.

mod common;

use common::{add_door, add_wall, id, session, styled};
use curvalite_core::model::DoorKind;
use curvalite_core::{DoorSettings, Edit, Session};
use serde_json::json;

const OUTSIDE: &str = "Outside wall 350 mm";

/// How much of x the lines of an object cover at this height, for each distance across.
fn along(s: &Session, n: u128, z: f64) -> Vec<f64> {
    let cut = s.cut_lines(z);
    let Some(object) = cut.iter().find(|c| c.id == id(n)) else {
        return Vec::new();
    };
    let on_plane = |p: &[f64; 3]| (p[2] + object.frame.origin[2] - z).abs() < 1e-9;
    assert!(object.lines.iter().flatten().all(on_plane), "at the cut");
    let mut rows: Vec<(f64, f64)> = Vec::new();
    for line in &object.lines {
        let length = (line[1][0] - line[0][0]).abs();
        match rows.iter_mut().find(|r| (r.0 - line[0][1]).abs() < 1e-6) {
            Some(row) => row.1 += length,
            None => rows.push((line[0][1], length)),
        }
    }
    rows.into_iter().map(|r| r.1).collect()
}

fn assert_lengths(found: &[f64], expected: f64) {
    assert_eq!(found.len(), 3, "four layers have three lines between them");
    for length in found {
        assert!((length - expected).abs() < 1e-6, "{length}, not {expected}");
    }
}

fn opening(n: u128, sill: f64, height: f64) -> Edit {
    Edit::AddDoor {
        id: id(n),
        kind: DoorKind::Opening,
        at: [2.0, 0.0, 0.0],
        direction: None,
        opens_towards: None,
        snap: None,
        seen: None,
        hidden: Vec::new(),
        settings: DoorSettings {
            width: Some(1.0),
            height: Some(height),
            elevation: sill,
            ..DoorKind::Opening.starting_settings()
        },
    }
}

#[test]
fn layers_stop_at_the_openings_that_are_cut_too() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        opening(2, 0.8, 1.2),
    ])
    .unwrap();
    assert_lengths(&along(&s, 1, 0.4), 4.0);
    assert_lengths(&along(&s, 1, 1.4), 3.0);
    assert_lengths(&along(&s, 1, 2.4), 4.0);
}

#[test]
fn layers_run_on_below_an_opening_that_goes_through_the_top() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        opening(2, 0.8, 2.5),
    ])
    .unwrap();
    assert_lengths(&along(&s, 1, 0.4), 4.0);
    assert_lengths(&along(&s, 1, 1.4), 3.0);
}

#[test]
fn only_what_the_cut_goes_through_has_lines() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [0.0, 5.0], [4.0, 5.0]),
        add_door(3, [2.0, 5.0]),
    ])
    .unwrap();
    let ids = |z: f64| s.cut_lines(z).iter().map(|c| c.id).collect::<Vec<_>>();
    assert_eq!(ids(1.4), [id(1), id(3)], "one layer has no lines between");
    assert_eq!(ids(2.2), [id(1)], "above the door");
    assert!(ids(-0.1).is_empty() && ids(2.8).is_empty());
}

#[test]
fn a_door_shows_its_swing() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    let cut = s.cut_lines(1.4);
    let points: Vec<_> = cut[0].lines.iter().flatten().collect();
    let furthest = points.iter().map(|p| p[1]).fold(0.0, f64::max);
    assert!(furthest > 0.3, "the leaf stands open in plan: {furthest}");
    assert!(cut[0].lines.iter().any(|l| l.len() > 4), "an arc");
}

#[test]
fn a_door_that_is_closed_shows_how_far_it_can_open() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    let mut furthest = |maximum: f64, aperture: f64| {
        let settings = json!({ "maximum_aperture": maximum, "aperture": aperture });
        let edit = json!({ "do": "change_doors", "ids": [id(2)], "settings": settings });
        s.apply(&[serde_json::from_value(edit).unwrap()]).unwrap();
        let cut = s.cut_lines(1.4);
        let points = cut.iter().find(|c| c.id == id(2)).map(|c| c.lines.concat());
        points
            .into_iter()
            .flatten()
            .map(|p| p[1])
            .fold(0.0, f64::max)
    };
    let quarter = furthest(50.0, 0.0);
    assert!(quarter > 0.6, "a quarter circle: {quarter}");
    assert!(
        (furthest(50.0, 80.0) - quarter).abs() < 1e-9,
        "however far it is open"
    );
    assert!(furthest(25.0, 0.0) < quarter - 0.1);
    assert!(furthest(0.0, 0.0) < 0.2, "a door that cannot open");
}

/// The layers beside a joint end there, while the core runs through. The line between them is there once.
#[test]
fn no_line_of_a_joint_lies_on_another() {
    let mut s = session();
    let style = serde_json::json!({ "do": "change_walls", "ids": [id(1)], "settings": { "style": "Outside wall 350 mm" } });
    s.apply(&[
        add_wall(1, [0.0, 0.0], [8.0, 0.0]),
        serde_json::from_value(style).unwrap(),
        add_wall(2, [4.0, 0.0], [4.0, 6.0]),
    ])
    .unwrap();
    let cut = s.cut_lines(1.4);
    let lines = &cut.iter().find(|c| c.id == id(1)).unwrap().lines;
    // Two pieces of the line that stops at the other wall, and two whole lines.
    assert_eq!(lines.len(), 4, "{lines:?}");
}
