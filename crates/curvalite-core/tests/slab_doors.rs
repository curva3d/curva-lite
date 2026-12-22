//! Doors and windows that lie flat in a slab and cut it, once their style goes into slabs: docs/behaviour/29, parity 02 and 03.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::versions::WALL as VERSION;
use curvalite_core::{Edit, Session, Transform};
use serde_json::{Value as Json, json};

const SLAB: u128 = 1;
const OBJECT: u128 = 2;
const KINDS: [&str; 2] = ["door", "window"];

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

/// A slab of 10 m by 10 m with its top at the height 0, and the first styles of doors and windows going into slabs or not.
fn slab_session(goes: bool) -> Session {
    let mut s = session();
    s.apply(&[edit(json!({ "do": "add_slab", "id": id(SLAB),
        "outline": { "kind": "area", "area": { "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]], "holes": [] } },
        "settings": {} }))])
    .unwrap();
    let mut door = json!(s.model().door_styles[0]);
    door["goes_into"]["slabs"] = json!(goes);
    let name = s.model().door_styles[0].name.clone();
    let found = s
        .model()
        .window_styles
        .iter()
        .find(|w| w.name == "One leaf");
    let mut window = json!(found.unwrap());
    window["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": goes, "roofs": false });
    s.apply(&[
        edit(json!({ "do": "change_door_style", "name": name, "style": door })),
        edit(json!({ "do": "change_window_style", "name": "One leaf", "style": window })),
    ])
    .unwrap();
    s
}

fn settings(kind: &str) -> Json {
    if kind == "door" {
        json!(DoorKind::Door.starting_settings())
    } else {
        json!(DoorKind::Window.starting_settings())
    }
}

/// A level curve of 1 m by 2 m.
fn curve(kind: &str, z: f64) -> Edit {
    edit(
        json!({ "do": "add_door_from_curve", "id": id(OBJECT), "kind": kind,
        "corners": [[4.0, 4.0, z], [5.0, 4.0, z], [5.0, 6.0, z], [4.0, 6.0, z]], "settings": settings(kind) }),
    )
}

fn slab_area(s: &Session) -> f64 {
    s.shapes(&[id(SLAB)]).unwrap().slabs[0].area
}

fn shape(s: &Session) -> curvalite_core::session::ChangedDoor {
    s.shapes(&[id(OBJECT)]).unwrap().doors.remove(0)
}

fn moved(by: [f64; 3], id_of: u128) -> Edit {
    Edit::Transform {
        ids: vec![id(id_of)],
        by: Transform::Move { by },
    }
}

#[test]
fn a_level_curve_on_a_slab_gives_a_door_or_window_that_lies_in_it() {
    for kind in KINDS {
        let mut s = slab_session(true);
        let whole = slab_area(&s);
        s.apply(&[curve(kind, 0.0)]).unwrap();
        let d = door(&s, OBJECT);
        assert_eq!(d.slab.as_ref().map(|h| h.slab), Some(id(SLAB)), "{kind}");
        assert!(d.host.is_none() && d.version == VERSION, "{kind}");
        assert!(near(slab_area(&s), whole - 2.0), "{}", slab_area(&s));
        let built = shape(&s);
        assert!(!built.parts.is_empty(), "{kind} has no parts");
        // Flat: the height of the object runs level, and the parts are inside the thickness of the slab.
        let axes = built.frame.axes.expect("lies flat");
        assert!(near(axes[0][2], 0.0) && near(axes[1][2], -1.0), "{axes:?}");
        assert!(built.frame.origin[2] < 0.0, "{:?}", built.frame.origin);
    }
}

#[test]
fn slabs_are_off_at_first_so_a_door_or_window_stands_upright() {
    for kind in KINDS {
        let mut s = slab_session(false);
        let whole = slab_area(&s);
        s.apply(&[curve(kind, 0.0)]).unwrap();
        assert!(door(&s, OBJECT).slab.is_none(), "{kind}");
        assert!(near(slab_area(&s), whole), "{kind}");
        assert!(shape(&s).frame.axes.is_none(), "{kind}");
    }
}

#[test]
fn a_click_on_a_slab_is_the_middle_of_the_hole_up_to_the_edge_of_the_slab() {
    for kind in KINDS {
        let mut s = slab_session(true);
        // Near the far edge, where it still fits.
        s.apply(&[edit(
            json!({ "do": "add_door", "id": id(OBJECT), "kind": kind,
            "at": [5.0, 8.9, 0.0], "direction": [1.0, 0.0], "settings": settings(kind) }),
        )])
        .unwrap();
        let d = door(&s, OBJECT);
        assert!(d.slab.is_some(), "{kind}");
        let (_, height) = d.size();
        assert!(near(d.point[1], 8.9 - height / 2.0), "{:?}", d.point);
        assert!(near(d.settings.elevation, 0.0), "{kind}");
        // The hole is taken from the slab.
        assert!(slab_area(&s) < 100.0, "{kind}");
    }
}

#[test]
fn it_moves_copies_mirrors_and_goes_with_its_slab_and_is_free_off_it() {
    for kind in KINDS {
        let mut s = slab_session(true);
        s.apply(&[curve(kind, 0.0)]).unwrap();
        let hinge = door(&s, OBJECT).settings.hinge;
        s.apply(&[Edit::Transform {
            ids: vec![id(OBJECT)],
            by: Transform::Mirror {
                point: [3.0, 0.0],
                direction: [0.0, 1.0],
            },
        }])
        .unwrap();
        let d = door(&s, OBJECT);
        assert!(d.slab.is_some() && d.settings.hinge != hinge, "{kind}");
        assert!(near(slab_area(&s), 98.0), "{kind} {}", slab_area(&s));
        s.apply(&[moved([0.0, 0.0, 3.0], SLAB)]).unwrap();
        assert!(near(door(&s, OBJECT).point[2], 3.0), "{kind}");
        s.apply(&[moved([50.0, 0.0, 0.0], OBJECT)]).unwrap();
        assert!(door(&s, OBJECT).slab.is_none(), "{kind}");
        assert!(near(slab_area(&s), 100.0), "{kind}");
        s.apply(&[Edit::Delete {
            ids: vec![id(SLAB)],
        }])
        .unwrap();
        assert!(
            s.model().doors.contains_key(&id(OBJECT)),
            "a free one stays: {kind}"
        );

        let mut s = slab_session(true);
        s.apply(&[curve(kind, 0.0)]).unwrap();
        s.apply(&[Edit::Delete {
            ids: vec![id(SLAB)],
        }])
        .unwrap();
        assert!(s.model().doors.is_empty(), "{kind}");
    }
}
