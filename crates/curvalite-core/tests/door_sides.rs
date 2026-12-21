//! The side a door opens to and the side its hinges are on, in its shape.

mod common;

use common::*;
use curvalite_core::model::{End, Side};
use curvalite_core::{Door, Edit, Session, Transform};
use opo_engine::Body;
use serde_json::json;

const WAYS: [(Side, End); 4] = [
    (Side::Left, End::Start),
    (Side::Left, End::End),
    (Side::Right, End::Start),
    (Side::Right, End::End),
];

fn set(n: u128, settings: serde_json::Value) -> Edit {
    serde_json::from_value(json!({ "do": "change_doors", "ids": [id(n)], "settings": settings }))
        .unwrap()
}

/// A wall along x with a door in it at 2 m.
fn with_door((opens_to, hinge): (Side, End)) -> Session {
    let mut s = session();
    older_door_style(&mut s);
    let wall = add_wall(1, [0.0, 0.0], [4.0, 0.0]);
    let sides = set(2, json!({ "opens_to": opens_to, "hinge": hinge }));
    s.apply(&[wall, add_door(2, [2.0, 0.0]), sides]).unwrap();
    s
}

/// Where the hinges are and which way the open leaf points, in the world, from the lines of a plan.
fn hinge_and_leaf(s: &Session) -> ([f64; 2], [f64; 2]) {
    let cut = s.cut_lines(1.2).into_iter().find(|c| c.id == id(2));
    let cut = cut.expect("a swing");
    let place = |p: [f64; 3]| {
        let q = cut.frame;
        let (x, y) = (q.x_axis, [-q.x_axis[1], q.x_axis[0]]);
        std::array::from_fn(|i| q.origin[i] + x[i] * p[0] + y[i] * p[1])
    };
    // The leaf is the straight one; the swing is an arc.
    let leaf = cut.lines.iter().find(|l| l.len() == 2).expect("a leaf");
    (place(leaf[0]), place(leaf[1]))
}

#[test]
fn a_door_opens_to_the_side_the_user_chose() {
    for way in WAYS {
        let s = with_door(way);
        let (hinge, tip) = hinge_and_leaf(&s);
        let along = if way.1 == End::Start { -1.0 } else { 1.0 };
        let out = if way.0 == Side::Left { 1.0 } else { -1.0 };
        assert!(
            (hinge[0] - 2.0) * along > 0.3,
            "{way:?}: hinges at {hinge:?}"
        );
        assert!(
            (tip[1] - hinge[1]) * out > 0.4,
            "{way:?}: the leaf goes to {tip:?}"
        );
        assert!(everything(&s).doors[0].not_shown == ["aperture"], "{way:?}");
    }
}

/// The middle of the leaf in the world, across the wall.
fn leaf_aside(s: &Session) -> f64 {
    let door = &everything(s).doors[0];
    let leaf = door
        .parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Leaf"));
    let mut all = Vec::new();
    for part in leaf {
        let Body::Extrusion {
            outer, direction, ..
        } = &part.body
        else {
            panic!("an extrusion")
        };
        for p in outer.0.iter().map(|c| c.points[0][1]) {
            all.extend([p, p + direction[1]]);
        }
    }
    all.iter().sum::<f64>() / all.len() as f64 * door.frame.x_axis[0]
}

#[test]
fn the_closed_leaf_is_on_the_side_it_opens_to() {
    for way in WAYS {
        let aside = leaf_aside(&with_door(way));
        let out = if way.0 == Side::Left { 1.0 } else { -1.0 };
        assert!(aside * out > 0.1, "{way:?}: {aside}");
    }
}

#[test]
fn the_hole_in_the_wall_stays_the_same() {
    let hole = |way| {
        let s = with_door(way);
        assert_eq!(openings(&s, 1), 1);
        area(&shape(&s, 1))
    };
    for way in WAYS {
        assert_eq!(hole(way), hole(WAYS[0]));
    }
}

#[test]
fn a_mirrored_door_is_the_mirror_image() {
    let mut s = with_door(WAYS[0]);
    let (hinge, tip) = hinge_and_leaf(&s);
    let by = Transform::Mirror {
        point: [2.0, 0.0],
        direction: [0.0, 1.0],
    };
    s.apply(&[Edit::Transform {
        ids: vec![id(1), id(2)],
        by,
    }])
    .unwrap();
    let (other_hinge, other_tip) = hinge_and_leaf(&s);
    for (a, b) in [(hinge, other_hinge), (tip, other_tip)] {
        assert!(
            (4.0 - a[0] - b[0]).abs() < 1e-9 && (a[1] - b[1]).abs() < 1e-9,
            "{a:?} {b:?}"
        );
    }
}

fn saved(s: &Session) -> Door {
    door(s, 2)
}

#[test]
fn only_files_with_such_doors_need_this_version() {
    let versions = WAYS.map(|way| saved(&with_door(way)).version);
    // The first and the last are the same door turned round, which older versions make too.
    assert_eq!(versions, [1, 4, 4, 1]);
    let wall = wall(&with_door(WAYS[1]), 1);
    assert_eq!(wall.version, 4);
}

fn base(s: &Session) -> [[f64; 3]; 3] {
    let all = everything(s);
    let door = all.doors.iter().find(|d| d.record.id == id(2)).unwrap();
    door.handles.base.expect("a door has a base")
}

fn dragged(grip: &str, to: [f64; 3]) -> Edit {
    let edit = serde_json::json!({ "do": "move_door", "id": id(2), "to": to, "grip": grip });
    serde_json::from_value(edit).unwrap()
}

fn assert_at(a: [f64; 3], b: [f64; 3]) {
    let is_same = a.iter().zip(b).all(|(a, b)| (a - b).abs() < 1e-9);
    assert!(is_same, "{a:?} is not {b:?}");
}

#[test]
fn the_points_of_the_base_are_the_same_whichever_way_a_door_opens() {
    for way in WAYS {
        let s = with_door(way);
        let door = &everything(&s).doors[0];
        let (at, half) = (door.record.point, door.record.settings.width.unwrap() / 2.0);
        let [left, centre, right] = base(&s);
        assert_at(left, [at[0] - half, 0.0, 0.0]);
        assert_at(centre, [at[0], 0.0, 0.0]);
        assert_at(right, [at[0] + half, 0.0, 0.0]);
        let side = door.handles.opening_side.unwrap();
        assert_eq!(side[1] > 0.0, way.0 == Side::Left, "{way:?}");
    }
}

#[test]
fn a_door_is_moved_by_each_point_of_its_base() {
    for way in WAYS {
        for (i, grip) in ["left", "centre", "right"].into_iter().enumerate() {
            let mut s = with_door(way);
            s.apply(&[dragged(grip, [1.5, 0.1, 0.0])]).unwrap();
            assert_at(base(&s)[i], [1.5, 0.0, 0.0]);
            s.apply(&[
                add_wall(3, [0.0, 5.0], [4.0, 5.0]),
                dragged(grip, [2.5, 5.1, 0.0]),
            ])
            .unwrap();
            assert_at(base(&s)[i], [2.5, 5.0, 0.0]);
            let door = everything(&s).doors[0].record.clone();
            assert_eq!(door.host.unwrap().wall, id(3));
            assert_eq!((door.settings.opens_to, door.settings.hinge), way);
        }
    }
}

/// The drag starts where the point is, so a drag to that place moves nothing.
#[test]
fn a_point_of_the_base_is_where_the_drag_puts_it_also_for_a_free_door_with_an_offset() {
    let mut s = with_door(WAYS[1]);
    let offset = serde_json::json!({ "do": "change_doors", "ids": [id(2)], "settings":
        { "alignment": "exterior", "alignment_offset": 0.05, "elevation": 0.2, "horizontal_alignment": "left" } });
    s.apply(&[serde_json::from_value(offset).unwrap()]).unwrap();
    for to in [[2.0, 3.0, 0.2], [3.0, 4.0, 0.2]] {
        for (i, grip) in ["left", "centre", "right"].into_iter().enumerate() {
            s.apply(&[dragged(grip, to)]).unwrap();
            assert_at(base(&s)[i], to);
        }
    }
}
