//! What the published 0.1.4 does not know gets a number that 0.1.4 refuses, so that it keeps such an object as it is and does not
//! drop a part of it without a word. When the new thing is taken away, the object goes back.

mod common;

use common::curtain::{curtain, edit, made, record};
use common::{id, session};
use curvalite_core::curtain_wall::starting_curtain_wall_styles;
use curvalite_core::door_style::starting_door_styles;
use curvalite_core::railing::starting_railing_styles;
use curvalite_core::stair::starting_stair_styles;
use curvalite_core::styles::{Style, StyleList, starting_slab_styles};
use curvalite_core::table::starting_table_styles;
use curvalite_core::window::starting_window_styles;
use serde::{Serialize, de::DeserializeOwned};
use serde_json::{Value, json};

/// The highest numbers that 0.1.4 reads.
const STAIR: u32 = 4;
const CURTAIN_WALL: u32 = 4;
const TABLE: u32 = 4;

#[test]
fn a_stair_with_what_0_1_4_does_not_know_is_refused_by_it() {
    let mut s = session();
    let add = json!({ "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [],
        "towards": [5.0, 0.0], "settings": { "steps": 12 } });
    s.apply(&[edit(add)]).unwrap();
    let version = |s: &curvalite_core::Session| s.model().stairs[&id(1)].version;
    assert!(version(&s) <= STAIR);
    let change = |settings: Value| {
        edit(json!({ "do": "change_stairs", "ids": [id(1)], "settings": settings }))
    };
    s.apply(&[change(json!({ "top_thickness": 0.3 }))]).unwrap();
    assert!(version(&s) > STAIR);
    s.apply(&[change(json!({ "top_thickness": 0.0 }))]).unwrap();
    assert!(version(&s) <= STAIR);
}

#[test]
fn a_curtain_wall_style_with_supports_is_refused_by_0_1_4_in_the_wall_and_in_the_list() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    assert!(record(&s, 1).version <= CURTAIN_WALL);
    let mut style = json!(s.model().curtain_wall_styles[0]);
    let name = style["name"].clone();
    style["supports"] = json!({ "spacing": 2.0, "ends": true, "offset": 0.1, "width": 0.05, "depth": 0.1, "turn": 0.0 });
    s.apply(&[edit(
        json!({ "do": "change_curtain_wall_style", "name": name, "style": style }),
    )])
    .unwrap();
    assert!(record(&s, 1).version > CURTAIN_WALL);
}

#[test]
fn a_table_whose_style_hides_its_total_row_is_refused_by_0_1_4_and_goes_back_when_shown() {
    let mut s = session();
    let style = s.model().table_styles[0].clone();
    s.apply(&[edit(
        json!({ "do": "add_table", "id": id(1), "settings": { "style": style.name } }),
    )])
    .unwrap();
    let version = |s: &curvalite_core::Session| s.model().tables[0].version;
    assert!(version(&s) <= TABLE);
    let mut hidden = style.clone();
    hidden.show_total = false;
    let change = |style: &curvalite_core::table::TableStyle| {
        edit(json!({ "do": "change_table_style", "name": style.name, "style": style }))
    };
    s.apply(&[change(&hidden)]).unwrap();
    assert!(version(&s) > TABLE);
    s.apply(&[change(&style)]).unwrap();
    assert!(version(&s) <= TABLE);
}

#[test]
fn a_railing_style_with_a_list_of_parts_is_refused_by_0_1_4_and_still_edited_by_this_version() {
    const RAILING: u32 = 4;
    let mut s = session();
    let add = json!({ "do": "add_railing", "id": id(1), "points": [[0.0, 0.0, 0.0], [3.0, 0.0, 0.0]],
        "settings": {} });
    s.apply(&[edit(add)]).unwrap();
    let version = |s: &curvalite_core::Session| s.model().railings[&id(1)].version;
    assert!(version(&s) <= RAILING);
    let plain = json!(s.model().railing_styles[0]);
    let name = plain["name"].clone();
    let change =
        |style: &Value| edit(json!({ "do": "change_railing_style", "name": name, "style": style }));
    let mut listed = plain.clone();
    listed["parts"] = json!([{ "kind": "rail", "size": 0.04, "spacing": 0.0 },
        { "kind": "post", "size": 0.05, "spacing": 1.0 }]);
    s.apply(&[change(&listed)]).unwrap();
    assert!(version(&s) > RAILING);
    assert!(version(&s) <= curvalite_core::versions::reads::RAILING);
    let style = s.model().railing_styles[0].clone();
    assert!(
        StyleList::new(&[style]).version
            > StyleList::new(&[starting_railing_styles()[0].clone()]).version
    );
    // This version can still change what it made itself.
    s.apply(&[edit(
        json!({ "do": "change_railings", "ids": [id(1)], "settings": { "height": 1.2 } }),
    )])
    .unwrap();
    s.apply(&[change(&plain)]).unwrap();
    assert!(version(&s) <= RAILING);
}

/// What 0.1.5 does not know in a style gets a list number that 0.1.5 refuses, and this build reads its own list again.
#[test]
fn a_list_with_what_0_1_5_does_not_know_is_refused_by_it_and_read_by_this_version() {
    fn check<S: Style + Serialize + DeserializeOwned>(key: &str, first: &S, add: &Value) {
        let mut style = json!(first);
        for (name, value) in add.as_object().unwrap() {
            style[name] = value.clone();
        }
        let style: S = serde_json::from_value(style).unwrap();
        assert!(
            StyleList::new(std::slice::from_ref(first)).version <= S::V015,
            "{key}"
        );
        let list = StyleList::new(&[style]);
        assert_eq!(list.version, S::V016, "{key} {add}");
        let file = edit(json!({ "do": "restore", key: list }));
        let read = session().load_all(&file).map(|_| ()).map_err(|e| e.0);
        assert_eq!(read, Ok(()), "{key} {add}");
    }
    let stair = &starting_stair_styles()[0];
    check("stair_styles", stair, &json!({ "balanced": true }));
    check("stair_styles", stair, &json!({ "curved_landings": true }));
    check(
        "stair_styles",
        stair,
        &json!({ "part_materials": { "Treads": "Oak" } }),
    );
    check(
        "slab_styles",
        &starting_slab_styles()[0],
        &json!({ "edge": "square" }),
    );
    check(
        "window_styles",
        &starting_window_styles()[0],
        &json!({ "bars_on_leaf": true }),
    );
    check(
        "table_styles",
        &starting_table_styles()[0],
        &json!({ "show_total": false }),
    );
    let turns = json!({ "turns": { "mullion": 10.0, "transom": 0.0 } });
    check(
        "curtain_wall_styles",
        &starting_curtain_wall_styles()[0],
        &turns,
    );
    let parts = json!({ "parts": [{ "kind": "glass", "size": 0.012, "spacing": 0.0 }, { "kind": "post", "size": 0.05, "spacing": 1.0 }] });
    check("railing_styles", &starting_railing_styles()[0], &parts);
    check(
        "window_styles",
        &starting_window_styles()[0],
        &json!({ "sash_angle": 30.0 }),
    );
    check(
        "door_styles",
        &starting_door_styles()[0],
        &json!({ "opening": "entrance" }),
    );
    check(
        "slab_styles",
        &starting_slab_styles()[0],
        &json!({ "edge": "square" }),
    );
}
