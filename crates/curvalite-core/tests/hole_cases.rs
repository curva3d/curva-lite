//! Holes that lie over each other or reach an edge, and objects clicked on a hip or ridge: a clear message or a right shape.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const HOST: u128 = 1;
const TAN: f64 = 0.577_350_269_189_625_7;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A hip roof or a slab of 10 m by 6 m, with openings and windows going into both.
fn session_with(host: Json) -> Session {
    let mut s = session();
    s.apply(&[edit(host)]).unwrap();
    let mut opening = json!(s.model().opening_styles[0]);
    opening["goes_into"]["roofs"] = json!(true);
    opening["goes_into"]["slabs"] = json!(true);
    let found = s
        .model()
        .window_styles
        .iter()
        .find(|w| w.name == "One leaf");
    let mut window = json!(found.unwrap());
    window["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": true, "roofs": true });
    s.apply(&[
        edit(json!({ "do": "change_opening_style", "name": "Standard", "style": opening })),
        edit(json!({ "do": "change_window_style", "name": "One leaf", "style": window })),
    ])
    .unwrap();
    s
}

fn roof() -> Session {
    session_with(json!({ "do": "add_roof", "id": id(HOST),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
        "settings": { "form": "hip", "slope": 30.0 } }))
}

fn slab() -> Session {
    session_with(json!({ "do": "add_slab", "id": id(HOST),
        "outline": { "kind": "area", "area": { "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 6.0], [0.0, 6.0]], "holes": [] } },
        "settings": {} }))
}

/// Click an object of 1 m by 1 m at a point.
fn click(s: &mut Session, kind: &str, n: u128, at: [f64; 3]) -> curvalite_core::Result<()> {
    let mut settings = if kind == "window" {
        json!(DoorKind::Window.starting_settings())
    } else {
        json!(DoorKind::Opening.starting_settings())
    };
    if kind == "window" {
        settings["style"] = json!("One leaf");
    } else {
        settings["style"] = json!("Standard");
    }
    settings["width"] = json!(1.0);
    settings["height"] = json!(1.0);
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(n), "kind": kind, "at": at,
        "direction": [1.0, 0.0], "settings": settings }),
    )])
    .map(|_| ())
}

fn area(s: &Session) -> f64 {
    let all = s.shapes(&[id(HOST)]).unwrap();
    all.roofs
        .first()
        .map_or_else(|| all.slabs[0].area, |r| r.area)
}

/// On the south plane of the roof.
fn south(x: f64, y: f64) -> [f64; 3] {
    [x, y, y * TAN]
}

#[test]
fn two_holes_over_each_other_are_taken_away_once() {
    let cos = 30f64.to_radians().cos();
    let mut s = roof();
    click(&mut s, "opening", 2, south(5.0, 0.5)).unwrap();
    let one = 60.0 - area(&s);
    assert!((one - cos).abs() < 1e-6, "{one}");
    click(&mut s, "opening", 3, south(5.0, 0.5)).unwrap();
    assert!((60.0 - area(&s) - one).abs() < 1e-6, "{}", area(&s));
    // Half over the first: one and a half.
    click(&mut s, "opening", 4, south(5.5, 0.5)).unwrap();
    assert!((60.0 - area(&s) - 1.5 * one).abs() < 1e-6, "{}", area(&s));
    let mut s = slab();
    click(&mut s, "opening", 2, [5.0, 3.0, 0.0]).unwrap();
    click(&mut s, "opening", 3, [5.5, 3.0, 0.0]).unwrap();
    assert!((area(&s) - 58.5).abs() < 1e-6, "{}", area(&s));
}

#[test]
fn an_opening_over_an_edge_cuts_what_is_on_the_slab_or_roof() {
    let mut s = slab();
    click(&mut s, "opening", 2, [9.8, 3.0, 0.0]).unwrap();
    assert!((area(&s) - 59.3).abs() < 1e-6, "{}", area(&s));
    let mut s = roof();
    click(&mut s, "opening", 2, south(5.0, 0.0)).unwrap();
    assert!(area(&s) < 60.0);
}

#[test]
fn a_window_that_does_not_fit_is_refused_with_a_reason() {
    for (mut s, at) in [
        (slab(), [9.8, 3.0, 0.0]),
        // On a hip line, on the ridge, and over the side edge of the roof.
        (roof(), south(1.0, 1.0)),
        (roof(), south(5.0, 3.0)),
        (roof(), south(0.0, 0.0)),
    ] {
        let refused = click(&mut s, "window", 2, at).unwrap_err();
        let text = refused.to_string();
        assert!(
            text.contains("fit") || text.contains("cut"),
            "{at:?} {text}"
        );
        assert!(s.model().doors.is_empty(), "{at:?}");
    }
    let mut s = roof();
    click(&mut s, "window", 2, south(5.0, 1.0)).unwrap();
}

#[test]
fn an_opening_on_the_ridge_that_would_cut_nothing_is_refused() {
    let mut s = roof();
    let refused = click(&mut s, "opening", 2, south(5.0, 3.0)).unwrap_err();
    assert!(refused.to_string().contains("Nothing would be cut"));
}
