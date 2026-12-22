//! What Curva Lite does where the parity lists said "unsure": two levels at one height, things whose top is at the next level,
//! spaces, and a section line that is not at zero. None of this was compared with anything; these tests say what ours does.

mod common;

use common::curtain::edit;
use common::space::{add, room};
use common::*;
use curvalite_core::{Edit, LevelEdit, LevelList, SectionSettings, Session};
use serde_json::{Value, json};

const BUILDING: u128 = 1;
const FLOOR_1: u128 = 2;
const FLOOR_2: u128 = 102;

fn change(list: &LevelList, value: Value) -> LevelList {
    let edit: LevelEdit = serde_json::from_value(value).unwrap();
    list.apply(&edit).unwrap()
}

fn set(list: &LevelList, n: u128, what: &str, to: impl Into<Value>) -> LevelList {
    change(
        list,
        json!({"do": "change_level", "id": id(n), what: to.into()}),
    )
}

/// Floors at 0 and 3 m, the lower one 3 m high. Their link switches are on.
fn levels() -> LevelList {
    let added = change(
        &LevelList::starting(),
        json!({"do": "add_level", "id": id(FLOOR_2), "building": id(BUILDING)}),
    );
    set(
        &set(&added, FLOOR_1, "linked", true),
        FLOOR_2,
        "linked",
        true,
    )
}

fn follow(s: &mut Session, before: &LevelList, after: &LevelList) {
    s.apply(&[Edit::FollowLevels {
        before: before.clone(),
        after: after.clone(),
    }])
    .unwrap();
}

#[test]
fn of_two_levels_at_one_height_what_stands_there_goes_with_whichever_is_moved() {
    let list = set(&levels(), FLOOR_2, "elevation", 0.0);
    for moved in [FLOOR_1, FLOOR_2] {
        let mut s = session();
        s.apply(&[add_wall(11, [0.0, 0.0], [4.0, 0.0])]).unwrap();
        follow(&mut s, &list, &set(&list, moved, "elevation", 1.0));
        let at = wall(&s, 11).settings.elevation;
        assert!(
            (at - 1.0).abs() < 1e-9,
            "moving level {moved} left the wall at {at}"
        );
    }
}

#[test]
fn a_column_a_stair_and_a_curtain_wall_as_high_as_their_level_stretch_with_it() {
    let list = levels();
    let mut s = session();
    s.apply(&[
        edit(json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [0.0, 0.0, 0.0],
            "settings": { "height": 3.0 } })),
        edit(json!({ "do": "add_stair", "id": id(12), "start": [5.0, 0.0, 0.0], "settings": { "height": 3.0 } })),
        edit(json!({ "do": "add_curtain_wall", "id": id(13), "start": [0.0, 5.0], "end": [4.0, 5.0],
            "settings": { "height": 3.0 } })),
    ])
    .unwrap();
    follow(&mut s, &list, &set(&list, FLOOR_1, "height", 3.5));
    let m = s.model();
    assert!((m.members[&id(11)].height() - 3.5).abs() < 1e-9, "column");
    assert!(
        (m.stairs[&id(12)].settings.height - 3.5).abs() < 1e-9,
        "stair"
    );
    assert!(
        (m.curtain_walls[&id(13)].height() - 3.5).abs() < 1e-9,
        "curtain wall"
    );
}

#[test]
fn a_space_moves_with_its_level_and_one_as_high_as_it_stretches() {
    let list = levels();
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [4.0, 0.0], [4.0, 4.0]),
        add_wall(3, [4.0, 4.0], [0.0, 4.0]),
        add_wall(4, [0.0, 4.0], [0.0, 0.0]),
        add(20, &room([2.0, 2.0]), &json!({ "height": 3.0 })),
    ])
    .unwrap();
    let height = set(&list, FLOOR_1, "height", 3.5);
    follow(&mut s, &list, &height);
    assert!((s.model().spaces[&id(20)].settings.height - 3.5).abs() < 1e-9);
    follow(&mut s, &height, &set(&height, FLOOR_1, "elevation", 1.0));
    assert!((s.model().spaces[&id(20)].settings.elevation - 1.0).abs() < 1e-9);
}

#[test]
fn a_section_line_above_zero_is_drawn_at_its_height() {
    let mut s = session();
    s.apply(&[Edit::AddSection {
        id: id(1),
        start: [0.0, 0.0],
        end: [4.0, 0.0],
        towards: Some([1.0, 3.0]),
        settings: SectionSettings {
            elevation: 3.0,
            ..SectionSettings::default()
        },
        jogs: Vec::new(),
        style: None,
    }])
    .unwrap();
    let drawn = s.shapes(&[id(1)]).unwrap().sections.remove(0);
    // The lines are given in the frame of the line, which stands at its height.
    assert!((drawn.frame.origin[2] - 3.0).abs() < 1e-9);
    assert!(!drawn.lines.is_empty());
    assert!(drawn.lines.iter().flatten().all(|p| p[2].abs() < 1e-9));
}
