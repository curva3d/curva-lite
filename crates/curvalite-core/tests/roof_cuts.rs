//! Roofs with a square cut at the eaves or a flat cut-off. They use the newer roof object (library 8cd5c66, 0.13.1) and are
//! saved at version 6, which 0.1.5 refuses. Values are those that the object's own test values give for a hip roof of 10 by 6 m
//! at 30 degrees.

mod common;

use common::{id, session};
use curvalite_core::roof_view::ChangedRoof;
use curvalite_core::{Edit, Roof, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn near(a: f64, b: f64, tol: f64) -> bool {
    (a - b).abs() < tol
}

/// A hip roof of 10 by 6 m with these settings.
fn roof(settings: Json) -> Session {
    let mut s = session();
    s.apply(&[edit(json!({
        "do": "add_roof", "id": id(1),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
        "settings": settings
    }))])
    .unwrap();
    s
}

fn shape(s: &Session) -> ChangedRoof {
    s.shapes(&[id(1)]).unwrap().roofs.remove(0)
}

fn record(s: &Session) -> &Roof {
    &s.model().roofs[&id(1)]
}

#[test]
fn a_square_cut_takes_a_little_less_than_a_plumb_cut() {
    let plumb = roof(json!({ "form": "hip", "slope": 30.0 }));
    let square = roof(json!({ "form": "hip", "slope": 30.0, "edge_cut": "square" }));
    let (p, q) = (shape(&plumb).volume, shape(&square).volume);
    assert!(q < p, "square {q} should be less than plumb {p}");
    assert!(q > 0.9 * p, "the wedge is small: square {q}, plumb {p}");
}

#[test]
fn a_flat_cut_off_at_one_metre_gives_the_values_of_the_object() {
    let s = roof(json!({ "form": "hip", "slope": 30.0, "cut_height": 1.0 }));
    let c = shape(&s);
    let slopes: f64 = c.slope_areas.iter().sum();
    assert!(near(slopes, 66.718, 2e-3), "slopes together {slopes}");
    assert!(near(c.volume, 24.352, 2e-3), "volume {}", c.volume);
}

#[test]
fn a_roof_with_a_square_cut_or_a_cut_off_is_saved_at_version_6_and_others_are_not() {
    let plumb = roof(json!({ "form": "hip", "slope": 30.0 }));
    assert!(
        record(&plumb).version < 6,
        "a plumb hip roof stays at its old version"
    );
    let square = roof(json!({ "form": "hip", "slope": 30.0, "edge_cut": "square" }));
    assert_eq!(record(&square).version, 6);
    let cut = roof(json!({ "form": "hip", "slope": 30.0, "cut_height": 1.0 }));
    assert_eq!(record(&cut).version, 6);
}

#[test]
fn a_shed_roof_is_not_cut_off_flat_and_a_negative_cut_off_is_refused() {
    let mut s = session();
    let shed = edit(json!({
        "do": "add_roof", "id": id(2),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
        "settings": { "form": "shed", "cut_height": 1.0 }
    }));
    assert!(s.apply(std::slice::from_ref(&shed)).is_err());
    let negative = edit(json!({
        "do": "add_roof", "id": id(3),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
        "settings": { "form": "hip", "cut_height": -1.0 }
    }));
    assert!(s.apply(std::slice::from_ref(&negative)).is_err());
}

#[test]
fn a_gable_ridge_moved_from_the_middle_has_two_slopes_at_different_angles_and_is_saved_at_6() {
    let mut moved = roof(json!({ "form": "gable", "slope": 30.0, "ridge_offset": 1.0 }));
    let c = shape(&moved);
    assert_eq!(c.slope_areas.len(), 2);
    assert!(
        (c.slope_areas[0] - c.slope_areas[1]).abs() > 0.1,
        "the two slopes differ: {:?}",
        c.slope_areas
    );
    assert_eq!(record(&moved).version, 6);
    // A ridge is moved only on a gable whose reference is the top: a hip roof refuses it.
    let hip = edit(json!({
        "do": "add_roof", "id": id(2),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
        "settings": { "form": "hip", "ridge_offset": 1.0 }
    }));
    assert!(moved.apply(std::slice::from_ref(&hip)).is_err());
}
