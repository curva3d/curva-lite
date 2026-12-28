//! A section through a curved wall: where the cutting plane crosses each layer's arcs, a line goes up the wall.
//!
//! Hand figure: a half circle wall of centre (0, 0) and centreline radius 10 m, from (-10, 0) to (10, 0)
//! through (0, 10). Its layer boundaries lie at radii 10 + d, where d is each layer boundary's offset to the
//! left of the straight wall: 0.155, 0.035 and -0.165 m. A plane x = 5 crosses a circle of radius r at
//! y = sqrt(r^2 - 25), and only the upper arc is there.

mod common;

use common::{add_door, id, session, styled};
use curvalite_core::Edit;
use serde_json::json;

fn curve(n: u128, through: Option<[f64; 2]>) -> Edit {
    serde_json::from_value(json!({ "do": "curve_wall", "id": id(n), "through": through })).unwrap()
}

#[test]
fn a_plane_across_a_curved_wall_gives_a_line_where_it_crosses_each_layer_arc() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    let lines = s.wall_layers_at([5.0, 0.0], [1.0, 0.0]);
    let mut ys: Vec<f64> = lines
        .iter()
        .filter(|w| w.id == id(1))
        .flat_map(|w| w.lines.iter().map(|l| l[0][1]))
        .collect();
    ys.sort_by(f64::total_cmp);
    ys.dedup_by(|a, b| (*a - *b).abs() < 1e-6);
    let want: Vec<f64> = [0.155, 0.035, -0.165]
        .iter()
        .map(|d| ((10.0 + d) * (10.0 + d) - 25.0f64).sqrt())
        .collect();
    let mut want = want;
    want.sort_by(f64::total_cmp);
    assert_eq!(ys.len(), want.len(), "lines at {ys:?}, expected {want:?}");
    for (got, expect) in ys.iter().zip(&want) {
        assert!(
            (got - expect).abs() < 1e-4,
            "line at y {got}, expected {expect}"
        );
    }
}

#[test]
fn a_plane_that_misses_the_arc_gives_no_line() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    // The plane x = 12 is beyond the circle of radius 10.2 around (0, 0), so it crosses nothing.
    let lines = s.wall_layers_at([12.0, 0.0], [1.0, 0.0]);
    assert!(lines.iter().all(|w| w.id != id(1) || w.lines.is_empty()));
}

/// The points where the plane crosses the wall, as the lines' first points, sorted.
fn crossings(s: &curvalite_core::Session, start: [f64; 2], looks: [f64; 2]) -> Vec<[f64; 2]> {
    let mut at: Vec<[f64; 2]> = s
        .wall_layers_at(start, looks)
        .iter()
        .filter(|w| w.id == id(1))
        .flat_map(|w| w.lines.iter().map(|l| [l[0][0], l[0][1]]))
        .collect();
    at.sort_by(|a, b| a[0].total_cmp(&b[0]).then(a[1].total_cmp(&b[1])));
    at.dedup_by(|a, b| (a[0] - b[0]).abs() < 1e-6 && (a[1] - b[1]).abs() < 1e-6);
    at
}

/// The radii of the three layer boundaries of the wall.
fn boundary_radii() -> [f64; 3] {
    [10.155, 10.035, 9.835]
}

#[test]
fn a_radial_cut_gives_a_line_at_each_boundary_radius() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    // The plane x = 0 runs through the centre, so it crosses each boundary at its radius.
    let at = crossings(&s, [0.0, 0.0], [1.0, 0.0]);
    let mut want: Vec<f64> = boundary_radii().to_vec();
    want.sort_by(f64::total_cmp);
    assert_eq!(at.len(), 3, "{at:?}");
    for (p, r) in at.iter().zip(&want) {
        assert!(p[0].abs() < 1e-6, "not on x = 0: {p:?}");
        assert!((p[1] - r).abs() < 1e-4, "at y {}, expected {r}", p[1]);
    }
}

#[test]
fn a_plane_that_crosses_the_wall_twice_gives_two_cuts_per_boundary() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    // The plane y = 5 runs across the arc, so it crosses each boundary at x = +-sqrt(r^2 - 25).
    let at = crossings(&s, [0.0, 5.0], [0.0, 1.0]);
    assert_eq!(at.len(), 6, "{at:?}");
    let mut want: Vec<f64> = boundary_radii()
        .iter()
        .flat_map(|r| {
            let x = (r * r - 25.0f64).sqrt();
            [x, -x]
        })
        .collect();
    want.sort_by(f64::total_cmp);
    for (p, x) in at.iter().zip(&want) {
        assert!((p[0] - x).abs() < 1e-4, "at x {}, expected {x}", p[0]);
        assert!((p[1] - 5.0).abs() < 1e-6, "not on y = 5: {p:?}");
    }
}

#[test]
fn a_plane_that_touches_only_the_inner_boundary_has_no_line_for_it() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    // The plane y = 10 is beyond the inner boundary, at 9.835, so that boundary is not crossed.
    let at = crossings(&s, [0.0, 10.0], [0.0, 1.0]);
    assert_eq!(at.len(), 4, "{at:?}");
    for p in &at {
        let r = (p[0] * p[0] + 100.0f64).sqrt();
        assert!(
            (r - 10.035).abs() < 1e-4 || (r - 10.155).abs() < 1e-4,
            "{p:?} at radius {r}"
        );
    }
}

#[test]
fn a_plane_through_a_door_still_gives_the_lines_as_a_straight_wall_does() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    s.apply(&[curve(1, Some([0.0, 10.0]))]).unwrap();
    let before = crossings(&s, [0.0, 0.0], [1.0, 0.0]);
    s.apply(&[add_door(2, [0.0, 10.0])]).unwrap();
    let after = crossings(&s, [0.0, 0.0], [1.0, 0.0]);
    assert_eq!(
        before, after,
        "openings do not interrupt the layers in a section, as for a straight wall"
    );
}
