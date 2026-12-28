//! The planes that a stair's underside is taken to be, against the solid that OPO makes for the same stair: at a
//! few points under a straight flight and under a landing, the solid's lowest height is within 1 mm of the plane.

mod common;

use common::{contains, id, session};
use curvalite_core::stair_layout::stair_undersides;
use curvalite_core::{Edit, Session};
use opo_engine::Body;
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

/// The lowest height of the solid over a point, found by stepping up 1 mm from below the plane and then halving.
fn lowest(body: &Body, x: f64, y: f64, plane: f64) -> f64 {
    let mut below = plane - 0.5;
    let mut z = below;
    while !contains(body, [x, y, z]) {
        below = z;
        z += 0.001;
        assert!(z < plane + 0.5, "no solid over ({x}, {y}) near {plane}");
    }
    let (mut lo, mut hi) = (below, z);
    for _ in 0..30 {
        let mid = (lo + hi) / 2.0;
        if contains(body, [x, y, mid]) {
            hi = mid;
        } else {
            lo = mid;
        }
    }
    hi
}

fn compare(s: &Session, points: &[(usize, [f64; 2])]) {
    let record = &s.model().stairs[&id(1)];
    let planes = stair_undersides(record).unwrap();
    let body = s
        .shapes(&[id(1)])
        .unwrap()
        .stairs
        .remove(0)
        .solid
        .expect("the stair has a solid");
    for (index, [x, y]) in points {
        let plane = planes[*index].height([*x, *y]);
        let solid = lowest(&body, *x, *y, plane);
        assert!(
            (solid - plane).abs() <= 0.001,
            "plane {index} at ({x}, {y}): the solid is {solid:.4} m, the plane {plane:.4} m"
        );
    }
}

#[test]
fn a_straight_stair_underside_is_the_plane_under_its_treads() {
    let s = made(&[edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [],
        "towards": [1.0, 0.0],
        "settings": { "steps": 12, "height": 3.0, "tread": 0.28, "width": 1.0 }
    }))]);
    // Points in the middle of three treads, along the middle of the flight.
    let points: Vec<(usize, [f64; 2])> = [1.0, 4.5, 8.5]
        .iter()
        .map(|k| (0, [k * 0.28, 0.0]))
        .collect();
    compare(&s, &points);
}

#[test]
fn a_stair_with_a_landing_has_the_same_underside_under_each_flight_and_the_landing() {
    let s = made(&[edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [[2.5, 0.0]],
        "towards": [2.5, 3.0],
        "settings": { "steps": 14, "height": 3.0, "tread": 0.28, "width": 1.0 }
    }))]);
    let record = &s.model().stairs[&id(1)];
    let planes = stair_undersides(record).unwrap();
    assert_eq!(planes.len(), 3, "a flight, a landing and a flight");
    let centre = |p: &curvalite_core::area::Area| {
        let n = p.boundary.len() as f64;
        let sum = p
            .boundary
            .iter()
            .fold([0.0, 0.0], |a, q| [a[0] + q[0], a[1] + q[1]]);
        [sum[0] / n, sum[1] / n]
    };
    let first = [planes[0].origin[0] + 0.5, planes[0].origin[1]];
    let landing = centre(&planes[1].outline);
    let second = [planes[2].origin[0], planes[2].origin[1] + 0.5];
    compare(&s, &[(0, first), (1, landing), (2, second)]);
}

#[test]
fn every_flight_after_a_landing_starts_a_riser_above_it() {
    let s = made(&[edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [[2.0, 0.0], [2.0, 2.5]],
        "towards": [5.0, 2.5],
        "settings": { "steps": 18, "height": 3.0, "tread": 0.28, "width": 1.0 }
    }))]);
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    assert_eq!(planes.len(), 5, "three flights and two landings");
    let along = |i: usize, d: f64| {
        let (o, w) = (planes[i].origin, planes[i].way);
        (i, [o[0] + w[0] * d, o[1] + w[1] * d])
    };
    let corner = |i: usize| {
        let b = &planes[i].outline.boundary;
        let n = b.len() as f64;
        let sum = b.iter().fold([0.0, 0.0], |a, q| [a[0] + q[0], a[1] + q[1]]);
        (i, [sum[0] / n, sum[1] / n])
    };
    compare(
        &s,
        &[
            along(0, 0.5),
            corner(1),
            along(2, 0.5),
            corner(3),
            // The last flight has one tread, of 0.28 m.
            along(4, 0.1),
        ],
    );
}

#[test]
fn a_flat_flight_has_a_level_underside() {
    let s = made(&[
        edit(json!({
            "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [[2.5, 0.0]],
            "towards": [2.5, 3.0],
            "settings": { "steps": 14, "height": 3.0, "tread": 0.28, "width": 1.0 }
        })),
        edit(json!({ "do": "change_stairs", "ids": [id(1)], "settings": { "flat_flights": "2" } })),
    ]);
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let flat = &planes[2];
    assert_eq!(flat.slope, 0.0);
    let b = &flat.outline.boundary;
    let middle = [(b[0][0] + b[2][0]) / 2.0, (b[0][1] + b[2][1]) / 2.0];
    compare(&s, &[(2, middle)]);
}

#[test]
fn a_flat_flight_in_the_middle_has_a_level_underside() {
    let s = made(&[
        edit(json!({
            "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [[2.0, 0.0], [2.0, 1.5]],
            "towards": [0.0, 1.5],
            "settings": { "steps": 15, "height": 3.0, "tread": 0.28, "width": 1.0 }
        })),
        edit(json!({ "do": "change_stairs", "ids": [id(1)], "settings": { "flat_flights": "2" } })),
    ]);
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let flats: Vec<_> = planes
        .iter()
        .enumerate()
        .filter(|(_, p)| p.slope == 0.0)
        .collect();
    assert!(!flats.is_empty(), "a flat flight has a level plane");
    for (index, plane) in flats {
        let b = &plane.outline.boundary;
        let middle = [(b[0][0] + b[2][0]) / 2.0, (b[0][1] + b[2][1]) / 2.0];
        compare(&s, &[(index, middle)]);
    }
}
