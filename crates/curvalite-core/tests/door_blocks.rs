//! Doors and openings drawn from blocks of the file, as docs/behaviour/29 says: the hole stays, the parts are the fallback.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn wall() -> Session {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [8.0, 0.0])]).unwrap();
    s
}

fn style_with_blocks(s: &Session, kind: &str, blocks: Json) -> Edit {
    let mut style = json!(if kind == "door" {
        s.model().door_styles[0].clone()
    } else {
        unreachable!()
    });
    style["name"] = json!("Blocked");
    style["blocks"] = blocks;
    edit(json!({ "do": "add_door_style", "style": style }))
}

fn place(n: u128, kind: DoorKind, name: &str) -> Edit {
    let mut settings = json!(kind.starting_settings());
    settings["style"] = json!(name);
    edit(json!({ "do": "add_door", "id": id(n), "kind": match kind {
        DoorKind::Door => "door", DoorKind::Opening => "opening", DoorKind::Window => "window" },
        "at": [2.0, 0.0, 0.0], "settings": settings }))
}

#[test]
fn a_door_style_with_blocks_gives_them_to_its_doors_and_keeps_its_hole() {
    let mut s = wall();
    let blocks = json!({ "model": "Door 3D", "plan": "Door plan" });
    let add = style_with_blocks(&s, "door", blocks);
    s.apply(&[add, place(2, DoorKind::Door, "Blocked")])
        .unwrap();
    let door = everything(&s).doors.remove(0);
    assert_eq!(door.blocks.model.as_deref(), Some("Door 3D"));
    assert_eq!(door.blocks.plan.as_deref(), Some("Door plan"));
    assert!(door.in_wall);
    // The wall keeps the hole of the door.
    assert_eq!(openings(&s, 1), 1);
    // The parts are still made, for the plain door when the block is gone.
    assert!(!door.parts.is_empty());
}

#[test]
fn a_door_with_only_a_plan_block_keeps_its_parts_for_the_model() {
    let mut s = wall();
    let add = style_with_blocks(&s, "door", json!({ "plan": "Door plan" }));
    s.apply(&[add, place(2, DoorKind::Door, "Blocked")])
        .unwrap();
    let door = everything(&s).doors.remove(0);
    assert_eq!(door.blocks.model, None);
    assert_eq!(door.blocks.plan.as_deref(), Some("Door plan"));
}

#[test]
fn an_opening_style_with_a_block_gives_it_to_its_openings() {
    let mut s = wall();
    let mut style = json!(s.model().opening_styles[0]);
    style["name"] = json!("Arch");
    style["blocks"] = json!({ "model": "Arch 3D" });
    s.apply(&[
        edit(json!({ "do": "add_opening_style", "style": style })),
        place(2, DoorKind::Opening, "Arch"),
    ])
    .unwrap();
    let opening = everything(&s).doors.remove(0);
    assert_eq!(opening.blocks.model.as_deref(), Some("Arch 3D"));
    assert_eq!(openings(&s, 1), 1);
}

#[test]
fn changing_the_blocks_of_a_style_changes_its_doors() {
    let mut s = wall();
    let name = s.model().door_styles[0].name.clone();
    s.apply(&[place(2, DoorKind::Door, &name)]).unwrap();
    let mut style = json!(s.model().door_styles[0]);
    style["blocks"] = json!({ "model": "Door 3D" });
    let changes = s
        .apply(&[edit(
            json!({ "do": "change_door_style", "name": name, "style": style }),
        )])
        .unwrap();
    assert_eq!(changes.doors[0].blocks.model.as_deref(), Some("Door 3D"));
}
