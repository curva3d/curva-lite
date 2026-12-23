//! Walls made from a Grasshopper file (docs/behaviour/42): what the core gives the definition and what cuts its shape.

mod common;

use common::*;
use curvalite_core::styles::StyleList;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn definition() -> Json {
    json!({
        "file_name": "wall.gh", "file": "AAAA", "path": "Path", "height": "Tall", "thickness": "Thick",
        "pieces": [{"name": "Solid"}],
        "inputs": [
            {"name": "Tall", "kind": "number", "default": 5.0},
            {"name": "Thick", "kind": "number", "default": 5.0},
            {"name": "Rows", "kind": "slider", "editable": "object", "default": 3.0, "min": 1.0, "max": 9.0}
        ]
    })
}

fn styled(definition: Json) -> Edit {
    let mut style = json!(session().model().styles[0]);
    style["name"] = json!("Made");
    style["grasshopper"] = definition;
    edit(json!({ "do": "add_style", "style": style }))
}

/// A wall of 4 m from (1, 2) along x, of the style, with its style's thickness and height.
fn made() -> Session {
    let mut s = session();
    let mut wall = add_wall(1, [1.0, 2.0], [5.0, 2.0]);
    if let Edit::AddWall { settings, .. } = &mut wall {
        settings.style = "Made".to_owned();
    }
    s.apply(&[styled(definition()), wall]).unwrap();
    s
}

fn shown(s: &Session) -> Json {
    let wall = s.shapes(&[id(1)]).unwrap().walls.remove(0);
    serde_json::to_value(wall).unwrap()
}

#[test]
fn the_definition_gets_the_line_the_height_and_the_thickness() {
    let s = made();
    let wall = shown(&s);
    let style = &s.model().styles[0];
    let thickness: f64 = style.layers.iter().map(|l| l.thickness).sum();
    let run = &wall["grasshopper"];
    let path = &run["curves"]["Path"];
    assert_eq!(path[0][0], json!(0.0));
    assert_eq!(path[1][0], json!(4.0));
    assert_eq!(path[0][1], path[1][1], "beside the drawn line");
    assert_eq!(run["values"]["Tall"], json!(style.height));
    assert_eq!(run["values"]["Thick"], json!(thickness));
    assert_eq!(run["values"]["Rows"], json!(3.0));
    assert_eq!(run["lengths"], json!(["Tall", "Thick"]));
    assert!(wall.get("holes").is_none(), "nothing cuts it yet");
}

#[test]
fn a_door_in_it_gives_a_hole_and_runs_nothing_new() {
    let mut s = made();
    let key = shown(&s)["grasshopper"]["key"].clone();
    let changes = s
        .apply(&[edit(
            json!({ "do": "add_door", "id": id(2), "at": [3.0, 2.0, 0.0] }),
        )])
        .unwrap();
    assert!(changes.walls[0].shape_changed);
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    let wall = shown(&s);
    assert_eq!(wall["holes"].as_array().map(Vec::len), Some(1));
    assert_eq!(wall["grasshopper"]["key"], key);
}

#[test]
fn a_value_of_its_own_runs_it_again_and_an_ordinary_wall_has_no_run() {
    let mut s = made();
    let key = shown(&s)["grasshopper"]["key"].clone();
    let changes = s
        .apply(&[edit(
            json!({ "do": "set_wall_values", "ids": [id(1)], "values": { "Rows": 5.0 } }),
        )])
        .unwrap();
    assert!(changes.walls[0].shape_changed);
    assert_ne!(shown(&s)["grasshopper"]["key"], key);
    s.apply(&[add_wall(3, [0.0, 8.0], [4.0, 8.0])]).unwrap();
    let plain = serde_json::to_value(s.shapes(&[id(3)]).unwrap().walls.remove(0)).unwrap();
    assert!(plain.get("grasshopper").is_none() && plain.get("holes").is_none());
}

#[test]
fn curva_lite_0_1_3_refuses_such_a_style_and_its_walls() {
    let s = made();
    let plain = session();
    assert!(
        StyleList::new(&s.model().styles).version > StyleList::new(&plain.model().styles).version
    );
    assert_eq!(s.model().walls[&id(1)].version, 9);
    assert!(
        !json!(plain.model().styles)
            .to_string()
            .contains("grasshopper")
    );
    for (key, value) in [("path", Json::Null), ("thickness", json!("Nothing"))] {
        let mut bad = definition();
        bad[key] = value;
        assert!(session().apply(&[styled(bad)]).is_err(), "{key}");
    }
}
