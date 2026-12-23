//! A curtain wall that leans, and one made from a leaning rectangular surface.

mod common;

use common::{id, session};
use curvalite_core::curtain_wall_surface::from_surface;
use curvalite_core::preview::bounds;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const WALL: u128 = 1;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A curtain wall of 4 m along x, 3 m high along its face.
fn made(lean: f64) -> Session {
    let mut s = session();
    s.apply(&[common::curtain::curtain(
        WALL,
        [0.0, 0.0],
        [4.0, 0.0],
        &json!({ "height": 3.0, "lean": lean }),
    )])
    .unwrap();
    s
}

/// The box of all its solids in its frame, and their volume.
fn size(s: &Session) -> ([[f64; 3]; 2], f64) {
    let c = s.shapes(&[id(WALL)]).unwrap();
    assert!(c.problems.is_empty(), "{:?}", c.problems);
    let parts = &c.curtain_walls[0].parts;
    let boxes = parts.iter().filter_map(|p| bounds(&p.body));
    let all = boxes.reduce(|a, b| {
        [
            [0, 1, 2].map(|i| a[0][i].min(b[0][i])),
            [0, 1, 2].map(|i| a[1][i].max(b[1][i])),
        ]
    });
    (all.unwrap(), c.curtain_walls[0].volume)
}

#[test]
fn a_leaning_curtain_wall_goes_over_to_its_front() {
    let ([low, high], volume) = size(&made(0.0));
    let ([leaning_low, leaning_high], same) = size(&made(30.0));
    let (sin, cos) = 30f64.to_radians().sin_cos();
    assert!((volume - same).abs() < 1e-6, "{volume} {same}");
    assert!((leaning_high[2] - (high[2] * cos - low[1] * sin)).abs() < 0.05);
    // Its front is to the right of its line, and its top is there.
    assert!(
        leaning_low[1] < low[1] - 1.0,
        "{} {}",
        leaning_low[1],
        low[1]
    );
    assert!(leaning_high[1] <= high[1] + 0.05);
    let s = made(30.0);
    assert_eq!(
        s.model().curtain_walls[&id(WALL)].version,
        curvalite_core::versions::CURTAIN_WALL_LEANING
    );
}

#[test]
fn a_leaning_surface_gives_its_lean_and_the_height_along_it() {
    // It leans 1 m over 2 m of height towards -y, the front of a line along x.
    let surface = [
        [0.0, 0.0, 0.0],
        [4.0, 0.0, 0.0],
        [4.0, -1.0, 2.0],
        [0.0, -1.0, 2.0],
    ];
    let wall = from_surface(&surface).unwrap();
    let way = (wall.end[0] - wall.start[0]).signum();
    assert!(
        (wall.lean - way * 0.5f64.atan().to_degrees()).abs() < 1e-9,
        "{wall:?}"
    );
    assert!((wall.height - 5f64.sqrt()).abs() < 1e-9);
}

#[test]
fn a_mirrored_one_leans_the_other_way_in_the_model_and_a_steep_one_is_refused() {
    let mut s = made(30.0);
    s.apply(&[edit(json!({ "do": "transform", "ids": [id(WALL)],
        "by": { "kind": "mirror", "point": [0, 0], "direction": [1, 0] } }))])
        .unwrap();
    let wall = &s.model().curtain_walls[&id(WALL)];
    // Its ends change places, so that its front is the mirror image of its front.
    assert!(wall.start[0] > wall.end[0]);
    assert_eq!(wall.settings.lean, 30.0);
    let err = s
        .apply(&[edit(
            json!({ "do": "change_curtain_walls", "ids": [id(WALL)], "settings": { "lean": 70 } }),
        )])
        .unwrap_err();
    assert!(err.0.contains("60"), "{err}");
}
