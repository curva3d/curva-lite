//! Furniture, elements and annotations of a style made from a Grasshopper file (description 46): the core keeps the
//! definition and the values, and says how Rhino is to run it.

mod common;

use common::*;
use curvalite_core::versions::FURNITURE;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(v: Json) -> Edit {
    serde_json::from_value(v).unwrap()
}

fn style() -> Json {
    json!({
        "of": "furniture", "name": "Made", "size": [1.0, 0.5, 0.75], "origin": [-0.5, -0.25, 0.0], "blocks": {},
        "grasshopper": {
            "file_name": "table.gh", "file": "AAAA",
            "pieces": [{ "name": "Top" }],
            "inputs": [{ "name": "Width", "kind": "slider", "editable": "object", "default": 1.0, "min": 0.5, "max": 2.0 }],
            "outputs": []
        }
    })
}

fn session_with_one() -> Session {
    let mut s = session();
    s.apply(&[
        edit(json!({ "do": "add_furniture_style", "style": style() })),
        edit(
            json!({ "do": "add_furniture", "id": id(1), "kind": "furniture", "point": [0.0, 0.0, 0.0],
            "settings": { "style": "Made" } }),
        ),
    ])
    .unwrap();
    s
}

fn run(s: &Session) -> Json {
    let all = s.shapes(&[id(1)]).unwrap().furniture;
    serde_json::to_value(&all[0]).unwrap()["grasshopper"].clone()
}

fn set(s: &mut Session, value: Json) -> Result<curvalite_core::Changes, curvalite_core::Error> {
    s.apply(&[edit(
        json!({ "do": "set_furniture_values", "ids": [id(1)], "values": { "Width": value } }),
    )])
}

#[test]
fn an_object_of_a_grasshopper_style_runs_with_its_own_values() {
    let mut s = session_with_one();
    assert_eq!(run(&s)["values"]["Width"], json!(1.0));
    let first = run(&s)["key"].clone();
    let changed = set(&mut s, json!(1.5)).unwrap();
    assert!(changed.furniture[0].shape_changed);
    assert_eq!(run(&s)["values"]["Width"], json!(1.5));
    assert_ne!(run(&s)["key"], first);
    assert!(set(&mut s, json!(5.0)).is_err(), "outside the slider");
    set(&mut s, Json::Null).unwrap();
    assert_eq!(run(&s)["key"], first);
}

#[test]
fn curva_lite_0_1_3_refuses_such_a_style_and_its_objects() {
    let s = session_with_one();
    assert_eq!(s.model().furniture[&id(1)].version, FURNITURE);
}

#[test]
fn such_a_style_has_no_blocks() {
    let mut with = style();
    with["blocks"] = json!({ "model": "Block" });
    let error = session()
        .apply(&[edit(json!({ "do": "add_furniture_style", "style": with }))])
        .unwrap_err();
    assert!(error.0.contains("no blocks"), "{}", error.0);
}
