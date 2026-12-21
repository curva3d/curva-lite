//! Door and opening styles, openings from curves, and arrays: docs/behaviour/29 and 24.

mod common;

use common::*;
use curvalite_core::model::{DoorKind, VERSION_OF_LOOKS as VERSION};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const WALL: u128 = 1;
const DOOR: u128 = 2;
const OPENING: u128 = 3;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn add(n: u128, kind: &str, at: [f64; 3], settings: Json) -> Edit {
    let mut s = json!({});
    s.as_object_mut()
        .unwrap()
        .extend(settings.as_object().unwrap().clone());
    edit(json!({ "do": "add_door", "id": id(n), "kind": kind, "at": at, "settings": s }))
}

fn with_start(kind: DoorKind, values: Json) -> Json {
    let mut all = json!(kind.starting_settings());
    all.as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    all
}

fn wall_with(extra: Vec<Edit>) -> Session {
    let mut s = session();
    let mut edits = vec![add_wall(WALL, [0.0, 0.0], [8.0, 0.0])];
    edits.extend(extra);
    s.apply(&edits).unwrap();
    s
}

fn door_style(s: &Session, values: Json) -> Json {
    let mut style = json!(s.model().door_styles[0]);
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    style
}

fn opening_style(s: &Session, values: Json) -> Json {
    let mut style = json!(s.model().opening_styles[0]);
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    style
}

fn set(n: u128, settings: Json) -> Edit {
    edit(json!({ "do": "change_doors", "ids": [id(n)], "settings": settings }))
}

fn opening_at(n: u128, x: f64, settings: Json) -> Edit {
    add(
        n,
        "opening",
        [x, 0.0, 0.0],
        with_start(DoorKind::Opening, settings),
    )
}

#[test]
fn every_file_starts_with_one_style_of_each_kind_and_new_ones_have_its_size() {
    let s = session();
    assert_eq!(s.model().door_styles.len(), 1);
    assert_eq!(s.model().opening_styles.len(), 1);
    assert_eq!(s.model().door_styles[0].sizes[0].name, "Default");
    let d = DoorKind::Door.starting_settings();
    assert_eq!(d.profile.as_deref(), Some("Default"));
    assert_eq!((d.width, d.height), (Some(0.9), Some(2.0)));
    let o = DoorKind::Opening.starting_settings();
    assert_eq!(o.profile.as_deref(), Some("Default"));
    assert_eq!((o.width, o.height), (Some(0.9), Some(1.0)));
}

#[test]
fn a_door_style_changes_the_sizes_of_the_doors_that_use_it() {
    let mut s = wall_with(vec![add(
        DOOR,
        "door",
        [2.0, 0.0, 0.0],
        with_start(DoorKind::Door, json!({})),
    )]);
    let wide = door_style(
        &s,
        json!({ "name": "Wide", "sizes": [
            { "name": "Default", "width": 0.9, "height": 2.0 },
            { "name": "90 x 210", "width": 0.9, "height": 2.1 }] }),
    );
    s.apply(&[edit(json!({ "do": "add_door_style", "style": wide }))])
        .unwrap();
    s.apply(&[set(DOOR, json!({ "style": "Wide", "profile": "90 x 210" }))])
        .unwrap();
    assert_eq!(door(&s, DOOR).size(), (0.9, 2.1));
    assert_eq!(door(&s, DOOR).settings.style, "Wide");
    // Changing the size in the style changes the door, which stays where it is.
    let wider = door_style(
        &s,
        json!({ "name": "Wide", "sizes": [
            { "name": "Default", "width": 0.9, "height": 2.0 },
            { "name": "90 x 210", "width": 1.1, "height": 2.2 }] }),
    );
    let wider = json!({ "do": "change_door_style", "name": "Wide", "style": wider });
    s.apply(&[edit(wider)]).unwrap();
    assert_eq!(door(&s, DOOR).size(), (1.1, 2.2));
    // Deleting the size turns the door to Other, with the same numbers.
    let without = door_style(
        &s,
        json!({ "name": "Wide", "sizes": [{ "name": "Default", "width": 0.9, "height": 2.0 }] }),
    );
    let without = json!({ "do": "change_door_style", "name": "Wide", "style": without });
    s.apply(&[edit(without)]).unwrap();
    let d = door(&s, DOOR);
    assert_eq!((d.settings.profile.clone(), d.size()), (None, (1.1, 2.2)));
}

#[test]
fn a_typed_width_makes_the_size_other() {
    let mut s = wall_with(vec![add(
        DOOR,
        "door",
        [2.0, 0.0, 0.0],
        with_start(DoorKind::Door, json!({})),
    )]);
    s.apply(&[set(DOOR, json!({ "width": 1.0 }))]).unwrap();
    assert_eq!(door(&s, DOOR).settings.profile, None);
    s.apply(&[set(DOOR, json!({ "profile": "Default" }))])
        .unwrap();
    assert_eq!(door(&s, DOOR).size(), (0.9, 2.0));
}

#[test]
fn a_style_in_use_and_the_first_style_cannot_be_deleted() {
    let mut s = wall_with(vec![]);
    let own = door_style(&s, json!({ "name": "Mine" }));
    s.apply(&[edit(json!({ "do": "add_door_style", "style": own }))])
        .unwrap();
    s.apply(&[add(
        DOOR,
        "door",
        [2.0, 0.0, 0.0],
        with_start(DoorKind::Door, json!({ "style": "Mine" })),
    )])
    .unwrap();
    let delete = |name: &str| edit(json!({ "do": "delete_door_style", "name": name }));
    assert!(
        s.apply(&[delete("Mine")])
            .unwrap_err()
            .0
            .contains("uses it")
    );
    assert!(s.apply(&[delete("Hinged")]).is_err());
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(DOOR)] }))])
        .unwrap();
    s.apply(&[delete("Mine")]).unwrap();
    assert_eq!(s.model().door_styles.len(), 1);
}

#[test]
fn the_frame_and_handle_of_a_style_change_the_shape_of_the_door() {
    let mut s = wall_with(vec![add(
        DOOR,
        "door",
        [2.0, 0.0, 0.0],
        with_start(DoorKind::Door, json!({})),
    )]);
    let parts = |s: &Session| everything(s).doors.remove(0).parts.len();
    let before = parts(&s);
    let style = door_style(&s, json!({ "frame_width": 0.08, "handle": false }));
    let style = json!({ "do": "change_door_style", "name": "Hinged", "style": style });
    s.apply(&[edit(style)]).unwrap();
    assert!(parts(&s) < before, "the handle is gone");
    assert_eq!(
        door(&s, DOOR).door_style.as_ref().unwrap().frame_width,
        0.08
    );
    // An older Curva Lite would make it with the first style, so it cannot read it.
    assert_eq!(door(&s, DOOR).version, VERSION);
}

#[test]
fn a_style_that_opo_cannot_make_is_refused() {
    let mut s = wall_with(vec![]);
    let style = door_style(
        &s,
        json!({ "name": "Tall", "sizes": [
        { "name": "Default", "width": 0.9, "height": 9.0 }] }),
    );
    let result = s.apply(&[edit(json!({ "do": "add_door_style", "style": style }))]);
    assert!(result.is_err());
    assert_eq!(s.model().door_styles.len(), 1);
}

#[test]
fn a_style_that_does_not_go_into_walls_stands_free() {
    let mut s = wall_with(vec![]);
    let style = door_style(
        &s,
        json!({ "name": "Free", "goes_into": { "walls": false, "curtain_walls": false } }),
    );
    s.apply(&[edit(json!({ "do": "add_door_style", "style": style }))])
        .unwrap();
    s.apply(&[add(
        DOOR,
        "door",
        [2.0, 0.0, 0.0],
        with_start(DoorKind::Door, json!({ "style": "Free" })),
    )])
    .unwrap();
    assert!(door(&s, DOOR).host.is_none());
}

#[test]
fn an_opening_style_with_a_shape_of_straight_sides_cuts_that_shape() {
    let mut s = wall_with(vec![]);
    let triangle = json!([[-0.5, 0.0], [0.5, 0.0], [0.0, 1.0]]);
    let style = opening_style(
        &s,
        json!({ "name": "Triangle", "shape": triangle,
            "sizes": [{ "name": "Default", "width": 1.0, "height": 1.0 }] }),
    );
    s.apply(&[edit(json!({ "do": "add_opening_style", "style": style }))])
        .unwrap();
    let settings =
        json!({ "style": "Triangle", "profile": "Default", "width": 1.0, "height": 1.0 });
    s.apply(&[opening_at(OPENING, 2.0, settings)]).unwrap();
    let opening = everything(&s).doors.remove(0);
    assert!(opening.in_wall);
    // A closed triangle has four points, a rectangle five.
    assert!(
        opening.outline.iter().all(|line| line.len() == 4),
        "{:?}",
        opening.outline
    );
    assert_eq!(door(&s, OPENING).version, VERSION);
    // Stretched to 2 m wide.
    s.apply(&[set(OPENING, json!({ "width": 2.0 }))]).unwrap();
    let corners: Vec<f64> = everything(&s).doors[0].outline[0]
        .iter()
        .map(|p| p[0])
        .collect();
    let (lo, hi) = corners
        .iter()
        .fold((f64::MAX, f64::MIN), |(l, h), x| (l.min(*x), h.max(*x)));
    assert!((hi - lo - 2.0).abs() < 1e-9, "{lo} {hi}");
}

#[test]
fn an_opening_style_with_a_bad_shape_is_refused() {
    let mut s = wall_with(vec![]);
    let bow = json!([[0.0, 0.0], [1.0, 1.0], [1.0, 0.0], [0.0, 1.0]]);
    let style = opening_style(&s, json!({ "name": "Bow", "shape": bow }));
    assert!(
        s.apply(&[edit(json!({ "do": "add_opening_style", "style": style }))])
            .is_err()
    );
}

fn from_curve(n: u128, kind: &str, corners: Json) -> Edit {
    edit(
        json!({ "do": "add_door_from_curve", "id": id(n), "kind": kind, "corners": corners,
        "settings": with_start(if kind == "door" { DoorKind::Door } else { DoorKind::Opening }, json!({})) }),
    )
}

#[test]
fn an_upright_curve_in_a_wall_gives_an_opening_in_that_wall() {
    let mut s = wall_with(vec![]);
    let curve = json!([
        [3.0, 0.0, 0.5],
        [4.0, 0.0, 0.5],
        [4.0, 0.0, 1.5],
        [3.0, 0.0, 1.5]
    ]);
    s.apply(&[from_curve(OPENING, "opening", curve)]).unwrap();
    let o = door(&s, OPENING);
    assert_eq!(o.host.as_ref().map(|h| h.wall), Some(id(WALL)));
    assert_eq!(o.size(), (1.0, 1.0));
    assert_eq!(o.settings.elevation, 0.5);
    assert_eq!(o.settings.profile, None);
    assert!((o.host.as_ref().unwrap().at - 3.5).abs() < 1e-9);
    assert_eq!(openings(&s, WALL), 1);
}

#[test]
fn a_curve_that_is_a_triangle_gives_an_opening_of_that_shape_and_no_door() {
    let mut s = wall_with(vec![]);
    let curve = json!([[3.0, 0.0, 0.0], [4.0, 0.0, 0.0], [3.5, 0.0, 1.0]]);
    s.apply(&[from_curve(OPENING, "opening", curve.clone())])
        .unwrap();
    assert!(door(&s, OPENING).shape.is_some());
    assert_eq!(everything(&s).doors[0].outline[0].len(), 4);
    let refused = s.apply(&[from_curve(DOOR, "door", curve)]).unwrap_err();
    assert!(refused.0.contains("OPO"), "{}", refused.0);
}

#[test]
fn a_level_curve_gives_a_free_opening_and_a_leaning_one_is_refused() {
    let mut s = wall_with(vec![]);
    let level = json!([
        [1.0, 5.0, 2.0],
        [3.0, 5.0, 2.0],
        [3.0, 6.0, 2.0],
        [1.0, 6.0, 2.0]
    ]);
    s.apply(&[from_curve(OPENING, "opening", level)]).unwrap();
    let o = door(&s, OPENING);
    assert!(o.host.is_none());
    assert_eq!(o.size(), (2.0, 1.0));
    let tilted = json!([
        [0.0, 0.0, 0.0],
        [1.0, 0.0, 0.5],
        [1.0, 1.0, 0.5],
        [0.0, 1.0, 0.0]
    ]);
    assert!(s.apply(&[from_curve(4, "opening", tilted)]).is_err());
}

#[test]
fn an_array_of_three_by_two_windows_is_one_step_and_one_undo() {
    let mut s = wall_with(vec![add(
        DOOR,
        "window",
        [1.0, 0.0, 0.0],
        json!({ "style": "One leaf", "width": null, "height": null, "elevation": 0.9 }),
    )]);
    let ids: Vec<_> = (10..20).map(id).collect();
    let array = json!({ "do": "array_openings", "ids": [id(DOOR)], "new_ids": ids,
        "along": { "count": 3, "distance": 2.0 }, "up": { "count": 2, "distance": 1.5 } });
    s.apply(&[edit(array)]).unwrap();
    assert_eq!(s.model().doors.len(), 6);
    let mut at: Vec<(i64, i64)> = s
        .model()
        .doors
        .values()
        .map(|d| {
            (
                (d.host.as_ref().unwrap().at * 100.0).round() as i64,
                (d.settings.elevation * 100.0).round() as i64,
            )
        })
        .collect();
    at.sort_unstable();
    assert_eq!(
        at,
        [
            (100, 90),
            (100, 240),
            (300, 90),
            (300, 240),
            (500, 90),
            (500, 240)
        ]
    );
    assert!(
        s.model()
            .doors
            .values()
            .all(|d| d.settings.style == "One leaf")
    );
}

#[test]
fn an_array_needs_one_wall_and_stays_in_it() {
    let mut s = wall_with(vec![
        opening_at(OPENING, 1.0, json!({})),
        add_wall(9, [0.0, 5.0], [8.0, 5.0]),
        add(
            DOOR,
            "opening",
            [1.0, 5.0, 0.0],
            with_start(DoorKind::Opening, json!({})),
        ),
    ]);
    let array = |ids: Vec<u128>, count: usize, distance: f64| {
        edit(
            json!({ "do": "array_openings", "ids": ids.iter().map(|n| id(*n)).collect::<Vec<_>>(),
            "new_ids": (30..60).map(id).collect::<Vec<_>>(),
            "along": { "count": count, "distance": distance }, "up": { "count": 1, "distance": 0.0 } }),
        )
    };
    assert!(
        s.apply(&[array(vec![OPENING, DOOR], 2, 1.0)])
            .unwrap_err()
            .0
            .contains("same wall")
    );
    assert!(
        s.apply(&[array(vec![OPENING], 5, 3.0)])
            .unwrap_err()
            .0
            .contains("past the end")
    );
    s.apply(&[array(vec![OPENING], 3, 1.5)]).unwrap();
    assert_eq!(openings(&s, WALL), 3);
}
