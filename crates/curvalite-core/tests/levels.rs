//! Buildings and levels: every rule of docs/behaviour/05-levels.md that the core decides.

mod common;

use common::id;
use curvalite_core::levels::{Building, Level};
use curvalite_core::{LevelEdit, LevelList};
use serde_json::{Value, json};

const TOWER: u128 = 1;
const GROUND: u128 = 2;

fn edit(value: Value) -> LevelEdit {
    serde_json::from_value(value).unwrap()
}

fn change_level(n: u128, what: &str, to: f64) -> LevelEdit {
    edit(json!({"do": "change_level", "id": id(n), what: to}))
}

/// A building with levels 10, 11, … above the first one.
fn floors(count: u128) -> LevelList {
    (0..count).fold(LevelList::starting(), |list, i| {
        let add = LevelEdit::AddLevel {
            id: id(10 + i),
            building: id(TOWER),
        };
        list.apply(&add).unwrap()
    })
}

fn building(list: &LevelList, n: u128) -> &Building {
    list.buildings.iter().find(|b| b.id == id(n)).unwrap()
}

fn level(list: &LevelList, n: u128) -> &Level {
    let mut all = list.buildings.iter().flat_map(|b| &b.levels);
    all.find(|l| l.id == id(n)).unwrap()
}

fn elevations(list: &LevelList) -> Vec<f64> {
    let levels = &building(list, TOWER).levels;
    levels.iter().map(|l| l.elevation).collect()
}

fn heights(list: &LevelList) -> Vec<Option<f64>> {
    list.places().iter().map(|p| p.height).collect()
}

fn refused(list: &LevelList, edit: &LevelEdit) -> String {
    list.apply(edit).unwrap_err().0
}

#[test]
fn a_file_starts_with_one_building_and_one_level() {
    let list = LevelList::read(&Value::Null).unwrap();
    assert_eq!(list.buildings.len(), 1);
    assert_eq!(list.buildings[0].name, "Building");
    assert_eq!(list.buildings[0].elevation, 0.0);
    let [floor] = &list.buildings[0].levels[..] else {
        panic!("one level")
    };
    assert_eq!((floor.name.as_str(), floor.elevation), ("Floor 1", 0.0));
    assert_eq!(floor.cut_plane_height, 1.4);
    assert_eq!(heights(&list), [None], "the top level has no height");
    assert_eq!(
        list,
        LevelList::read(&Value::Null).unwrap(),
        "also the next time"
    );
}

#[test]
fn a_new_level_is_three_metres_above_the_highest() {
    let list = floors(2);
    assert_eq!(elevations(&list), [0.0, 3.0, 6.0]);
    assert_eq!(heights(&list), [Some(3.0), Some(3.0), None]);
    assert_eq!(level(&list, 11).name, "Floor 3");
    let raised = list.apply(&change_level(11, "elevation", 7.5)).unwrap();
    let add = LevelEdit::AddLevel {
        id: id(20),
        building: id(TOWER),
    };
    assert_eq!(level(&raised.apply(&add).unwrap(), 20).elevation, 10.5);
}

#[test]
fn a_new_building_has_one_level_and_a_free_name() {
    let add = |n: u128| LevelEdit::AddBuilding {
        id: id(n),
        level: id(n + 1),
    };
    let list = LevelList::starting().apply(&add(30)).unwrap();
    let list = list.apply(&add(40)).unwrap();
    let names: Vec<_> = list.buildings.iter().map(|b| b.name.as_str()).collect();
    assert_eq!(names, ["Building", "Building 2", "Building 3"]);
    assert_eq!(building(&list, 40).levels.len(), 1);
    assert!(list.apply(&add(30)).is_err(), "the same id again");
}

#[test]
fn a_height_moves_the_levels_above() {
    let list = floors(3).apply(&change_level(10, "height", 4.2)).unwrap();
    assert_eq!(elevations(&list), [0.0, 3.0, 7.2, 10.2]);
    let list = list.apply(&change_level(GROUND, "height", 2.5)).unwrap();
    assert_eq!(elevations(&list), [0.0, 2.5, 6.7, 9.7]);
    assert!(refused(&list, &change_level(10, "height", 0.0)).contains("more than zero"));
    assert!(refused(&list, &change_level(10, "height", -1.0)).contains("more than zero"));
    assert!(refused(&list, &change_level(12, "height", 3.0)).contains("top level"));
}

#[test]
fn a_building_takes_its_levels_along() {
    let up = edit(json!({"do": "change_building", "id": id(TOWER), "elevation": 10}));
    let list = floors(1).apply(&up).unwrap();
    assert_eq!(elevations(&list), [0.0, 3.0], "measured from the building");
    let places = list.places();
    assert_eq!(places.iter().map(|p| p.z).collect::<Vec<_>>(), [10.0, 13.0]);
    assert_eq!(places[1].cut_z, 14.4);
}

#[test]
fn levels_are_by_elevation_and_buildings_by_name() {
    let list = floors(2)
        .apply(&change_level(11, "elevation", -3.0))
        .unwrap();
    assert_eq!(elevations(&list), [-3.0, 0.0, 3.0]);
    let add = LevelEdit::AddBuilding {
        id: id(30),
        level: id(31),
    };
    let rename = edit(json!({"do": "change_building", "id": id(30), "name": " annex "}));
    let list = list.apply(&add).unwrap().apply(&rename).unwrap();
    let names: Vec<_> = list.buildings.iter().map(|b| b.name.as_str()).collect();
    assert_eq!(names, ["annex", "Building"]);
}

#[test]
fn two_levels_can_share_an_elevation_but_not_nearly() {
    // As tried in VisualARQ 3.2, and a copy of a level needs it (description 05 and 36).
    let list = floors(1);
    let same = list
        .apply(&change_level(10, "elevation", 0.0))
        .expect("the same elevation");
    assert_eq!(elevations(&same), [0.0, 0.0]);
    let message = refused(&list, &change_level(10, "elevation", 0.0001));
    assert!(message.contains("closer together"), "{message}");
    let add = LevelEdit::AddBuilding {
        id: id(30),
        level: id(31),
    };
    list.apply(&add).expect("levels of two buildings can be");
}

#[test]
fn the_last_building_and_the_last_level_can_go() {
    let delete = |n: u128| LevelEdit::DeleteLevel { id: id(n) };
    let building = |n: u128| LevelEdit::DeleteBuilding { id: id(n) };
    let list = floors(1).apply(&delete(GROUND)).unwrap();
    assert_eq!(elevations(&list), [3.0], "the others stay where they are");
    // The last level goes too, without asking. The building stays, and a new level is Level 00 at its elevation.
    let empty = list.apply(&delete(10)).unwrap();
    assert!(empty.buildings[0].levels.is_empty());
    let add = LevelEdit::AddLevel {
        id: id(70),
        building: id(TOWER),
    };
    let again = empty.apply(&add).unwrap();
    let level = &again.buildings[0].levels[0];
    assert_eq!((level.name.as_str(), level.elevation), ("Level 00", 0.0));
    assert_eq!(level.cut_plane_height, 1.4);
    assert!(again.places().iter().any(|p| p.id == id(70)));
    // The last building goes too; adding one again works.
    let none = list.apply(&building(TOWER)).unwrap();
    assert!(none.buildings.is_empty());
    let add = LevelEdit::AddBuilding {
        id: id(30),
        level: id(31),
    };
    let two = none.apply(&add).unwrap();
    assert_eq!(two.buildings.len(), 1);
}

#[test]
fn what_cannot_be_is_refused() {
    let list = floors(1);
    for (what, to) in [
        ("cut_plane_height", 0.0),
        ("cut_plane_height", -1.0),
        ("elevation", 1e6),
        ("elevation", 1e300),
        ("height", 1e300),
    ] {
        assert!(
            list.apply(&change_level(GROUND, what, to)).is_err(),
            "{what} {to}"
        );
    }
    let name = edit(json!({"do": "change_level", "id": id(GROUND), "name": "  "}));
    assert!(refused(&list, &name).contains("needs a name"));
    let name = edit(json!({"do": "change_building", "id": id(TOWER), "name": ""}));
    assert!(refused(&list, &name).contains("needs a name"));
    assert!(list.apply(&change_level(99, "elevation", 1.0)).is_err());
    assert!(
        list.apply(&LevelEdit::DeleteBuilding { id: id(99) })
            .is_err()
    );
}

#[test]
fn a_saved_list_is_read_back() {
    let list = floors(2)
        .apply(&change_level(10, "cut_plane_height", 1.0))
        .unwrap();
    let saved = serde_json::to_value(&list).unwrap();
    assert_eq!(LevelList::read(&saved).unwrap(), list);
}

#[test]
fn damaged_lists_are_replaced_and_newer_ones_are_left_alone() {
    let good = serde_json::to_value(floors(1)).unwrap();
    let damaged = |pointer: &str, value: Value| {
        let mut list = good.clone();
        *list.pointer_mut(pointer).unwrap() = value;
        LevelList::read(&list).unwrap() == LevelList::starting()
    };
    assert!(
        !damaged("/buildings", json!([])),
        "no building is no damage"
    );
    // A building without levels is no damage: the last level can be deleted.
    assert!(!damaged("/buildings/0/levels", json!([])));
    assert!(damaged("/buildings/0/levels/1/elevation", json!("high")));
    assert!(damaged("/buildings/0/levels/1/id", json!(id(GROUND))));
    assert!(LevelList::read(&json!("nothing")).unwrap() == LevelList::starting());
    let newer = json!({"version": 4, "towers": []});
    assert!(
        LevelList::read(&newer)
            .unwrap_err()
            .0
            .contains("newer version")
    );
}

/// The same list in a file whose unit was changed without scaling the model.
fn in_another_unit(list: &LevelList, from: f64, to: f64) -> LevelList {
    list.clone().in_unit(from, from).in_unit(0.0, to)
}

#[test]
fn in_another_unit_the_numbers_stay() {
    let list = floors(2)
        .apply(&change_level(GROUND, "height", 2.8))
        .unwrap();
    let larger = in_another_unit(&list, 1000.0, 1.0);
    assert_eq!(elevations(&larger), [0.0, 2800.0, 5800.0]);
    assert_eq!(level(&larger, GROUND).cut_plane_height, 1400.0);
    assert_eq!(larger.places()[1].cut_z, 4200.0);
    assert_eq!(larger.note(), None);
    assert_eq!(
        in_another_unit(&larger, 1.0, 1000.0).buildings,
        list.buildings
    );
    let feet = 1.0 / 0.3048;
    let back = in_another_unit(&in_another_unit(&list, 1.0, feet), feet, 1.0);
    assert_eq!(back.buildings, list.buildings, "no rounding is left");
}

#[test]
fn a_list_without_a_unit_has_the_one_it_was_found_in() {
    let saved = serde_json::to_value(floors(1)).unwrap();
    assert!(saved.get("unit").is_none());
    let list = LevelList::read(&saved).unwrap().in_unit(1000.0, 1.0);
    assert_eq!(elevations(&list), [0.0, 3000.0]);
    assert_eq!(list.unit, Some(1.0));
    let first = LevelList::starting().in_unit(1000.0, 1000.0);
    assert_eq!(first.buildings, LevelList::starting().buildings);
}

#[test]
fn no_unit_loses_a_level_and_the_list_can_still_be_changed() {
    // From a nanometre to a light year, with a list that is usual in metres.
    let units = [
        1e9,
        1e6,
        1000.0,
        1.0,
        1e-3,
        1.0 / 1.495978707e11,
        1.0 / 9.4607304725808e15,
    ];
    for from in units {
        for to in units {
            let list = in_another_unit(&floors(3), from, to);
            let case = format!("from {from} to {to}");
            let saved = serde_json::to_value(&list).unwrap();
            assert_eq!(LevelList::read(&saved).unwrap(), list, "{case}");
            assert_eq!(list.places().len(), 4, "{case}");
            let by = from / to;
            let is_usual = 3.0 * by >= 1e-3 && 9.0 * by <= 1e5;
            assert_eq!(list.note().is_none(), is_usual, "{case}");
            // The same edits as in an ordinary list, typed in the numbers the user sees.
            let list = list
                .apply(&change_level(10, "height", 2.5 * by))
                .expect(&case);
            let list = list
                .apply(&change_level(11, "elevation", 5.0 * by))
                .expect(&case);
            let list = list
                .apply(&change_level(12, "cut_plane_height", 1.2 * by))
                .expect(&case);
            let seen: Vec<_> = elevations(&list)
                .iter()
                .map(|e| (e / by * 1e6).round() / 1e6)
                .collect();
            assert_eq!(seen, [0.0, 3.0, 5.0, 8.5], "{case}");
            assert!(
                list.apply(&change_level(11, "elevation", 3.0 * by)).is_ok(),
                "{case}"
            );
            let gone = LevelEdit::DeleteLevel { id: id(12) };
            assert_eq!(elevations(&list.apply(&gone).unwrap()).len(), 3, "{case}");
        }
    }
}
