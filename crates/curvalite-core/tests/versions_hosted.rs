//! What 0.1.3 does not know of openings: it reads walls, doors, windows and openings up to version 8, and lists of window styles up
//! to 3. What lies in a roof, a door or window in a slab, and a window style that goes into something else are above that.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::styles::StyleList;
use curvalite_core::{Edit, Session, Transform, versions};
use serde_json::{Value as Json, json};

const HOST: u128 = 1;
const OBJECT: u128 = 2;
const WALL_ID: u128 = 3;
/// What 0.1.3 reads.
const OLD_WALLS: u32 = 8;
const OLD_WINDOW_STYLES: u32 = 3;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn window_style(s: &Session, slabs: bool, roofs: bool) -> Edit {
    let found = s
        .model()
        .window_styles
        .iter()
        .find(|w| w.name == "One leaf");
    let mut style = json!(found.unwrap());
    style["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": slabs, "roofs": roofs });
    edit(json!({ "do": "change_window_style", "name": "One leaf", "style": style }))
}

fn click(kind: DoorKind, at: [f64; 3]) -> Edit {
    let mut settings = json!(kind.starting_settings());
    if kind == DoorKind::Window {
        settings["style"] = json!("One leaf");
    }
    edit(
        json!({ "do": "add_door", "id": id(OBJECT), "kind": kind, "at": at, "direction": [1.0, 0.0],
        "settings": settings }),
    )
}

fn record(s: &Session, n: u128) -> String {
    let m = s.model();
    match m.walls.get(&id(n)) {
        Some(wall) => serde_json::to_string(wall).unwrap(),
        None => serde_json::to_string(&m.doors[&id(n)]).unwrap(),
    }
}

/// A wall beside a hip roof into which openings go.
fn with_roof() -> Session {
    let mut s = session();
    s.apply(&[add_wall(WALL_ID, [0.0, 20.0], [4.0, 20.0])])
        .unwrap();
    s.apply(&[edit(json!({ "do": "add_roof", "id": id(HOST),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
        "settings": {} }))])
    .unwrap();
    let mut style = json!(s.model().opening_styles[0]);
    style["goes_into"]["roofs"] = json!(true);
    s.apply(&[edit(
        json!({ "do": "change_opening_style", "name": "Standard", "style": style }),
    )])
    .unwrap();
    s
}

#[test]
fn an_object_in_a_roof_is_above_what_0_1_3_reads_and_free_again_it_is_as_before() {
    let (mut s, mut free) = (with_roof(), with_roof());
    let z = 32.66_f64.to_radians().tan();
    s.apply(&[click(DoorKind::Opening, [5.0, 1.0, z])]).unwrap();
    assert!(door(&s, OBJECT).roof.is_some() && door(&s, OBJECT).version > OLD_WALLS);
    // The wall beside it is not raised.
    assert!(s.model().walls[&id(WALL_ID)].version <= OLD_WALLS);
    // Moved off the roof, it has the version of one that was never in it.
    s.apply(&[Edit::Transform {
        ids: vec![id(OBJECT)],
        by: Transform::Move {
            by: [40.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    assert!(door(&s, OBJECT).roof.is_none() && door(&s, OBJECT).version <= OLD_WALLS);
    free.apply(&[click(DoorKind::Opening, [45.0, 1.0, z])])
        .unwrap();
    assert_eq!(door(&s, OBJECT).version, door(&free, OBJECT).version);
}

#[test]
fn a_door_or_window_in_a_slab_is_above_what_0_1_3_reads_and_free_again_it_is_below() {
    for kind in [DoorKind::Door, DoorKind::Window] {
        let mut s = session();
        s.apply(&[edit(json!({ "do": "add_slab", "id": id(HOST),
            "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
            "settings": {} }))])
        .unwrap();
        let change = if kind == DoorKind::Door {
            let mut style = json!(s.model().door_styles[0]);
            style["goes_into"]["slabs"] = json!(true);
            edit(
                json!({ "do": "change_door_style", "name": style["name"].clone(), "style": style }),
            )
        } else {
            window_style(&s, true, false)
        };
        s.apply(&[change]).unwrap();
        s.apply(&[click(kind, [5.0, 3.0, 0.0])]).unwrap();
        let lying = door(&s, OBJECT);
        assert!(
            lying.slab.is_some() && lying.version > OLD_WALLS,
            "{kind:?}"
        );
        s.apply(&[Edit::Transform {
            ids: vec![id(OBJECT)],
            by: Transform::Move {
                by: [40.0, 0.0, 0.0],
            },
        }])
        .unwrap();
        // A window style that goes into slabs is still new to 0.1.3, so only a door is below its limit again.
        if kind == DoorKind::Door {
            assert!(door(&s, OBJECT).version <= OLD_WALLS);
        }
    }
}

#[test]
fn a_window_style_that_goes_into_more_is_above_what_0_1_3_reads_and_without_it_all_is_as_before() {
    for (slabs, roofs) in [(true, false), (false, true)] {
        let mut s = session();
        s.apply(&[add_wall(WALL_ID, [0.0, 0.0], [4.0, 0.0])])
            .unwrap();
        s.apply(&[click(DoorKind::Window, [2.0, 0.0, 0.0])])
            .unwrap();
        let before = (record(&s, OBJECT), record(&s, WALL_ID));
        let list =
            |s: &Session| serde_json::to_string(&StyleList::new(&s.model().window_styles)).unwrap();
        let styles = list(&s);
        assert!(StyleList::new(&s.model().window_styles).version <= OLD_WINDOW_STYLES);
        s.apply(&[window_style(&s, slabs, roofs)]).unwrap();
        assert!(StyleList::new(&s.model().window_styles).version > OLD_WINDOW_STYLES);
        assert_eq!(door(&s, OBJECT).version, versions::WALL);
        assert_eq!(s.model().walls[&id(WALL_ID)].version, versions::WALL);
        s.apply(&[window_style(&s, false, false)]).unwrap();
        assert_eq!((record(&s, OBJECT), record(&s, WALL_ID)), before);
        assert_eq!(list(&s), styles);
    }
}
