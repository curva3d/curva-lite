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
