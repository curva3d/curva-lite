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
