//! Spiral stairs, stairs of boards without a slab, and the thickness of a stair's slab at the floors.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session, Stair};
use opo_engine::Body;
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A spiral stair around the origin with its first step along x.
fn spiral(settings: Json) -> Edit {
    let mut all = json!({ "radius": 1.0 });
    let given = settings.as_object().unwrap().clone();
    all.as_object_mut().unwrap().extend(given);
    edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [[1.0, 0.0]], "settings": all
    }))
}

fn change(settings: Json) -> Edit {
    edit(json!({ "do": "change_stairs", "ids": [id(1)], "settings": settings }))
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn record(s: &Session) -> &Stair {
    &s.model().stairs[&id(1)]
}

fn refused(s: &mut Session, edit: Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(&[edit]).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

#[test]
fn a_spiral_stair_turns_as_far_as_its_steps_reach() {
    let s = made(&[spiral(json!({}))]);
    let shape = s.shapes(&[id(1)]).unwrap().stairs.remove(0);
    assert!(shape.solid.is_some());
    assert!((shape.angle.unwrap() - 214.859).abs() < 1e-3);
    assert_eq!(shape.points, [[0.0, 0.0, 0.0], [1.0, 0.0, 0.0]]);
    assert!(shape.volume > 0.0);
    // Its data is closed to 0.1.4, which would draw a straight one.
    assert_eq!(record(&s).version, curvalite_core::versions::STAIR_SHAPED);
}

#[test]
fn another_radius_keeps_the_angle_and_another_tread_keeps_the_radius() {
    let mut s = made(&[spiral(json!({}))]);
    let angle = record(&s).angle().unwrap();
    s.apply(&[change(json!({ "radius": 0.8 }))]).unwrap();
    assert!(near(record(&s).settings.tread, 0.2));
    assert!(near(record(&s).angle().unwrap(), angle));
    s.apply(&[change(json!({ "tread": 0.3 }))]).unwrap();
    assert!(near(record(&s).settings.radius.unwrap(), 0.8));
    assert!(near(
        record(&s).angle().unwrap(),
        (15.0 * 0.3 / 0.8_f64).to_degrees()
    ));
    s.apply(&[change(json!({ "angle": 360.0 }))]).unwrap();
    assert!(near(
        record(&s).settings.tread,
        std::f64::consts::TAU * 0.8 / 15.0
    ));
}

#[test]
fn a_spiral_stair_that_cannot_be_is_refused_with_the_reason() {
    let mut s = made(&[spiral(json!({}))]);
    assert!(refused(&mut s, change(json!({ "angle": 400.0 }))).contains("360°"));
    assert!(refused(&mut s, change(json!({ "radius": 0.5 }))).contains("half its width"));
    assert!(refused(&mut s, change(json!({ "radius": null }))).contains("straight"));
    let mut other = session();
    let same = edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [[0.0, 0.0]],
        "settings": { "radius": 1.0 }
    }));
    assert!(other.apply(&[same]).unwrap_err().0.contains("centre"));
}

#[test]
fn mirroring_turns_a_spiral_stair_the_other_way() {
    let mut s = made(&[spiral(json!({}))]);
    let mirror = json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [1.0, 0.0] });
    let by = edit(json!({ "do": "transform", "ids": [id(1)], "by": mirror }));
    s.apply(&[by]).unwrap();
    assert!(record(&s).settings.clockwise);
}

#[test]
fn a_hole_above_a_spiral_stair_follows_its_turn() {
    let s = made(&[spiral(json!({ "height": 3.0 }))]);
    let hole = s.model().stair_clearance(id(1), 2.0, 0.2).unwrap();
    assert!(!hole.outlines.is_empty());
    // The steps go on over the far side, from the half of the turn on.
    let all = hole.outlines.iter().flatten();
    assert!(all.clone().any(|p| p[1] < -0.4));
    assert!(
        all.into_iter()
            .all(|p| (0.49..1.51).contains(&p[0].hypot(p[1])))
    );
}

#[test]
fn a_style_of_boards_makes_treads_and_risers_without_a_slab() {
    let mut s = made(&[edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [], "towards": [1.0, 0.0],
        "settings": {}
    }))]);
    let solid_volume = s.shapes(&[id(1)]).unwrap().stairs[0].volume;
    let mut style = json!(s.model().stair_styles[0]);
    style["boards"] = json!({ "tread_thickness": 0.025, "nosing": 0.05, "riser_thickness": 0.025 });
    let name = s.model().stair_styles[0].name.clone();
    s.apply(&[edit(
        json!({ "do": "change_stair_style", "name": name, "style": style }),
    )])
    .unwrap();
    let shape = s.shapes(&[id(1)]).unwrap().stairs.remove(0);
    let Some(Body::Union { of }) = &shape.solid else {
        panic!("{:?}", shape.solid)
    };
    // Fourteen treads and a riser for each step.
    assert!(of.len() >= 28, "{}", of.len());
    assert!(shape.volume < solid_volume);
    assert_eq!(record(&s).version, curvalite_core::versions::STAIR_SHAPED);
    let top = change(json!({ "top_thickness": 0.2 }));
    assert!(refused(&mut s, top).contains("on a slab"));
}

#[test]
fn the_slab_can_be_thicker_at_the_floors() {
    let mut s = made(&[edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [], "towards": [1.0, 0.0],
        "settings": {}
    }))]);
    let plain = s.shapes(&[id(1)]).unwrap().stairs[0].volume;
    s.apply(&[change(
        json!({ "top_thickness": 0.3, "bottom_thickness": 0.3 }),
    )])
    .unwrap();
    assert!(s.shapes(&[id(1)]).unwrap().stairs[0].volume > plain);
    s.apply(&[change(
        json!({ "top_thickness": 0.0, "bottom_thickness": 0.0 }),
    )])
    .unwrap();
    assert!(near(s.shapes(&[id(1)]).unwrap().stairs[0].volume, plain));
}
