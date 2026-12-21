//! Every row of the behaviour description that the core decides.

mod common;

use common::*;
use curvalite_core::model::{End, Side};
use curvalite_core::saved::Saved;
use curvalite_core::{Edit, Session, Transform, Wall};
use serde_json::json;

const T: f64 = 0.3;

fn room() -> Session {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [4.0, 0.0], [4.0, 3.0]),
        add_door(11, [2.0, 0.1]),
    ])
    .unwrap();
    s
}

fn near(a: f64, b: f64) {
    assert!((a - b).abs() < 1e-6, "{a} is not {b}");
}

fn moved(ids: &[u128], by: [f64; 3]) -> Edit {
    transformed(ids, Transform::Move { by })
}

fn transformed(ids: &[u128], by: Transform) -> Edit {
    Edit::Transform {
        ids: ids.iter().map(|n| id(*n)).collect(),
        by,
    }
}

fn stretched(ids: &[u128], direction: [f64; 3], factor: f64) -> Edit {
    transformed(
        ids,
        Transform::Scale {
            centre: [0.0; 3],
            direction,
            factor,
        },
    )
}

fn settings(json: serde_json::Value) -> serde_json::Map<String, serde_json::Value> {
    json.as_object().unwrap().clone()
}

#[test]
fn two_walls_meet_with_a_mitre() {
    let s = room();
    let (a, b) = (shape(&s, 1), shape(&s, 2));
    near(area(&a) + area(&b), 4.15 * 3.15 - 3.85 * 2.85);
    near(area(&a), 4.0 * T);
    assert!(overlap(&a, &b) < 1e-6);
}

#[test]
fn a_gap_of_both_radii_together_closes_and_the_lines_stay() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [3.7, 0.0]),
        add_wall(2, [4.0, 0.0], [4.0, 3.0]),
    ])
    .unwrap();
    near(area(&shape(&s, 1)), 4.0 * T);
    assert_eq!(wall(&s, 1).end, [3.7, 0.0]);
    let edit = Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: settings(json!({"cleanup_radius": 0.1})),
    };
    s.apply(&[edit]).unwrap();
    near(area(&shape(&s, 1)), 3.7 * T);
}

#[test]
fn a_wall_against_a_side_stops_at_the_face() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [2.0, 0.0], [2.0, 3.0]),
    ])
    .unwrap();
    near(area(&shape(&s, 1)), 4.0 * T);
    near(area(&shape(&s, 2)), 2.85 * T);
}

#[test]
fn lifting_a_wall_clear_undoes_the_corner() {
    let mut s = room();
    let c = s
        .apply(&[Edit::MoveWallBottom { id: id(2), z: 3.0 }])
        .unwrap();
    assert_eq!(c.walls.len(), 2, "both walls change");
    // Each ends square at its own line.
    let square = [shape(&s, 1), shape(&s, 2)];
    near(area(&square[0]), 4.0 * T);
    near(area(&square[1]), 3.0 * T);
    assert!(overlap(&square[0], &square[1]) > 0.01, "above each other");
    near(square[1].frame.origin[2], 3.0);
}

#[test]
fn a_wall_is_dragged_by_its_points_and_arrows() {
    let mut s = room();
    s.apply(&[Edit::MoveWallEnd {
        id: id(1),
        end: End::Start,
        to: [-1.0, 0.0],
    }])
    .unwrap();
    // The door stays where it was in the world.
    near(door(&s, 11).point[0], 2.0);
    near(door(&s, 11).host.unwrap().at, 3.0);
    s.apply(&[Edit::StretchWall {
        id: id(1),
        end: End::End,
        to: [5.0, 7.0],
    }])
    .unwrap();
    assert_eq!(wall(&s, 1).end, [5.0, 0.0]);
    s.apply(&[Edit::MoveWallTop { id: id(1), z: 3.2 }]).unwrap();
    assert_eq!(wall(&s, 1).settings.height, Some(3.2));
    let c = s
        .apply(&[Edit::MoveWallBottom { id: id(1), z: 0.5 }])
        .unwrap();
    assert_eq!(wall(&s, 1).settings.height, Some(3.2));
    near(door(&s, 11).point[2], 0.5);
    assert!(c.doors.iter().any(|d| d.record.id == id(11)));
}

#[test]
fn a_door_slides_jumps_and_comes_loose() {
    let mut s = room();
    assert_eq!((openings(&s, 1), openings(&s, 2)), (1, 0));
    let go = |to| Edit::MoveDoor {
        id: id(11),
        to,
        grip: None,
        snap: None,
        seen: None,
        hidden: Vec::new(),
    };
    s.apply(&[go([1.0, 0.2, 0.0])]).unwrap();
    near(door(&s, 11).host.unwrap().at, 1.0);
    let c = s.apply(&[go([4.1, 1.5, 0.0])]).unwrap();
    assert_eq!((openings(&s, 1), openings(&s, 2)), (0, 1));
    assert_eq!((c.walls.len(), c.doors.len()), (2, 1));
    let c = s.apply(&[go([8.0, 8.0, 0.0])]).unwrap();
    assert!(!c.doors[0].in_wall);
    assert_eq!(openings(&s, 2), 0);
    s.apply(&[go([2.0, 0.0, 0.0])]).unwrap();
    assert_eq!(openings(&s, 1), 1);
}

#[test]
fn a_door_moved_off_its_wall_snaps_back_within_one_thickness() {
    let mut s = room();
    s.apply(&[moved(&[11], [0.0, 0.29, 0.0])]).unwrap();
    assert_eq!(door(&s, 11).point, [2.0, 0.0, 0.0]);
    s.apply(&[moved(&[11], [0.0, 0.31, 0.0])]).unwrap();
    assert!(door(&s, 11).host.is_none());
    near(door(&s, 11).point[1], 0.31);
}

#[test]
fn off_centre_walls_measure_from_their_line() {
    let mut s = room();
    let edit = Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: settings(json!({"alignment": "left"})),
    };
    s.apply(&[edit]).unwrap();
    near(door(&s, 11).point[1], -0.15);
    s.apply(&[moved(&[11], [0.0, -0.29, 0.0])]).unwrap();
    assert!(door(&s, 11).host.is_some());
    s.apply(&[moved(&[11], [0.0, -0.31, 0.0])]).unwrap();
    near(door(&s, 11).point[1], -0.46);
}

#[test]
fn a_door_past_the_end_cuts_what_is_left_then_comes_loose() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_door(11, [3.0, 0.0]),
    ])
    .unwrap();
    s.apply(&[moved(&[11], [1.2, 0.0, 0.0])]).unwrap();
    near(door(&s, 11).host.unwrap().at, 4.2);
    assert_eq!(openings(&s, 1), 1);
    s.apply(&[moved(&[11], [0.2, 0.0, 0.0])]).unwrap();
    assert!(door(&s, 11).host.is_none());
    assert_eq!(openings(&s, 1), 0);
}

#[test]
fn a_raised_door_stays_in_the_wall() {
    let mut s = room();
    s.apply(&[moved(&[11], [0.0, 0.0, 0.5])]).unwrap();
    assert!(door(&s, 11).host.is_some());
    near(opening_bottoms(&s, 1)[0], 0.5);
    s.apply(&[moved(&[11], [0.0, 0.0, 3.0])]).unwrap();
    assert!(door(&s, 11).host.is_some());
    assert_eq!(openings(&s, 1), 0, "it is above the wall");
}

#[test]
fn a_rotated_door_turns_back() {
    let mut s = room();
    let before = door(&s, 11);
    for angle in [30.0, 90.0, 180.0] {
        let by = Transform::Rotate {
            centre: [2.0, 0.0],
            angle,
        };
        s.apply(&[transformed(&[11], by)]).unwrap();
        assert_eq!(door(&s, 11), before);
    }
}

#[test]
fn a_copied_door_cuts_its_own_opening_and_may_overlap() {
    let mut s = room();
    let copy = Edit::Copy {
        ids: vec![(id(11), id(12))],
        by: Transform::Move {
            by: [0.4, 0.0, 0.0],
        },
    };
    s.apply(&[copy]).unwrap();
    assert_eq!(openings(&s, 1), 2);
}

#[test]
fn a_door_opens_to_the_side_of_its_point() {
    let mut s = room();
    let edit = Edit::OpenDoor {
        id: id(11),
        towards: [2.0, -1.0],
    };
    let c = s.apply(&[edit]).unwrap();
    assert_eq!(door(&s, 11).settings.opens_to, Side::Right);
    assert!(c.doors[0].shape_changed);
    assert!(!c.doors[0].not_shown.contains(&"opens_to"));
}

#[test]
fn a_wall_and_its_doors_go_together() {
    for ids in [&[1, 2, 11][..], &[1, 2][..]] {
        let mut s = room();
        let before = everything(&s);
        let turn = Transform::Rotate {
            centre: [1.0, 1.0],
            angle: 37.0,
        };
        let c = s
            .apply(&[moved(ids, [5.0, 2.0, 1.0]), transformed(ids, turn)])
            .unwrap();
        assert_eq!(openings(&s, 1), 1);
        near(door(&s, 11).point[2], 1.0);
        assert!(
            c.walls.iter().all(|w| !w.shape_changed),
            "only places moved"
        );
        assert_eq!(before.walls[0].solid, shape(&s, 1).solid);
    }
}

#[test]
fn a_mirror_image_keeps_the_side_of_the_room() {
    let mut s = room();
    let edit = Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: settings(json!({"alignment": "left"})),
    };
    s.apply(&[edit]).unwrap();
    let by = Transform::Mirror {
        point: [0.0, 5.0],
        direction: [1.0, 0.0],
    };
    s.apply(&[transformed(&[1, 2, 11], by)]).unwrap();
    // The wall lay below its line and is now above it.
    near(door(&s, 11).point[1], 10.15);
    assert_eq!(door(&s, 11).settings.opens_to, Side::Right);
}

#[test]
fn a_copy_of_only_a_wall_has_no_doors() {
    let mut s = room();
    let by = Transform::Move {
        by: [0.0, 10.0, 0.0],
    };
    let copy = |ids| Edit::Copy {
        ids,
        by: by.clone(),
    };
    s.apply(&[copy(vec![(id(1), id(3))])]).unwrap();
    assert_eq!(openings(&s, 3), 0);
    let both = copy(vec![(id(1), id(4)), (id(11), id(14))]);
    s.apply(&[both]).unwrap();
    assert_eq!(openings(&s, 4), 1);
    assert_eq!(openings(&s, 1), 1);
}

#[test]
fn deleting_a_door_closes_its_opening_and_a_wall_takes_its_doors() {
    let mut s = room();
    let saved: (Vec<_>, Vec<_>) = (
        s.model().walls.values().cloned().collect(),
        s.model().doors.values().cloned().collect(),
    );
    s.apply(&[Edit::Delete { ids: vec![id(11)] }]).unwrap();
    assert_eq!(openings(&s, 1), 0);
    s.load(saved.0.clone(), saved.1.clone()).unwrap();
    let c = s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    assert_eq!(c.removed, vec![id(1), id(11)]);
    assert!(s.model().doors.is_empty());
    // Undo puts the saved objects back, in any order.
    for (walls, doors) in [(vec![], saved.1.clone()), (saved.0.clone(), vec![])] {
        s.apply(&[Edit::Restore(Box::new(Saved {
            walls,
            doors,
            ..Saved::default()
        }))])
        .unwrap();
    }
    assert_eq!(openings(&s, 1), 1);
    assert_eq!(door(&s, 11), saved.1[0]);
}

#[test]
fn a_scaled_wall_keeps_its_thickness_and_the_size_of_its_doors() {
    let mut s = room();
    s.apply(&[
        stretched(&[1], [1.0, 0.0, 0.0], 1.5),
        stretched(&[1], [0.0, 1.0, 0.0], 1.5),
        stretched(&[1], [0.0, 0.0, 1.0], 1.5),
    ])
    .unwrap();
    near(wall(&s, 1).length(), 6.0);
    near(wall(&s, 1).settings.height.unwrap(), 4.05);
    near(door(&s, 11).host.unwrap().at, 3.0);
    assert_eq!(door(&s, 11).settings.width, Some(0.7));
    assert_eq!(door(&s, 11).settings.height, Some(2.0));
}

#[test]
fn the_centre_of_a_door_moves_in_proportion() {
    let mut s = room();
    let left = Edit::ChangeDoors {
        ids: vec![id(11)],
        settings: settings(json!({"horizontal_alignment": "left"})),
    };
    s.apply(&[left, stretched(&[1], [1.0, 0.0, 0.0], 2.0)])
        .unwrap();
    // The centre was at 2.35.
    near(door(&s, 11).host.unwrap().at + 0.35, 4.7);
}

#[test]
fn a_scaled_door_changes_one_direction_at_a_time() {
    let mut s = room();
    s.apply(&[stretched(&[11], [1.0, 0.0, 0.0], 1.2)]).unwrap();
    near(door(&s, 11).size().0, 0.84);
    assert_eq!(door(&s, 11).settings.height, Some(2.0));
    s.apply(&[stretched(&[11], [0.0, 0.0, 1.0], 1.1)]).unwrap();
    near(door(&s, 11).size().1, 2.2);
    let slanted = stretched(&[11], [1.0, 0.0, 1.0], 1.1);
    assert!(s.apply(&[slanted]).is_err());
}

#[test]
fn several_objects_change_together() {
    let mut s = room();
    let edit = Edit::ChangeWalls {
        ids: vec![id(1), id(2)],
        settings: settings(json!({"height": 3.0, "tag": "W"})),
    };
    let c = s.apply(&[edit]).unwrap();
    assert_eq!(c.walls.len(), 2);
    assert!(s.model().walls.values().all(|w| w.settings.tag == "W"));
}

#[test]
fn doors_stand_free_and_turn() {
    let mut s = session();
    s.apply(&[add_door(11, [5.0, 5.0])]).unwrap();
    let turn = Edit::TurnDoor {
        id: id(11),
        towards: [5.0, 9.0],
    };
    let c = s.apply(&[turn]).unwrap();
    assert_eq!(c.doors[0].frame.x_axis, [0.0, 1.0]);
    assert!(!c.doors[0].parts.is_empty());
    // The first door style has a lever, so its hardware is drawn.
    assert!(
        c.doors[0]
            .parts
            .iter()
            .any(|p| p.part.as_deref() == Some("Hardware"))
    );
}

#[test]
fn walls_at_different_elevations_are_separate() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [0.0, 0.0], [4.0, 0.0]),
        Edit::MoveWallBottom { id: id(2), z: 2.7 },
    ])
    .unwrap();
    near(area(&shape(&s, 1)), 4.0 * T);
    near(area(&shape(&s, 2)), 4.0 * T);
}

#[test]
fn mistakes_change_nothing_and_say_why() {
    let mut s = room();
    let before = s.model().clone();
    let wide = Edit::ChangeDoors {
        ids: vec![id(11)],
        settings: settings(json!({"width": 9.0})),
    };
    let unknown = Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: settings(json!({"colour": "red"})),
    };
    let point = Edit::MoveWallEnd {
        id: id(1),
        end: End::End,
        to: [0.0, 0.0],
    };
    let flipped = Edit::MoveWallTop { id: id(1), z: -1.0 };
    let far = moved(&[1], [f64::INFINITY, 0.0, 0.0]);
    for (edit, text) in [
        (wide, "Width must be between 400 mm and 1400 mm."),
        (unknown, "There is no setting named “colour”."),
        (point, "too short"),
        (flipped, "must be more than zero"),
        (far, "too far from the origin"),
        (add_wall(1, [0.0, 0.0], [1.0, 0.0]), "the id of another"),
        (moved(&[99], [1.0, 0.0, 0.0]), "not in the model"),
    ] {
        let e = s.apply(&[moved(&[2], [1.0, 0.0, 0.0]), edit]).unwrap_err();
        assert!(e.0.contains(text), "{e}");
        assert_eq!(s.model(), &before);
    }
}

#[test]
fn a_wall_drawn_exactly_over_another_is_refused() {
    let mut s = room();
    let over = |start: [f64; 2], end: [f64; 2], elevation: f64| {
        let edit = json!({ "do": "add_wall", "id": id(90), "start": start, "end": end,
            "refuse_double": true, "settings": { "elevation": elevation } });
        serde_json::from_value::<Edit>(edit).unwrap()
    };
    let first = s.model().walls[&id(1)].clone();
    for (a, b) in [(first.start, first.end), (first.end, first.start)] {
        let e = s
            .apply(&[over(a, b, first.settings.elevation)])
            .unwrap_err();
        assert!(e.0.contains("already"), "{e}");
    }
    // On another floor it is a wall of its own.
    s.apply(&[over(first.start, first.end, 5.0)]).unwrap();
}

/// Walls on one line lie beside each other with another alignment or offset, and can have other sizes.
#[test]
fn only_a_wall_that_fills_the_same_is_refused_as_a_double() {
    let draw = |n: u128, turned: bool, settings: &serde_json::Value| {
        let (start, end) = if turned {
            ([5, 0], [0, 0])
        } else {
            ([0, 0], [5, 0])
        };
        let edit = json!({ "do": "add_wall", "id": id(n), "start": start, "end": end,
            "refuse_double": true, "settings": settings });
        serde_json::from_value::<Edit>(edit).unwrap()
    };
    let mut s = session();
    s.apply(&[draw(1, false, &json!({"alignment": "left"}))])
        .unwrap();
    for (turned, settings) in [
        (false, json!({"alignment": "left"})),
        (true, json!({"alignment": "right"})),
        (
            false,
            json!({"alignment": "centre", "alignment_offset": -0.15}),
        ),
    ] {
        let e = s.preview(&[draw(2, turned, &settings)]).unwrap_err();
        assert!(e.0.contains("already"), "{settings}");
    }
    for (turned, settings) in [
        (false, json!({"alignment": "right"})),
        (true, json!({"alignment": "left"})),
        (false, json!({"alignment": "left", "alignment_offset": 0.3})),
        (false, json!({"alignment": "left", "height": 1.0})),
        (
            false,
            json!({"alignment": "left", "style": "Partition 100 mm"}),
        ),
    ] {
        s.preview(&[draw(2, turned, &settings)]).unwrap();
    }
}

#[test]
fn a_file_with_one_bad_door_still_opens() {
    let mut s = room();
    let walls: Vec<Wall> = s.model().walls.values().cloned().collect();
    let mut bad = door(&s, 11);
    bad.settings.width = Some(5.0);
    let c = s.load(walls, vec![bad]).unwrap();
    assert_eq!(c.problems.len(), 1);
    assert_eq!(c.walls.len(), 2);
    // Its wall can still be edited.
    s.apply(&[Edit::MoveWallTop { id: id(1), z: 3.0 }]).unwrap();
}

#[test]
fn an_example_is_made_without_the_objects_of_the_model() {
    let mut s = room();
    let style = json!({"name": "Own", "height": 3.3, "layers": [
        {"name": "Blocks", "thickness": 0.2, "kind": "core"}]});
    s.apply(&[serde_json::from_value(json!({"do": "add_style", "style": style})).unwrap()])
        .unwrap();
    let before = s.model().clone();
    // On a wall of the model, which a preview would join it to.
    let wall: Edit =
        serde_json::from_value(json!({"do": "add_wall", "id": id(50), "start": [0, 0],
        "end": [0, 2], "settings": {"style": "Own"}}))
        .unwrap();
    let shown = s.example(std::slice::from_ref(&wall)).unwrap();
    let ids: Vec<_> = shown.objects.iter().map(|o| o.id).collect();
    assert_eq!(ids, [id(50)], "nothing of the model");
    assert!(s.preview(&[wall]).unwrap().objects.len() > 1);
    let top = shown.objects[0].lines.iter().flatten().map(|p| p[2]);
    near(top.fold(0.0, f64::max), 3.3);
    let wrong: Edit =
        serde_json::from_value(json!({"do": "add_wall", "id": id(51), "start": [0, 0],
        "end": [0, 2], "settings": {"height": -1}}))
        .unwrap();
    assert!(s.example(&[wrong]).is_err());
    assert_eq!(*s.model(), before);
}

#[test]
fn a_preview_shows_the_result_and_changes_nothing() {
    let mut s = room();
    let before = s.model().clone();
    let edits = [Edit::MoveWallEnd {
        id: id(1),
        end: End::Start,
        to: [-1.0, 1.0],
    }];
    let p = s.preview(&edits).unwrap();
    assert_eq!(s.model(), &before);
    let c = s.apply(&edits).unwrap();
    assert_eq!(p.objects.len(), c.walls.len() + c.doors.len());
    assert!(p.objects.iter().all(|o| !o.lines.is_empty()));
    let wall = p.objects.iter().find(|o| o.id == id(1)).unwrap();
    assert!(!wall.details.is_empty(), "the opening shows");
}

#[test]
fn only_the_affected_walls_change() {
    let mut s = room();
    s.apply(&[
        add_wall(3, [20.0, 0.0], [24.0, 0.0]),
        add_door(13, [22.0, 0.0]),
    ])
    .unwrap();
    let c = s.apply(&[Edit::MoveWallTop { id: id(3), z: 3.0 }]).unwrap();
    assert_eq!((c.walls.len(), c.doors.len()), (1, 0));
}

#[test]
fn a_plan_far_from_the_origin_is_as_exact() {
    let far = [500_000.0, 6_000_000.0];
    let mut s = session();
    let at = |x: f64, y: f64| [far[0] + x, far[1] + y];
    s.apply(&[
        add_wall(1, at(0.0, 0.0), at(4.0, 0.0)),
        add_wall(2, at(4.0, 0.0), at(4.0, 3.0)),
    ])
    .unwrap();
    assert_eq!(shape(&s, 1).solid, shape(&room_without_door(), 1).solid);
}

fn room_without_door() -> Session {
    let mut s = room();
    s.apply(&[Edit::Delete { ids: vec![id(11)] }]).unwrap();
    s
}

fn unit_changed(ids: &[u128], factor: f64) -> Edit {
    Edit::ChangeUnit {
        ids: ids.iter().map(|n| id(*n)).collect(),
        factor,
    }
}

#[test]
fn another_unit_makes_everything_larger_and_back() {
    for factor in [1000.0, 0.001, 0.3048, 1e6] {
        let mut s = room();
        let (before, solid) = (s.model().clone(), shape(&s, 1).solid);
        let made = s.apply(&[unit_changed(&[1, 2, 11], factor)]).unwrap();
        near(wall(&s, 1).length() / factor, 4.0);
        near(wall(&s, 1).thickness().unwrap() / factor, 0.3);
        near(wall(&s, 1).height().unwrap() / factor, 2.7);
        near(door(&s, 11).size().0 / factor, 0.7);
        // The shape is the same one, so many times larger: with its corner and its opening.
        assert_eq!(shape(&s, 1).solid, solid);
        assert_eq!(shape(&s, 1).scale, factor);
        assert_eq!(made.doors[0].scale, factor);
        assert!(!made.doors[0].parts.is_empty());
        assert_eq!(made.problems.len(), 1, "the door's size is not allowed");
        assert!(made.problems[0].message.contains("must be between"));
        s.apply(&[unit_changed(&[1, 2, 11], 1.0 / factor)]).unwrap();
        assert_eq!(wall(&s, 1).scale, 1.0);
        near(wall(&s, 1).length(), before.walls[&id(1)].length());
        assert_eq!(shape(&s, 1).solid, solid);
    }
}

#[test]
fn a_door_that_is_still_allowed_gets_no_message() {
    let mut s = room();
    let made = s.apply(&[unit_changed(&[1, 2, 11], 0.9144)]).unwrap();
    assert!(made.problems.is_empty());
}

#[test]
fn objects_in_another_unit_can_still_be_changed() {
    let mut s = room();
    s.apply(&[unit_changed(&[1, 2, 11], 1000.0)]).unwrap();
    s.apply(&[moved(&[1], [0.0, 100.0, 0.0])]).unwrap();
    s.apply(&[moved(&[11], [500.0, 0.0, 0.0])]).unwrap();
    assert_eq!(openings(&s, 1), 1);
    near(door(&s, 11).point[0], 2500.0);
    let change = |name: &str, value: f64| Edit::ChangeDoors {
        ids: vec![id(11)],
        settings: settings(json!({ name: value })),
    };
    s.apply(&[change("elevation", 100.0)]).unwrap();
    near(opening_bottoms(&s, 1)[0], 0.1);
    // A new size has to be one that OPO allows.
    let error = s.apply(&[change("width", 900.0)]).unwrap_err();
    assert!(error.0.contains("must be between"));
    near(door(&s, 11).size().0, 700.0);
    assert_eq!(door(&s, 11).scale, 1000.0);
}

#[test]
fn saved_objects_keep_their_scale() {
    let mut s = room();
    let plain = serde_json::to_value(wall(&s, 1)).unwrap();
    assert!(plain.get("scale").is_none(), "older files stay the same");
    s.apply(&[unit_changed(&[1, 2, 11], 1000.0)]).unwrap();
    let mut t = session();
    let model = s.model();
    t.load(
        model.walls.values().cloned().collect(),
        model.doors.values().cloned().collect(),
    )
    .unwrap();
    assert_eq!(shape(&t, 1).solid, shape(&s, 1).solid);
    assert_eq!(shape(&t, 1).scale, 1000.0);
}

#[test]
fn walls_of_different_scales_can_meet() {
    let mut s = room();
    s.apply(&[unit_changed(&[1, 2, 11], 0.01)]).unwrap();
    // An ordinary wall, drawn after the unit changed, from the corner of the small ones.
    s.apply(&[add_wall(3, [0.04, 0.0], [5.0, 0.0])]).unwrap();
    assert!(area(&shape(&s, 3)) > 4.0 * T);
    assert!(shape(&s, 1).solid.is_some());
}
