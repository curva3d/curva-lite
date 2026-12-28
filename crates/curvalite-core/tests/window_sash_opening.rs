//! The sashes of a hung and a sliding window move with the aperture, as VisualARQ's trials show: a hung window's one sash
//! slides up, and a sliding window's sash moves by its own width. At 0 they are closed; at 100 they are fully open.

mod common;

use common::{id, session};
use curvalite_core::preview::bounds;
use curvalite_core::session::ChangedDoor;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A one-leaf window in a wall, with its style changed by these values.
fn window_with(values: Json) -> Session {
    let mut s = session();
    s.apply(&[
        common::add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "style": "One leaf", "width": 1.2, "height": 1.2, "elevation": 0.9 }
        })),
    ])
    .unwrap();
    let mut style = json!(s.model().window_styles[0]);
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    let name = s.model().window_styles[0].name.clone();
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": name, "style": style }),
    )])
    .unwrap();
    s
}

/// The window at this aperture, in its shape.
fn at_aperture(mut s: Session, aperture: f64) -> ChangedDoor {
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "aperture": aperture } }),
    )])
    .unwrap();
    s.shapes(&[id(2)]).unwrap().doors.remove(0)
}

/// The boxes of the sashes, in the order of the parts.
fn sashes(d: &ChangedDoor) -> Vec<[[f64; 3]; 2]> {
    d.parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Sash"))
        .filter_map(|p| bounds(&p.body))
        .collect()
}

fn centre(b: &[[f64; 3]; 2], axis: usize) -> f64 {
    (b[0][axis] + b[1][axis]) / 2.0
}

#[test]
fn a_hung_windows_lower_sash_slides_up_by_its_height_and_the_upper_stays() {
    let closed = sashes(&at_aperture(window_with(json!({ "opening": "hung" })), 0.0));
    let open = sashes(&at_aperture(
        window_with(json!({ "opening": "hung" })),
        100.0,
    ));
    assert_eq!(
        closed.len(),
        open.len(),
        "the same sashes at both apertures"
    );
    assert!(!closed.is_empty(), "a hung window has its sash");
    // The two sashes are on two tracks: the lower on the room side (smaller y), the upper on the outer side.
    let near = closed.iter().map(|b| b[0][1]).fold(f64::MAX, f64::min);
    let far = closed.iter().map(|b| b[1][1]).fold(f64::MIN, f64::max);
    let split = (near + far) / 2.0;
    let lower: Vec<_> = closed.iter().filter(|b| centre(b, 1) < split).collect();
    let height = lower.iter().map(|b| b[1][2]).fold(f64::MIN, f64::max)
        - lower.iter().map(|b| b[0][2]).fold(f64::MAX, f64::min);
    assert!(!lower.is_empty(), "a hung window has a lower sash");
    let mut moved_up = 0;
    for (c, o) in closed.iter().zip(&open) {
        let rise = centre(o, 2) - centre(c, 2);
        if centre(c, 1) < split {
            assert!(
                (rise - height).abs() < 0.001,
                "the lower sash rises by its height {height}, rose {rise}"
            );
            moved_up += 1;
        } else {
            assert!(
                rise.abs() < 1e-6,
                "the upper sash stays where it is, moved {rise}"
            );
        }
    }
    assert!(moved_up > 0, "the lower sash moves");
}

#[test]
fn a_sliding_windows_sashes_move_by_their_own_width_in_opposite_directions() {
    let closed = sashes(&at_aperture(
        window_with(json!({ "opening": "sliding" })),
        0.0,
    ));
    let open = sashes(&at_aperture(
        window_with(json!({ "opening": "sliding" })),
        100.0,
    ));
    assert_eq!(
        closed.len(),
        open.len(),
        "the same sashes at both apertures"
    );
    assert!(closed.len() >= 2, "a sliding window has two sashes");
    let mid = closed.iter().map(|b| centre(b, 0)).sum::<f64>() / closed.len() as f64;
    for (c, o) in closed.iter().zip(&open) {
        let width = c[1][0] - c[0][0];
        let shift = centre(o, 0) - centre(c, 0);
        if centre(c, 0) < mid {
            assert!(
                shift > 0.5 * width,
                "the left sash moves right by about its width, moved {shift}"
            );
        } else {
            assert!(
                shift < -0.5 * width,
                "the right sash moves left by about its width, moved {shift}"
            );
        }
    }
}
