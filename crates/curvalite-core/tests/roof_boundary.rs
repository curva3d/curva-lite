//! Subtract Boundary and Add Boundary of a roof (docs/behaviour/roof-courtyard.md): a closed boundary taken away from a roof makes a
//! courtyard, or cuts the outline; added back, it fills the courtyard it covers.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const ROOF: u128 = 1;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A 10 m square roof with no courtyard.
fn roof() -> Session {
    let mut s = session();
    let square = [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]];
    s.apply(&[edit(json!({ "do": "add_roof", "id": id(ROOF),
        "outline": { "kind": "area", "area": { "boundary": square, "holes": [] } } }))])
        .unwrap();
    s
}

fn boundary(s: &mut Session, what: &str, corners: &[[f64; 2]]) -> Result<(), String> {
    s.apply(&[edit(
        json!({ "do": what, "ids": [id(ROOF)], "boundary": corners }),
    )])
    .map(|_| ())
    .map_err(|e| e.0)
}

/// The courtyards of the roof, and the outline of it.
fn parts(s: &Session) -> (usize, Vec<[f64; 2]>) {
    let r = &s.model().roofs[&id(ROOF)].area;
    (r.holes.len(), r.boundary.clone())
}

#[test]
fn a_boundary_inside_the_roof_makes_a_courtyard_and_adding_it_back_fills_it() {
    let mut s = roof();
    let court = [[4.0, 4.0], [6.0, 4.0], [6.0, 6.0], [4.0, 6.0]];
    boundary(&mut s, "subtract_boundary", &court).unwrap();
    let (holes, outline) = parts(&s);
    assert_eq!(holes, 1, "the boundary makes one courtyard");
    assert_eq!(outline.len(), 4, "the outline stays a square");

    boundary(&mut s, "add_boundary", &court).unwrap();
    let (holes, _) = parts(&s);
    assert_eq!(holes, 0, "adding the boundary back fills the courtyard");
}

#[test]
fn a_boundary_across_the_outline_cuts_it() {
    let mut s = roof();
    boundary(
        &mut s,
        "subtract_boundary",
        &[[8.0, -2.0], [12.0, -2.0], [12.0, 12.0], [8.0, 12.0]],
    )
    .unwrap();
    let (holes, outline) = parts(&s);
    assert_eq!(holes, 0, "no courtyard, the boundary is on the edge");
    let most = outline.iter().map(|p| p[0]).fold(f64::MIN, f64::max);
    assert!(
        (most - 8.0).abs() < 1e-6,
        "the outline is cut back to x 8, found {most}"
    );
}

#[test]
fn a_boundary_beside_the_roof_changes_nothing() {
    let mut s = roof();
    let before = parts(&s);
    let err = boundary(
        &mut s,
        "subtract_boundary",
        &[[20.0, 0.0], [22.0, 0.0], [22.0, 2.0], [20.0, 2.0]],
    )
    .unwrap_err();
    assert!(err.contains("beside"), "{err}");
    assert_eq!(parts(&s).0, before.0);
}

/// A point turned about the origin by `deg`.
fn turn(p: [f64; 2], deg: f64) -> [f64; 2] {
    let (s, c) = deg.to_radians().sin_cos();
    [p[0] * c - p[1] * s, p[0] * s + p[1] * c]
}

/// A 10 by 6 m roof turned 30 degrees, each edge with its own slope: edge 1 at 25, edge 2 at 35, edge 3 at 45, edge 4 at 55.
fn turned_roof() -> Session {
    let mut s = session();
    let corners = [[0.0, 0.0], [10.0, 0.0], [10.0, 6.0], [0.0, 6.0]].map(|p| turn(p, 30.0));
    s.apply(&[edit(json!({ "do": "add_roof", "id": id(ROOF),
        "outline": { "kind": "area", "area": { "boundary": corners, "holes": [] } },
        "settings": { "form": "by_edge", "edge_slopes": [[1, 25.0], [2, 35.0], [3, 45.0], [4, 55.0]] } }))])
        .unwrap();
    s
}

/// Each edge of the outline as its two corners and its slope.
fn edges(s: &Session) -> Vec<([f64; 2], [f64; 2], f64)> {
    let r = &s.model().roofs[&id(ROOF)];
    let b = &r.area.boundary;
    let n = b.len();
    (0..n)
        .map(|i| {
            let angle = r
                .settings
                .edge_slopes
                .iter()
                .find(|e| e.edge == i + 1)
                .map_or(r.settings.slope, |e| e.angle);
            (b[i], b[(i + 1) % n], angle)
        })
        .collect()
}

fn same(a: [f64; 2], b: [f64; 2]) -> bool {
    (a[0] - b[0]).abs() < 1e-6 && (a[1] - b[1]).abs() < 1e-6
}

/// Every edge of `before` whose two corners are still next to each other in `after` keeps its slope. Returns how many were checked.
fn untouched_keep_their_slopes(
    before: &[([f64; 2], [f64; 2], f64)],
    after: &[([f64; 2], [f64; 2], f64)],
) -> usize {
    let mut checked = 0;
    for (p, q, angle) in before {
        if let Some((_, _, now)) = after.iter().find(|(a, b, _)| same(*a, *p) && same(*b, *q)) {
            assert!(
                (now - angle).abs() < 1e-9,
                "the edge from {p:?} to {q:?} was {angle}, now {now}"
            );
            checked += 1;
        }
    }
    checked
}

#[test]
fn a_courtyard_on_a_turned_roof_leaves_every_edge_with_its_slope() {
    let mut s = turned_roof();
    let before = edges(&s);
    let court = [[4.0, 2.0], [6.0, 2.0], [6.0, 4.0], [4.0, 4.0]].map(|p| turn(p, 30.0));
    boundary(&mut s, "subtract_boundary", &court).unwrap();
    assert_eq!(
        untouched_keep_their_slopes(&before, &edges(&s)),
        4,
        "all four edges keep their corners"
    );
    boundary(&mut s, "add_boundary", &court).unwrap();
    assert_eq!(parts(&s).0, 0);
    assert_eq!(untouched_keep_their_slopes(&before, &edges(&s)), 4);
}

#[test]
fn a_cut_across_an_edge_on_a_turned_roof_keeps_the_slope_of_the_edges_it_leaves() {
    let mut s = turned_roof();
    let before = edges(&s);
    let cut = [[8.0, -2.0], [12.0, -2.0], [12.0, 8.0], [8.0, 8.0]].map(|p| turn(p, 30.0));
    boundary(&mut s, "subtract_boundary", &cut).unwrap();
    let kept = untouched_keep_their_slopes(&before, &edges(&s));
    assert!(
        kept >= 1,
        "the edge on the far side is still there with its corners"
    );
}

/// Signed area of a closed curve: positive when it runs counter-clockwise.
fn signed_area(pts: &[[f64; 2]]) -> f64 {
    let n = pts.len();
    (0..n)
        .map(|i| pts[i][0] * pts[(i + 1) % n][1] - pts[(i + 1) % n][0] * pts[i][1])
        .sum::<f64>()
        / 2.0
}

#[test]
fn a_clockwise_roof_and_a_clockwise_or_counter_clockwise_courtyard_give_the_same_result() {
    for court_reversed in [false, true] {
        let mut s = session();
        // The same turned roof, but its outline runs clockwise.
        let mut corners = [[0.0, 0.0], [10.0, 0.0], [10.0, 6.0], [0.0, 6.0]]
            .map(|p| turn(p, 30.0))
            .to_vec();
        corners.reverse();
        s.apply(&[edit(json!({ "do": "add_roof", "id": id(ROOF),
            "outline": { "kind": "area", "area": { "boundary": corners, "holes": [] } },
            "settings": { "form": "by_edge", "edge_slopes": [[1, 25.0], [2, 35.0], [3, 45.0], [4, 55.0]] } }))])
            .unwrap();
        let before = edges(&s);
        let outline_sign = signed_area(&parts(&s).1).signum();

        let mut court = [[4.0, 2.0], [6.0, 2.0], [6.0, 4.0], [4.0, 4.0]]
            .map(|p| turn(p, 30.0))
            .to_vec();
        if court_reversed {
            court.reverse();
        }
        boundary(&mut s, "subtract_boundary", &court).unwrap();
        let (holes, outline) = parts(&s);
        assert_eq!(holes, 1, "reversed courtyard: {court_reversed}");
        assert_eq!(
            signed_area(&outline).signum(),
            outline_sign,
            "the outline keeps its winding"
        );
        assert_eq!(
            untouched_keep_their_slopes(&before, &edges(&s)),
            4,
            "reversed courtyard: {court_reversed}"
        );

        boundary(&mut s, "add_boundary", &court).unwrap();
        assert_eq!(
            parts(&s).0,
            0,
            "adding back fills the courtyard, reversed: {court_reversed}"
        );
        assert_eq!(untouched_keep_their_slopes(&before, &edges(&s)), 4);
    }
}

/// A corner that is dragged, as a handle does.
fn drag(s: &mut Session, ring: usize, corner: usize, to: [f64; 2]) -> Result<(), String> {
    s.apply(&[edit(json!({ "do": "move_roof_corner", "id": id(ROOF),
        "ring": ring, "corner": corner, "to": to }))])
        .map(|_| ())
        .map_err(|e| e.0)
}

#[test]
fn a_corner_of_a_courtyard_moves_alone_and_the_outline_stays() {
    let mut s = roof();
    let court = [[4.0, 4.0], [6.0, 4.0], [6.0, 6.0], [4.0, 6.0]];
    boundary(&mut s, "subtract_boundary", &court).unwrap();
    let before = s.model().roofs[&id(ROOF)].area.clone();
    let from = before.holes[0]
        .iter()
        .position(|p| *p == [4.0, 4.0])
        .unwrap();
    drag(&mut s, 1, from, [3.0, 2.0]).unwrap();
    let after = s.model().roofs[&id(ROOF)].area.clone();
    assert_eq!(after.boundary, before.boundary);
    let mut expected = before.holes.clone();
    expected[0][from] = [3.0, 2.0];
    assert_eq!(after.holes, expected);
}

#[test]
fn a_corner_of_the_outline_moves_and_the_courtyard_stays() {
    let mut s = roof();
    let court = [[4.0, 4.0], [6.0, 4.0], [6.0, 6.0], [4.0, 6.0]];
    boundary(&mut s, "subtract_boundary", &court).unwrap();
    let before = s.model().roofs[&id(ROOF)].area.clone();
    let from = before.boundary.iter().position(|p| *p == [10.0, 10.0]);
    drag(&mut s, 0, from.unwrap(), [12.0, 11.0]).unwrap();
    let after = s.model().roofs[&id(ROOF)].area.clone();
    assert_eq!(after.holes, before.holes);
    assert!(after.boundary.contains(&[12.0, 11.0]), "{after:?}");
    assert!(after.boundary.contains(&[0.0, 11.0]), "{after:?}");
}

#[test]
fn a_corner_that_would_cross_the_courtyard_and_one_that_is_not_there_are_refused() {
    let mut s = roof();
    let court = [[4.0, 4.0], [6.0, 4.0], [6.0, 6.0], [4.0, 6.0]];
    boundary(&mut s, "subtract_boundary", &court).unwrap();
    let before = s.model().clone();
    let far = before.roofs[&id(ROOF)].area.boundary.iter();
    let far = far.clone().position(|p| *p == [10.0, 10.0]).unwrap();
    drag(&mut s, 0, far, [5.0, 5.0]).unwrap_err();
    drag(&mut s, 1, 0, [20.0, 20.0]).unwrap_err();
    drag(&mut s, 1, 9, [5.0, 5.0]).unwrap_err();
    drag(&mut s, 2, 0, [5.0, 5.0]).unwrap_err();
    assert_eq!(*s.model(), before);
}
