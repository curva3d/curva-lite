//! Solids that belong to objects: added, subtracted, cutting from outside, and the whole shape of a wall.

mod common;

use common::{add_door, add_wall, id, session, shape};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn attach(object: u128, solid: Json) -> Edit {
    edit(json!({ "do": "attach_solids", "items": [{ "object": id(object), "solid": solid }] }))
}

fn one(n: u128, way: &str) -> Json {
    json!({ "id": id(n), "way": way, "solid": "blob", "volume": 0.5 })
}

fn cutter(n: u128, by: u128) -> Json {
    json!({ "id": id(n), "way": "interfere", "solid": "world", "volume": 0.25, "cutter": id(by) })
}

fn base(n: u128) -> Json {
    json!({ "id": id(n), "way": "base", "solid": "shape", "volume": 2.0, "size": [4.0, 2.0] })
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn wall_with(solid: Json) -> Session {
    made(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), attach(1, solid)])
}

#[test]
fn a_solid_that_is_added_changes_the_shape_of_the_wall() {
    let mut s = made(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]);
    let changes = s.apply(&[attach(1, one(10, "add"))]).unwrap();
    let wall = &changes.walls[0];
    assert!(wall.shape_changed);
    assert_eq!(wall.record.solids.items.len(), 1);
    assert_eq!(s.model().walls[&id(1)].solids.items[0].id, id(10));
}

#[test]
fn a_solid_taken_out_again_changes_the_shape_back() {
    let mut s = wall_with(one(10, "subtract"));
    let changes = s
        .apply(&[edit(json!({ "do": "extract_solids", "objects": [id(1)] }))])
        .unwrap();
    assert!(changes.walls[0].shape_changed);
    assert!(s.model().walls[&id(1)].solids.is_empty());
}

#[test]
fn every_kind_of_object_takes_solids_and_a_door_does_too() {
    let mut s = made(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [2.0, 0.0])]);
    s.apply(&[attach(2, one(10, "add"))]).unwrap();
    assert_eq!(s.model().doors[&id(2)].solids.items.len(), 1);
}

#[test]
fn what_is_not_in_the_model_is_refused() {
    let mut s = session();
    assert!(s.apply(&[attach(9, one(10, "add"))]).is_err());
}

#[test]
fn the_cut_follows_the_cutter_and_stays_when_it_is_gone() {
    let mut s = wall_with(cutter(10, 77));
    let refresh =
        edit(json!({ "do": "refresh_cutter", "cutter": id(77), "solid": "moved", "volume": 0.3 }));
    let changes = s.apply(&[refresh]).unwrap();
    assert!(changes.walls[0].shape_changed);
    assert_eq!(s.model().walls[&id(1)].solids.items[0].solid, "moved");
    // Nothing tells the core that the cutter is deleted: the hole is simply still there.
    let gone = s.apply(&[edit(json!({ "do": "delete", "ids": [id(77)] }))]);
    assert!(gone.is_ok());
    assert_eq!(s.model().walls[&id(1)].solids.items.len(), 1);
}

#[test]
fn interferences_are_removed_by_their_cutter() {
    let mut s = wall_with(cutter(10, 77));
    let remove = |cutters: Json| {
        edit(json!({ "do": "remove_interferences", "objects": [id(1)], "cutters": cutters }))
    };
    assert!(s.apply(&[remove(json!([id(78)]))]).is_err());
    s.apply(&[remove(json!([id(77)]))]).unwrap();
    assert!(s.model().walls[&id(1)].solids.is_empty());
}

#[test]
fn a_wall_with_its_own_solid_is_stretched_with_its_line_and_has_no_layer_lines() {
    let mut s = wall_with(base(10));
    assert_eq!(shape(&s, 1).stretch, Some([1.0, 2.7 / 2.0]));
    s.apply(&[edit(
        json!({ "do": "stretch_wall", "id": id(1), "end": "end", "to": [6.0, 0.0] }),
    )])
    .unwrap();
    let stretch = shape(&s, 1).stretch.unwrap();
    assert!((stretch[0] - 1.5).abs() < 1e-9);
    assert!(shape(&s, 1).layer_lines.is_empty());
}

#[test]
fn a_door_still_cuts_a_wall_with_its_own_solid() {
    let s = made(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        attach(1, base(10)),
        add_door(2, [2.0, 0.0]),
    ]);
    assert_eq!(common::openings(&s, 1), 1);
}

#[test]
fn records_with_solids_share_the_version_of_everything_new_and_come_back_the_same() {
    let s = wall_with(one(10, "add"));
    let record = serde_json::to_value(&s.model().walls[&id(1)]).unwrap();
    assert_eq!(record["version"], 7);
    let again: curvalite_core::Wall = serde_json::from_value(record).unwrap();
    assert_eq!(again, s.model().walls[&id(1)]);
}

#[test]
fn records_without_solids_look_as_they_did() {
    let s = made(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]);
    let record = serde_json::to_value(&s.model().walls[&id(1)]).unwrap();
    assert!(record.get("solids").is_none());
    assert!(record["version"].as_u64().unwrap() < 7);
}

#[test]
fn the_volume_is_the_one_measured_with_the_solids() {
    let mut s = made(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        attach(1, one(10, "add")),
    ]);
    s.apply(&[edit(
        json!({ "do": "measure_solids", "items": [{ "object": id(1), "volume": 3.5 }] }),
    )])
    .unwrap();
    assert_eq!(s.model().walls[&id(1)].solids.measured, Some(3.5));
}

#[test]
fn two_objects_do_not_cut_each_other() {
    let mut s = made(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [0.0, 3.0], [4.0, 3.0]),
    ]);
    s.apply(&[attach(1, cutter(10, 2))]).unwrap();
    assert!(s.apply(&[attach(2, cutter(11, 1))]).is_err());
}

#[test]
fn undo_puts_the_record_back() {
    let s = wall_with(one(10, "add"));
    let record = s.model().walls[&id(1)].clone();
    let mut other = session();
    let saved = serde_json::json!({ "do": "restore", "walls": [record.clone()] });
    other.apply(&[edit(saved)]).unwrap();
    assert_eq!(other.model().walls[&id(1)].solids, record.solids);
}

#[test]
fn a_solid_that_moved_or_turned_over_is_replaced_and_the_wall_is_made_again() {
    let mut s = wall_with(one(10, "add"));
    let replace = |blob: &str, object: u128, solid: u128| {
        edit(json!({ "do": "replace_solids", "items": [
            { "object": id(object), "solid": id(solid), "blob": blob, "volume": 0.5 }] }))
    };
    let changes = s.apply(&[replace("moved", 1, 10)]).unwrap();
    assert!(changes.walls[0].shape_changed);
    assert_eq!(s.model().walls[&id(1)].solids.items[0].solid, "moved");
    // What is not there cannot be replaced.
    assert!(s.apply(&[replace("x", 1, 99)]).is_err());
    assert!(s.apply(&[replace("x", 2, 10)]).is_err());
}

#[test]
fn a_solid_that_cuts_from_outside_is_not_replaced_by_hand() {
    let mut s = wall_with(cutter(10, 77));
    let replace = edit(json!({ "do": "replace_solids", "items": [
        { "object": id(1), "solid": id(10), "blob": "x", "volume": 0.5 }] }));
    assert!(s.apply(&[replace]).is_err());
}

#[test]
fn every_kind_of_record_with_solids_is_at_the_newest_version_of_its_kind() {
    let s = wall_with(one(10, "add"));
    assert_eq!(s.model().walls[&id(1)].version, 7);
}
