//! The first part of the export to IFC: walls, and the doors and windows in them, of one level.

mod common;

use common::*;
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
        "settings": { "elevation": 0.9, "style": "One leaf", "width": null, "height": null } }),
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

/// Every kind that the writer cannot take yet is counted in the message, and the walls are still written.
#[test]
fn each_kind_that_is_not_written_is_named_in_the_message() {
    let square = json!([[0.0, 10.0], [2.0, 10.0], [2.0, 13.0], [0.0, 13.0]]);
    let kinds: [(&str, Edit); 6] = [
        (
            "slab",
            edit(json!({ "do": "add_slab", "id": id(10), "settings": {},
                "outline": { "kind": "area", "area": { "boundary": square, "holes": [] } } })),
        ),
        (
            "column",
            edit(
                json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [0.0, 0.0, 0.0],
                "settings": { "height": 3.0 } }),
            ),
        ),
        (
            "beam",
            edit(
                json!({ "do": "add_member", "id": id(12), "kind": "beam", "start": [0.0, 0.0, 0.0],
                "end": [4.0, 0.0, 0.0], "settings": {} }),
            ),
        ),
        (
            "stair",
            edit(
                json!({ "do": "add_stair", "id": id(13), "start": [0.0, 0.0, 0.0],
                "towards": [5.0, 0.0], "settings": { "height": 2.8 } }),
            ),
        ),
        (
            "railing",
            edit(json!({ "do": "add_railing", "id": id(14), "settings": {},
                "points": [[0.0, 0.0, 0.0], [4.0, 0.0, 0.0]] })),
        ),
        (
            "curtain wall",
            common::curtain::curtain(15, [0.0, 0.0], [5.0, 0.0], &json!({ "height": 3.0 })),
        ),
    ];
    for (name, add) in kinds {
        let mut s = house();
        s.apply(&[add]).unwrap();
        let (done, text) = write(&s, name);
        assert_eq!(count(&text, "IFCWALL"), 2, "{name}: the walls are written");
        assert!(
            done.left_out
                .iter()
                .any(|l| l.starts_with(&format!("1 {name}"))),
            "{name}: {:?}",
            done.left_out
        );
        assert!(done.message.contains("Left out"), "{name}");
    }
}
