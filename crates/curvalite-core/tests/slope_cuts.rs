//! Sloped slabs and walls cut each other by their kinds of layer, as level slabs and walls do.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const SLAB: u128 = 1;
const WALL: u128 = 2;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// 4 m by 3 m seen from above, rising 2 m over the 4 m, from a height of 1 m.
fn ramp() -> Edit {
    edit(json!({ "do": "add_slab", "id": id(SLAB), "settings": {},
        "outline": { "kind": "sloped", "rings": [[[0, 0, 1], [4, 0, 3], [4, 3, 3], [0, 3, 1]]] } }))
}

/// Across the slab, half way up it.
fn wall() -> Edit {
    edit(
        json!({ "do": "add_wall", "id": id(WALL), "start": [2.0, -1.0], "end": [2.0, 4.0],
        "settings": { "height": 3.0 } }),
    )
}

/// The volumes of the solids of the slab and of the wall.
fn volumes(s: &Session) -> (f64, f64) {
    let c = s.shapes(&[id(SLAB), id(WALL)]).unwrap();
    assert!(c.problems.is_empty(), "{:?}", c.problems);
    let slab = c.slabs.first().and_then(|x| x.solid.as_ref());
    let wall = c.walls.first().and_then(|x| x.solid.as_ref());
    (
        slab.map_or(0.0, |b| b.volume()),
        wall.map_or(0.0, |b| b.volume()),
    )
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    for one in edits {
        s.apply(std::slice::from_ref(one)).unwrap();
    }
    s
}

#[test]
fn a_wall_goes_through_a_sloped_slab_in_either_order() {
    let slab = volumes(&made(&[ramp()])).0;
    let whole = volumes(&made(&[wall()])).1;
    for edits in [[ramp(), wall()], [wall(), ramp()]] {
        let mut s = made(&edits);
        let (cut_slab, cut_wall) = volumes(&s);
        assert!(cut_slab < slab - 0.01, "{cut_slab} of {slab}");
        assert!(cut_wall <= whole + 1e-6, "{cut_wall} of {whole}");
        // Together they fill their space once.
        assert!(cut_slab + cut_wall < slab + whole - 0.01);
        let shown = s.shapes(&[id(SLAB)]).unwrap().slabs[0].volume;
        assert!(
            (shown - cut_slab).abs() < 1e-6,
            "{shown} against {cut_slab}"
        );
        s.apply(&[edit(json!({ "do": "delete", "ids": [id(WALL)] }))])
            .unwrap();
        assert!(
            (volumes(&s).0 - slab).abs() < 1e-6,
            "the slab is whole again"
        );
    }
}

#[test]
fn a_wall_moved_away_leaves_the_sloped_slab_whole() {
    let slab = volumes(&made(&[ramp()])).0;
    let mut s = made(&[ramp(), wall()]);
    s.apply(&[edit(
        json!({ "do": "transform", "ids": [id(WALL)], "by": { "kind": "move", "by": [20, 0, 0] } }),
    )])
    .unwrap();
    assert!((volumes(&s).0 - slab).abs() < 1e-6);
}

#[test]
fn the_core_of_the_slab_takes_the_finishes_of_the_wall() {
    let thick = edit(
        json!({ "do": "add_wall", "id": id(WALL), "start": [2.0, -1.0], "end": [2.0, 4.0],
        "settings": { "height": 3.0, "style": "Outside wall 350 mm" } }),
    );
    let whole = volumes(&made(std::slice::from_ref(&thick))).1;
    let (slab, wall) = volumes(&made(&[ramp(), thick]));
    let alone = volumes(&made(&[ramp()])).0;
    // The finishes, 0.15 m of them, lose what is inside the core of the slab, which is 0.2 m thick.
    let angle = (0.5f64).atan();
    let thickness = made(&[ramp()]).shapes(&[id(SLAB)]).unwrap().slabs[0].thickness;
    let upright = thickness / angle.cos();
    let core = 0.2 / angle.cos();
    assert!(
        (whole - wall - 0.15 * 3.0 * core).abs() < 2e-3,
        "{whole} - {wall}"
    );
    // The core of the wall, 0.2 m, goes through the slab.
    assert!(
        (alone - slab - 0.2 * 3.0 * upright).abs() < 2e-3,
        "{alone} - {slab}"
    );
}

#[test]
fn a_wall_that_goes_up_to_a_sloped_slab_takes_nothing_from_it() {
    let high = edit(json!({ "do": "add_slab", "id": id(SLAB), "settings": {},
        "outline": { "kind": "sloped", "rings": [[[0, 0, 3], [4, 0, 4], [4, 3, 4], [0, 3, 3]]] } }));
    let alone = volumes(&made(std::slice::from_ref(&high))).0;
    let mut s = made(&[high, wall()]);
    s.apply(&[edit(
        json!({ "do": "extend", "ids": [id(WALL)], "side": "top", "to": [id(SLAB)] }),
    )])
    .unwrap();
    assert!((volumes(&s).0 - alone).abs() < 1e-6);
}

/// A level slab over the same 4 m by 3 m, 2 m high, so that the ramp passes through it.
fn flat() -> Edit {
    edit(
        json!({ "do": "add_slab", "id": id(3), "settings": { "elevation": 2.0 },
        "outline": { "kind": "area", "area": { "boundary": [[0, 0], [4, 0], [4, 3], [0, 3]], "holes": [] } } }),
    )
}

/// The volume of the slab with this id, as it is shown.
fn shown(s: &Session, n: u128) -> f64 {
    s.shapes(&[id(n)]).unwrap().slabs[0].volume
}

#[test]
fn a_level_slab_and_a_sloped_slab_that_are_not_ordered_cut_the_same_in_either_order() {
    // Slabs that are not made one over the other have no order. A core still goes before a finish, so the cut
    // is there, but it must not depend on which slab was made first (docs/behaviour/27).
    let ramp_whole = shown(&made(&[ramp()]), SLAB);
    let flat_whole = shown(&made(&[flat()]), 3);
    let [a, b] = [[ramp(), flat()], [flat(), ramp()]].map(|edits| {
        let s = made(&edits);
        (shown(&s, SLAB), shown(&s, 3))
    });
    assert!((a.0 - b.0).abs() < 1e-6, "ramp {} against {}", a.0, b.0);
    assert!((a.1 - b.1).abs() < 1e-6, "flat {} against {}", a.1, b.1);
    assert!(a.0 <= ramp_whole + 1e-6 && a.1 <= flat_whole + 1e-6);
}
