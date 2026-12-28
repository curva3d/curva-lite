//! A window whose style has a sash angle is made from the newer casement: its sash opens by the angle, and it is saved at
//! the sash version, which 0.1.4 does not read. A window without an angle keeps the shipped casement.

mod common;

use common::*;
use curvalite_core::versions::DOOR_SASH;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A wall with one swing window of a style with the given sash angle.
fn with_window(sash_angle: f64) -> Session {
    let mut s = session();
    let wall = json!({ "name": "Plain", "height": 3.3, "layers": [
        { "name": "Blocks", "thickness": 0.12, "kind": "core" }]});
    s.apply(&[edit(json!({ "do": "add_style", "style": wall }))])
        .unwrap();
    let mut style = json!(s.model().window_styles)[0].clone();
    style["name"] = json!("Opening");
    style["sash_angle"] = json!(sash_angle);
    s.apply(&[edit(json!({ "do": "add_window_style", "style": style }))])
        .unwrap();
    s.apply(&[
        styled(1, "Plain", [0.0, 0.0], [6.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "window", "at": [3.0, 0.0, 0.0],
            "settings": { "style": "Opening", "width": 1.2, "height": 1.0, "elevation": 0.9 }
        })),
    ])
    .unwrap();
    s
}

/// The box of the parts of the window with this in their name.
fn sash_box(s: &Session) -> [[f64; 3]; 2] {
    box_of(s, "Sash")
}

fn box_of(s: &Session, name: &str) -> [[f64; 3]; 2] {
    let door = s.shapes(&[id(2)]).unwrap().doors.remove(0);
    let mut lo = [f64::MAX; 3];
    let mut hi = [f64::MIN; 3];
    for part in door
        .parts
        .iter()
        .filter(|p| p.part.as_deref().is_some_and(|n| n.contains(name)))
    {
        if let Some(b) = curvalite_core::preview::bounds(&part.body) {
            for k in 0..3 {
                lo[k] = lo[k].min(b[0][k]);
                hi[k] = hi[k].max(b[1][k]);
            }
        }
    }
    [lo, hi]
}

#[test]
fn a_window_with_a_sash_angle_is_saved_at_the_sash_version() {
    let s = with_window(30.0);
    assert_eq!(door(&s, 2).version, DOOR_SASH);
}

#[test]
fn a_window_without_a_sash_angle_keeps_its_version() {
    let s = with_window(0.0);
    assert!(door(&s, 2).version < DOOR_SASH);
}

#[test]
fn the_sash_of_a_window_with_an_angle_stands_away_from_its_closed_place() {
    let closed = sash_box(&with_window(0.0));
    let open = sash_box(&with_window(30.0));
    let moved = (0..3).any(|k| {
        (open[1][k] - closed[1][k]).abs() > 0.01 || (open[0][k] - closed[0][k]).abs() > 0.01
    });
    assert!(moved, "closed {closed:?} open {open:?}");
}

#[test]
fn a_sliding_window_with_an_angle_keeps_its_sliding_kind_and_version() {
    let mut s = session();
    let wall = json!({ "name": "Plain", "height": 3.3, "layers": [
        { "name": "Blocks", "thickness": 0.12, "kind": "core" }]});
    s.apply(&[edit(json!({ "do": "add_style", "style": wall }))])
        .unwrap();
    let mut style = json!(s.model().window_styles)[0].clone();
    style["name"] = json!("Sliding");
    style["opening"] = json!("sliding");
    style["sash_angle"] = json!(30.0);
    s.apply(&[edit(json!({ "do": "add_window_style", "style": style }))])
        .unwrap();
    s.apply(&[
        styled(1, "Plain", [0.0, 0.0], [6.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "window", "at": [3.0, 0.0, 0.0],
            "settings": { "style": "Sliding", "width": 1.2, "height": 1.0, "elevation": 0.9 }
        })),
    ])
    .unwrap();
    assert!(door(&s, 2).version < DOOR_SASH);
}

/// The newer casement has no gap round the frame of its own, so the frame would jump by 10 mm when the style gets an angle.
#[test]
fn a_sash_angle_leaves_the_frame_where_it_is() {
    let [closed, open] = [0.0, 30.0].map(|angle| box_of(&with_window(angle), "Frame"));
    for (a, b) in closed.as_flattened().iter().zip(open.as_flattened()) {
        assert!((a - b).abs() < 1e-9, "{closed:?} {open:?}");
    }
}
