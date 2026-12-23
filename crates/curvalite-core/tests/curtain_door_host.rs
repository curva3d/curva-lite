//! A door or window can name the curtain wall it lies in. Doors without one save exactly as they did before.

mod common;

use common::curtain::{curtain, edit, made, pieces, shape};
use common::id;
use curvalite_core::door::{CurtainHost, Door, DoorKind};
use curvalite_core::{Edit, Session};
use serde_json::json;

fn a_door() -> Door {
    Door::new(id(1), DoorKind::Door, [1.0, 0.0, 0.0], [1.0, 0.0])
}

#[test]
fn a_door_without_a_curtain_host_saves_as_before() {
    let saved = serde_json::to_value(a_door()).unwrap();
    assert!(
        saved.get("curtain").is_none(),
        "a door with no curtain wall writes no curtain record"
    );
}

#[test]
fn an_older_record_has_no_curtain_host() {
    let saved = serde_json::to_value(a_door()).unwrap();
    let door: Door = serde_json::from_value(saved).unwrap();
    assert!(door.curtain.is_none());
}

#[test]
fn a_curtain_host_is_saved_and_comes_back() {
    let mut door = a_door();
    door.curtain = Some(CurtainHost {
        curtain_wall: id(7),
        at: 2.5,
    });
    let saved = serde_json::to_value(&door).unwrap();
    assert_eq!(
        saved["curtain"],
        json!({ "curtain_wall": id(7), "at": 2.5 })
    );
    let back: Door = serde_json::from_value(saved).unwrap();
    assert_eq!(back.curtain, door.curtain);
}

/// The middles, along the wall, of its mullions in order.
fn mullions(s: &Session) -> Vec<f64> {
    let mut xs: Vec<f64> = pieces(&shape(s, 1))
        .iter()
        .filter(|p| p.material == "aluminium" && p.is_upright())
        .map(|p| (p.low[0] + p.high[0]) / 2.0)
        .collect();
    xs.sort_by(f64::total_cmp);
    xs.dedup_by(|a, b| (*a - *b).abs() < 1e-6);
    xs
}

/// A door 2.1 m high at `x` in curtain wall 1, with its curtain record.
fn door_in_wall(s: &mut Session, x: f64, width: f64) {
    s.apply(&[
        edit(json!({ "do": "add_door", "id": id(20), "kind": "door", "at": [x, 0.0, 0.0] })),
        edit(json!({ "do": "change_doors", "ids": [id(20)], "settings": { "width": width, "height": 2.1, "elevation": 0.0 } })),
        edit(json!({ "do": "set_door_curtain", "id": id(20), "curtain": { "curtain_wall": id(1), "at": x } })),
    ])
    .unwrap();
}

#[test]
fn a_door_over_a_mullion_cuts_the_curtain_wall() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    let xs = mullions(&s);
    assert!(xs.len() >= 2, "the wall has mullions to put the door over");
    let before = shape(&s, 1).volume;
    door_in_wall(&mut s, xs[1], 0.9);
    assert!(shape(&s, 1).volume < before - 1e-9);
    // The mullion the door crosses is shortened: what is left of it stands above the door's head.
    let above = pieces(&shape(&s, 1)).iter().any(|p| {
        p.material == "aluminium"
            && ((p.low[0] + p.high[0]) / 2.0 - xs[1]).abs() < 1e-6
            && p.low[2] > 2.0
    });
    assert!(
        above,
        "a mullion the door crosses still stands above its head"
    );
}

#[test]
fn a_door_inside_one_panel_cuts_only_that_panel() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    let xs = mullions(&s);
    let before = shape(&s, 1).volume;
    door_in_wall(&mut s, (xs[1] + xs[2]) / 2.0, 0.9);
    assert!(shape(&s, 1).volume < before - 1e-9);
    assert_eq!(mullions(&s), xs, "no mullion moves");
}

#[test]
fn a_curtain_wall_is_not_changed_by_a_door_away_from_it() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    let before = shape(&s, 1);
    // Five metres off the wall, so the door is in no curtain wall.
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(20), "kind": "door", "at": [2.0, 5.0, 0.0] }),
    )])
    .unwrap();
    let after = shape(&s, 1);
    assert_eq!(after.volume, before.volume);
    assert_eq!(after.parts.len(), before.parts.len());
}

#[test]
fn a_door_in_a_curtain_wall_has_a_record_version_that_0_1_4_refuses() {
    use curvalite_core::versions::DOOR_CURTAIN;
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    let xs = mullions(&s);
    door_in_wall(&mut s, xs[1], 0.9);
    assert_eq!(s.model().doors[&id(20)].version, DOOR_CURTAIN);
    s.apply(&[edit(
        json!({ "do": "set_door_curtain", "id": id(20), "curtain": null }),
    )])
    .unwrap();
    assert!(
        s.model().doors[&id(20)].version < DOOR_CURTAIN,
        "taken out of the curtain wall, it goes back"
    );
}

#[test]
fn a_door_keeps_its_place_when_the_start_of_its_curtain_wall_moves() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    door_in_wall(&mut s, 2.0, 0.9);
    s.apply(&[edit(
        json!({ "do": "move_curtain_wall_end", "id": id(1), "end": "start", "to": [1.0, 0.0] }),
    )])
    .unwrap();
    let door = &s.model().doors[&id(20)];
    let host = door.curtain.as_ref().expect("the door stays in the wall");
    assert!(
        (host.at - 1.0).abs() < 1e-9,
        "measured from the new start, the door is 1 m along"
    );
    assert!(
        (door.point[0] - 2.0).abs() < 1e-9,
        "the door has not moved in space"
    );
}

#[test]
fn a_door_is_let_go_when_its_curtain_wall_moves_off_it() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    door_in_wall(&mut s, 2.0, 0.9);
    s.apply(&[edit(
        json!({ "do": "move_curtain_wall_end", "id": id(1), "end": "start", "to": [3.0, 0.0] }),
    )])
    .unwrap();
    assert!(
        s.model().doors[&id(20)].curtain.is_none(),
        "a door the wall no longer reaches is no longer in it"
    );
}

#[test]
fn a_door_goes_with_its_curtain_wall() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    door_in_wall(&mut s, 2.0, 0.9);
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(1)] }))])
        .unwrap();
    assert!(
        !s.model().doors.contains_key(&id(20)),
        "deleting the curtain wall deletes the door in it"
    );
}

fn move_by(ids: serde_json::Value, by: [f64; 3]) -> Edit {
    edit(json!({ "do": "transform", "ids": ids, "by": { "kind": "move", "by": by } }))
}

#[test]
fn a_door_moves_with_its_curtain_wall() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    door_in_wall(&mut s, 2.0, 0.9);
    s.apply(&[move_by(json!([id(1)]), [0.0, 2.0, 0.0])])
        .unwrap();
    let door = &s.model().doors[&id(20)];
    assert!(
        door.curtain
            .as_ref()
            .is_some_and(|h| h.curtain_wall == id(1)),
        "the door is still in its wall"
    );
    assert!(
        (door.point[1] - 2.0).abs() < 1e-9,
        "the door went up with the wall"
    );
}

#[test]
fn a_door_dragged_off_its_curtain_wall_is_let_go() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    door_in_wall(&mut s, 2.0, 0.9);
    s.apply(&[move_by(json!([id(20)]), [0.0, 10.0, 0.0])])
        .unwrap();
    assert!(s.model().doors[&id(20)].curtain.is_none());
}

#[test]
fn a_door_dragged_onto_another_curtain_wall_joins_it() {
    let mut s = made(&[
        curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({ "height": 3.0 })),
        curtain(2, [0.0, 5.0], [6.0, 5.0], &json!({ "height": 3.0 })),
    ]);
    door_in_wall(&mut s, 2.0, 0.9);
    s.apply(&[move_by(json!([id(20)]), [0.0, 5.0, 0.0])])
        .unwrap();
    let door = &s.model().doors[&id(20)];
    assert!(
        door.curtain
            .as_ref()
            .is_some_and(|h| h.curtain_wall == id(2)),
        "dragged onto the other wall, the door joins it"
    );
}

#[test]
fn a_copied_curtain_wall_takes_a_copy_of_its_door() {
    let mut s = made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )]);
    door_in_wall(&mut s, 2.0, 0.9);
    s.apply(&[edit(json!({
        "do": "copy",
        "ids": [[id(1), id(2)], [id(20), id(21)]],
        "by": { "kind": "move", "by": [0.0, 4.0, 0.0] }
    }))])
    .unwrap();
    let copy = &s.model().doors[&id(21)];
    assert!(
        copy.curtain
            .as_ref()
            .is_some_and(|h| h.curtain_wall == id(2)),
        "the copied door is in the copied wall"
    );
    assert!((copy.point[1] - 4.0).abs() < 1e-9);
}

/// A door in curtain wall 1 at `x` with its own settings added to the usual ones.
fn door_with(s: &mut Session, x: f64, extra: serde_json::Value) {
    let mut settings = json!({ "width": 0.9, "height": 2.1, "elevation": 0.0 });
    settings
        .as_object_mut()
        .unwrap()
        .extend(extra.as_object().unwrap().clone());
    s.apply(&[
        edit(json!({ "do": "add_door", "id": id(20), "kind": "door", "at": [x, 0.0, 0.0] })),
        edit(json!({ "do": "change_doors", "ids": [id(20)], "settings": settings })),
        edit(json!({ "do": "set_door_curtain", "id": id(20), "curtain": { "curtain_wall": id(1), "at": x } })),
    ])
    .unwrap();
}

fn plain_wall() -> Session {
    made(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "height": 3.0 }),
    )])
}

#[test]
fn a_left_aligned_door_cuts_from_its_insertion_point() {
    // Start at the first mullion: a door left-aligned there cuts the panel to its right, and
    // one centred 0.45 m further along cuts the same ground.
    let probe = plain_wall();
    let x = mullions(&probe)[1];
    let mut left = plain_wall();
    door_with(&mut left, x, json!({ "horizontal_alignment": "left" }));
    let mut centred = plain_wall();
    door_with(
        &mut centred,
        x + 0.45,
        json!({ "horizontal_alignment": "centre" }),
    );
    let (a, b) = (shape(&left, 1).volume, shape(&centred, 1).volume);
    assert!(
        (a - b).abs() < 1e-9,
        "left {a} and centred {b} cut the same"
    );
}

#[test]
fn a_top_aligned_door_cuts_below_its_elevation() {
    let mut top = plain_wall();
    door_with(
        &mut top,
        2.0,
        json!({ "vertical_alignment": "top", "elevation": 2.1 }),
    );
    let mut bottom = plain_wall();
    door_with(&mut bottom, 2.0, json!({ "elevation": 0.0 }));
    let (a, b) = (shape(&top, 1).volume, shape(&bottom, 1).volume);
    assert!(
        (a - b).abs() < 1e-9,
        "top at 2.1 and bottom at 0 cut the same"
    );
}

#[test]
fn an_alignment_offset_does_not_change_the_cut() {
    let mut offset = plain_wall();
    door_with(&mut offset, 2.0, json!({ "alignment_offset": 0.2 }));
    let mut plain = plain_wall();
    door_with(&mut plain, 2.0, json!({}));
    let (a, b) = (shape(&offset, 1).volume, shape(&plain, 1).volume);
    assert!(
        (a - b).abs() < 1e-9,
        "the offset {a} and none {b} cut the same"
    );
}

#[test]
fn the_opening_side_does_not_change_the_cut() {
    let mut right = plain_wall();
    door_with(&mut right, 2.0, json!({ "opens_to": "right" }));
    let mut left = plain_wall();
    door_with(&mut left, 2.0, json!({ "opens_to": "left" }));
    let (a, b) = (shape(&right, 1).volume, shape(&left, 1).volume);
    assert!((a - b).abs() < 1e-9, "either side cuts the same");
}

#[test]
fn a_door_in_a_curtain_wall_shows_its_swing_in_plan() {
    let mut s = plain_wall();
    door_in_wall(&mut s, 2.0, 0.9);
    let cuts = s.cut_lines(1.0);
    assert!(
        cuts.iter().any(|c| c.id == id(20) && !c.lines.is_empty()),
        "the door's swing is drawn in a plan through the door"
    );
}

#[test]
fn a_section_through_a_door_in_a_curtain_wall_has_nothing_in_the_opening() {
    let mut s = plain_wall();
    door_in_wall(&mut s, 2.0, 0.9);
    // In a section through the middle of the door, at x 2.0, there is no glass below its top.
    for z in [0.5, 1.0, 2.0] {
        assert!(!glass_at(&s, 2.0, z), "glass at height {z} in the opening");
    }
}

#[test]
fn a_door_placed_on_a_curtain_wall_joins_it() {
    let mut s = plain_wall();
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(20), "kind": "door", "at": [2.0, 0.1, 0.0] }),
    )])
    .unwrap();
    let door = &s.model().doors[&id(20)];
    assert!(
        door.curtain
            .as_ref()
            .is_some_and(|h| h.curtain_wall == id(1)),
        "a door placed on the curtain wall is in it"
    );
}

#[test]
fn a_door_placed_away_from_every_wall_stays_free() {
    let mut s = plain_wall();
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(20), "kind": "door", "at": [2.0, 5.0, 0.0] }),
    )])
    .unwrap();
    assert!(s.model().doors[&id(20)].curtain.is_none());
}

/// Twice the area, in the wall's elevation, of a loop of straight sides: its shoelace area.
fn loop_area(l: &opo_engine::Loop) -> f64 {
    let pts: Vec<[f64; 2]> =
        l.0.iter()
            .map(|c| [c.points[0][0], c.points[0][2]])
            .collect();
    let n = pts.len();
    let twice: f64 = (0..n)
        .map(|i| {
            let (a, b) = (pts[i], pts[(i + 1) % n]);
            a[0] * b[1] - b[0] * a[1]
        })
        .sum();
    twice.abs() / 2.0
}

/// The area of the glass in the wall's elevation: each panel's outline less its holes.
fn glass_area(s: &Session) -> f64 {
    shape(s, 1)
        .parts
        .iter()
        .filter(|p| p.material.as_deref() == Some("glass"))
        .map(|p| match &p.body {
            opo_engine::Body::Extrusion { outer, holes, .. } => {
                loop_area(outer) - holes.iter().map(loop_area).sum::<f64>()
            }
            _ => 0.0,
        })
        .sum()
}

#[test]
fn a_window_inside_a_panel_cuts_its_glass() {
    let mut s = plain_wall();
    door_with(&mut s, 2.0, json!({ "elevation": 0.6, "height": 1.9 }));
    let removed = glass_area(&plain_wall()) - glass_area(&s);
    // 0.9 m wide, 1.9 m high, and clear of every mullion and transom.
    assert!((removed - 0.9 * 1.9).abs() < 1e-6, "removed {removed}");
}

#[test]
fn a_door_on_the_floor_notches_the_glass_at_its_bottom() {
    let mut s = plain_wall();
    door_with(&mut s, 2.0, json!({}));
    let removed = glass_area(&plain_wall()) - glass_area(&s);
    // At least the glass in the door's outline is gone: from the glass bottom (0.05 m) to the
    // door's top (2.1 m less half the transom, 0.025 m). OPO's own outline at the door's edges is
    // a little wider, so this is a lower bound only.
    let least = 0.9 * (2.1 - 0.025 - 0.05);
    assert!(
        removed > least - 1e-6,
        "removed {removed}, at least {least}"
    );
}

/// Whether glass lies at this point of the wall's elevation: inside a panel's outline and not in a hole.
fn glass_at(s: &Session, x: f64, z: f64) -> bool {
    use geo::{Contains, LineString, Point, Polygon};
    let inside = |l: &opo_engine::Loop| {
        let ring: Vec<(f64, f64)> =
            l.0.iter()
                .map(|c| (c.points[0][0], c.points[0][2]))
                .collect();
        Polygon::new(LineString::from(ring), Vec::new()).contains(&Point::new(x, z))
    };
    shape(s, 1)
        .parts
        .iter()
        .filter(|p| p.material.as_deref() == Some("glass"))
        .any(|p| match &p.body {
            opo_engine::Body::Extrusion { outer, holes, .. } => {
                inside(outer) && !holes.iter().any(inside)
            }
            _ => false,
        })
}

#[test]
fn a_door_of_its_style_size_placed_in_a_curtain_wall_cuts_it() {
    let mut s = plain_wall();
    let before = shape(&s, 1).volume;
    // Placed with no size of its own, as the command places it: its size comes from its style.
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(20), "kind": "door", "at": [2.0, 0.1, 0.0] }),
    )])
    .unwrap();
    assert!(s.model().doors[&id(20)].curtain.is_some());
    assert!(
        shape(&s, 1).volume < before - 1e-9,
        "the wall is cut by the door's size from its style"
    );
}

#[test]
fn a_point_in_a_curtain_wall_is_in_one_and_one_off_it_is_not() {
    let s = plain_wall();
    let door = curvalite_core::DoorSettings::default();
    assert!(s.in_curtain_wall([2.0, 0.0, 0.0], &door));
    assert!(!s.in_curtain_wall([2.0, 5.0, 0.0], &door));
}
