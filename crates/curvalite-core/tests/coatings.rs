//! The coating of a column: a ring around its profile that is a part of its own.

mod common;

use common::{id, session};
use curvalite_core::styles::StyleList;
use curvalite_core::{Edit, Session};
use opo_engine::{Body, Loop};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn style(of: &str, kind: &str, coating: Option<f64>) -> Json {
    let mut style = json!({
        "of": of, "name": "Coated", "material": "steel",
        "profile": {
            "kind": kind, "width": 0.2, "depth": 0.4, "web_thickness": 0.01,
            "flange_thickness": 0.02, "wall_thickness": 0.015
        }
    });
    if of == "column" {
        style["height"] = json!(3.0);
    }
    if let Some(t) = coating {
        style["coating"] = json!(t);
    }
    style
}

fn column_with(style: &Json) -> Result<Session, String> {
    let mut s = session();
    s.apply(&[edit(json!({ "do": "add_profile_style", "style": style }))])
        .map_err(|e| e.0)?;
    s.apply(&[edit(json!({
        "do": "add_member", "id": id(1), "kind": "column", "start": [0.0, 0.0, 0.0],
        "settings": { "style": "Coated" }
    }))])
    .map_err(|e| e.0)?;
    Ok(s)
}

fn area(l: &Loop) -> f64 {
    let p: Vec<[f64; 3]> = l.0.iter().map(|c| c.points[0]).collect();
    let n = p.len();
    ((0..n)
        .map(|i| p[i][0] * p[(i + 1) % n][1] - p[(i + 1) % n][0] * p[i][1])
        .sum::<f64>())
    .abs()
        / 2.0
}

/// The outer outline of the ring, which is a polygon here.
fn outer_area(coating: &Body) -> f64 {
    let Body::Difference { from, .. } = coating else {
        panic!("a ring is a difference");
    };
    let Body::Extrusion { outer, .. } = from.as_ref() else {
        panic!("an extrusion");
    };
    area(outer)
}

#[test]
fn a_rectangle_gets_a_ring_of_its_thickness_all_round() {
    let s = column_with(&style("column", "rectangle", Some(0.02))).unwrap();
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    let ring = c.coating.expect("a coating");
    let (w, d) = (0.2 + 0.04, 0.4 + 0.04);
    assert!((outer_area(&ring) - w * d).abs() < 1e-9);
    assert!(c.solid.is_some());
}

#[test]
fn a_style_without_one_has_none_and_is_saved_as_before() {
    let s = column_with(&style("column", "rectangle", None)).unwrap();
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    assert!(c.coating.is_none());
    let saved = serde_json::to_value(&s.model().column_styles).unwrap();
    assert!(!saved.to_string().contains("coating"));
    assert_eq!(StyleList::new(&s.model().column_styles).version, 1);
    assert_eq!(c.record.version, 1);
}

#[test]
fn a_style_with_one_needs_the_newer_version() {
    let s = column_with(&style("column", "rectangle", Some(0.02))).unwrap();
    assert_eq!(StyleList::new(&s.model().column_styles).version, 2);
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    assert_eq!(c.record.version, 2);
}

#[test]
fn every_kind_of_profile_has_its_coating_or_a_clear_refusal() {
    for kind in [
        "rectangle",
        "i_section",
        "circle",
        "rect_hollow",
        "circ_hollow",
        "channel",
        "angle",
    ] {
        match column_with(&style("column", kind, Some(0.01))) {
            Ok(s) => {
                let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
                assert!(c.coating.is_some(), "{kind}");
            }
            Err(message) => assert!(
                message.contains("coating") || message.contains("cannot have this profile"),
                "{kind}: {message}"
            ),
        }
    }
    // The rectangle and the circle are always made.
    for kind in ["rectangle", "circle", "rect_hollow", "circ_hollow"] {
        assert!(
            column_with(&style("column", kind, Some(0.01))).is_ok(),
            "{kind}"
        );
    }
}

#[test]
fn a_coating_that_does_not_fit_or_a_beam_with_one_is_refused() {
    let message = column_with(&style("column", "rectangle", Some(0.0)))
        .err()
        .expect("refused");
    assert!(message.contains("more than zero"), "{message}");
    let mut s = session();
    let beam = style("beam", "rectangle", Some(0.02));
    let message = s
        .apply(&[edit(json!({ "do": "add_profile_style", "style": beam }))])
        .unwrap_err()
        .0;
    assert!(message.contains("column"), "{message}");
}
