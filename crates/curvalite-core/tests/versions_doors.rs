//! What 0.1.3 does not know of doors and windows: each is saved above what 0.1.3 reads, and taking it back leaves the
//! records as they were, byte for byte.

mod common;

use common::*;
use curvalite_core::session::Session;
use curvalite_core::styles::StyleList;
use curvalite_core::{Edit, versions};
use serde_json::{Value as Json, json};

/// The newest wall, door and window record, and door and window style list, that 0.1.3 reads.
const READ_RECORD: u32 = 8;
const READ_LIST: u32 = 3;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn drawn(kind: &str) -> Session {
    let mut s = session();
    let settings = if kind == "window" {
        json!({ "style": "One leaf", "elevation": 0.9 })
    } else {
        json!({ "aperture": 0 })
    };
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({ "do": "add_door", "id": id(2), "kind": kind, "at": [2.0, 0.0, 0.0], "settings": settings })),
    ])
    .unwrap();
    s
}

/// The records and the style lists as they are saved.
fn saved(s: &Session) -> String {
    let m = s.model();
    let doors = StyleList::new(&m.door_styles);
    let windows = StyleList::new(&m.window_styles);
    serde_json::to_string(&json!([m.walls, m.doors, doors, windows])).unwrap()
}

fn versions_of(s: &Session) -> (u32, u32, u32) {
    let m = s.model();
    (
        m.doors[&id(2)].version,
        StyleList::new(&m.door_styles).version,
        StyleList::new(&m.window_styles).version,
    )
}

fn change_style(s: &mut Session, kind: &str, style: Json) {
    let name = style["name"].clone();
    let what = format!("change_{kind}_style");
    s.apply(&[edit(json!({ "do": what, "name": name, "style": style }))])
        .unwrap();
}

fn style_of(s: &Session, kind: &str) -> Json {
    let used = &json!(s.model().doors[&id(2)])[if kind == "door" {
        "door_style"
    } else {
        "style"
    }];
    used.clone()
}

/// Set a value of the style, then take it back.
fn a_style_value(kind: &str, key: &str, value: Json) {
    let mut s = drawn(kind);
    let before = saved(&s);
    let old = style_of(&s, kind);
    let mut new = old.clone();
    new[key] = value;
    change_style(&mut s, kind, new);
    let (record, doors, windows) = versions_of(&s);
    assert_eq!(record, versions::WALL, "{key}");
    assert!(record > READ_RECORD);
    assert!(
        if kind == "door" { doors } else { windows } > READ_LIST,
        "{key}"
    );
    change_style(&mut s, kind, old);
    assert_eq!(saved(&s), before, "{key}");
}

#[test]
fn where_the_leaf_of_a_door_stands_is_refused_by_0_1_3() {
    a_style_value("door", "leaf_place", json!("exterior"));
}

#[test]
fn a_door_without_its_frame_is_refused_by_0_1_3() {
    a_style_value("door", "frame", json!(false));
}

#[test]
fn attributes_of_the_stop_are_refused_by_0_1_3() {
    let parts = json!({ "parts": { "Stop": { "colour": { "own": "#0000ff" } } } });
    a_style_value("door", "attributes", parts);
}

#[test]
fn where_the_leaves_of_a_window_stand_is_refused_by_0_1_3() {
    a_style_value("window", "leaf_place", json!("centre"));
}

#[test]
fn a_window_without_glass_is_refused_by_0_1_3() {
    a_style_value("window", "glass", json!(false));
}

#[test]
fn a_window_without_the_frame_of_its_glass_is_refused_by_0_1_3() {
    a_style_value("window", "glass_frame", json!(false));
}

#[test]
fn a_window_without_its_frame_is_refused_by_0_1_3() {
    a_style_value("window", "frame", json!(false));
}

#[test]
fn a_window_frame_that_follows_the_wall_is_refused_by_0_1_3() {
    a_style_value("window", "frame_follows", json!(true));
}

/// Set a value of the door or window itself, then take it back.
fn a_value_of_the_object(kind: &str, set: Json, back: Json) {
    let mut s = drawn(kind);
    let change = |s: &mut Session, settings: &Json| {
        s.apply(&[edit(
            json!({ "do": "change_doors", "ids": [id(2)], "settings": settings }),
        )])
        .unwrap();
    };
    change(&mut s, &back);
    let before = saved(&s);
    change(&mut s, &set);
    let record = versions_of(&s).0;
    assert_eq!(record, versions::WALL, "{set}");
    assert!(record > READ_RECORD);
    change(&mut s, &back);
    assert_eq!(saved(&s), before, "{set}");
}

#[test]
fn a_door_that_is_cut_part_way_is_refused_by_0_1_3() {
    a_value_of_the_object(
        "door",
        json!({ "alignment": "exterior", "cut_depth": 0.1 }),
        json!({ "alignment": "exterior", "cut_depth": 0.0 }),
    );
}

#[test]
fn the_aperture_of_a_window_is_refused_by_0_1_3() {
    a_value_of_the_object(
        "window",
        json!({ "aperture": 25.0 }),
        json!({ "aperture": 0.0 }),
    );
}

#[test]
fn the_maximum_aperture_of_a_window_is_refused_by_0_1_3() {
    a_value_of_the_object(
        "window",
        json!({ "maximum_aperture": 80.0 }),
        json!({ "maximum_aperture": 50.0 }),
    );
}

#[test]
fn a_door_whose_cut_depth_changes_nothing_stays_readable_by_0_1_3() {
    for settings in [
        json!({ "alignment": "centre", "cut_depth": 0.1 }),
        json!({ "alignment": "exterior", "cut_depth": 2.0 }),
    ] {
        let mut s = drawn("door");
        s.apply(&[edit(
            json!({ "do": "change_doors", "ids": [id(2)], "settings": settings }),
        )])
        .unwrap();
        assert!(versions_of(&s).0 <= READ_RECORD, "{settings}");
    }
}
