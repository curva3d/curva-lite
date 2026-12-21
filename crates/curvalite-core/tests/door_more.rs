//! Volume and area shown, the leaf turned round by its style, the handle of a window from its middle or its top, and
//! the versions that these need.

mod common;

use common::*;
use curvalite_core::model::VERSION;
use curvalite_core::preview::bounds;
use curvalite_core::session::ChangedDoor;
use curvalite_core::{Edit, Session};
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
    settings.as_object_mut().unwrap().extend(extra.as_object().unwrap().clone());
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

fn set_door_style(s: &mut Session, values: Json) {
    let mut style = json!(s.model().door_styles[0]);
    style.as_object_mut().unwrap().extend(values.as_object().unwrap().clone());
    let name = s.model().door_styles[0].name.clone();
    s.apply(&[edit(json!({ "do": "change_door_style", "name": name, "style": style }))]).unwrap();
}

fn set_window_style(s: &mut Session, values: Json) {
    let mut style = json!(s.model().window_styles[0]);
    style.as_object_mut().unwrap().extend(values.as_object().unwrap().clone());
    let name = s.model().window_styles[0].name.clone();
    s.apply(&[edit(json!({ "do": "change_window_style", "name": name, "style": style }))]).unwrap();
}

fn part_boxes(d: &ChangedDoor, name: &str) -> Vec<[[f64; 3]; 2]> {
    d.parts.iter().filter(|p| p.part.as_deref() == Some(name)).filter_map(|p| bounds(&p.body)).collect()
}

#[test]
fn the_area_and_the_volume_of_a_door_a_window_and_an_opening_are_shown() {
    for (kind, has_parts) in [("door", true), ("window", true), ("opening", false)] {
        let mut settings = json!({});
        if kind == "opening" {
            settings = json!({ "width": 1.0, "height": 2.0 });
        }
        let s = drawn(kind, settings);
        let d = shown(&s);
        let (w, h) = door(&s, 2).size();
        assert!((d.area - w * h).abs() < 1e-9, "{kind}: {}", d.area);
        assert!(d.area > 0.3, "{kind}");
        if has_parts {
            assert!(d.volume > 0.0 && d.volume < d.area * 0.3, "{kind}: {}", d.volume);
        } else {
            // The hole in a wall of 300 mm.
            assert!((d.volume - d.area * 0.3).abs() < 1e-6, "{kind}: {}", d.volume);
        }
    }
}

#[test]
fn a_leaf_that_a_style_turns_round_opens_to_the_other_side() {
    let side = |invert: bool| {
        let mut s = drawn("door", json!({ "aperture": 0 }));
        set_door_style(&mut s, json!({ "invert_opening": invert }));
        let leaf = part_boxes(&shown(&s), "Leaf");
        let (low, high) = leaf.iter().fold((f64::MAX, f64::MIN), |(l, h), b| (l.min(b[0][1]), h.max(b[1][1])));
        (low + high) / 2.0
    };
    let (plain, turned) = (side(false), side(true));
    assert!(plain * turned < 0.0 || (plain - turned).abs() > 0.02, "{plain} {turned}");
}

#[test]
fn the_handle_of_a_window_can_be_counted_from_its_middle_or_its_top() {
    let height = |from: &str, offset: f64| {
        let mut s = drawn("window", json!({}));
        set_window_style(&mut s, json!({ "handle": true, "handle_from": from, "handle_height": offset }));
        let boxes = part_boxes(&shown(&s), "Hardware");
        assert!(!boxes.is_empty(), "{from}");
        boxes.iter().map(|b| (b[0][2] + b[1][2]) / 2.0).sum::<f64>() / boxes.len() as f64
    };
    let (bottom, middle, top) = (height("bottom", 0.0), height("middle", 0.0), height("top", 0.1));
    assert!((middle - bottom).abs() < 0.05, "no height is the middle: {bottom} {middle}");
    assert!(top > middle + 0.1, "{top} {middle}");
    assert!(height("top", 0.3) < top - 0.1, "more from the top is lower");
    assert!(height("middle", 0.2) > middle + 0.1, "more from the middle is higher");
}

#[test]
fn the_round_plate_and_the_new_handle_heights_need_the_version_after_that_of_0_1_2() {
    let mut s = drawn("door", json!({}));
    let before = door(&s, 2).version;
    set_door_style(&mut s, json!({ "handle_plate": "round" }));
    assert_eq!(door(&s, 2).version, VERSION, "a round plate");
    set_door_style(&mut s, json!({ "handle_plate": "none", "handle_from": "top", "handle_height": 0.1 }));
    assert_eq!(door(&s, 2).version, VERSION, "a handle from the top");
    set_door_style(&mut s, json!({ "handle_plate": "rectangle", "handle_from": "floor", "handle_height": 0.9 }));
    assert_eq!(door(&s, 2).version, before, "the starting values are for 0.1.2 too");
}
