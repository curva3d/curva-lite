//! Railings made from a Grasshopper file (docs/behaviour/42): what the core gives the definition, keeps and refuses.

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
        "file_name": "rail.gh", "file": "AAAA", "path": "Path", "height": "Tall",
        "pieces": [{"name": "Rail"}],
        "inputs": [
            {"name": "Tall", "kind": "number", "default": 5.0},
            {"name": "Gap", "kind": "slider", "editable": "object", "default": 0.2, "min": 0.1, "max": 1.0}
        ]
    })
}

fn styled(definition: Json) -> Edit {
    let mut style = json!(session().model().railing_styles[0]);
    style["name"] = json!("Made");
    style["grasshopper"] = definition;
    edit(json!({ "do": "add_railing_style", "style": style }))
}

/// A railing along x from (1, 2) to (4, 2) and then to (4, 6), 0.5 above the ground.
fn made() -> Session {
    let mut s = session();
    let points = [[1.0, 2.0, 0.5], [4.0, 2.0, 0.5], [4.0, 6.0, 0.5]];
    s.apply(&[
        styled(definition()),
        edit(json!({ "do": "add_railing", "id": id(1), "points": points,
            "settings": { "style": "Made" } })),
    ])
    .unwrap();
    s
}

fn run(s: &Session) -> Json {
    let railing = s.shapes(&[id(1)]).unwrap().railings.remove(0);
    assert!(railing.parts.is_empty(), "Rhino makes the shape");
    serde_json::to_value(railing.grasshopper.expect("a run")).unwrap()
}

#[test]
fn the_definition_gets_the_path_from_the_origin_of_the_railing_and_its_height() {
    let s = made();
    let first = run(&s);
    assert_eq!(
        first["curves"]["Path"],
        json!([[0.0, 0.0, 0.0], [3.0, 0.0, 0.0], [3.0, 4.0, 0.0]])
    );
    assert_eq!(first["values"]["Tall"], json!(1.0));
    assert_eq!(first["values"]["Gap"], json!(0.2));
    assert_eq!(first["lengths"], json!(["Tall"]));
}

#[test]
fn moving_it_runs_nothing_new_and_another_path_height_or_value_does() {
    let mut s = made();
    let key = |s: &Session| run(s)["key"].clone();
    let first = key(&s);
    let changes = s
        .apply(&[edit(
            json!({ "do": "change_railings", "ids": [id(1)], "settings": { "name": "A" } }),
        )])
        .unwrap();
    assert!(!changes.railings[0].shape_changed);
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    for change in [
        json!({ "do": "move_railing_point", "id": id(1), "point": 2, "to": [4.0, 7.0, 0.5] }),
        json!({ "do": "change_railings", "ids": [id(1)], "settings": { "height": 1.5 } }),
        json!({ "do": "set_railing_values", "ids": [id(1)], "values": { "Gap": 0.4 } }),
    ] {
        let before = key(&s);
        let changes = s.apply(&[edit(change)]).unwrap();
        assert!(changes.railings[0].shape_changed);
        assert_ne!(key(&s), before);
    }
    assert_ne!(key(&s), first);
    let tall = json!({ "do": "set_railing_values", "ids": [id(1)], "values": { "Tall": 2.0 } });
    assert!(s.apply(&[edit(tall)]).is_err(), "the railing sets it");
}

#[test]
fn a_style_without_a_path_or_with_a_height_that_is_no_number_is_refused() {
    for (key, value) in [("path", Json::Null), ("height", json!("Nothing"))] {
        let mut bad = definition();
        bad[key] = value;
        assert!(session().apply(&[styled(bad)]).is_err(), "{key}");
    }
    let mut only_path = definition();
    only_path["inputs"] = json!([]);
    only_path["height"] = Json::Null;
    session().apply(&[styled(only_path)]).unwrap();
}

#[test]
fn curva_lite_0_1_3_refuses_such_a_style_and_its_railings_and_a_file_is_read_back() {
    let s = made();
    let plain = session();
    let list = StyleList::new(&s.model().railing_styles);
    assert_eq!(
        list.version,
        StyleList::new(&plain.model().railing_styles).version.max(4)
    );
    assert_eq!(s.model().railings[&id(1)].version, 4);
    assert!(
        !json!(plain.model().railing_styles)
            .to_string()
            .contains("grasshopper")
    );
    let mut read = session();
    read.load_all(&Edit::Restore(Box::new(curvalite_core::saved::Saved {
        railings: s.model().railings.values().cloned().collect(),
        ..Default::default()
    })))
    .unwrap();
    assert_eq!(
        json!(read.model().railings[&id(1)]),
        json!(s.model().railings[&id(1)])
    );
}
