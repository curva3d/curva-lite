//! Doors and windows made from a Grasshopper file (docs/behaviour/46): what the core keeps, runs with and refuses.

mod common;

use common::*;
use curvalite_core::styles::StyleList;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A definition with a plain width, and the two values of the host that go by name.
fn definition(hole: Json) -> Json {
    json!({
        "file_name": "door.gh", "file": "AAAA",
        "pieces": [{"name": "Frame", "plan": true}, {"name": "Leaf"}],
        "inputs": [
            {"name": "Width", "kind": "slider", "editable": "object", "default": 1.0, "min": 0.5, "max": 2.0},
            {"name": "%<this.host.thickness>%", "kind": "number", "default": 0.077},
            {"name": "%<this.host.height>%", "kind": "number", "default": 2.222},
            {"name": "%<this.openingSide>%", "kind": "integer", "default": 7.0}
        ],
        "outputs": [],
        "hole": hole
    })
}

fn door_session(hole: Json) -> Session {
    let mut s = session();
    let mut style = json!(s.model().door_styles[0]);
    style["name"] = json!("Made");
    style["grasshopper"] = definition(hole);
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        edit(json!({ "do": "add_door_style", "style": style })),
        add_door(2, [2.0, 0.0]),
        add_door(3, [8.0, 3.0]),
        edit(
            json!({ "do": "change_doors", "ids": [id(2), id(3)], "settings": { "style": "Made" } }),
        ),
    ])
    .unwrap();
    s
}

fn run(s: &Session, n: u128) -> Json {
    let door = s.shapes(&[id(n)]).unwrap().doors.remove(0);
    serde_json::to_value(door.grasshopper.expect("a run")).unwrap()
}

#[test]
fn a_door_of_a_grasshopper_style_runs_with_the_values_of_its_wall_by_name() {
    let s = door_session(json!("auto"));
    let wall = &s.model().walls[&id(1)];
    let (thickness, height) = (wall.thickness().unwrap(), wall.height().unwrap());
    let hosted = run(&s, 2);
    assert_eq!(hosted["values"]["Width"], json!(1.0));
    assert_eq!(
        hosted["lengths"],
        json!(["%<this.host.thickness>%", "%<this.host.height>%"])
    );
    assert_eq!(
        hosted["values"]["%<this.host.thickness>%"],
        json!(thickness)
    );
    assert_eq!(hosted["values"]["%<this.host.height>%"], json!(height));
    // Standing free, the value of the file counts.
    let free = run(&s, 3);
    assert_eq!(free["values"]["%<this.host.thickness>%"], json!(0.077));
    assert_eq!(free["values"]["%<this.host.height>%"], json!(2.222));
    assert_ne!(hosted["key"], free["key"]);
    // The side goes by name too, with or without a wall.
    assert_eq!(hosted["values"]["%<this.openingSide>%"], json!(0.0));
    assert_eq!(free["values"]["%<this.openingSide>%"], json!(0.0));
}

#[test]
fn another_opening_side_is_another_run() {
    let mut s = door_session(json!("auto"));
    let changes = s
        .apply(&[edit(
            json!({ "do": "change_doors", "ids": [id(2)], "settings": { "opens_to": "right" } }),
        )])
        .unwrap();
    assert!(changes.doors[0].shape_changed);
    assert_eq!(run(&s, 2)["values"]["%<this.openingSide>%"], json!(1.0));
}

#[test]
fn another_thickness_of_the_wall_is_another_run() {
    let mut s = door_session(json!("auto"));
    let before = run(&s, 2)["key"].clone();
    let mut thicker = json!(s.model().styles[0]);
    thicker["name"] = json!("Thick");
    thicker["layers"][0]["thickness"] = json!(0.45);
    s.apply(&[
        edit(json!({ "do": "add_style", "style": thicker })),
        edit(json!({ "do": "change_walls", "ids": [id(1)], "settings": { "style": "Thick" } })),
    ])
    .unwrap();
    assert_ne!(run(&s, 2)["key"], before);
}

#[test]
fn its_own_values_are_set_and_refused_as_for_columns() {
    let mut s = door_session(json!("auto"));
    let before = run(&s, 2)["key"].clone();
    s.apply(&[edit(
        json!({ "do": "set_door_values", "ids": [id(2)], "values": { "Width": 1.4 } }),
    )])
    .unwrap();
    assert_eq!(run(&s, 2)["values"]["Width"], json!(1.4));
    assert_ne!(run(&s, 2)["key"], before);
    // The host values are not for an object to change.
    let refused = s.apply(&[edit(
        json!({ "do": "set_door_values", "ids": [id(2)], "values": { "%<this.host.height>%": 2.5 } }),
    )]);
    assert!(refused.is_err());
    s.apply(&[edit(
        json!({ "do": "set_door_values", "ids": [id(2)], "values": { "Width": null } }),
    )])
    .unwrap();
    assert_eq!(run(&s, 2)["values"]["Width"], json!(1.0));
}

#[test]
fn curva_lite_0_1_3_refuses_such_styles_and_the_doors_that_hold_them() {
    let s = door_session(json!("auto"));
    let plain = session();
    let list = StyleList::new(&s.model().door_styles);
    assert!(list.version > StyleList::new(&plain.model().door_styles).version);
    assert_eq!(list.version, 4, "the published 0.1.3 reads up to 3");
    assert_eq!(
        s.model().doors[&id(2)].version,
        9,
        "the published 0.1.3 reads up to 8"
    );
    assert_eq!(plain.model().doors.len(), 0);
}

#[test]
fn a_style_with_an_output_for_the_hole_names_one_of_the_definition() {
    let s = door_session(json!({ "output": "Frame" }));
    assert_eq!(
        serde_json::to_value(&s.model().door_styles.last().unwrap().grasshopper).unwrap()["hole"],
        json!({ "output": "Frame" })
    );
    let mut bad = json!(s.model().door_styles[0]);
    bad["name"] = json!("Bad");
    bad["grasshopper"] = definition(json!({ "output": "Nothing" }));
    let mut other = door_session(json!("auto"));
    assert!(
        other
            .apply(&[edit(json!({ "do": "add_door_style", "style": bad }))])
            .is_err()
    );
}

#[test]
fn a_window_can_have_a_grasshopper_style_too() {
    let mut s = session();
    let mut style = json!(s.model().window_styles[0]);
    style["name"] = json!("Made");
    style["grasshopper"] = definition(json!("auto"));
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        edit(json!({ "do": "add_window_style", "style": style })),
        edit(
            json!({ "do": "add_door", "id": id(2), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "style": "Made" } }),
        ),
    ])
    .unwrap();
    let values = run(&s, 2)["values"].clone();
    assert_eq!(values["Width"], json!(1.0));
    assert_eq!(StyleList::new(&s.model().window_styles).version, 4);
}

#[test]
fn files_without_such_styles_are_written_as_before() {
    let s = session();
    let text = serde_json::to_string(&s.model().door_styles).unwrap();
    assert!(!text.contains("grasshopper") && !text.contains("hole"));
    let text = serde_json::to_string(&s.model().window_styles).unwrap();
    assert!(!text.contains("grasshopper"));
}

#[test]
fn the_box_of_the_shape_is_the_size_of_the_hole_and_of_the_cut() {
    let mut s = door_session(json!("auto"));
    let set = |size: [f64; 2]| edit(json!({ "do": "set_hole_box", "id": id(2), "size": size }));
    let size = |s: &Session| s.model().doors[&id(2)].size();
    let volume = |s: &Session| {
        s.shapes(&[id(1)]).unwrap().walls[0]
            .solid
            .as_ref()
            .unwrap()
            .volume()
    };
    let (before, full) = (size(&s), volume(&s));
    s.apply(&[set([before.0 + 0.5, before.1])]).unwrap();
    assert_eq!(size(&s), (before.0 + 0.5, before.1));
    let cut = full - volume(&s);
    let thickness = s.model().walls[&id(1)].thickness().unwrap();
    assert!((cut - 0.5 * before.1 * thickness).abs() < 1e-6, "{cut}");
    assert_eq!(
        s.shapes(&[id(2)]).unwrap().doors[0].hole_box,
        Some([before.0 + 0.5, before.1])
    );
    // Nothing for what is no size, and a new style starts without a box.
    s.apply(&[set([0.0, 2.0])]).unwrap();
    assert_eq!(size(&s), (before.0 + 0.5, before.1));
    s.apply(&[set([1.5, 2.0])]).unwrap();
    let other = s.model().door_styles[0].name.clone();
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "style": other } }),
    )])
    .unwrap();
    assert_eq!(s.model().doors[&id(2)].hole_box, None);
}

#[test]
fn a_curve_chosen_as_the_hole_cuts_its_own_shape_and_no_box() {
    let mut s = door_session(json!({ "output": "Frame" }));
    let door = |s: &Session| s.shapes(&[id(2)]).unwrap().doors.remove(0);
    s.apply(&[edit(
        json!({ "do": "set_hole_box", "id": id(2), "size": [1.2, 2.0] }),
    )])
    .unwrap();
    let boxed = door(&s);
    assert!((boxed.area - 2.4).abs() < 1e-6, "{}", boxed.area);
    // A pointed hole: a triangle of the same width and height has half the area.
    let changes = s
        .apply(&[edit(
            json!({ "do": "set_hole_box", "id": id(2), "size": [1.2, 2.0],
            "outline": [[-0.6, 0.0], [0.6, 0.0], [0.0, 2.0]] }),
        )])
        .unwrap();
    assert!(changes.doors[0].shape_changed);
    let pointed = door(&s);
    assert!((pointed.area - 1.2).abs() < 1e-6, "{}", pointed.area);
    assert!(
        (pointed.volume - boxed.volume / 2.0).abs() < 1e-6,
        "{} of {}",
        pointed.volume,
        boxed.volume
    );
    assert_eq!(pointed.hole_shape.map(|s| s.len()), Some(3));
    assert!(s.model().doors[&id(2)].version > 8, "0.1.3 reads up to 8");
    // A file that is read has the box and the shape as it was saved: the wall is cut without a run.
    let mut read = session();
    let walls = s.model().walls.values().cloned().collect();
    let doors = s.model().doors.values().cloned().collect();
    let styles = StyleList::new(&s.model().styles);
    read.load_with(walls, doors, Vec::new(), Some(styles))
        .unwrap();
    assert_eq!(
        json!(read.model().doors[&id(2)]),
        json!(s.model().doors[&id(2)])
    );
    // A solid, or a curve that cannot be a hole, leaves the box.
    s.apply(&[edit(
        json!({ "do": "set_hole_box", "id": id(2), "size": [1.2, 2.0],
        "outline": [[0.0, 0.0], [1.0, 1.0], [1.0, 0.0], [0.0, 1.0]] }),
    )])
    .unwrap();
    assert_eq!(door(&s).hole_shape, None);
    assert!((door(&s).area - 2.4).abs() < 1e-6);
}
