//! A curved wall: its arc, its layers, and its turn back to straight.
//!
//! Hand figure: a chord of 4 m with its arc 1 m from the chord, so the radius is 2.5 m and the arc
//! turns through 2 x 0.9273 rad. Its section is 0.3 m thick and 2.7 m high, and the faces of the
//! arc are concentric with it, 0.15 m either side. So the volume is 2.7 x 1.8546 x (2.5 x 0.3) = 3.7557 m3.

mod common;

use common::{add_wall, id, session, shape, styled, wall};
use curvalite_core::Edit;
use serde_json::json;

fn curve(n: u128, through: Option<[f64; 2]>) -> Edit {
    serde_json::from_value(json!({ "do": "curve_wall", "id": id(n), "through": through })).unwrap()
}

#[test]
fn a_curved_wall_is_the_arc_through_its_point() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    let straight = s.shapes(&[id(1)]).unwrap().walls[0].volume;
    assert!((straight - 3.24).abs() < 1e-6, "straight {straight}");
    s.apply(&[curve(1, Some([2.0, 1.0]))]).unwrap();
    let curved = s.shapes(&[id(1)]).unwrap().walls[0].volume;
    assert!(
        (curved - 3.7557).abs() < 1e-3,
        "curved {curved}, expected 3.7557"
    );
}

#[test]
fn a_curved_wall_has_the_layers_of_a_straight_one_in_the_same_order_and_thickness() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    let layers = |s: &curvalite_core::Session| -> Vec<(String, f64)> {
        s.shapes(&[id(1)]).unwrap().walls[0]
            .layers
            .iter()
            .map(|l| (l.name.clone(), l.thickness))
            .collect()
    };
    let straight = layers(&s);
    assert!(!straight.is_empty(), "the straight wall has no layers");
    s.apply(&[curve(1, Some([2.0, 1.0]))]).unwrap();
    assert_eq!(layers(&s), straight);
}

#[test]
fn a_curved_wall_turned_straight_again_is_the_straight_wall() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    let straight = s.shapes(&[id(1)]).unwrap().walls[0].volume;
    s.apply(&[curve(1, Some([2.0, 1.0]))]).unwrap();
    s.apply(&[curve(1, None)]).unwrap();
    let back = s.shapes(&[id(1)]).unwrap().walls[0].volume;
    assert!((back - straight).abs() < 1e-9, "back {back} of {straight}");
}

#[test]
fn a_large_half_circle_wall_is_a_true_arc_within_a_tenth_of_a_millimetre() {
    // A half circle of radius 10 m: its centre line is 10 m from the centre, the section 0.3 m thick and 2.7 m high.
    // Hand figure: the half annulus is pi/2 x (10.15^2 - 9.85^2) = pi/2 x 6, times 2.7 high = 25.4469 m3.
    // Straight pieces of 0.1 mm sagitta lose well under 0.01 m3 of it.
    let mut s = session();
    s.apply(&[add_wall(1, [-10.0, 0.0], [10.0, 0.0])]).unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    let volume = s.shapes(&[id(1)]).unwrap().walls[0].volume;
    let hand = std::f64::consts::FRAC_PI_2 * 6.0 * 2.7;
    assert!(
        (volume - hand).abs() < 1e-2,
        "half circle {volume}, expected {hand}"
    );
}

#[test]
fn a_straight_wall_continuing_a_curved_one_joins_it_at_the_end() {
    // The arc ends at (4, 0), where the straight wall starts: both are kept, and neither is lost.
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [4.0, 0.0], [8.0, 0.0]),
    ])
    .unwrap();
    let straight = s.shapes(&[id(1)]).unwrap().walls[0].volume;
    s.apply(&[curve(1, Some([2.0, 1.0]))]).unwrap();
    let walls = s.shapes(&[id(1), id(2)]).unwrap().walls;
    assert_eq!(walls.len(), 2, "both walls are still there");
    let curved = walls.iter().find(|w| w.record.id == id(1)).unwrap().volume;
    let other = walls.iter().find(|w| w.record.id == id(2)).unwrap().volume;
    assert!(
        curved > 0.0 && other > 0.0,
        "curved {curved}, straight {other}"
    );
    // The straight wall is 4 m of the same section: its volume is unchanged by the arc beside it,
    // up to the mitre where they meet.
    assert!(
        (other - straight).abs() < 0.1 * straight,
        "straight {other} against {straight}"
    );
    assert!(curved > 3.5 && curved < 3.9, "curved {curved}");
}

#[test]
fn a_u_of_a_half_circle_and_two_straight_walls_has_the_volume_of_its_three_parts() {
    // Hand figure: the half circle is 25.4469 m3 (see above). Each straight wall is 4 m x 0.3 m x 2.7 m = 3.24 m3.
    // The arc leaves each end straight up or down, so the straight walls continue it with flat butt joints,
    // and no part of one is inside another. The total is 25.4469 + 2 x 3.24 = 31.9269 m3.
    let mut s = session();
    s.apply(&[
        add_wall(1, [-10.0, 0.0], [10.0, 0.0]),
        add_wall(2, [-10.0, -4.0], [-10.0, 0.0]),
        add_wall(3, [10.0, 0.0], [10.0, -4.0]),
    ])
    .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    let walls = s.shapes(&[id(1), id(2), id(3)]).unwrap().walls;
    let total: f64 = walls.iter().map(|w| w.volume).sum();
    let hand = std::f64::consts::FRAC_PI_2 * 6.0 * 2.7 + 2.0 * 3.24;
    assert!(
        (total - hand).abs() < 0.02,
        "total {total}, expected {hand}"
    );
}

#[test]
fn a_curved_wall_is_as_long_as_its_arc_for_a_table_and_for_its_area() {
    // A half circle of radius 10 m has an arc of 10 pi = 31.4159 m, where its chord is 20 m.
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    let curve: Edit =
        serde_json::from_value(json!({ "do": "curve_wall", "id": id(1), "through": [0.0, 10.0] }))
            .unwrap();
    s.apply(&[curve]).unwrap();
    let w = wall(&s, 1);
    assert!(
        (w.path_length() - 10.0 * std::f64::consts::PI).abs() < 1e-3,
        "arc {}",
        w.path_length()
    );
    let changed = shape(&s, 1);
    assert!(
        (changed.area - w.path_length() * 2.7).abs() < 1e-3,
        "area {}",
        changed.area
    );
}
