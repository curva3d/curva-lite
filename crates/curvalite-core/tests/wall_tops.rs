//! A wall that reaches a sloped slab, or slabs over parts of it, as description 47 tells: its top follows the
//! underside, it keeps its own height elsewhere, and it steps upright at the edge of a slab.

mod common;

use common::{id, session};
use curvalite_core::edit_tools::ToolEdit;
use curvalite_core::extend::ExtendSide;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const WALL: u128 = 1;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A wall of 6 m along y at x = 8, 2.7 m high.
fn walled() -> Session {
    let mut s = session();
    s.apply(&[edit(
        json!({ "do": "add_wall", "id": id(WALL), "start": [8, -1], "end": [8, 5],
        "settings": { "height": 2.7 } }),
    )])
    .unwrap();
    s
}

fn level_slab(s: &mut Session, n: u128, y: [f64; 2], top: f64) {
    let area = json!({ "boundary": [[6, y[0]], [10, y[0]], [10, y[1]], [6, y[1]]], "holes": [] });
    s.apply(&[edit(
        json!({ "do": "add_slab", "id": id(n), "settings": { "elevation": top },
        "outline": { "kind": "area", "area": area } }),
    )])
    .unwrap();
}

fn extend(s: &mut Session, to: &[u128]) {
    s.apply(&[Edit::Tool(ToolEdit::Extend {
        ids: vec![id(WALL)],
        side: ExtendSide::Top,
        to: to.iter().map(|n| id(*n)).collect(),
        faces: Vec::new(),
    })])
    .unwrap();
}

/// The volume of the wall as it is shown.
fn volume(s: &Session) -> f64 {
    let c = s.shapes(&[id(WALL)]).unwrap();
    let wall = &c.walls[0];
    assert!(c.problems.is_empty(), "{:?}", c.problems);
    let solid = wall.solid.as_ref().unwrap().volume();
    assert!(
        (solid - wall.volume).abs() < 1e-6,
        "{solid} {}",
        wall.volume
    );
    solid
}

fn close(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-3
}

#[test]
fn a_wall_steps_at_the_edge_of_a_slab_over_a_part_of_it() {
    let mut s = walled();
    let thickness = volume(&s) / (6.0 * 2.7);
    // Tops at 3.0 and 3.5; the slabs are as thick as each other.
    level_slab(&mut s, 2, [0.0, 3.0], 3.0);
    let slab = s.model().slabs[&id(2)].thickness();
    extend(&mut s, &[2]);
    let low = 3.0 - slab;
    let expected = thickness * (3.0 * 2.7 + 3.0 * low);
    assert!(close(volume(&s), expected), "{} {expected}", volume(&s));
    level_slab(&mut s, 3, [3.0, 6.0], 3.5);
    extend(&mut s, &[3]);
    let high = 3.5 - slab;
    let expected = thickness * (1.0 * 2.7 + 3.0 * low + 2.0 * high);
    assert!(close(volume(&s), expected), "{} {expected}", volume(&s));
    let wall = &s.model().walls[&id(WALL)];
    assert!(close(wall.height().unwrap(), high));
    assert_eq!(wall.version, curvalite_core::versions::WALL_STEPPED);
    // Without the slabs it is as before.
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(2), id(3)] }))])
        .unwrap();
    assert!(close(volume(&s), thickness * 6.0 * 2.7));
    assert!(s.model().walls[&id(WALL)].version < curvalite_core::versions::WALL_STEPPED);
}

#[test]
fn a_wall_follows_the_underside_of_a_sloped_slab() {
    let mut s = walled();
    let thickness = volume(&s) / (6.0 * 2.7);
    // Its top rises from 3 at y 0 to 4.5 at y 3.
    s.apply(&[edit(
        json!({ "do": "add_slab", "id": id(2), "settings": {}, "outline": { "kind": "sloped",
        "rings": [[[6, 0, 3], [10, 0, 3], [10, 3, 4.5], [6, 3, 4.5]]] } }),
    )])
    .unwrap();
    let slab = s.model().slabs[&id(2)].thickness();
    extend(&mut s, &[2]);
    let under = 3.0 - slab * 1.25f64.sqrt();
    let expected = thickness * (3.0 * 2.7 + 3.0 * (under + 0.75));
    assert!(close(volume(&s), expected), "{} {expected}", volume(&s));
    // Moving the slab up takes the top with it.
    s.apply(&[edit(json!({ "do": "transform", "ids": [id(2)],
        "by": { "kind": "move", "by": [0, 0, 1] } }))])
        .unwrap();
    let expected = expected + thickness * 3.0;
    assert!(close(volume(&s), expected), "{} {expected}", volume(&s));
}

#[test]
fn a_wall_under_one_level_slab_stays_a_plain_one() {
    let mut s = walled();
    level_slab(&mut s, 2, [-2.0, 6.0], 3.0);
    let slab = s.model().slabs[&id(2)].thickness();
    extend(&mut s, &[2]);
    let wall = &s.model().walls[&id(WALL)];
    assert!(close(wall.height().unwrap(), 3.0 - slab));
    assert!(wall.version < curvalite_core::versions::WALL_STEPPED);
    volume(&s);
}
