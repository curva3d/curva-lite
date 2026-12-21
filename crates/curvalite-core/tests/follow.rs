//! Objects that follow their level: every rule of docs/behaviour/06-objects-and-levels.md that the
//! core decides.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::{DoorSettings, Edit, LevelEdit, LevelList, Session, WallSettings};
use geo::Area;
use serde_json::{Value, json};

const BUILDING: u128 = 1;
const FLOOR_1: u128 = 2;
const FLOOR_2: u128 = 102;
const FLOOR_3: u128 = 103;

fn change(list: &LevelList, edit: Value) -> LevelList {
    let edit: LevelEdit = serde_json::from_value(edit).unwrap();
    list.apply(&edit).unwrap()
}

/// Floors at 0, 3 and 6 m. Their link switches are on.
fn levels() -> LevelList {
    let added = [FLOOR_2, FLOOR_3]
        .iter()
        .fold(LevelList::starting(), |list, n| {
            let add = json!({"do": "add_level", "id": id(*n), "building": id(BUILDING)});
            change(&list, add)
        });
    [FLOOR_1, FLOOR_2, FLOOR_3]
        .iter()
        .fold(added, |list, n| set(&list, *n, "linked", true))
}

fn set(list: &LevelList, n: u128, what: &str, to: impl Into<Value>) -> LevelList {
    let what_level = json!({"do": "change_level", "id": id(n), what: to.into()});
    change(list, what_level)
}

fn raise(list: &LevelList, building: u128, to: f64) -> LevelList {
    change(
        list,
        json!({"do": "change_building", "id": id(building), "elevation": to}),
    )
}

fn at(n: u128, y: f64, elevation: f64, height: Option<f64>) -> Edit {
    Edit::AddWall {
        refuse_double: false,
        id: id(n),
        start: [0.0, y],
        end: [4.0, y],
        settings: WallSettings {
            elevation,
            height,
            ..WallSettings::default()
        },
    }
}

fn free_door(n: u128, z: f64, settings: DoorSettings) -> Edit {
    Edit::AddDoor {
        id: id(n),
        kind: DoorKind::Door,
        at: [50.0, f64::from(u32::try_from(n).unwrap()), z],
        direction: None,
        opens_towards: None,
        snap: None,
        seen: None,
        hidden: Vec::new(),
        settings,
    }
}

fn model(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn follow(s: &mut Session, before: &LevelList, after: &LevelList) -> Vec<u128> {
    let edit = Edit::FollowLevels {
        before: before.clone(),
        after: after.clone(),
    };
    let changes = s.apply(&[edit]).unwrap();
    let walls = changes.walls.iter().map(|w| w.record.id.as_u128());
    walls
        .chain(changes.doors.iter().map(|d| d.record.id.as_u128()))
        .collect()
}

/// The elevation and the own height of a wall.
fn sizes(s: &Session, n: u128) -> (f64, Option<f64>) {
    let settings = wall(s, n).settings;
    (settings.elevation, settings.height)
}

#[test]
fn a_height_moves_what_stands_above_and_stretches_walls_as_high_as_their_level() {
    let list = levels();
    let mut s = model(&[
        at(11, 0.0, 0.0, Some(3.0)),
        at(12, 5.0, 0.0, None),
        at(13, 10.0, 3.0, Some(3.0)),
        at(14, 15.0, 6.0, Some(3.0)),
        at(15, 20.0, 0.5, Some(3.0)),
        at(16, 25.0, 4.25, Some(1.0)),
    ]);
    let changed = follow(&mut s, &list, &set(&list, FLOOR_1, "height", 3.5));
    assert_eq!(changed, [11, 13, 14, 16]);
    assert_eq!(sizes(&s, 11), (0.0, Some(3.5)));
    assert_eq!(
        sizes(&s, 12),
        (0.0, None),
        "2.7 m is not the level's height"
    );
    assert_eq!(
        sizes(&s, 13),
        (3.5, Some(3.0)),
        "its level is as high as it was"
    );
    assert_eq!(
        sizes(&s, 14),
        (6.5, Some(3.0)),
        "the top level has no height"
    );
    assert_eq!(
        sizes(&s, 15),
        (0.5, Some(3.0)),
        "it does not stand on its level"
    );
    assert_eq!(sizes(&s, 16), (4.75, Some(1.0)), "between two levels");
}

#[test]
fn an_automatic_height_that_is_the_level_s_height_follows_too() {
    let list = set(&levels(), FLOOR_1, "height", 2.7);
    let mut s = model(&[at(11, 0.0, 0.0, None)]);
    follow(&mut s, &list, &set(&list, FLOOR_1, "height", 3.0));
    assert_eq!(sizes(&s, 11), (0.0, Some(3.0)));
}

#[test]
fn an_elevation_moves_one_level_and_changes_two_heights() {
    let list = levels();
    let mut s = model(&[
        at(11, 0.0, 0.0, Some(3.0)),
        at(12, 5.0, 3.0, Some(3.0)),
        at(13, 10.0, 6.0, Some(3.0)),
    ]);
    let after = set(&list, FLOOR_2, "elevation", 3.5);
    assert_eq!(follow(&mut s, &list, &after), [11, 12]);
    assert_eq!(sizes(&s, 11), (0.0, Some(3.5)));
    assert_eq!(sizes(&s, 12), (3.5, Some(2.5)));
    assert_eq!(sizes(&s, 13), (6.0, Some(3.0)));
    // And back, exactly.
    follow(&mut s, &after, &list);
    assert_eq!(sizes(&s, 11), (0.0, Some(3.0)));
    assert_eq!(sizes(&s, 12), (3.0, Some(3.0)));
}

#[test]
fn many_changes_leave_no_rounding_behind() {
    let mut list = levels();
    let mut s = model(&[at(11, 0.0, 3.0, Some(3.0)), at(12, 5.0, 6.0, Some(2.0))]);
    for height in [3.1, 2.95, 3.3, 2.7, 3.07, 3.0] {
        for floor in [FLOOR_1, FLOOR_2] {
            let next = set(&list, floor, "height", height);
            follow(&mut s, &list, &next);
            list = next;
        }
        assert_eq!(sizes(&s, 11), (list.places()[1].z, Some(height)));
        assert_eq!(sizes(&s, 12), (list.places()[2].z, Some(2.0)));
    }
    assert_eq!(list, levels());
}

#[test]
fn a_building_takes_everything_from_its_lowest_level_up() {
    let list = levels();
    let mut s = model(&[
        at(11, 0.0, 0.0, Some(3.0)),
        at(12, 5.0, 100.0, None),
        at(13, 10.0, -0.1, None),
    ]);
    assert_eq!(
        follow(&mut s, &list, &raise(&list, BUILDING, 2.0)),
        [11, 12]
    );
    assert_eq!(sizes(&s, 11), (2.0, Some(3.0)));
    assert_eq!(sizes(&s, 12), (102.0, None));
    assert_eq!(sizes(&s, 13), (-0.1, None), "below the lowest level");
}

#[test]
fn doors_and_openings_in_a_wall_move_once_and_free_ones_by_themselves() {
    let list = levels();
    let mut s = model(&[
        at(11, 0.0, 3.0, Some(3.0)),
        add_door(21, [2.0, 0.0]),
        free_door(22, 3.0, DoorSettings::default()),
        free_door(
            23,
            3.0,
            DoorSettings {
                link_to_level: false,
                ..DoorSettings::default()
            },
        ),
    ]);
    // A door in a wall moves with it, whatever its own switch says.
    let off = json!({"do": "change_doors", "ids": [id(21)], "settings": {"link_to_level": false}});
    s.apply(&[serde_json::from_value(off).unwrap()]).unwrap();
    let moved = follow(&mut s, &list, &set(&list, FLOOR_1, "height", 4.0));
    assert_eq!(moved, [11, 21, 22]);
    let z = |n| door(&s, n).point[2];
    assert_eq!((z(21), z(22), z(23)), (4.0, 4.0, 3.0));
    assert_eq!(openings(&s, 11), 1);
    assert_eq!(opening_bottoms(&s, 11), [0.0]);
}

#[test]
fn both_switches_must_be_on() {
    let list = levels();
    for (wall_on, level_on) in [(true, true), (true, false), (false, true), (false, false)] {
        let mut s = model(&[at(11, 0.0, 3.0, Some(3.0))]);
        let switch =
            json!({"do": "change_walls", "ids": [id(11)], "settings": {"link_to_level": wall_on}});
        s.apply(&[serde_json::from_value(switch).unwrap()]).unwrap();
        let list = set(&list, FLOOR_2, "linked", level_on);
        let raised = set(&list, FLOOR_1, "height", 3.5);
        follow(&mut s, &list, &raised);
        follow(&mut s, &raised, &set(&raised, FLOOR_2, "height", 2.0));
        let expected = if wall_on && level_on {
            (3.5, Some(2.0))
        } else {
            (3.0, Some(3.0))
        };
        assert_eq!(sizes(&s, 11), expected, "wall {wall_on}, level {level_on}");
    }
}

#[test]
fn where_buildings_overlap_the_first_one_counts() {
    let add = json!({"do": "add_building", "id": id(200), "level": id(201)});
    let list = raise(&change(&levels(), add), 200, -1.0);
    let list = set(&list, 201, "linked", true);
    let name = json!({"do": "change_building", "id": id(200), "name": "Annex"});
    let annex_first = change(&list, name);
    for (list, is_first) in [(list, false), (annex_first, true)] {
        let mut s = model(&[at(11, 0.0, 0.0, None), at(12, 5.0, -0.5, None)]);
        follow(&mut s, &list, &raise(&list, 200, 9.0));
        assert_eq!(sizes(&s, 11).0, if is_first { 10.0 } else { 0.0 });
        assert_eq!(sizes(&s, 12).0, 9.5, "only the annex goes that low");
    }
    // A switch that is off does not hand an object to the next building.
    let list = raise(
        &change(
            &levels(),
            json!({"do": "add_building", "id": id(200), "level": id(201)}),
        ),
        200,
        -1.0,
    );
    let list = set(&list, FLOOR_1, "linked", false);
    let mut s = model(&[at(11, 0.0, 0.0, None)]);
    assert!(follow(&mut s, &list, &raise(&list, 200, 9.0)).is_empty());
}

#[test]
fn adding_deleting_and_renaming_move_nothing() {
    let list = levels();
    let edits = [
        json!({"do": "delete_level", "id": id(FLOOR_1)}),
        json!({"do": "delete_level", "id": id(FLOOR_2)}),
        json!({"do": "delete_level", "id": id(FLOOR_3)}),
        json!({"do": "add_level", "id": id(104), "building": id(BUILDING)}),
        json!({"do": "change_level", "id": id(FLOOR_2), "name": "Attic"}),
        json!({"do": "change_level", "id": id(FLOOR_2), "cut_plane_height": 1.0}),
        json!({"do": "change_level", "id": id(FLOOR_2), "linked": false}),
    ];
    let walls = [0.0, 3.0, 6.0].map(|z| at(11 + z as u128, z * 2.0, z, Some(3.0)));
    for edit in edits {
        let mut s = model(&walls);
        assert!(
            follow(&mut s, &list, &change(&list, edit.clone())).is_empty(),
            "{edit}"
        );
    }
}

#[test]
fn joined_walls_keep_their_corners() {
    let list = levels();
    let mut corner = vec![
        add_wall(11, [0.0, 0.0], [4.0, 0.0]),
        add_wall(12, [4.0, 0.0], [4.0, 3.0]),
    ];
    corner.push(
        serde_json::from_value(json!({"do": "change_walls", "ids": [id(11), id(12)],
        "settings": {"elevation": 3.0, "height": 3.0}}))
        .unwrap(),
    );
    let mut s = model(&corner);
    let before = [area(&shape(&s, 11)), area(&shape(&s, 12))];
    follow(&mut s, &list, &set(&list, FLOOR_1, "height", 3.5));
    assert_eq!([area(&shape(&s, 11)), area(&shape(&s, 12))], before);
    // One stays behind, but they still overlap in height, so they are still joined there.
    let off = json!({"do": "change_walls", "ids": [id(12)], "settings": {"link_to_level": false}});
    s.apply(&[serde_json::from_value(off).unwrap()]).unwrap();
    let list = set(&list, FLOOR_1, "height", 3.5);
    let high = set(&list, FLOOR_1, "height", 5.0);
    follow(&mut s, &list, &high);
    assert_eq!((sizes(&s, 11).0, sizes(&s, 12).0), (5.0, 3.5));
    let at = |n, z: f64| plan_at(&shape(&s, n), z).unsigned_area();
    assert_eq!([at(11, 1.0), at(12, 2.0)], before);
    // Under and over the other wall, each ends as if it were alone.
    assert!((at(11, 2.5) - 1.2).abs() < 1e-9 && (at(12, 1.0) - 0.9).abs() < 1e-9);
    // Above each other they are not.
    follow(&mut s, &high, &set(&high, FLOOR_1, "height", 9.0));
    assert!((area(&shape(&s, 11)) - 1.2).abs() < 1e-9);
    assert_eq!((sizes(&s, 11).0, sizes(&s, 12).0), (9.0, 3.5));
}

#[test]
fn a_door_that_no_longer_fits_is_handled_as_when_the_wall_is_changed_by_hand() {
    let list = levels();
    let build = || model(&[at(11, 0.0, 0.0, Some(3.0)), add_door(21, [2.0, 0.0])]);
    for height in [2.5, 2.0, 1.0, 0.001] {
        let (mut by_level, mut by_hand) = (build(), build());
        let hand = json!({"do": "change_walls", "ids": [id(11)], "settings": {"height": height}});
        let hand = by_hand.apply(&[serde_json::from_value(hand).unwrap()]);
        let level = by_level.apply(&[Edit::FollowLevels {
            before: list.clone(),
            after: set(&list, FLOOR_1, "height", height),
        }]);
        assert_eq!(level.err(), hand.err(), "{height}");
        assert_same(&by_level, &by_hand);
    }
}

#[test]
fn it_works_the_same_in_every_unit() {
    for by in [1e-6, 1e-3, 0.3048, 1e3, 1e6] {
        let list = levels().in_unit(1.0, 1.0).in_unit(1.0, 1.0 / by);
        let mut s = model(&[at(11, 0.0, 0.0, Some(3.0)), at(12, 5.0, 3.0, Some(3.0))]);
        let larger = json!({"do": "change_unit", "ids": [id(11), id(12)], "factor": by});
        s.apply(&[serde_json::from_value(larger).unwrap()]).unwrap();
        follow(&mut s, &list, &set(&list, FLOOR_1, "height", 3.5 * by));
        let near =
            |a: f64, b: f64| assert!((a / by - b).abs() < 1e-9, "{by}: {} is not {b}", a / by);
        near(sizes(&s, 11).1.unwrap(), 3.5);
        near(sizes(&s, 12).0, 3.5);
        near(sizes(&s, 12).1.unwrap(), 3.0);
    }
}

#[test]
fn records_and_lists_of_older_versions_are_linked() {
    let old = json!({"version": 1, "id": id(11), "start": [0, 0], "end": [4, 0],
        "settings": {"height": 3.0, "elevation": 3.0}});
    let wall: curvalite_core::Wall = serde_json::from_value(old).unwrap();
    assert!(wall.settings.link_to_level);
    let mut list = serde_json::to_value(levels()).unwrap();
    for level in list["buildings"][0]["levels"].as_array_mut().unwrap() {
        assert_eq!(
            level.as_object_mut().unwrap().remove("linked"),
            Some(json!(true))
        );
    }
    assert_eq!(LevelList::read(&list).unwrap(), levels());
}

#[test]
fn a_list_that_cannot_be_used_is_refused() {
    let mut s = model(&[at(11, 0.0, 0.0, None)]);
    let mut empty = levels();
    // A model may have no building; two buildings with one id is what cannot be used.
    let first = empty.buildings[0].clone();
    empty.buildings.push(first);
    let edit = Edit::FollowLevels {
        before: levels(),
        after: empty,
    };
    assert!(s.apply(&[edit]).is_err());
}

#[test]
fn furniture_goes_along_with_its_level_unless_it_is_not_linked() {
    let list = levels();
    let style = json!({ "do": "add_furniture_style", "style": {
        "of": "furniture", "name": "Chair", "size": [0.5, 0.5, 0.9], "blocks": { "model": "Chair" } } });
    let place = |n: u128, z: f64| {
        json!({ "do": "add_furniture", "id": id(n), "kind": "furniture", "point": [0.0, 0.0, z],
            "settings": { "style": "Chair" } })
    };
    let edits: Vec<Edit> = [
        style,
        place(31, 0.0),
        place(32, 3.0),
        json!({ "do": "change_furniture", "ids": [id(32)], "settings": { "link_to_level": false } }),
        place(33, 6.0),
    ]
    .into_iter()
    .map(|e| serde_json::from_value(e).unwrap())
    .collect();
    let mut s = model(&edits);
    follow(&mut s, &list, &set(&list, FLOOR_1, "height", 3.5));
    let z = |n: u128| s.model().furniture[&id(n)].point[2];
    assert_eq!(z(31), 0.0, "on the first level, which does not move");
    assert_eq!(z(32), 3.0, "not linked");
    assert_eq!(z(33), 6.5, "linked, two levels up");
}
