//! Which wall runs through where walls cross or several meet: always the one drawn first,
//! whatever their ids are.

mod common;

use common::*;
use curvalite_core::plan::Point;
use curvalite_core::session::ChangedWall;
use curvalite_core::{Edit, Session, Transform, Wall};
use geo::{Area, BooleanOps};

const T: f64 = 0.3;

type Line = (Point, Point);

/// A wall along x and one across its middle, both 4 m long.
const CROSSING: [Line; 2] = [([0.0, 0.0], [4.0, 0.0]), ([2.0, -2.0], [2.0, 2.0])];

/// Draw walls one after the other, with these ids.
fn drawn(ids: &[u128], lines: &[Line]) -> Session {
    let mut s = session();
    for (n, (a, b)) in ids.iter().zip(lines) {
        s.apply(&[add_wall(*n, *a, *b)]).unwrap();
    }
    s
}

/// Every order of a few ids.
fn orders(ids: &[u128]) -> Vec<Vec<u128>> {
    if ids.is_empty() {
        return vec![Vec::new()];
    }
    let mut all = Vec::new();
    for (i, first) in ids.iter().enumerate() {
        let rest: Vec<u128> = [&ids[..i], &ids[i + 1..]].concat();
        all.extend(
            orders(&rest)
                .into_iter()
                .map(|o| [vec![*first], o].concat()),
        );
    }
    all
}

fn same_plan(a: &ChangedWall, b: &ChangedWall) -> bool {
    plan(a).xor(&plan(b)).unsigned_area() < 1e-6
}

/// Walls look the same and share no space, whatever ids they got.
fn assert_ids_do_not_matter(lines: &[Line]) {
    let ids: Vec<u128> = (1..=lines.len() as u128).collect();
    let first = drawn(&ids, lines);
    for order in orders(&ids) {
        let s = drawn(&order, lines);
        for (i, n) in order.iter().enumerate() {
            let wall = shape(&s, *n);
            assert!(
                same_plan(&shape(&first, ids[i]), &wall),
                "line {i} with ids {order:?}"
            );
            for other in &order[i + 1..] {
                assert!(overlap(&wall, &shape(&s, *other)) < 1e-6);
            }
        }
    }
}

#[test]
fn a_wall_drawn_twice_is_there_once() {
    let line = ([0.0, 0.0], [4.0, 0.0]);
    let s = drawn(&[1, 2], &[line, line]);
    let [first, second] = [1, 2].map(|n| shape(&s, n));
    assert!((area(&first) + area(&second) - 4.0 * T).abs() < 1e-6);
    assert!(overlap(&first, &second) < 1e-6);
}

#[test]
fn the_wall_drawn_first_runs_through() {
    for ids in [[1, 2], [2, 1]] {
        let s = drawn(&ids, &CROSSING);
        assert!((area(&shape(&s, ids[0])) - 4.0 * T).abs() < 1e-6, "{ids:?}");
        assert!((area(&shape(&s, ids[1])) - (4.0 - T) * T).abs() < 1e-6);
    }
    assert_ids_do_not_matter(&CROSSING);
}

#[test]
fn several_crossing_walls_do_not_depend_on_their_ids() {
    // Three through one point, and a fourth across two of them.
    assert_ids_do_not_matter(&[
        ([0.0, 0.0], [4.0, 0.0]),
        ([2.0, -2.0], [2.0, 2.0]),
        ([0.5, -1.5], [3.5, 1.5]),
        ([0.0, 1.0], [4.0, 1.2]),
    ]);
}

#[test]
fn a_t_joint_does_not_depend_on_ids() {
    assert_ids_do_not_matter(&[([0.0, 0.0], [4.0, 0.0]), ([2.0, 0.1], [2.0, 2.0])]);
}

#[test]
fn walls_that_run_against_one_place_do_not_depend_on_ids() {
    // Two on one side of a wall, at an angle to each other.
    assert_ids_do_not_matter(&[
        ([0.0, 0.0], [4.0, 0.0]),
        ([2.0, 0.0], [2.0, 2.0]),
        ([2.0, 0.0], [3.5, 1.5]),
    ]);
}

#[test]
fn a_corner_of_several_walls_does_not_depend_on_ids() {
    assert_ids_do_not_matter(&[
        ([0.0, 0.0], [3.0, 0.0]),
        ([0.0, 0.0], [0.0, 3.0]),
        ([0.0, 0.0], [-3.0, -1.0]),
        ([0.0, 0.0], [1.0, -3.0]),
    ]);
}

#[test]
fn walls_that_nearly_meet_in_one_point_do_not_depend_on_ids() {
    assert_ids_do_not_matter(&[
        ([0.1, 0.0], [3.0, 0.0]),
        ([0.0, 0.05], [0.0, 3.0]),
        ([-0.05, -0.1], [-3.0, -1.0]),
    ]);
}

/// The plan area of a 4 m wall that runs through, and of one that a wall cuts.
const THROUGH: f64 = 4.0 * T;
const CUT: f64 = (4.0 - T) * T;

fn assert_first(s: &Session, first: u128, later: u128) {
    let areas = [first, later].map(|n| area(&shape(s, n)));
    assert!((areas[0] - THROUGH).abs() < 1e-6, "{first}: {areas:?}");
    assert!((areas[1] - CUT).abs() < 1e-6, "{later}: {areas:?}");
}

/// The walls as they are in a file.
fn saved(s: &Session) -> Vec<Wall> {
    let text = serde_json::to_string(&s.model().walls.values().collect::<Vec<_>>()).unwrap();
    serde_json::from_str(&text).unwrap()
}

fn restored(walls: Vec<Wall>) -> Edit {
    Edit::Restore {
        walls,
        doors: Vec::new(),
        sections: Vec::new(),
        slabs: Vec::new(),
        members: Vec::new(),
        stairs: Vec::new(),
        railings: Vec::new(),
        curtain_walls: Vec::new(),
        spaces: Vec::new(),
        slab_styles: None,
        column_styles: None,
        beam_styles: None,
        window_styles: None,
        stair_styles: None,
        railing_styles: None,
        curtain_wall_styles: None,
        space_styles: None,
        removed: Vec::new(),
        styles: None,
    }
}

fn moved(n: u128, x: f64) -> Edit {
    Edit::Transform {
        ids: vec![id(n)],
        by: Transform::Move { by: [x, 0.0, 0.0] },
    }
}

#[test]
fn the_order_stays_after_editing_saving_and_undo() {
    let mut s = drawn(&[2, 1], &CROSSING);
    let before = saved(&s);
    // The first wall goes away and comes back, and gets other settings.
    s.apply(&[moved(2, 20.0)]).unwrap();
    s.apply(&[moved(2, -20.0)]).unwrap();
    let height = serde_json::json!({"height": 3.0});
    s.apply(&[Edit::ChangeWalls {
        ids: vec![id(2)],
        settings: height.as_object().unwrap().clone(),
    }])
    .unwrap();
    assert_first(&s, 2, 1);
    s.apply(&[Edit::Delete { ids: vec![id(2)] }]).unwrap();
    s.apply(&[restored(before.clone())]).unwrap();
    assert_eq!(saved(&s), before, "undo puts back the same records");
    assert_first(&s, 2, 1);
    let mut opened = session();
    opened.load(saved(&s), Vec::new()).unwrap();
    assert_first(&opened, 2, 1);
}

#[test]
fn a_copy_is_later_than_every_wall_there_is() {
    // The copy crosses its original. The other wall is out of the way.
    let mut s = drawn(&[8, 9], &CROSSING);
    let turn = Transform::Rotate {
        centre: [2.0, 0.0],
        angle: 90.0,
    };
    s.apply(&[moved(9, 20.0)]).unwrap();
    s.apply(&[Edit::Copy {
        ids: vec![(id(8), id(1))],
        by: turn,
    }])
    .unwrap();
    assert_first(&s, 8, 1);
}

#[test]
fn copies_keep_the_order_of_their_originals() {
    let mut s = drawn(&[2, 1], &CROSSING);
    let by = Transform::Move {
        by: [20.0, 0.0, 0.0],
    };
    s.apply(&[Edit::Copy {
        ids: vec![(id(1), id(3)), (id(2), id(4))],
        by,
    }])
    .unwrap();
    assert_first(&s, 4, 3);
    assert_first(&s, 2, 1);
}

#[test]
fn walls_from_another_file_come_after_those_that_are_here() {
    // Both files count from 1. The other one has the lower ids.
    let mut s = drawn(&[11, 12], &[CROSSING[0], ([10.0, 0.0], [14.0, 0.0])]);
    let other = drawn(&[2, 1], &[CROSSING[1], ([0.0, 1.0], [4.0, 1.0])]);
    let mut walls = saved(&other);
    let pairs = vec![(id(1), id(3)), (id(2), id(4))];
    for (w, (_, new)) in walls.iter_mut().zip(&pairs) {
        w.id = *new;
    }
    s.apply(&[restored(walls), Edit::DrawLast { ids: pairs }])
        .unwrap();
    // 11 was here, then 4 was drawn before 3 in the other file.
    assert_first(&s, 11, 4);
    let order = |n| wall(&s, n).order;
    assert_eq!([order(11), order(12), order(4), order(3)], [1, 2, 3, 4]);
    // And a wall drawn now is the last one.
    s.apply(&[add_wall(5, [3.0, -2.0], [3.0, 0.5])]).unwrap();
    assert_eq!(wall(&s, 5).order, 5);
}

#[test]
fn files_without_an_order_always_open_the_same() {
    let line = |n: u128, (a, b): Line| {
        let text = serde_json::json!({"version": 1, "id": id(n), "start": a, "end": b});
        serde_json::from_value::<Wall>(text).unwrap()
    };
    let walls = [line(2, CROSSING[0]), line(1, CROSSING[1])];
    for list in [walls.to_vec(), walls.iter().rev().cloned().collect()] {
        let mut s = session();
        s.load(list, Vec::new()).unwrap();
        // As in the versions that made such files, the lower id runs through.
        assert_first(&s, 1, 2);
        let text = serde_json::to_value(wall(&s, 1)).unwrap();
        assert!(text.get("order").is_none(), "opening changes no record");
        // What is drawn or copied now is later than all of them.
        s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
        s.apply(&[add_wall(1, CROSSING[1].0, CROSSING[1].1)])
            .unwrap();
        assert_first(&s, 2, 1);
    }
}

#[test]
fn only_restored_walls_can_be_made_last() {
    let mut s = drawn(&[1], &CROSSING[..1]);
    let unknown = Edit::DrawLast {
        ids: vec![(id(1), id(7))],
    };
    assert!(s.apply(&[unknown]).is_err());
}

#[test]
fn an_order_without_room_for_more_does_no_harm() {
    let mut s = drawn(&[1], &CROSSING[..1]);
    let mut walls = saved(&s);
    walls[0].order = u64::MAX;
    s.load(walls, Vec::new()).unwrap();
    s.apply(&[add_wall(2, CROSSING[1].0, CROSSING[1].1)])
        .unwrap();
    assert_first(&s, 1, 2);
}
