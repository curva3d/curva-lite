//! Openings: every row of docs/behaviour/02-openings.md that the core decides, and their records.

mod common;

use common::*;
use curvalite_core::hosting::DoorSide;
use curvalite_core::model::{Depth, DoorKind, DoorSettings, Horizontal, Vertical};
use curvalite_core::preview::solid_lines;
use curvalite_core::{Door, Edit, Session, Transform, Wall};
use opo_engine::Body;
use serde_json::{Value, json};

const WALL: u128 = 1;
const OPENING: u128 = 21;

fn add_opening(n: u128, at: [f64; 2]) -> Edit {
    Edit::AddDoor {
        id: id(n),
        kind: DoorKind::Opening,
        at: [at[0], at[1], 0.0],
        direction: None,
        opens_towards: None,
        snap: None,
        seen: None,
        hidden: Vec::new(),
        // The size that the tests calculate with, whatever a new one starts with.
        settings: DoorSettings {
            height: Some(2.1),
            ..DoorKind::Opening.starting_settings()
        },
    }
}

/// A 4 m wall along x with an opening in the middle.
fn drawn() -> Session {
    let mut s = session();
    s.apply(&[
        add_wall(WALL, [0.0, 0.0], [4.0, 0.0]),
        add_opening(OPENING, [2.0, 0.1]),
    ])
    .unwrap();
    s
}

fn change(values: Value) -> Edit {
    Edit::ChangeDoors {
        ids: vec![id(OPENING)],
        settings: values.as_object().unwrap().clone(),
    }
}

fn moved(n: u128, by: [f64; 3]) -> Edit {
    Edit::Transform {
        ids: vec![id(n)],
        by: Transform::Move { by },
    }
}

/// The corners of the box around each hole, in the wall's frame.
fn holes(s: &Session, wall: u128) -> Vec<[[f64; 3]; 2]> {
    let Some(Body::Difference { minus, .. }) = shape(s, wall).solid else {
        return Vec::new();
    };
    let corners = |hole: &Body| {
        let mut lines = Vec::new();
        solid_lines(hole, &mut lines, &mut Vec::new());
        let mut found = [[f64::INFINITY; 3], [f64::NEG_INFINITY; 3]];
        for p in lines.iter().flatten() {
            for (axis, value) in p.iter().enumerate() {
                found[0][axis] = found[0][axis].min(*value);
                found[1][axis] = found[1][axis].max(*value);
            }
        }
        found
    };
    minus.iter().map(corners).collect()
}

fn near(a: &[f64], b: &[f64]) {
    let same = a.iter().zip(b).all(|(x, y)| (x - y).abs() < 1e-9);
    assert!(a.len() == b.len() && same, "{a:?} is not {b:?}");
}

/// The only hole of the wall: from and to along the wall, and its bottom and top.
fn assert_hole(s: &Session, expected: [f64; 4]) {
    let all = holes(s, WALL);
    assert_eq!(all.len(), 1);
    let [low, high] = all[0];
    near(&[low[0], high[0], low[2], high[2]], &expected);
}

#[test]
fn an_opening_cuts_its_wall_right_through() {
    let s = drawn();
    assert_hole(&s, [1.55, 2.45, 0.0, 2.1]);
    let [low, high] = holes(&s, WALL)[0];
    assert!(low[1] < -0.15 && high[1] > 0.15, "{low:?} {high:?}");
    let opening = everything(&s).doors.remove(0);
    assert!(opening.in_wall && opening.parts.is_empty());
    assert!(opening.not_shown.is_empty());
    assert_eq!(opening.handles.opening_side, None);
    // Its edges are on both faces of the wall.
    let faces: Vec<f64> = opening.outline.iter().map(|line| line[0][1]).collect();
    assert_eq!(faces.len(), 2);
    near(
        &[faces[0].min(faces[1]), faces[0].max(faces[1])],
        &[-0.15, 0.15],
    );
    for line in &opening.outline {
        assert_eq!(line.len(), 5);
        assert_eq!(line.first(), line.last());
    }
}

#[test]
fn the_hole_moves_with_the_opening() {
    let mut s = drawn();
    s.apply(&[moved(OPENING, [1.0, 0.0, 0.0])]).unwrap();
    assert_hole(&s, [2.55, 3.45, 0.0, 2.1]);
    s.apply(&[moved(OPENING, [0.0, 0.0, 0.5])]).unwrap();
    assert_hole(&s, [2.55, 3.45, 0.5, 2.6]);
    s.apply(&[moved(OPENING, [0.0, 0.0, 3.0])]).unwrap();
    assert_eq!(openings(&s, WALL), 0, "above the wall");
    s.apply(&[moved(OPENING, [0.0, 0.0, -3.5])]).unwrap();
    s.apply(&[moved(OPENING, [0.0, 5.0, 0.0])]).unwrap();
    assert_eq!(openings(&s, WALL), 0, "away from the wall");
    let free = everything(&s).doors.remove(0);
    assert!(!free.in_wall && free.outline.len() == 2);
}

#[test]
fn deleting_closes_the_hole_and_a_wall_takes_its_openings() {
    let mut s = drawn();
    s.apply(&[Edit::Delete {
        ids: vec![id(OPENING)],
    }])
    .unwrap();
    assert_eq!(openings(&s, WALL), 0);
    let mut s = drawn();
    let c = s
        .apply(&[Edit::Delete {
            ids: vec![id(WALL)],
        }])
        .unwrap();
    assert!(c.removed.contains(&id(OPENING)));
}

#[test]
fn each_side_can_be_dragged_and_the_opposite_side_stays() {
    let sides = [
        (DoorSide::Start, [1.0, 0.0, 9.0], [1.0, 2.45, 0.3, 2.4]),
        (DoorSide::End, [3.0, 0.0, 9.0], [1.0, 3.0, 0.3, 2.4]),
        (DoorSide::Top, [9.0, 0.0, 2.2], [1.0, 3.0, 0.3, 2.2]),
        (DoorSide::Bottom, [9.0, 0.0, 0.1], [1.0, 3.0, 0.1, 2.2]),
    ];
    // Where the insertion point is in the hole makes no difference.
    for (across, up) in [
        (Horizontal::Left, Vertical::Bottom),
        (Horizontal::Centre, Vertical::Top),
        (Horizontal::Right, Vertical::Top),
    ] {
        let mut s = session();
        let mut opening = add_opening(OPENING, [2.0, 0.0]);
        if let Edit::AddDoor { at, settings, .. } = &mut opening {
            (settings.horizontal_alignment, settings.vertical_alignment) = (across, up);
            settings.elevation = if up == Vertical::Top { 2.4 } else { 0.3 };
            at[0] = match across {
                Horizontal::Left => 1.55,
                Horizontal::Centre => 2.0,
                Horizontal::Right => 2.45,
            };
        }
        s.apply(&[add_wall(WALL, [0.0, 0.0], [4.0, 0.0]), opening])
            .unwrap();
        assert_hole(&s, [1.55, 2.45, 0.3, 2.4]);
        for (side, to, expected) in sides {
            let edit = Edit::MoveDoorSide {
                id: id(OPENING),
                side,
                to,
            };
            s.apply(&[edit]).unwrap();
            assert_hole(&s, expected);
            let handles = everything(&s).doors[0].handles.sides.clone().unwrap();
            let [from, to, bottom, top] = expected;
            let (middle, level) = ((from + to) / 2.0, (bottom + top) / 2.0);
            near(&handles.start, &[from, 0.0, level]);
            near(&handles.end, &[to, 0.0, level]);
            near(&handles.top, &[middle, 0.0, top]);
            near(&handles.bottom, &[middle, 0.0, bottom]);
        }
    }
}

#[test]
fn a_side_cannot_pass_the_opposite_side() {
    let mut s = drawn();
    let before = s.model().clone();
    for (side, to) in [
        (DoorSide::Start, [2.5, 0.0, 0.0]),
        (DoorSide::End, [1.5, 0.0, 0.0]),
        (DoorSide::Top, [0.0, 0.0, -0.1]),
        (DoorSide::Bottom, [0.0, 0.0, 2.1]),
    ] {
        let id = id(OPENING);
        assert!(s.apply(&[Edit::MoveDoorSide { id, side, to }]).is_err());
    }
    assert_eq!(s.model(), &before);
}

#[test]
fn a_free_opening_is_dragged_along_its_own_direction() {
    let mut s = session();
    let mut opening = add_opening(OPENING, [0.0, 0.0]);
    if let Edit::AddDoor { direction, .. } = &mut opening {
        *direction = Some([0.0, 1.0]);
    }
    s.apply(&[opening]).unwrap();
    s.apply(&[Edit::MoveDoorSide {
        id: id(OPENING),
        side: DoorSide::End,
        to: [5.0, 1.45, 0.0],
    }])
    .unwrap();
    let d = door(&s, OPENING);
    near(&[d.size().0, d.point[0], d.point[1]], &[1.9, 0.0, 0.5]);
}

#[test]
fn openings_and_doors_may_overlap() {
    let mut s = drawn();
    s.apply(&[add_opening(22, [2.5, 0.0]), add_door(11, [1.5, 0.0])])
        .unwrap();
    assert_eq!(openings(&s, WALL), 3);
}

#[test]
fn a_cut_depth_starts_at_the_aligned_face() {
    let mut s = drawn();
    let depth = |s: &Session| {
        let [low, high] = holes(s, WALL)[0];
        [low[1].max(-0.15), high[1].min(0.15)]
    };
    s.apply(&[change(json!({"cut_depth": 0.1, "alignment": "exterior"}))])
        .unwrap();
    near(&depth(&s), &[0.05, 0.15]);
    s.apply(&[change(json!({"alignment_offset": -0.05}))])
        .unwrap();
    near(&depth(&s), &[0.0, 0.15]);
    s.apply(&[change(
        json!({"alignment": "interior", "alignment_offset": 0}),
    )])
    .unwrap();
    near(&depth(&s), &[-0.15, -0.05]);
    // The mirror image of a wall has it on the same side of the room.
    let mirror = Transform::Mirror {
        point: [0.0, 0.0],
        direction: [1.0, 0.0],
    };
    s.apply(&[Edit::Transform {
        ids: vec![id(WALL)],
        by: mirror,
    }])
    .unwrap();
    near(&depth(&s), &[0.05, 0.15]);
    assert_eq!(door(&s, OPENING).settings.alignment, Depth::Exterior);
    // Deeper than the wall is right through it.
    s.apply(&[change(json!({"cut_depth": 5}))]).unwrap();
    near(&depth(&s), &[-0.15, 0.15]);
    // A hollow in the middle of a wall cannot be made.
    s.apply(&[change(json!({"cut_depth": 0.1, "alignment": "centre"}))])
        .unwrap();
    near(&depth(&s), &[-0.15, 0.15]);
    assert_eq!(everything(&s).doors[0].not_shown, ["cut_depth"]);
}

#[test]
fn an_opening_goes_with_its_wall() {
    let mut s = drawn();
    let before = shape(&s, WALL).solid;
    for by in [
        Transform::Move {
            by: [1.0, 2.0, 3.0],
        },
        Transform::Rotate {
            centre: [5.0, 5.0],
            angle: 30.0,
        },
    ] {
        let ids = vec![id(WALL)];
        let c = s.apply(&[Edit::Transform { ids, by }]).unwrap();
        assert!(!c.doors[0].shape_changed);
    }
    assert_eq!(shape(&s, WALL).solid, before);
    s.apply(&[Edit::Copy {
        ids: vec![(id(WALL), id(2)), (id(OPENING), id(22))],
        by: Transform::Move {
            by: [0.0, 9.0, 0.0],
        },
    }])
    .unwrap();
    assert_eq!((openings(&s, WALL), openings(&s, 2)), (1, 1));
    assert_eq!(door(&s, 22).kind, DoorKind::Opening);
}

#[test]
fn another_unit_makes_an_opening_larger() {
    let mut s = drawn();
    let before = shape(&s, WALL).solid;
    let ids = vec![id(WALL), id(OPENING)];
    let c = s
        .apply(&[Edit::ChangeUnit {
            ids,
            factor: 1000.0,
        }])
        .unwrap();
    assert_eq!(shape(&s, WALL).solid, before);
    assert_eq!(c.doors[0].scale, 1000.0);
    assert!(c.problems[0].message.contains("an opening"));
}

#[test]
fn the_record_has_only_what_an_opening_has() {
    let mut s = drawn();
    for name in ["opens_to", "aperture", "maximum_aperture", "hinge"] {
        let error = s.apply(&[change(json!({name: "right"}))]).unwrap_err();
        assert!(error.0.contains("no setting named"), "{error}");
    }
    let record = serde_json::to_value(door(&s, OPENING)).unwrap();
    assert_eq!(record["kind"], "opening");
    let names: Vec<&String> = record["settings"].as_object().unwrap().keys().collect();
    let expected = [
        "name",
        "description",
        "tag",
        "profile",
        "width",
        "height",
        "cut_depth",
        "alignment",
        "alignment_offset",
        "horizontal_alignment",
        "vertical_alignment",
        "elevation",
        "link_to_level",
        "plan_visibility",
        "plan_cut",
        "plan_cut_height",
    ];
    assert_eq!(names, expected);
    let read: Door = serde_json::from_value(record).unwrap();
    assert_eq!(read, door(&s, OPENING));
}

/// Curva Lite 0.1 reads version 1 only. It does not know openings, so it must leave everything
/// in such a model alone.
#[test]
fn a_model_with_an_opening_needs_a_newer_version() {
    let mut s = session();
    older_door_style(&mut s);
    s.apply(&[
        add_wall(WALL, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [0.0, 5.0], [4.0, 5.0]),
        add_door(11, [2.0, 5.0]),
    ])
    .unwrap();
    let versions = |s: &Session| {
        let m = s.model();
        let walls = m.walls.values().map(|w| w.version);
        walls
            .chain(m.doors.values().map(|d| d.version))
            .collect::<Vec<_>>()
    };
    assert_eq!(versions(&s), [1, 1, 1]);
    let c = s.apply(&[add_opening(OPENING, [2.0, 0.0])]).unwrap();
    assert_eq!(versions(&s), [2, 2, 2, 2]);
    // All records are written again, and no other shape.
    assert_eq!((c.walls.len(), c.doors.len()), (2, 2));
    assert!(!c.walls[1].shape_changed);
    s.apply(&[moved(OPENING, [0.0, 2.0, 0.0])]).unwrap();
    assert_eq!(versions(&s), [2, 2, 2, 2], "a free one too");
    s.apply(&[Edit::Delete {
        ids: vec![id(OPENING)],
    }])
    .unwrap();
    assert_eq!(versions(&s), [1, 1, 1]);
}
#[test]
fn a_wall_from_a_version_after_this_one_is_still_refused() {
    let mut w = Wall::new(id(WALL), [0.0, 0.0], [4.0, 0.0]);
    w.version = curvalite_core::versions::WALL_STEPPED + 1;
    let error = session().load(vec![w], Vec::new()).unwrap_err();
    assert!(error.0.contains("newer version"));
}

#[test]
fn records_from_before_openings_open_as_they_were() {
    // Such a version ignored that a door opens to the right, so it must not read this one again.
    for (side, version) in [("left", 1), ("right", 4)] {
        assert_opens_as_it_was(side, version);
    }
}

fn assert_opens_as_it_was(side: &str, version: u32) {
    let w = json!({"version": 1, "id": id(WALL), "start": [0, 0], "end": [4, 0], "settings": {}});
    let d = json!({"version": 1, "id": id(11), "point": [2, 0, 0], "direction": [1, 0],
        "host": {"wall": id(WALL), "at": 2}, "settings": {"width": 0.8, "opens_to": side}});
    let mut s = session();
    let walls = vec![serde_json::from_value(w).unwrap()];
    s.load(walls, vec![serde_json::from_value(d).unwrap()])
        .unwrap();
    assert_eq!(openings(&s, WALL), 1);
    assert_eq!(door(&s, 11).kind, DoorKind::Door);
    let saved = serde_json::to_value(door(&s, 11)).unwrap();
    assert!(saved.get("kind").is_none());
    assert_eq!(
        (&saved["version"], &saved["settings"]["opens_to"]),
        (&json!(version), &json!(side))
    );
    assert_eq!(wall(&s, WALL).version, version);
}

/// Area and volume are shown for an opening: width times height, and that as deep as the wall or the cut depth.
#[test]
fn an_opening_shows_its_area_and_the_volume_it_takes_from_its_wall() {
    let mut s = drawn();
    let shown = |s: &Session| {
        let o = s.shapes(&[id(OPENING)]).unwrap().doors.remove(0);
        (o.area, o.volume)
    };
    let (area, volume) = shown(&s);
    near(&[area, volume], &[0.9 * 2.1, 0.9 * 2.1 * 0.3]);
    s.apply(&[change(json!({"cut_depth": 0.1}))]).unwrap();
    near(&[shown(&s).1], &[0.9 * 2.1 * 0.1]);
    s.apply(&[change(json!({"cut_depth": null, "width": 1.0}))])
        .unwrap();
    near(&[shown(&s).0], &[2.1]);
    // Away from walls it takes nothing out.
    let mut free = session();
    free.apply(&[add_opening(OPENING, [2.0, 0.1])]).unwrap();
    let o = free.shapes(&[id(OPENING)]).unwrap().doors.remove(0);
    near(&[o.area, o.volume], &[0.9 * 2.1, 0.0]);
}
