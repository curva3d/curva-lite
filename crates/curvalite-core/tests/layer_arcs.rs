//! The lines between the layers of a curved wall are arcs of the wall, also where a door cuts them.
//!
//! Hand figure: a half circle wall from (-10, 0) to (10, 0) through (0, 10), so its centre is
//! (0, 0) and its middle line is at radius 10. The wall frame starts at its first end, so there the
//! centre is (10, 0). Each layer arc is about that centre, so each of its
//! points is at a radius from 9.5 to 10.5, which is inside the wall's thickness.

mod common;

use common::{add_door, id, session, shape, styled};
use curvalite_core::{Edit, Session};
use serde_json::json;

fn curve(n: u128, through: Option<[f64; 2]>) -> Edit {
    serde_json::from_value(json!({ "do": "curve_wall", "id": id(n), "through": through })).unwrap()
}

/// The layer arcs of wall 1 in a plan cut at a height.
fn plan_arcs(s: &Session, z: f64) -> Vec<[[f64; 3]; 3]> {
    s.cut_lines(z)
        .into_iter()
        .filter(|c| c.id == id(1))
        .flat_map(|c| c.arcs)
        .collect()
}

#[test]
fn a_curved_wall_has_its_layer_lines_as_arcs_of_the_wall() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    let straight = shape(&s, 1);
    assert!(
        !straight.layer_lines.is_empty(),
        "the straight wall has no layer lines"
    );
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    let curved = shape(&s, 1);
    assert!(
        !curved.layer_arcs.is_empty(),
        "the curved wall has no layer arcs"
    );
    for arc in &curved.layer_arcs {
        for p in arc {
            let r = ((p[0] - 10.0).powi(2) + p[1] * p[1]).sqrt();
            assert!((9.5..=10.5).contains(&r), "a layer arc point at radius {r}");
        }
    }
}

#[test]
fn a_curved_wall_with_a_door_has_its_layer_arcs_cut_about_the_same_centre() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    let plain = plan_arcs(&s, 1.0);
    assert!(!plain.is_empty(), "no layer arcs in the plan");
    s.apply(&[add_door(2, [0.0, 10.0])]).unwrap();
    let cut = plan_arcs(&s, 1.0);
    assert!(
        cut.len() > plain.len(),
        "the door did not cut the layer arcs: {} then {}",
        plain.len(),
        cut.len()
    );
    for arc in &cut {
        for p in arc {
            let r = ((p[0] - 10.0).powi(2) + p[1] * p[1]).sqrt();
            assert!(
                (9.5..=10.5).contains(&r),
                "a layer arc point at radius {r} beside the door"
            );
        }
        // No piece is left where the door is, at the top of the arc.
        let mid = arc[1];
        assert!(
            !((mid[0] - 10.0).abs() < 0.3 && mid[1] > 9.5),
            "a layer arc lies where the door is: {mid:?}"
        );
    }
}

#[test]
fn a_door_in_a_curved_wall_cuts_its_solid_along_the_arc() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    let whole = shape(&s, 1).volume;
    s.apply(&[add_door(2, [0.0, 10.0])]).unwrap();
    let cut = shape(&s, 1).volume;
    let lost = whole - cut;
    // A door 0.9 m wide and 2.1 m high through a wall 0.35 m thick takes about 0.66 m3, and the
    // curve makes the wall a little longer where the door is.
    assert!(
        lost > 0.4 && lost < 0.9,
        "the door took {lost} m3 from the curved wall"
    );
}

#[test]
fn a_curved_wall_stays_in_the_floor_plan_with_its_layer_arcs() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [0.0, 2.0], [4.0, 2.0])])
        .unwrap();
    s.apply(&[curve(1, Some([2.0, 4.0]))]).unwrap();
    let plan = s.plan_lines(1.4, &[]);
    let wall = plan
        .iter()
        .find(|c| c.id == id(1))
        .expect("the curved wall is in the plan");
    assert!(!wall.arcs.is_empty(), "its layers are arcs in the plan");
}
