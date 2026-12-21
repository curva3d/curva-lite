//! The styles that a new file starts with, as the tries of docs/behaviour/38 say.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::window::Leaf;
use serde_json::json;

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-9
}

#[test]
fn the_first_door_style_has_a_frame_of_50_by_100_a_stop_of_20_a_leaf_of_50_and_a_lever_at_900() {
    let s = session();
    let d = &s.model().door_styles[0];
    assert!(near(d.frame_width, 0.05));
    assert_eq!(d.frame_depth, Some(0.1));
    assert!(near(d.stop_width, 0.02));
    assert!(near(d.leaf_thickness, 0.05));
    assert!(d.handle);
    assert!(near(d.handle_height, 0.9));
}

#[test]
fn the_window_styles_have_a_frame_of_50_by_100_a_leaf_of_50_glass_of_4_and_a_handle_in_the_middle()
{
    let s = session();
    for w in &s.model().window_styles {
        assert!(
            near(w.frame_width, 0.05) && near(w.frame_depth, 0.1),
            "{}",
            w.name
        );
        assert!(
            near(w.leaf_width, 0.05) && near(w.leaf_depth, 0.05),
            "{}",
            w.name
        );
        assert!(near(w.glass_thickness, 0.004), "{}", w.name);
        assert_eq!((w.bar_rows, w.bar_columns), (0, 0));
        let fixed = w.leaves.iter().all(|l| matches!(l, Leaf::Fixed));
        assert_eq!(w.handle, !fixed, "{}", w.name);
        assert!(near(w.handle_height, 0.0));
    }
}

#[test]
fn a_new_door_and_a_new_window_can_be_made_with_the_starting_styles() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [8.0, 0.0])]).unwrap();
    for (n, kind, at) in [(2, DoorKind::Door, 2.0), (3, DoorKind::Window, 5.0)] {
        let mut settings = json!(kind.starting_settings());
        settings["style"] = json!(match kind {
            DoorKind::Door => s.model().door_styles[0].name.clone(),
            _ => s.model().window_styles[0].name.clone(),
        });
        let e = json!({ "do": "add_door", "id": id(n), "kind": match kind {
            DoorKind::Door => "door", _ => "window" }, "at": [at, 0.0, 0.0], "settings": settings });
        s.apply(&[serde_json::from_value(e).unwrap()]).unwrap();
    }
    let all = everything(&s);
    assert!(all.doors.iter().all(|d| d.in_wall && !d.parts.is_empty()));
}

#[test]
fn a_window_of_an_old_file_that_keeps_no_style_of_its_own_looks_as_it_did() {
    let old = curvalite_core::window::legacy_window_style("One leaf").unwrap();
    assert_eq!(
        (old.frame_width, old.glass_thickness, old.handle),
        (0.07, 0.024, false)
    );
}

/// A wall with a door of the first style changed with these values; what its hardware looks like.
fn hardware(values: serde_json::Value) -> Vec<[[f64; 3]; 2]> {
    let mut s = session();
    let mut style = json!(s.model().door_styles[0]);
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    let name = s.model().door_styles[0].name.clone();
    let change = json!({ "do": "change_door_style", "name": name, "style": style });
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        serde_json::from_value(
            json!({ "do": "add_door", "id": id(2), "kind": "door", "at": [2.0, 0.0, 0.0],
            "settings": json!(DoorKind::Door.starting_settings()) }),
        )
        .unwrap(),
        serde_json::from_value(change).unwrap(),
    ])
    .unwrap();
    let all = everything(&s);
    all.doors[0]
        .parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Hardware"))
        .filter_map(|p| curvalite_core::preview::bounds(&p.body))
        // The hinges are small and at the ends of the leaf; what is left is the handle, each side in one piece.
        .filter(|b| (b[0][2] + b[1][2]) / 2.0 > 0.5 && (b[0][2] + b[1][2]) / 2.0 < 1.5)
        .collect()
}

#[test]
fn a_door_starts_with_one_lever_and_a_plate_on_the_interior_side() {
    let one = hardware(json!({}));
    let both = hardware(json!({ "handle_side": "both" }));
    let plain = hardware(json!({ "handle_plate": "none" }));
    assert!(both.len() > one.len(), "{} {}", both.len(), one.len());
    assert_eq!(one.len(), plain.len() + 1, "a plate under the lever");
    assert_eq!(plain.len(), 1, "one side only");
    assert_eq!(both.len(), 4, "a lever and a plate on each side");
}

#[test]
fn the_edge_offset_moves_the_handle_and_one_that_opo_cannot_make_is_still_kept() {
    let x = |edge: f64| {
        let b = hardware(
            json!({ "handle_edge": edge, "handle_plate": "none", "handle_side": "interior" }),
        );
        let all = b.iter().fold(None::<[f64; 2]>, |a, p| {
            let (lo, hi) = (p[0][0], p[1][0]);
            Some(a.map_or([lo, hi], |a| [a[0].min(lo), a[1].max(hi)]))
        });
        let all = all.unwrap();
        (all[0] + all[1]).abs() / 2.0
    };
    // 25 mm is less than OPO's smallest backset, so the handle is moved by hand; 55 mm is not.
    assert!(x(0.025) > x(0.055) + 0.02, "{} {}", x(0.025), x(0.055));
}

#[test]
fn a_stop_depth_is_kept_in_the_style_and_one_that_is_too_deep_is_refused() {
    let mut s = session();
    let mut style = json!(s.model().door_styles[0]);
    assert_eq!(style["stop_depth"], json!(0.03));
    style["stop_depth"] = json!(0.5);
    let name = s.model().door_styles[0].name.clone();
    let change = json!({ "do": "change_door_style", "name": name, "style": style });
    assert!(s.apply(&[serde_json::from_value(change).unwrap()]).is_err());
}

/// The handle of the first door style with these values: the bounds of each piece that is not a hinge.
fn handle_pieces(values: serde_json::Value) -> Vec<[[f64; 3]; 2]> {
    let mut s = session();
    let mut style = json!(s.model().door_styles[0]);
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    let name = s.model().door_styles[0].name.clone();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        serde_json::from_value(
            json!({ "do": "add_door", "id": id(2), "kind": "door", "at": [2.0, 0.0, 0.0],
            "settings": json!(DoorKind::Door.starting_settings()) }),
        )
        .unwrap(),
        serde_json::from_value(json!({ "do": "change_door_style", "name": name, "style": style }))
            .unwrap(),
    ])
    .unwrap();
    everything(&s).doors[0]
        .parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Hardware"))
        .filter_map(|p| curvalite_core::preview::bounds(&p.body))
        .filter(|b| b[1][0] - b[0][0] > 0.03)
        .collect()
}

#[test]
fn the_height_of_a_handle_counts_from_the_top_the_middle_or_the_bottom_of_the_leaf() {
    let z = |from: &str, height: f64| {
        let p = handle_pieces(json!({ "handle_from": from, "handle_height": height,
            "handle_plate": "none", "handle_side": "interior" }));
        assert_eq!(p.len(), 1, "{from}");
        (p[0][0][2] + p[0][1][2]) / 2.0
    };
    let (top, middle, bottom) = (z("top", 0.1), z("middle", 0.0), z("bottom", 0.9));
    assert!(top > middle && middle > bottom, "{top} {middle} {bottom}");
    assert!((top - 1.82).abs() < 0.03, "{top}");
    assert!((middle - 1.0).abs() < 0.06, "{middle}");
    assert!((bottom - 0.9).abs() < 0.06, "{bottom}");
    // An offset in the other direction.
    assert!(z("middle", -0.2) < middle - 0.15);
}

#[test]
fn a_round_plate_is_a_block_of_many_sides_as_wide_as_it_is_high() {
    let plain = handle_pieces(json!({ "handle_plate": "none", "handle_side": "interior" }));
    let round = handle_pieces(json!({ "handle_plate": "round", "handle_side": "interior" }));
    assert_eq!(round.len(), plain.len() + 1);
    let plate = round.iter().find(|b| {
        (b[1][0] - b[0][0] - 0.09).abs() < 0.002 && (b[1][2] - b[0][2] - 0.09).abs() < 0.002
    });
    assert!(plate.is_some(), "{round:?}");
}
