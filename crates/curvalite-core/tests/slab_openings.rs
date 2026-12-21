//! An opening that lies in a slab and cuts it: docs/behaviour/29 ("From curves", "What they go into"), 28 and 34.

mod common;

use common::*;
use curvalite_core::model::{DoorKind, VERSION};
use curvalite_core::{Edit, Session, Transform};
use serde_json::{Value as Json, json};

const SLAB: u128 = 1;
const OPENING: u128 = 2;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A slab of 10 m by 10 m whose top is at the height 0, so that a curve at 0 lies on it.
fn slab_session(goes_into_slabs: bool) -> Session {
    let mut s = session();
    s.apply(&[edit(json!({ "do": "add_slab", "id": id(SLAB),
        "outline": { "kind": "area", "area": { "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]], "holes": [] } },
        "settings": {} }))])
    .unwrap();
    if goes_into_slabs {
        let mut style = json!(s.model().opening_styles[0]);
        style["goes_into"]["slabs"] = json!(true);
        s.apply(&[edit(
            json!({ "do": "change_opening_style", "name": "Standard", "style": style }),
        )])
        .unwrap();
    }
    s
}

fn settings() -> Json {
    let mut all = json!(DoorKind::Opening.starting_settings());
    all["style"] = json!("Standard");
    all
}

/// A square curve of 2 m by 1 m on the slab.
fn curve(z: f64) -> Edit {
    edit(
        json!({ "do": "add_door_from_curve", "id": id(OPENING), "kind": "opening",
        "corners": [[4.0, 4.0, z], [6.0, 4.0, z], [6.0, 5.0, z], [4.0, 5.0, z]], "settings": settings() }),
    )
}

fn all(s: &Session) -> curvalite_core::Changes {
    let m = s.model();
    let ids: Vec<_> = m.slabs.keys().chain(m.doors.keys()).copied().collect();
    s.shapes(&ids).unwrap()
}

fn slab_area(s: &Session) -> f64 {
    all(s).slabs[0].area
}

#[test]
fn a_level_curve_on_a_slab_whose_style_goes_into_slabs_cuts_it() {
    let mut s = slab_session(true);
    let whole = slab_area(&s);
    s.apply(&[curve(0.0)]).unwrap();
    let hole = door(&s, OPENING);
    assert_eq!(hole.slab.as_ref().map(|h| h.slab), Some(id(SLAB)));
    assert!(hole.host.is_none());
    assert!(
        (slab_area(&s) - (whole - 2.0)).abs() < 1e-6,
        "{} {}",
        whole,
        slab_area(&s)
    );
    // The record of the slab is as it was: the hole is taken off when it is built.
    assert!(s.model().slabs[&id(SLAB)].area.holes.is_empty());
    assert_eq!(hole.version, VERSION);
    // The hole is where the curve was: its base is the middle of the lower edge.
    assert!(
        (hole.point[0] - 5.0).abs() < 1e-9 && (hole.point[1] - 4.0).abs() < 1e-9,
        "{:?}",
        hole.point
    );
}

#[test]
fn slabs_are_off_at_first_so_the_same_curve_stands_free() {
    let mut s = slab_session(false);
    let whole = slab_area(&s);
    s.apply(&[curve(0.0)]).unwrap();
    assert!(door(&s, OPENING).slab.is_none());
    assert!((slab_area(&s) - whole).abs() < 1e-9);
}

#[test]
fn a_curve_off_the_slab_or_at_another_height_stands_free() {
    let mut s = slab_session(true);
    s.apply(&[curve(2.0)]).unwrap();
    assert!(door(&s, OPENING).slab.is_none());
}

#[test]
fn an_opening_put_by_its_size_on_a_slab_lies_in_it() {
    let mut s = slab_session(true);
    let whole = slab_area(&s);
    let mut settings = settings();
    settings["width"] = json!(1.0);
    settings["height"] = json!(3.0);
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(OPENING), "kind": "opening",
        "at": [5.0, 5.0, 0.0], "settings": settings }),
    )])
    .unwrap();
    assert!(door(&s, OPENING).slab.is_some());
    assert!((slab_area(&s) - (whole - 3.0)).abs() < 1e-6);
}

#[test]
fn the_slab_gives_the_hole_back_when_the_opening_goes_and_takes_the_opening_when_it_goes() {
    let mut s = slab_session(true);
    let whole = slab_area(&s);
    s.apply(&[curve(0.0)]).unwrap();
    s.apply(&[Edit::Delete {
        ids: vec![id(OPENING)],
    }])
    .unwrap();
    assert!((slab_area(&s) - whole).abs() < 1e-9);
    s.apply(&[curve(0.0)]).unwrap();
    s.apply(&[Edit::Delete {
        ids: vec![id(SLAB)],
    }])
    .unwrap();
    assert!(s.model().doors.is_empty(), "the opening goes with its slab");
}

#[test]
fn the_opening_moves_with_its_slab_and_keeps_its_hole() {
    let mut s = slab_session(true);
    s.apply(&[curve(0.0)]).unwrap();
    let before = door(&s, OPENING).point;
    let area = slab_area(&s);
    s.apply(&[Edit::Transform {
        ids: vec![id(SLAB)],
        by: Transform::Move {
            by: [3.0, 1.0, 0.0],
        },
    }])
    .unwrap();
    let after = door(&s, OPENING);
    assert!(
        (after.point[0] - before[0] - 3.0).abs() < 1e-9
            && (after.point[1] - before[1] - 1.0).abs() < 1e-9
    );
    assert!(after.slab.is_some());
    assert!((slab_area(&s) - area).abs() < 1e-9);
}

#[test]
fn the_opening_follows_the_height_of_its_slab() {
    let mut s = slab_session(true);
    s.apply(&[curve(0.0)]).unwrap();
    s.apply(&[edit(
        json!({ "do": "change_slabs", "ids": [id(SLAB)], "settings": { "elevation": 3.0 } }),
    )])
    .unwrap();
    let o = door(&s, OPENING);
    assert!(o.slab.is_some());
    assert!((o.point[2] - 3.0).abs() < 1e-9, "{:?}", o.point);
}

#[test]
fn an_opening_moved_off_its_slab_stands_free_and_the_slab_is_whole() {
    let mut s = slab_session(true);
    let whole = slab_area(&s);
    s.apply(&[curve(0.0)]).unwrap();
    s.apply(&[Edit::Transform {
        ids: vec![id(OPENING)],
        by: Transform::Move {
            by: [20.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    assert!(
        door(&s, OPENING).slab.is_none(),
        "it stands free outside the slab"
    );
    assert!((slab_area(&s) - whole).abs() < 1e-9);
}

#[test]
fn the_slab_is_drawn_with_the_hole_and_the_opening_shows_its_edge() {
    let mut s = slab_session(true);
    s.apply(&[curve(0.0)]).unwrap();
    let all = all(&s);
    let o = &all.doors[0];
    assert!(!o.in_wall);
    assert_eq!(o.outline.len(), 1);
    assert_eq!(o.outline[0].len(), 5, "four corners, closed");
    assert!(
        o.outline[0].iter().all(|p| p[2].abs() < 1e-9),
        "it lies flat"
    );
    assert!((o.area - 2.0).abs() < 1e-9);
    assert!((o.volume - 2.0 * all.slabs[0].thickness).abs() < 1e-9);
}

#[test]
fn only_a_model_with_an_opening_in_a_slab_has_the_newest_version() {
    use curvalite_core::model::VERSION_OF_LOOKS;
    let mut s = slab_session(true);
    assert_eq!(
        s.model().slabs[&id(SLAB)].version,
        1,
        "a plain slab is as it was"
    );
    s.apply(&[curve(0.0)]).unwrap();
    assert_eq!(VERSION, 8);
    assert_eq!(
        door(&s, OPENING).version,
        VERSION,
        "0.1.2 would drop the slab"
    );
    // Without it the records are as before, byte for byte: a free one has the version of its time.
    s.apply(&[Edit::Delete {
        ids: vec![id(OPENING)],
    }])
    .unwrap();
    s.apply(&[curve(2.0)]).unwrap();
    assert!(door(&s, OPENING).slab.is_none());
    assert!(door(&s, OPENING).version <= VERSION_OF_LOOKS);
    let json = serde_json::to_string(&door(&s, OPENING)).unwrap();
    assert!(!json.contains("\"slab\""), "{json}");
}
