//! What a review of join3 found about openings in slabs, kept as the rules that they broke.

mod common;

use common::*;
use curvalite_core::model::{DoorKind, VERSION_OF_LOOKS};
use curvalite_core::{Edit, Session, Transform};
use serde_json::{Value as Json, json};

const SLAB: u128 = 1;
const OPENING: u128 = 2;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn slab_with_opening() -> Session {
    slab_with("opening")
}

/// The same slab with an opening, a door or a window of 2 m by 1 m in it.
fn slab_with(kind: &str) -> Session {
    let mut s = session();
    s.apply(&[edit(json!({ "do": "add_slab", "id": id(SLAB),
        "outline": { "kind": "area", "area": { "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]], "holes": [] } },
        "settings": {} }))])
    .unwrap();
    let model = s.model();
    let (change, mut style, kind_of) = match kind {
        "door" => (
            "change_door_style",
            json!(model.door_styles[0]),
            DoorKind::Door,
        ),
        "window" => {
            let found = model.window_styles.iter().find(|w| w.name == "One leaf");
            (
                "change_window_style",
                json!(found.unwrap()),
                DoorKind::Window,
            )
        }
        _ => (
            "change_opening_style",
            json!(model.opening_styles[0]),
            DoorKind::Opening,
        ),
    };
    style["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": true, "roofs": false });
    let name = style["name"].clone();
    s.apply(&[edit(json!({ "do": change, "name": name, "style": style }))])
        .unwrap();
    let mut settings = json!(kind_of.starting_settings());
    settings["style"] = name;
    // 2 m by 1 m, on the part of the slab between y = 4 and y = 5. A door is not so wide: 1 m by 2 m.
    let (right, far) = if kind == "door" {
        (5.0, 6.0)
    } else {
        (6.0, 5.0)
    };
    let corners = [
        [4.0, 4.0, 0.0],
        [right, 4.0, 0.0],
        [right, far, 0.0],
        [4.0, far, 0.0],
    ];
    s.apply(&[edit(
        json!({ "do": "add_door_from_curve", "id": id(OPENING), "kind": kind,
        "corners": corners, "settings": settings }),
    )])
    .unwrap();
    assert!(door(&s, OPENING).slab.is_some());
    s
}

/// The middle of the hole of the opening in plan, from what its record says.
fn hole_middle(s: &Session) -> [f64; 2] {
    let d = door(s, OPENING);
    let (_, height) = d.size();
    let left = [-d.direction[1], d.direction[0]];
    [
        d.point[0] + left[0] * height / 2.0,
        d.point[1] + left[1] * height / 2.0,
    ]
}

fn slab_area(s: &Session) -> f64 {
    s.shapes(&[id(SLAB)]).unwrap().slabs[0].area
}

fn near(a: [f64; 2], b: [f64; 2]) -> bool {
    (a[0] - b[0]).abs() < 1e-6 && (a[1] - b[1]).abs() < 1e-6
}

/// Mirroring the slab and its opening must put the hole at the mirror image of where it was (5, 4.5 about the line y = 0 is
/// (5, -4.5)). The opening's record keeps its base, its direction and its depth to the left, and the mirror turns the left
/// the other way, so the hole is a whole depth off its place, and the opening may leave its slab.
#[test]
fn a_mirrored_slab_with_its_opening_has_the_hole_at_the_mirror_image_of_where_it_was() {
    let mut s = slab_with_opening();
    assert!(near(hole_middle(&s), [5.0, 4.5]));
    s.apply(&[Edit::Transform {
        ids: vec![id(SLAB), id(OPENING)],
        by: Transform::Mirror {
            point: [0.0, 0.0],
            direction: [1.0, 0.0],
        },
    }])
    .unwrap();
    assert!(
        near(hole_middle(&s), [5.0, -4.5]),
        "the hole is at {:?}",
        hole_middle(&s)
    );
}

/// The same with the slab alone selected: the opening goes where the slab goes.
#[test]
fn a_mirrored_slab_alone_takes_its_opening_to_the_mirror_image_of_the_hole() {
    let mut s = slab_with_opening();
    s.apply(&[Edit::Transform {
        ids: vec![id(SLAB)],
        by: Transform::Mirror {
            point: [20.0, 0.0],
            direction: [0.0, 1.0],
        },
    }])
    .unwrap();
    // The mirror image of (5, 4.5) about x = 20 is (35, 4.5).
    assert!(
        near(hole_middle(&s), [35.0, 4.5]),
        "the hole is at {:?}",
        hole_middle(&s)
    );
}

/// Copying a slab with its opening a little way (3 m) leaves the copied opening in the ORIGINAL slab, because the copy keeps the
/// id of the slab that it lay in and that slab still covers it: the original gets two holes and the copy none.
#[test]
fn a_copied_opening_lies_in_the_copy_of_its_slab_also_when_the_copy_overlaps_the_original() {
    let mut s = slab_with_opening();
    let whole = 100.0;
    s.apply(&[Edit::Copy {
        ids: vec![(id(SLAB), id(11)), (id(OPENING), id(12))],
        by: Transform::Move {
            by: [0.0, 3.0, 0.0],
        },
    }])
    .unwrap();
    let hosted_by = door(&s, 12).slab.map(|h| h.slab);
    assert_eq!(
        hosted_by,
        Some(id(11)),
        "the copy of the opening lies in the copy of the slab"
    );
    let areas: Vec<f64> = s
        .shapes(&[id(SLAB), id(11)])
        .unwrap()
        .slabs
        .iter()
        .map(|a| a.area)
        .collect();
    assert!(
        areas.iter().all(|a| (a - (whole - 2.0)).abs() < 1e-6),
        "{areas:?}"
    );
}

/// A vertical stretch of a slab with its opening must leave the hole as large in plan as it was: the depth of the hole is
/// a distance in plan, but the stretch scales it with the height of a door.
#[test]
fn stretching_a_slab_upwards_keeps_the_hole_as_large_in_plan() {
    let mut s = slab_with_opening();
    let before = slab_area(&s);
    s.apply(&[Edit::Transform {
        ids: vec![id(SLAB), id(OPENING)],
        by: Transform::Scale {
            centre: [0.0, 0.0, 0.0],
            direction: [0.0, 0.0, 1.0],
            factor: 2.0,
        },
    }])
    .unwrap();
    assert!(
        (door(&s, OPENING).hole_area() - 2.0).abs() < 1e-9,
        "hole area {}",
        door(&s, OPENING).hole_area()
    );
    assert!(
        (slab_area(&s) - before).abs() < 1e-6,
        "{} {}",
        before,
        slab_area(&s)
    );
}

/// A wall made after 0.1.2 must not change what version the walls of the file have: one slab added with 0.1.3 raises every wall and
/// door of the model to the version that 0.1.2 refuses, though nothing in them is new.
#[test]
fn adding_a_slab_leaves_the_version_of_a_wall_as_it_was() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    let before = wall(&s, 1).version;
    s.apply(&[edit(json!({ "do": "add_slab", "id": id(50),
        "outline": { "kind": "rectangle", "from": [0, 5], "to": [4, 8], "along": [1, 0] }, "settings": {} }))])
    .unwrap();
    assert!(wall(&s, 1).version <= VERSION_OF_LOOKS.max(before));
    assert_eq!(wall(&s, 1).version, before, "the wall was not changed");
}

fn transform(s: &mut Session, ids: &[u128], by: Transform) {
    let ids = ids.iter().map(|n| id(*n)).collect();
    s.apply(&[Edit::Transform { ids, by }]).unwrap();
}

/// The corners of the shape of the opening in the plan, from its record.
fn ring_of(s: &Session) -> Vec<[f64; 2]> {
    let d = door(s, OPENING);
    let left = [-d.direction[1], d.direction[0]];
    d.shape
        .clone()
        .expect("a shape from a curve")
        .iter()
        .map(|p| {
            [
                d.point[0] + d.direction[0] * p[0] + left[0] * p[1],
                d.point[1] + d.direction[1] * p[0] + left[1] * p[1],
            ]
        })
        .collect()
}

/// The corners of the hole of the opening in the plan, as the slab loses them.
fn bounds_of_hole(s: &Session) -> ([f64; 2], [f64; 2]) {
    let ring = ring_of(s);
    let range = |i: usize| {
        ring.iter()
            .map(|p| p[i])
            .fold([f64::MAX, f64::MIN], |[l, h], v| [l.min(v), h.max(v)])
    };
    (range(0), range(1))
}

#[test]
fn a_rotated_slab_with_its_opening_turns_the_hole_about_the_same_point() {
    for (angle, expect) in [
        (90.0, [-4.5, 5.0]),
        (180.0, [-5.0, -4.5]),
        (-90.0, [4.5, -5.0]),
    ] {
        let mut s = slab_with_opening();
        transform(
            &mut s,
            &[SLAB, OPENING],
            Transform::Rotate {
                centre: [0.0, 0.0],
                angle,
            },
        );
        assert!(
            near(hole_middle(&s), expect),
            "{angle}: {:?}",
            hole_middle(&s)
        );
        assert!((slab_area(&s) - 98.0).abs() < 1e-6);
    }
}

#[test]
fn a_rotated_slab_alone_takes_its_opening_with_it() {
    let mut s = slab_with_opening();
    transform(
        &mut s,
        &[SLAB],
        Transform::Rotate {
            centre: [0.0, 0.0],
            angle: 90.0,
        },
    );
    assert!(near(hole_middle(&s), [-4.5, 5.0]));
    assert!((slab_area(&s) - 98.0).abs() < 1e-6);
}

#[test]
fn a_slab_stretched_in_plan_takes_its_hole_as_stretched() {
    let mut s = slab_with_opening();
    transform(
        &mut s,
        &[SLAB, OPENING],
        Transform::Scale {
            centre: [0.0, 0.0, 0.0],
            direction: [1.0, 0.0, 0.0],
            factor: 2.0,
        },
    );
    assert!((door(&s, OPENING).hole_area() - 4.0).abs() < 1e-9);
    assert!(
        (slab_area(&s) - (200.0 - 4.0)).abs() < 1e-6,
        "{}",
        slab_area(&s)
    );
    let mut s = slab_with_opening();
    transform(
        &mut s,
        &[SLAB, OPENING],
        Transform::Scale {
            centre: [0.0, 0.0, 0.0],
            direction: [0.0, 1.0, 0.0],
            factor: 3.0,
        },
    );
    assert!((door(&s, OPENING).hole_area() - 6.0).abs() < 1e-9);
    assert!(
        (slab_area(&s) - (300.0 - 6.0)).abs() < 1e-6,
        "{}",
        slab_area(&s)
    );
    assert!(near(hole_middle(&s), [5.0, 13.5]));
}

#[test]
fn a_slab_moved_with_its_opening_keeps_the_hole_in_it() {
    let mut s = slab_with_opening();
    transform(
        &mut s,
        &[SLAB, OPENING],
        Transform::Move {
            by: [7.0, -3.0, 0.0],
        },
    );
    assert!(near(hole_middle(&s), [12.0, 1.5]));
    assert!((slab_area(&s) - 98.0).abs() < 1e-6);
}

#[test]
fn a_mirrored_opening_with_a_shape_of_its_own_is_cut_as_its_mirror_image() {
    let mut s = session();
    s.apply(&[edit(json!({ "do": "add_slab", "id": id(SLAB),
        "outline": { "kind": "area", "area": { "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]], "holes": [] } },
        "settings": {} }))])
    .unwrap();
    let mut style = json!(s.model().opening_styles[0]);
    style["goes_into"]["slabs"] = json!(true);
    s.apply(&[edit(
        json!({ "do": "change_opening_style", "name": "Standard", "style": style }),
    )])
    .unwrap();
    let mut settings = json!(curvalite_core::model::DoorKind::Opening.starting_settings());
    settings["style"] = json!("Standard");
    // An L: 2 m by 2 m with the top right corner taken away.
    s.apply(&[edit(json!({ "do": "add_door_from_curve", "id": id(OPENING), "kind": "opening",
        "corners": [[2.0, 2.0, 0.0], [4.0, 2.0, 0.0], [4.0, 3.0, 0.0], [3.0, 3.0, 0.0], [3.0, 4.0, 0.0], [2.0, 4.0, 0.0]],
        "settings": settings }))])
    .unwrap();
    let area = slab_area(&s);
    assert!((area - 97.0).abs() < 1e-6, "{area}");
    transform(
        &mut s,
        &[SLAB, OPENING],
        Transform::Mirror {
            point: [20.0, 0.0],
            direction: [0.0, 1.0],
        },
    );
    assert!((slab_area(&s) - 97.0).abs() < 1e-6, "{}", slab_area(&s));
    // The corner that was missing at the top right is now missing at the top left: the hole has a point at (36, 3).
    let (x, y) = bounds_of_hole(&s);
    assert!(
        x[0] > 35.9 && x[1] < 38.1 && y[0] > 1.9 && y[1] < 4.1,
        "{x:?} {y:?}"
    );
    let ring = ring_of(&s);
    assert!(ring.iter().any(|p| near(*p, [36.0, 3.0])), "{ring:?}");
}

#[test]
fn copying_a_slab_with_several_openings_gives_each_copy_its_own_in_the_copy() {
    let mut s = slab_with_opening();
    let mut settings = json!(curvalite_core::model::DoorKind::Opening.starting_settings());
    settings["style"] = json!("Standard");
    s.apply(&[edit(json!({ "do": "add_door_from_curve", "id": id(3), "kind": "opening",
        "corners": [[1.0, 1.0, 0.0], [2.0, 1.0, 0.0], [2.0, 2.0, 0.0], [1.0, 2.0, 0.0]], "settings": settings }))])
    .unwrap();
    s.apply(&[Edit::Copy {
        ids: vec![(id(SLAB), id(11)), (id(OPENING), id(12)), (id(3), id(13))],
        by: Transform::Move {
            by: [0.0, 3.0, 0.0],
        },
    }])
    .unwrap();
    for n in [12, 13] {
        assert_eq!(door(&s, n).slab.map(|h| h.slab), Some(id(11)));
    }
    for n in [SLAB, 11] {
        let area = s.shapes(&[id(n)]).unwrap().slabs[0].area;
        assert!((area - 97.0).abs() < 1e-6, "{area}");
    }
}

#[test]
fn copying_only_the_opening_leaves_the_slab_with_two_holes_where_they_are() {
    let mut s = slab_with_opening();
    s.apply(&[Edit::Copy {
        ids: vec![(id(OPENING), id(12))],
        by: Transform::Move {
            by: [0.0, 3.0, 0.0],
        },
    }])
    .unwrap();
    assert_eq!(door(&s, 12).slab.map(|h| h.slab), Some(id(SLAB)));
    assert!((slab_area(&s) - 96.0).abs() < 1e-6, "{}", slab_area(&s));
}

#[test]
fn an_opening_in_a_slab_cannot_be_made_into_an_array_along_a_wall() {
    let mut s = slab_with_opening();
    let result = s.apply(&[edit(json!({ "do": "array_openings", "ids": [id(OPENING)],
        "new_ids": [id(20), id(21)], "along": { "count": 2, "distance": 1.0 }, "up": { "count": 1, "distance": 0.0 } }))]);
    assert!(result.is_err());
    assert!(!s.model().doors.contains_key(&id(20)));
}

#[test]
fn a_file_of_another_unit_has_the_hole_scaled_with_its_slab() {
    let mut s = slab_with_opening();
    s.apply(&[edit(
        json!({ "do": "change_unit", "ids": [id(SLAB), id(OPENING)], "factor": 2.0 }),
    )])
    .unwrap();
    let area = slab_area(&s);
    assert!((area - 4.0 * 98.0).abs() < 1e-6, "{area}");
}

/// The hand test of 0.1.3 found that a slab was whole again, walls and all, as soon as it had an opening.
#[test]
fn walls_still_cut_a_slab_that_has_an_opening() {
    for kind in ["opening", "door", "window"] {
        walls_cut_the_slab_with(slab_with(kind));
    }
}

fn walls_cut_the_slab_with(mut s: Session) {
    let volume = |s: &Session| {
        let slab = s.shapes(&[id(SLAB)]).unwrap().slabs.remove(0);
        (slab.solid.unwrap().volume(), slab.parts.len())
    };
    let (with_hole, _) = volume(&s);
    // One wall beside the hole and one that crosses it, both through the slab.
    s.apply(&[
        styled(3, "Outside wall 350 mm", [0.0, 8.0], [10.0, 8.0]),
        styled(4, "Outside wall 350 mm", [5.0, 1.0], [5.0, 7.0]),
        Edit::Transform {
            ids: vec![id(3), id(4)],
            by: Transform::Move {
                by: [0.0, 0.0, -1.0],
            },
        },
    ])
    .unwrap();
    let (cut, parts) = volume(&s);
    assert!(parts > 0 && cut < with_hole - 0.1, "{cut} of {with_hole}");
    // Without the opening the slab is closed again, and the walls still cut it.
    s.apply(&[Edit::Delete {
        ids: vec![id(OPENING)],
    }])
    .unwrap();
    let (closed, parts) = volume(&s);
    assert!(parts > 0 && closed > cut + 0.1, "{closed} and {cut}");
}
