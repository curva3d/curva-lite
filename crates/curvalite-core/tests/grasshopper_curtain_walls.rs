//! Curtain walls made from a Grasshopper file (docs/behaviour/42): what the core gives the definition, keeps and refuses.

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
        "file_name": "facade.gh", "file": "AAAA", "path": "Path", "height": "Tall",
        "pieces": [{"name": "Frame"}],
        "inputs": [
            {"name": "Tall", "kind": "number", "default": 5.0},
            {"name": "Bays", "kind": "slider", "editable": "object", "default": 3.0, "min": 1.0, "max": 9.0}
        ]
    })
}

fn styled(definition: Json) -> Edit {
    let mut style = json!(session().model().curtain_wall_styles[0]);
    style["name"] = json!("Made");
    style["grasshopper"] = definition;
    edit(json!({ "do": "add_curtain_wall_style", "style": style }))
}

/// A curtain wall from (1, 2) to (1, 6), 3 m high.
fn made() -> Session {
    let mut s = session();
    s.apply(&[
        styled(definition()),
        edit(
            json!({ "do": "add_curtain_wall", "id": id(1), "start": [1.0, 2.0], "end": [1.0, 6.0],
            "settings": { "style": "Made" } }),
        ),
    ])
    .unwrap();
    s
}

fn run(s: &Session) -> Json {
    let wall = s.shapes(&[id(1)]).unwrap().curtain_walls.remove(0);
    assert!(wall.parts.is_empty(), "Rhino makes the shape");
    serde_json::to_value(wall.grasshopper.expect("a run")).unwrap()
}

#[test]
fn the_definition_gets_the_line_and_the_height() {
    let first = run(&made());
    assert_eq!(
        first["curves"]["Path"],
        json!([[0.0, 0.0, 0.0], [4.0, 0.0, 0.0]])
    );
    assert_eq!(first["values"]["Tall"], json!(3.0));
    assert_eq!(first["values"]["Bays"], json!(3.0));
    assert_eq!(first["lengths"], json!(["Tall"]));
}

#[test]
fn moving_it_runs_nothing_new_and_another_length_height_or_value_does() {
    let mut s = made();
    let moved =
        edit(json!({ "do": "move_curtain_wall_end", "id": id(1), "end": "end", "to": [5.0, 2.0] }));
    let first = run(&s)["key"].clone();
    let changes = s.apply(&[moved]).unwrap();
    assert!(!changes.curtain_walls[0].shape_changed, "as long as before");
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    assert_eq!(run(&s)["key"], first);
    for change in [
        json!({ "do": "move_curtain_wall_end", "id": id(1), "end": "end", "to": [6.0, 2.0] }),
        json!({ "do": "change_curtain_walls", "ids": [id(1)], "settings": { "height": 3.5 } }),
        json!({ "do": "set_curtain_wall_values", "ids": [id(1)], "values": { "Bays": 4.0 } }),
    ] {
        let before = run(&s)["key"].clone();
        let changes = s.apply(&[edit(change)]).unwrap();
        assert!(changes.curtain_walls[0].shape_changed);
        assert_ne!(run(&s)["key"], before);
    }
}

#[test]
fn curva_lite_0_1_3_refuses_such_a_style_and_its_curtain_walls() {
    let s = made();
    let plain = session();
    assert_eq!(StyleList::new(&s.model().curtain_wall_styles).version, 4);
    assert!(StyleList::new(&plain.model().curtain_wall_styles).version < 4);
    assert_eq!(s.model().curtain_walls[&id(1)].version, 4);
    let text = json!(plain.model().curtain_wall_styles).to_string();
    assert!(!text.contains("grasshopper"));
    let mut bad = definition();
    bad["path"] = Json::Null;
    assert!(session().apply(&[styled(bad)]).is_err());
}
