//! Where the leaves stand in the frame, windows without glass or its frame, the cut depth of a door, and the apertures of a
//! window. All of these need a version that 0.1.3 refuses.

mod common;

use common::*;
use curvalite_core::preview::{bounds, solid_lines};
use curvalite_core::session::ChangedDoor;
use curvalite_core::versions::WALL as VERSION;
use curvalite_core::{Edit, Session};
use opo_engine::Body;
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn drawn(kind: &str, extra: Json) -> Session {
    let mut s = session();
    let mut settings = json!({});
    if kind == "window" {
        settings = json!({ "style": "One leaf", "width": null, "height": null, "elevation": 0.9 });
    }
    settings
        .as_object_mut()
        .unwrap()
        .extend(extra.as_object().unwrap().clone());
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({ "do": "add_door", "id": id(2), "kind": kind, "at": [2.0, 0.0, 0.0], "settings": settings })),
    ])
    .unwrap();
    s
}

fn shown(s: &Session) -> ChangedDoor {
    s.shapes(&[id(2)]).unwrap().doors.remove(0)
}

fn set_style(s: &mut Session, kind: &str, values: Json) {
    let (mut style, name, what) = if kind == "door" {
        (
            json!(s.model().door_styles[0]),
            s.model().door_styles[0].name.clone(),
            "change_door_style",
        )
    } else {
        (
            json!(s.model().window_styles[0]),
            s.model().window_styles[0].name.clone(),
            "change_window_style",
        )
    };
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    s.apply(&[edit(json!({ "do": what, "name": name, "style": style }))])
        .unwrap();
}

/// The middle of the parts with these names, across the frame.
fn across(d: &ChangedDoor, names: &[&str]) -> f64 {
    let (low, high) = d
        .parts
        .iter()
        .filter(|p| p.part.as_deref().is_some_and(|n| names.contains(&n)))
        .filter_map(|p| bounds(&p.body))
        .fold((f64::MAX, f64::MIN), |(l, h), b| {
            (l.min(b[0][1]), h.max(b[1][1]))
        });
    (low + high) / 2.0
}

fn parts_named(d: &ChangedDoor, name: &str) -> usize {
    d.parts
        .iter()
        .filter(|p| p.part.as_deref() == Some(name))
        .count()
}

#[test]
fn the_leaf_of_a_door_stands_at_the_interior_side_in_the_middle_or_at_the_exterior_side() {
    let place = |way: &str| {
        let mut s = drawn("door", json!({ "aperture": 0 }));
        set_style(&mut s, "door", json!({ "leaf_place": way }));
        let d = shown(&s);
        (
            across(&d, &["Leaf"]),
            across(&d, &["Frame"]),
            across(&d, &["Hardware"]),
        )
    };
    let (interior, frame, handle) = place("interior");
    let (centre, _, moved_handle) = place("centre");
    let (exterior, _, _) = place("exterior");
    assert!(
        (interior - frame).abs() > 0.02,
        "the leaf starts off the middle: {interior} {frame}"
    );
    assert!((centre - frame).abs() < 1e-3, "{centre} {frame}");
    assert!(
        ((exterior - frame) + (interior - frame)).abs() < 1e-3,
        "the mirror image: {exterior} {interior}"
    );
    assert!(
        (handle - moved_handle).abs() > 0.02,
        "the handle goes with the leaf"
    );
}

#[test]
fn the_leaves_of_a_window_stand_where_the_style_says() {
    let place = |way: &str| {
        let mut s = drawn("window", json!({}));
        set_style(&mut s, "window", json!({ "leaf_place": way }));
        let d = shown(&s);
        (
            across(&d, &["Sash"]),
            across(&d, &["Frame"]),
            across(&d, &["Glazing"]),
        )
    };
    let (interior, frame, glass) = place("interior");
    let (centre, _, centred_glass) = place("centre");
    let (exterior, _, _) = place("exterior");
    assert!((centre - frame).abs() < 1e-3, "{centre} {frame}");
    assert!(((exterior - frame) + (interior - frame)).abs() < 1e-3);
    assert!(
        (glass - centred_glass).abs() > 0.01,
        "the glass goes with the leaf"
    );
}

#[test]
fn a_style_can_leave_out_the_glass_or_the_frame_of_the_glass() {
    let count = |values: Json| {
        let mut s = drawn("window", json!({}));
        set_style(&mut s, "window", values);
        let d = shown(&s);
        (
            parts_named(&d, "Glazing"),
            parts_named(&d, "Sash"),
            parts_named(&d, "Frame"),
        )
    };
    let (glass, sash, frame) = count(json!({}));
    assert!(glass > 0 && sash > 0 && frame > 0);
    assert_eq!(count(json!({ "glass": false })), (0, sash, frame));
    assert_eq!(count(json!({ "glass_frame": false })), (glass, 0, frame));
}

#[test]
fn what_0_1_2_does_not_know_is_written_in_the_newer_version() {
    for (kind, values) in [
        ("door", json!({ "leaf_place": "centre" })),
        ("window", json!({ "leaf_place": "exterior" })),
        ("window", json!({ "glass": false })),
        ("window", json!({ "glass_frame": false })),
    ] {
        let mut s = drawn(kind, json!({}));
        let before = s.model().doors.values().next().unwrap().version;
        assert!(before < VERSION, "{kind}");
        set_style(&mut s, kind, values.clone());
        assert_eq!(
            s.model().doors.values().next().unwrap().version,
            VERSION,
            "{kind} {values}"
        );
    }
    // The first style, as it starts, is read by 0.1.2 too.
    let s = drawn("door", json!({}));
    assert!(s.model().doors.values().next().unwrap().version < VERSION);
}

/// The corners of the box around each hole of the wall, in its frame.
fn holes(s: &Session) -> Vec<[[f64; 3]; 2]> {
    let Some(Body::Difference { minus, .. }) = shape(s, 1).solid else {
        return Vec::new();
    };
    minus
        .iter()
        .map(|hole| {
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
        })
        .collect()
}

#[test]
fn a_door_can_be_cut_only_part_of_the_way_into_its_wall_or_not_at_all() {
    let whole = holes(&drawn("door", json!({})));
    assert_eq!(whole.len(), 1);
    // The hole sticks out a little at both faces, so that the cut is clean.
    let thick = whole[0][1][1] - whole[0][0][1] - 0.02;
    let s = drawn("door", json!({ "cut_depth": 0.1, "alignment": "exterior" }));
    let part = holes(&s);
    assert_eq!(part.len(), 1);
    let depth = part[0][1][1].min(thick / 2.0) - part[0][0][1].max(-thick / 2.0);
    assert!((depth - 0.1).abs() < 1e-6, "{depth} {part:?} {thick}");
    assert!(
        part[0][1][1] > thick / 2.0 - 1e-6 || part[0][0][1] < -thick / 2.0 + 1e-6,
        "from a face of the wall"
    );
    assert_eq!(
        door(&s, 2).version,
        VERSION,
        "0.1.2 saves it and does not cut it"
    );
    let none = drawn("door", json!({ "cut_depth": 0.0 }));
    assert!(holes(&none).is_empty(), "none makes no hole");
}

#[test]
fn a_window_has_apertures_that_are_not_drawn_yet() {
    let s = drawn("window", json!({}));
    assert!(door(&s, 2).version < VERSION);
    assert!(shown(&s).not_shown.is_empty());
    let s = drawn("window", json!({ "aperture": 30, "maximum_aperture": 80 }));
    let w = door(&s, 2);
    assert_eq!(
        (w.settings.aperture, w.settings.maximum_aperture),
        (30.0, 80.0)
    );
    assert_eq!(w.version, VERSION);
    assert_eq!(shown(&s).not_shown, ["aperture"]);
    let saved = serde_json::to_value(&w).unwrap();
    assert_eq!(saved["settings"]["aperture"], json!(30.0));
    let plain = serde_json::to_value(door(&drawn("window", json!({})), 2)).unwrap();
    assert!(
        plain["settings"].get("aperture").is_none(),
        "the starting ones are not saved"
    );
    let mut s = drawn("window", json!({}));
    let bad =
        edit(json!({ "do": "change_doors", "ids": [id(2)], "settings": { "aperture": 120 } }));
    assert!(s.apply(&[bad]).is_err(), "more than 100%");
}

#[test]
fn the_frame_of_a_style_that_follows_the_wall_is_as_deep_as_the_wall_and_a_free_door_keeps_what_0_1_3_made()
 {
    let depth = |wall: bool| {
        let mut s = session();
        let mut changes = Vec::new();
        if wall {
            changes.push(add_wall(1, [0.0, 0.0], [4.0, 0.0]));
        }
        changes.push(edit(
            json!({ "do": "add_door", "id": id(2), "kind": "door", "at": [2.0, 0.0, 0.0],
            "settings": { "aperture": 0 } }),
        ));
        s.apply(&changes).unwrap();
        set_style(&mut s, "door", json!({ "frame_depth": null }));
        let d = shown(&s);
        let (low, high) = d
            .parts
            .iter()
            .filter(|p| p.part.as_deref() == Some("Frame"))
            .filter_map(|p| bounds(&p.body))
            .fold((f64::MAX, f64::MIN), |(l, h), b| {
                (l.min(b[0][1]), h.max(b[1][1]))
            });
        high - low
    };
    let (in_wall, free) = (depth(true), depth(false));
    // OPO's casing stands 10 mm proud of each face, so the whole frame is 20 mm deeper than what it stands in.
    // What 0.1.3 made for such a door: OPO's own depth, so that an older file keeps its shape.
    assert!((free - 0.135).abs() < 0.001, "free: {free}");
    assert!(
        (in_wall - 0.32).abs() < 0.001,
        "in a wall of 300 mm: {in_wall}"
    );
}

#[test]
fn the_frame_of_a_door_can_be_deleted_and_added_again_and_the_stop_and_the_leaf_stay() {
    let mut s = drawn("door", json!({ "aperture": 0 }));
    let count = |s: &Session| {
        let d = shown(s);
        (
            parts_named(&d, "Frame"),
            parts_named(&d, "Stop"),
            parts_named(&d, "Leaf"),
        )
    };
    // With its frame, the stop is a part of the frame.
    let (frame, stop, leaf) = count(&s);
    assert!(frame > 0 && stop == 0 && leaf > 0, "{frame} {stop} {leaf}");
    let version = door(&s, 2).version;
    set_style(&mut s, "door", json!({ "frame": false }));
    let (no_frame, stop, after) = count(&s);
    assert!(
        no_frame == 0 && stop > 0 && stop < frame && after == leaf,
        "{no_frame} {stop} {after}"
    );
    assert_eq!(door(&s, 2).version, VERSION);
    set_style(&mut s, "door", json!({ "frame": true }));
    assert_eq!(count(&s), (frame, 0, leaf));
    assert_eq!(door(&s, 2).version, version);
}

#[test]
fn the_frame_of_a_window_can_be_deleted() {
    let mut s = drawn("window", json!({}));
    let sashes = parts_named(&shown(&s), "Sash");
    set_style(&mut s, "window", json!({ "frame": false }));
    let d = shown(&s);
    assert_eq!(
        (parts_named(&d, "Frame"), parts_named(&d, "Sash")),
        (0, sashes)
    );
    assert_eq!(door(&s, 2).version, VERSION);
}

#[test]
fn the_frame_of_a_window_can_follow_the_depth_of_its_wall() {
    let mut s = drawn("window", json!({}));
    let depth = |s: &Session| {
        let d = shown(s);
        let (low, high) = d
            .parts
            .iter()
            .filter(|p| p.part.as_deref() == Some("Frame"))
            .filter_map(|p| bounds(&p.body))
            .fold((f64::MAX, f64::MIN), |(l, h), b| {
                (l.min(b[0][1]), h.max(b[1][1]))
            });
        high - low
    };
    assert!(
        (depth(&s) - 0.1).abs() < 1e-6,
        "off at first: {}",
        depth(&s)
    );
    set_style(&mut s, "window", json!({ "frame_follows": true }));
    let wall = shape(&s, 1).thickness;
    assert!(
        (depth(&s) - wall).abs() < 1e-6,
        "{} in a wall of {wall}",
        depth(&s)
    );
    assert_eq!(door(&s, 2).version, VERSION);
}

#[test]
fn the_stop_of_a_door_has_attributes_of_its_own_and_else_those_of_the_frame() {
    let mut s = drawn("door", json!({ "aperture": 0 }));
    let looks = |s: &Session| json!(shown(s).looks);
    let red = json!({ "colour": { "own": "#ff0000" } });
    set_style(
        &mut s,
        "door",
        json!({ "attributes": { "parts": { "Frame": red } } }),
    );
    let all = looks(&s);
    assert!(all.get("Stop").is_none(), "{all}");
    let blue = json!({ "colour": { "own": "#0000ff" } });
    set_style(
        &mut s,
        "door",
        json!({ "attributes": { "parts": { "Frame": red, "Stop": blue } } }),
    );
    let all = looks(&s);
    assert_ne!(all["Stop"], all["Frame"], "{all}");
}

/// From where to where across the frame the parts with this name reach.
fn span(d: &ChangedDoor, name: &str) -> [f64; 2] {
    let (low, high) = d
        .parts
        .iter()
        .filter(|p| p.part.as_deref() == Some(name))
        .filter_map(|p| bounds(&p.body))
        .fold((f64::MAX, f64::MIN), |(l, h), b| {
            (l.min(b[0][1]), h.max(b[1][1]))
        });
    [low, high]
}

#[test]
fn the_stop_goes_with_the_leaf_and_stays_inside_the_frame() {
    let mut s = drawn("door", json!({ "aperture": 0 }));
    let blue = json!({ "parts": { "Stop": { "colour": { "own": "#0000ff" } } } });
    set_style(&mut s, "door", json!({ "attributes": blue }));
    let at = |s: &mut Session, place: &str| {
        set_style(s, "door", json!({ "leaf_place": place }));
        let d = shown(s);
        (span(&d, "Stop"), span(&d, "Leaf"), span(&d, "Frame"))
    };
    let (stop, leaf, frame) = at(&mut s, "interior");
    assert!(
        stop[1] <= leaf[0] + 1e-6,
        "behind the leaf: {stop:?} {leaf:?}"
    );
    let (middle, leaf, _) = at(&mut s, "centre");
    assert!(
        (middle[1] - (stop[1] - 0.038)).abs() < 0.002,
        "{middle:?} {stop:?}"
    );
    assert!((middle[0] - stop[0]).abs() < 1e-6 && leaf[0] >= middle[1] - 1e-6);
    let (other, leaf, _) = at(&mut s, "exterior");
    let mirrored = [frame[0] + frame[1] - stop[1], frame[0] + frame[1] - stop[0]];
    assert!((other[0] - mirrored[0]).abs() < 1e-6 && (other[1] - mirrored[1]).abs() < 1e-6);
    assert!(leaf[1] <= other[0] + 1e-6, "{other:?} {leaf:?}");
}

/// Where the hinge of the open leaf is across the frame, in a plan. The open leaf is the long straight line.
fn hinge_across(s: &Session) -> f64 {
    let cut = s.cut_lines(1.5).into_iter().find(|c| c.id == id(2));
    let cut = cut.expect("a swing");
    let is_leaf = |l: &&Vec<[f64; 3]>| {
        let (a, b) = (l[0], l[l.len() - 1]);
        l.len() == 2 && (a[0] - b[0]).hypot(a[1] - b[1]) > 0.5 && (a[1] - b[1]).abs() > 0.3
    };
    let leaf = cut.lines.iter().find(is_leaf).expect("an open leaf");
    let (a, b) = (leaf[0][1], leaf[leaf.len() - 1][1]);
    if a.abs() < b.abs() { a } else { b }
}

#[test]
fn the_swing_of_a_door_and_the_plan_of_a_window_go_with_the_leaf() {
    for (kind, by) in [("door", 0.076), ("window", 0.05)] {
        let mut s = drawn(kind, json!({}));
        let before = hinge_across(&s);
        set_style(&mut s, kind, json!({ "leaf_place": "exterior" }));
        let moved = (hinge_across(&s) - before).abs();
        assert!((moved - by).abs() < 0.002, "{kind}: {moved}");
    }
}
