//! Slabs made from a sloped boundary, as description 47 tells: the source is the top face, the thickness is square to
//! it, the elevation is its lowest point and the area is measured along the slope.

mod common;

use common::{id, session};
use curvalite_core::preview::bounds;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const SLAB: u128 = 1;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// 4 m by 3 m seen from above, rising 2 m over the 4 m, from a height of 1 m.
fn ramp(settings: &Json) -> Edit {
    edit(
        json!({ "do": "add_slab", "id": id(SLAB), "settings": settings,
        "outline": { "kind": "sloped", "rings": [[[0, 0, 1], [4, 0, 3], [4, 3, 3], [0, 3, 1]]] } }),
    )
}

fn made(settings: &Json) -> Session {
    let mut s = session();
    s.apply(&[ramp(settings)]).unwrap();
    s
}

fn close(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-3
}

/// The lowest and highest of its solid, by the lines of its corners.
fn heights(s: &Session) -> [f64; 2] {
    let c = s.shapes(&[id(SLAB)]).unwrap();
    let [low, high] = bounds(c.slabs[0].solid.as_ref().unwrap()).unwrap();
    [low[2], high[2]]
}

#[test]
fn a_slab_from_a_sloped_boundary_lies_under_it() {
    let s = made(&json!({}));
    let settings = &s.model().slabs[&id(SLAB)].settings;
    let slope = settings.slope.unwrap();
    let angle = (0.5f64).atan().to_degrees();
    assert!(
        close(slope.angle, angle) && close(slope.direction, 0.0),
        "{slope:?}"
    );
    assert!(close(settings.elevation, 1.0));
    assert_eq!(
        s.model().slabs[&id(SLAB)].version,
        curvalite_core::versions::SLAB_SLOPED
    );
    let c = s.shapes(&[id(SLAB)]).unwrap();
    assert!(c.problems.is_empty(), "{:?}", c.problems);
    let slab = &c.slabs[0];
    let along = 12.0 / angle.to_radians().cos();
    assert!(close(slab.area, along), "{}", slab.area);
    assert!(
        close(slab.volume, along * slab.thickness),
        "{}",
        slab.volume
    );
    let solid = slab.solid.as_ref().unwrap().volume();
    assert!(close(solid, slab.volume), "{solid} against {}", slab.volume);
    let [low, high] = heights(&s);
    let upright = slab.thickness / angle.to_radians().cos();
    // In the frame of the slab, whose height 0 is its elevation.
    assert!(close(high, 2.0) && close(low, -upright), "{low} {high}");
    for p in &slab.corners[0] {
        assert!(close(p[2], 1.0 + p[0] / 2.0), "{p:?}");
    }
}

#[test]
fn moving_and_mirroring_a_sloped_slab_takes_its_slope_along() {
    let mut s = made(&json!({}));
    for by in [
        json!({ "kind": "move", "by": [5, 2, 1] }),
        json!({ "kind": "mirror", "point": [0, 0], "direction": [0, 1] }),
        json!({ "kind": "rotate", "centre": [0, 0], "angle": 90 }),
    ] {
        s.apply(&[edit(
            json!({ "do": "transform", "ids": [id(SLAB)], "by": by }),
        )])
        .unwrap();
    }
    let settings = &s.model().slabs[&id(SLAB)].settings;
    let slope = settings.slope.unwrap();
    // It rose along x, along -x after the mirror, and along -y after the turn.
    assert!(close(slope.direction, 270.0), "{slope:?}");
    assert!(close(settings.elevation, 2.0));
    let c = s.shapes(&[id(SLAB)]).unwrap();
    let corners = c.slabs[0].corners[0].iter().map(|p| p[2]);
    assert!(close(corners.fold(f64::NEG_INFINITY, f64::max), 4.0));
    let [low, high] = heights(&s);
    assert!(close(high, 2.0) && low < 0.0, "{low} {high}");
}

#[test]
fn a_level_boundary_in_space_makes_a_level_slab() {
    let mut s = session();
    s.apply(&[edit(
        json!({ "do": "add_slab", "id": id(SLAB), "settings": {},
        "outline": { "kind": "sloped", "rings": [[[0, 0, 2], [4, 0, 2], [4, 3, 2]]] } }),
    )])
    .unwrap();
    let settings = &s.model().slabs[&id(SLAB)].settings;
    assert!(settings.slope.is_none() && close(settings.elevation, 2.0));
}

#[test]
fn every_edge_cut_and_alignment_makes_a_solid() {
    for edge in ["plumb", "square", "level"] {
        for alignment in ["top", "centre", "bottom"] {
            let mut s = made(&json!({ "alignment": alignment }));
            let slope = s.model().slabs[&id(SLAB)].settings.slope.unwrap();
            s.apply(&[edit(
                json!({ "do": "change_slabs", "ids": [id(SLAB)], "settings": {
                "slope": { "angle": slope.angle, "direction": slope.direction, "edge": edge } } }),
            )])
            .unwrap();
            let c = s.shapes(&[id(SLAB)]).unwrap();
            assert!(
                c.problems.is_empty(),
                "{edge} {alignment}: {:?}",
                c.problems
            );
            let volume = c.slabs[0].solid.as_ref().unwrap().volume();
            assert!(volume > 3.0, "{edge} {alignment}: {volume}");
        }
    }
}

#[test]
fn a_sloped_slab_refuses_a_window_and_takes_an_opening() {
    let mut s = made(&json!({}));
    let found = s
        .model()
        .window_styles
        .iter()
        .find(|w| w.name == "One leaf");
    let mut window = json!(found.unwrap());
    window["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": true, "roofs": true });
    let mut opening = json!(s.model().opening_styles[0]);
    opening["goes_into"]["slabs"] = json!(true);
    s.apply(&[
        edit(json!({ "do": "change_window_style", "name": "One leaf", "style": window })),
        edit(json!({ "do": "change_opening_style", "name": "Standard", "style": opening })),
    ])
    .unwrap();
    let put = |kind: &str, n: u128| {
        let style = if kind == "window" {
            "One leaf"
        } else {
            "Standard"
        };
        edit(
            json!({ "do": "add_door", "id": id(n), "kind": kind, "at": [2.0, 1.5, 2.0],
            "direction": [1.0, 0.0], "settings": { "width": 1.0, "height": 1.0, "style": style } }),
        )
    };
    let err = s.apply(&[put("window", 2)]).unwrap_err();
    assert!(err.0.contains("sloped slab"), "{err}");
    s.apply(&[put("opening", 3)]).unwrap();
    let c = s.shapes(&[id(SLAB)]).unwrap();
    assert!(c.problems.is_empty(), "{:?}", c.problems);
}

/// The volume of the slab, as shown.
fn volume_of(s: &Session) -> f64 {
    s.shapes(&[id(SLAB)]).unwrap().slabs[0].volume
}

#[test]
fn the_edge_cut_can_be_changed_on_a_sloped_slab() {
    // Plumb is the start. Square and level tilt the outer edges (docs/behaviour/47, description 7).
    let plumb = volume_of(&made(&json!({})));
    let mut volumes = Vec::new();
    for edge in ["square", "level"] {
        let mut t = made(&json!({}));
        let slope = json!({ "angle": 26.565, "direction": 0.0, "edge": edge });
        t.apply(&[edit(json!({ "do": "change_slabs", "ids": [id(SLAB)],
            "settings": { "slope": slope } }))])
            .unwrap();
        volumes.push((edge, volume_of(&t)));
    }
    assert!(
        volumes.iter().all(|(_, v)| v.is_finite() && *v > 0.0),
        "{volumes:?}"
    );
    assert!(
        volumes.iter().any(|(_, v)| (v - plumb).abs() > 1e-3),
        "the edge cut changes nothing: {plumb} against {volumes:?}"
    );
}

#[test]
fn the_edge_can_be_chosen_on_the_slab_or_taken_from_its_style() {
    // The choice is made in Properties as "slope_edge": plumb, square, level, or by style.
    let plumb = volume_of(&made(&json!({})));
    let choose = |choice: &str| {
        let mut t = made(&json!({}));
        t.apply(&[edit(json!({ "do": "change_slabs", "ids": [id(SLAB)],
            "settings": { "slope_edge": choice } }))])
            .unwrap();
        volume_of(&t)
    };
    let changed = ["square", "level"]
        .iter()
        .any(|c| (choose(c) - plumb).abs() > 1e-3);
    assert!(changed, "no edge choice changes the slab: {plumb}");
    // Its style is plumb, so by style is plumb too.
    assert!(
        (choose("style") - plumb).abs() < 1e-6,
        "by style with a plumb style is not plumb"
    );
}

#[test]
fn a_new_sloped_slab_takes_the_edge_that_was_chosen_before() {
    for choice in ["square", "level"] {
        let new = made(&json!({ "slope_edge": choice }));
        let mut later = made(&json!({}));
        later
            .apply(&[edit(json!({ "do": "change_slabs", "ids": [id(SLAB)],
                "settings": { "slope_edge": choice } }))])
            .unwrap();
        assert!(
            (volume_of(&new) - volume_of(&later)).abs() < 1e-9,
            "{choice}"
        );
        assert_eq!(new.model().slabs[&id(SLAB)], later.model().slabs[&id(SLAB)]);
    }
}
