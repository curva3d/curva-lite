//! A slab or a roof is not made smaller under a window in it: a corner moved, a boundary subtracted or a guide moved
//! that would leave the window sticking out, or in the air, is refused.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const HOST: u128 = 1;
const WINDOW: u128 = 2;
const GUIDE: u128 = 3;
const TAN: f64 = 0.577_350_269_189_625_7;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A host of 10 by 6 m with a window of 1 by 1 m in it, and a guide along its east edge.
fn with_window(host: Json, at: [f64; 3]) -> Session {
    let mut s = session();
    let guide = json!({ "do": "add_guide", "id": id(GUIDE), "start": [10.0, -5.0], "end": [10.0, 11.0], "settings": {} });
    s.apply(&[edit(host), edit(guide)]).unwrap();
    let found = s
        .model()
        .window_styles
        .iter()
        .find(|w| w.name == "One leaf");
    let mut style = json!(found.unwrap());
    style["goes_into"] = json!({ "walls": true, "slabs": true, "roofs": true });
    let mut settings = json!(DoorKind::Window.starting_settings());
    settings["style"] = json!("One leaf");
    settings["width"] = json!(1.0);
    settings["height"] = json!(1.0);
    s.apply(&[
        edit(json!({ "do": "change_window_style", "name": "One leaf", "style": style })),
        edit(
            json!({ "do": "add_door", "id": id(WINDOW), "kind": "window", "at": at,
            "direction": [1.0, 0.0], "settings": settings }),
        ),
    ])
    .unwrap();
    let window = &s.model().doors[&id(WINDOW)];
    assert!(window.slab.is_some() || window.roof.is_some());
    s
}

fn slab() -> Session {
    with_window(
        json!({ "do": "add_slab", "id": id(HOST), "outline": { "kind": "area", "area": {
            "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 6.0], [0.0, 6.0]], "holes": [] } }, "settings": {} }),
        [8.5, 3.0, 0.0],
    )
}

fn roof() -> Session {
    with_window(
        json!({ "do": "add_roof", "id": id(HOST),
            "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
            "settings": { "form": "hip", "slope": 30.0 } }),
        [7.0, 1.5, 1.5 * TAN],
    )
}

fn refused(s: &mut Session, e: Json) {
    let before = s.model().clone();
    let message = s
        .apply(&[edit(e.clone())])
        .map(|_| ())
        .expect_err(&format!("not refused: {e}"))
        .0;
    assert!(message.contains("has to fit"), "{message}");
    assert_eq!(*s.model(), before);
}

fn area(from: f64) -> Json {
    json!([{ "boundary": [[from, -1.0], [11.0, -1.0], [11.0, 7.0], [from, 7.0]], "holes": [] }])
}

fn guide_to(x: f64) -> Json {
    json!({ "do": "move_with_guides", "ids": [id(GUIDE)], "by": { "kind": "move", "by": [x - 10.0, 0.0, 0.0] }, "free": [] })
}

/// Leaves part of the window out, and leaves all of it out.
const SLAB_EDGES: [f64; 2] = [8.7, 7.0];
const ROOF_EDGES: [f64; 2] = [8.8, 6.0];

#[test]
fn a_slab_is_not_made_smaller_under_a_window_by_a_corner() {
    for x in SLAB_EDGES {
        let mut s = slab();
        // A corner moved inwards: the edge next to the window now runs through it.
        refused(
            &mut s,
            json!({ "do": "move_slab_corner", "id": id(HOST), "ring": 0, "corner": 1, "to": [x - 2.0, 0.0] }),
        );
    }
}

#[test]
fn a_slab_is_not_made_smaller_under_a_window_by_subtracting() {
    for x in SLAB_EDGES {
        let mut s = slab();
        refused(
            &mut s,
            json!({ "do": "subtract_from_slabs", "ids": [id(HOST)], "areas": area(x) }),
        );
    }
}

#[test]
fn a_slab_is_not_made_smaller_under_a_window_by_a_guide() {
    for x in SLAB_EDGES {
        refused(&mut slab(), guide_to(x));
    }
}

#[test]
fn a_roof_is_not_made_smaller_under_a_window_by_a_corner() {
    for x in ROOF_EDGES {
        let mut s = roof();
        refused(
            &mut s,
            json!({ "do": "move_roof_corner", "id": id(HOST), "corner": 1, "to": [x, 0.0] }),
        );
    }
}

#[test]
fn a_roof_is_not_made_smaller_under_a_window_by_subtracting() {
    for x in ROOF_EDGES {
        let mut s = roof();
        refused(
            &mut s,
            json!({ "do": "subtract_from_roofs", "ids": [id(HOST)], "areas": area(x) }),
        );
    }
}

#[test]
fn a_roof_is_not_made_smaller_under_a_window_by_a_guide() {
    for x in ROOF_EDGES {
        refused(&mut roof(), guide_to(x));
    }
}

#[test]
fn a_change_that_leaves_the_window_on_its_host_goes_through() {
    let mut s = slab();
    s.apply(&[edit(
        json!({ "do": "subtract_from_slabs", "ids": [id(HOST)], "areas": area(9.5) }),
    )])
    .unwrap();
    assert!(s.model().doors[&id(WINDOW)].slab.is_some());
}

#[test]
fn a_window_goes_with_its_host_when_that_is_deleted() {
    for mut s in [slab(), roof()] {
        s.apply(&[edit(json!({ "do": "delete", "ids": [id(HOST)] }))])
            .unwrap();
        assert!(!s.model().doors.contains_key(&id(WINDOW)));
    }
}
