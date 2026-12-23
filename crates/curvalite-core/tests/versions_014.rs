//! What the published 0.1.4 does not know gets a number that 0.1.4 refuses, so that it keeps such an object as it is and does not
//! drop a part of it without a word. When the new thing is taken away, the object goes back.

mod common;

use common::curtain::{curtain, edit, made, record};
use common::{id, session};
use curvalite_core::railing::starting_railing_styles;
use curvalite_core::styles::StyleList;
use serde_json::{Value, json};

/// The highest numbers that 0.1.4 reads.
const STAIR: u32 = 4;
const CURTAIN_WALL: u32 = 4;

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
