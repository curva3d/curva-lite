//! The export to IFC: walls with their doors and windows, and the objects that stand on their own, on their levels.

mod common;

use common::*;
use curvalite_core::field_edit::FieldEdit;
use curvalite_core::fields::{FieldDef, FieldKind, FieldValue};
use curvalite_core::ifc_export::IfcOptions;
use curvalite_core::{Edit, LevelList};
use serde_json::{Value as Json, json};

fn edit(v: Json) -> Edit {
    serde_json::from_value(v).unwrap()
}

fn write(
    s: &curvalite_core::Session,
    name: &str,
) -> (curvalite_core::ifc_export::IfcWritten, String) {
    let path = std::env::temp_dir().join(format!("curvalite-{name}-{}.ifc", std::process::id()));
    let done = s
        .export_ifc(&LevelList::starting(), &IfcOptions::default(), &path)
        .unwrap();
    let text = std::fs::read_to_string(&path).unwrap();
    let _ = std::fs::remove_file(&path);
    (done, text)
}

fn count(text: &str, class: &str) -> usize {
    text.matches(&format!("={class}(")).count()
}

fn house() -> curvalite_core::Session {
    let mut s = session();
    let window = edit(
        json!({ "do": "add_door", "id": id(4), "kind": "window", "at": [3.0, 0.0, 0.0],
        "settings": { "elevation": 0.9, "style": "One leaf", "width": null, "height": null, "opens_to": "right" } }),
    );
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [4.0, 0.0], [4.0, 3.0]),
        add_door(3, [1.0, 0.0]),
        window,
    ])
    .unwrap();
    s
}

#[test]
fn walls_doors_and_windows_are_in_the_file() {
    let (done, text) = write(&house(), "all");
    assert!(text.starts_with("ISO-10303-21"), "{}", &text[..40]);
    assert!(text.contains("IFC4X3"));
    assert_eq!((done.walls, done.doors, done.windows), (2, 1, 1));
    assert_eq!(count(&text, "IFCWALL"), 2, "{text}");
    assert_eq!(count(&text, "IFCDOOR"), 1);
    assert_eq!(count(&text, "IFCWINDOW"), 1);
    assert_eq!(count(&text, "IFCOPENINGELEMENT"), 2);
    assert!(done.left_out.is_empty(), "{:?}", done.left_out);
    assert!(
        done.message.contains("2 walls, 1 door and 1 window"),
        "{}",
        done.message
    );
}

#[test]
fn a_spiral_stair_is_one_ifcstair_with_its_name_and_tag() {
    let mut s = house();
    s.apply(&[edit(json!({
        "do": "add_stair", "id": id(13), "start": [0.0, 0.0, 0.0], "turns": [[1.0, 0.0]],
        "settings": { "name": "Spiral", "description": "Turning", "tag": "S1", "height": 2.8 }
    }))])
    .unwrap();
    let (done, text) = write(&s, "spiral");
    assert_eq!(count(&text, "IFCSTAIR"), 1, "{text}");
    assert!(text.contains("Spiral") && text.contains("S1"), "{text}");
    assert!(done.message.contains("1 stair"), "{}", done.message);
}

#[test]
fn a_stair_with_a_flat_flight_is_left_out_with_the_reason() {
    // Its flat parts are not in the file yet, so the stair is left out rather than written with a piece missing.
    let mut s = house();
    s.apply(&[edit(json!({
        "do": "add_stair", "id": id(13), "start": [0.0, 0.0, 0.0], "turns": [[2.5, 0.0]],
        "towards": [2.5, 3.0], "settings": { "steps": 14, "height": 3.0, "tread": 0.28, "width": 1.0 }
    }))])
    .unwrap();
    s.apply(&[edit(
        json!({ "do": "change_stairs", "ids": [id(13)], "settings": { "flat_flights": "2" } }),
    )])
    .unwrap();
    let (done, text) = write(&s, "flat_stair");
    assert_eq!(count(&text, "IFCSTAIR"), 0, "{text}");
    assert!(
        done.left_out.iter().any(|l| l.contains("flat flight")),
        "{:?}",
        done.left_out
    );
}

#[test]
fn a_guide_that_is_not_written_is_named_in_the_message() {
    let mut s = house();
    s.apply(&[edit(
        json!({ "do": "add_guide", "id": id(40), "start": [0.0, 0.0], "end": [4.0, 0.0] }),
    )])
    .unwrap();
    let (done, _) = write(&s, "guide");
    assert!(
        done.left_out
            .iter()
            .any(|l| l.starts_with("1 guide: guide lines")),
        "{:?}",
        done.left_out
    );
    assert!(
        done.message.contains("Left out: 1 guide"),
        "{}",
        done.message
    );
}

#[test]
fn the_same_model_gives_the_same_file() {
    let s = house();
    assert_eq!(write(&s, "a").1, write(&s, "b").1);
}

#[test]
fn what_the_file_cannot_hold_is_said() {
    let mut s = house();
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(9), "kind": "opening", "at": [2.0, 0.0, 0.0] }),
    )])
    .unwrap();
    let (done, text) = write(&s, "left");
    assert_eq!(count(&text, "IFCWALL"), 2);
    assert!(
        done.left_out.iter().any(|l| l.contains("opening")),
        "{:?}",
        done.left_out
    );
}

#[test]
fn only_the_chosen_objects_are_written() {
    let s = house();
    let path = std::env::temp_dir().join(format!("curvalite-only-{}.ifc", std::process::id()));
    let options = IfcOptions {
        only: Some(vec![id(1), id(3)]),
        ..IfcOptions::default()
    };
    let done = s
        .export_ifc(&LevelList::starting(), &options, &path)
        .unwrap();
    let _ = std::fs::remove_file(&path);
    assert_eq!((done.walls, done.doors, done.windows), (1, 1, 0));
}

/// One of each kind that stands on its own, with a name, a description and a tag.
fn one_of_each() -> Vec<(&'static str, &'static str, Edit)> {
    let square = json!([[0.0, 10.0], [2.0, 10.0], [2.0, 13.0], [0.0, 13.0]]);
    let settings = |extra: Json| {
        let mut all = json!({ "name": "Named", "description": "Described", "tag": "T9" });
        for (k, v) in extra.as_object().unwrap() {
            all[k] = v.clone();
        }
        all
    };
    vec![
        (
            "slab",
            "IFCSLAB",
            edit(
                json!({ "do": "add_slab", "id": id(10), "settings": settings(json!({})),
                "outline": { "kind": "area", "area": { "boundary": square, "holes": [] } } }),
            ),
        ),
        (
            "roof",
            "IFCROOF",
            edit(
                json!({ "do": "add_roof", "id": id(16), "settings": settings(json!({})),
                "outline": { "kind": "rectangle", "from": [0, 20], "to": [6, 24], "along": [1, 0] } }),
            ),
        ),
        (
            "column",
            "IFCCOLUMN",
            edit(
                json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [8.0, 0.0, 0.0],
                "settings": settings(json!({ "height": 3.0 })) }),
            ),
        ),
        (
            "beam",
            "IFCBEAM",
            edit(
                json!({ "do": "add_member", "id": id(12), "kind": "beam", "start": [0.0, 6.0, 0.0],
                "end": [4.0, 6.0, 0.0], "settings": settings(json!({})) }),
            ),
        ),
        (
            "stair",
            "IFCSTAIR",
            edit(
                json!({ "do": "add_stair", "id": id(13), "start": [10.0, 0.0, 0.0],
                "towards": [15.0, 0.0], "settings": settings(json!({ "height": 2.8 })) }),
            ),
        ),
        (
            "railing",
            "IFCRAILING",
            edit(
                json!({ "do": "add_railing", "id": id(14), "settings": settings(json!({})),
                "points": [[0.0, -5.0, 0.0], [4.0, -5.0, 0.0]] }),
            ),
        ),
        (
            "curtain wall",
            "IFCCURTAINWALL",
            common::curtain::curtain(
                15,
                [0.0, -10.0],
                [5.0, -10.0],
                &settings(json!({ "height": 3.0 })),
            ),
        ),
    ]
}

#[test]
fn every_kind_that_stands_on_its_own_is_written_with_its_class_name_and_tag() {
    for (name, class, add) in one_of_each() {
        let mut s = house();
        s.apply(&[add]).unwrap();
        let (done, text) = write(&s, name);
        assert_eq!(count(&text, class), 1, "{name}: {:?}", done.left_out);
        let line = text
            .lines()
            .find(|l| l.contains(&format!("={class}(")))
            .unwrap();
        for word in ["'Named'", "'Described'", "'T9'"] {
            assert!(line.contains(word), "{name}: {line}");
        }
        assert!(done.left_out.is_empty(), "{name}: {:?}", done.left_out);
        assert_eq!(done.others, [format!("1 {name}")]);
    }
}

#[test]
fn a_column_stands_where_it_was_put_and_turned_as_it_is() {
    let mut s = session();
    s.apply(&[edit(
        json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [8.0, 2.0, 0.0],
            "settings": { "height": 3.0, "rotation": 30.0 } }),
    )])
    .unwrap();
    let (done, text) = write(&s, "placed");
    assert_eq!(done.others, ["1 column"]);
    // The writer turns and moves the solid itself, so its points are about the column's place.
    let near = text.lines().filter(|l| l.contains("IFCCARTESIANPOINT(("));
    let far = near.filter(|l| {
        let inside = l.split("((").nth(1).unwrap().split("))").next().unwrap();
        let v: Vec<f64> = inside.split(',').filter_map(|v| v.parse().ok()).collect();
        v.len() == 3 && (v[0] - 8.0).hypot(v[1] - 2.0) < 1.0
    });
    assert!(far.count() > 0, "{text}");
}

#[test]
fn each_level_is_a_storey_and_one_level_can_be_chosen() {
    let mut list = json!(LevelList::starting());
    let mut upper = list["buildings"][0]["levels"][0].clone();
    upper["id"] = json!(id(500));
    upper["name"] = json!("Upper");
    upper["elevation"] = json!(3.0);
    list["buildings"][0]["levels"]
        .as_array_mut()
        .unwrap()
        .push(upper);
    let list = LevelList::read(&list).unwrap();
    let mut s = house();
    s.apply(&[edit(
        json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [8.0, 0.0, 0.0],
            "settings": { "height": 3.0, "elevation": 3.0 } }),
    )])
    .unwrap();
    let path = std::env::temp_dir().join(format!("curvalite-levels-{}.ifc", std::process::id()));
    let done = s.export_ifc(&list, &IfcOptions::default(), &path).unwrap();
    let text = std::fs::read_to_string(&path).unwrap();
    assert_eq!(count(&text, "IFCBUILDINGSTOREY"), list.places().len());
    assert_eq!(
        (done.walls, done.others.as_slice()),
        (2, &["1 column".to_string()][..])
    );
    let chosen = IfcOptions {
        level: Some(id(500)),
        ..IfcOptions::default()
    };
    let done = s.export_ifc(&list, &chosen, &path).unwrap();
    let _ = std::fs::remove_file(&path);
    assert_eq!((done.walls, done.storey.as_str()), (0, "Upper"));
    assert_eq!(done.others, ["1 column"]);
    assert!(
        done.left_out.iter().any(|l| l.starts_with("2 walls")),
        "{:?}",
        done.left_out
    );
}

#[test]
fn what_the_writer_cannot_take_is_named_in_the_message() {
    let mut s = house();
    s.apply(&[
        edit(
            json!({ "do": "add_member", "id": id(12), "kind": "beam", "start": [0.0, 6.0, 0.0],
            "end": [4.0, 6.0, 1.0], "settings": {} }),
        ),
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Fire", FieldKind::Text),
        }),
        Edit::Field(FieldEdit::SetValues {
            id: id(1),
            values: [("Fire".to_string(), FieldValue::Text("60".into()))].into(),
        }),
    ])
    .unwrap();
    let (done, _) = write(&s, "cannot");
    assert!(done.message.contains("it leans"), "{}", done.message);
    assert!(
        done.message.contains("own fields of 1 object"),
        "{}",
        done.message
    );
}

#[test]
fn the_name_description_and_tag_of_walls_doors_and_windows_are_in_the_file() {
    let mut s = house();
    for (n, name) in [(1, "Front wall"), (3, "Front door"), (4, "Bay window")] {
        let kind = if n == 1 {
            "change_walls"
        } else {
            "change_doors"
        };
        s.apply(&[edit(json!({ "do": kind, "ids": [id(n)],
            "settings": { "name": name, "description": format!("{name} text"), "tag": format!("T{n}") } }))])
            .unwrap();
    }
    let (_, text) = write(&s, "tags");
    for word in [
        "Front wall",
        "Front door",
        "Bay window",
        "Front wall text",
        "'T1'",
        "'T3'",
        "'T4'",
    ] {
        assert!(text.contains(word), "{word} is in the file");
    }
}

#[test]
fn an_object_keeps_its_identity_when_another_wall_comes_before_it() {
    let ids = |text: &str| -> Vec<String> {
        text.lines()
            .filter(|l| l.contains("=IFCWALL("))
            .map(|l| l.split('\'').nth(1).unwrap_or("").to_string())
            .collect()
    };
    let mut s = house();
    let (_, before) = write(&s, "ids1");
    s.apply(&[add_wall(9, [0.0, 10.0], [4.0, 10.0])]).unwrap();
    let (_, after) = write(&s, "ids2");
    let (first, second) = (ids(&before), ids(&after));
    assert!(!first.is_empty());
    assert!(
        first.iter().all(|g| second.contains(g)),
        "{first:?} not all in {second:?}"
    );
}

#[test]
fn the_message_says_when_objects_that_cut_each_other_are_written_uncut() {
    let mut s = house();
    let (done, _) = write(&s, "whole");
    assert!(!done.message.contains("uncut"), "{}", done.message);
    s.apply(&[edit(
        json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [2.0, 0.0, 0.0],
            "settings": { "height": 3.0 } }),
    )])
    .unwrap();
    let (done, _) = write(&s, "cut");
    assert_eq!(done.uncut, 1);
    assert!(
        done.message
            .ends_with("1 object that another cuts in the model is written uncut."),
        "{}",
        done.message
    );
}

#[test]
fn an_opening_in_a_slab_leaves_its_hole_in_the_slab_and_is_named() {
    let mut s = session();
    s.apply(&[edit(
        json!({ "do": "add_slab", "id": id(1), "settings": {},
            "outline": { "kind": "rectangle", "from": [0, 0], "to": [10, 10], "along": [1, 0] } }),
    )])
    .unwrap();
    let mut style = json!(s.model().opening_styles[0]);
    style["goes_into"]["slabs"] = json!(true);
    let mut settings = json!(curvalite_core::model::DoorKind::Opening.starting_settings());
    settings["style"] = json!("Standard");
    s.apply(&[
        edit(json!({ "do": "change_opening_style", "name": "Standard", "style": style })),
        edit(
            json!({ "do": "add_door_from_curve", "id": id(2), "kind": "opening",
            "corners": [[4.0, 4.0, 0.0], [6.0, 4.0, 0.0], [6.0, 5.0, 0.0], [4.0, 5.0, 0.0]],
            "settings": settings }),
        ),
    ])
    .unwrap();
    let (done, text) = write(&s, "slab-opening");
    assert!(
        text.contains("IFCARBITRARYPROFILEDEFWITHVOIDS"),
        "the hole is in the slab"
    );
    assert!(
        done.left_out
            .iter()
            .any(|l| l.starts_with("1 opening: in a slab or roof")),
        "{:?}",
        done.left_out
    );
}
