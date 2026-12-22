//! A roof and a slab cut each other (docs/behaviour/27): core goes before normal, and between two layers of
//! the same kind the roof keeps the space.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const ROOF: u128 = 1;
const SLAB: u128 = 2;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A hip roof of 10 by 6 m from the ground up.
fn roof() -> Edit {
    edit(
        json!({ "do": "add_roof", "id": id(ROOF), "settings": { "slope": 30.0 },
        "outline": { "kind": "rectangle", "from": [0, 0], "to": [10, 6], "along": [1, 0] } }),
    )
}

/// A slab of 6 by 3 m whose top is this high, turned so that its frame is not that of the roof.
fn slab(height: f64) -> Edit {
    let area = json!({ "boundary": [[8, 1.5], [8, 4.5], [2, 4.5], [2, 1.5]], "holes": [] });
    edit(
        json!({ "do": "add_slab", "id": id(SLAB), "outline": { "kind": "area", "area": area },
        "settings": { "elevation": height } }),
    )
}

fn slab_volume(s: &Session) -> f64 {
    let shapes = s.shapes(&[id(SLAB)]).unwrap();
    shapes.slabs[0].solid.as_ref().unwrap().volume()
}

fn roof_volume(s: &Session) -> f64 {
    s.shapes(&[id(ROOF)]).unwrap().roofs[0].volume
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

#[test]
fn a_roof_that_goes_through_a_slab_takes_its_space_from_it() {
    let alone = slab_volume(&made(&[slab(0.8)]));
    let both = made(&[roof(), slab(0.8)]);
    let left = slab_volume(&both);
    assert!(left < alone - 0.05, "{left} of {alone}");
    assert!(left > 0.5 * alone, "{left} of {alone}");
}

#[test]
fn a_slab_clear_of_the_roof_stays_whole_and_so_does_the_roof() {
    let alone = slab_volume(&made(&[slab(8.0)]));
    let whole = roof_volume(&made(&[roof()]));
    let both = made(&[roof(), slab(8.0)]);
    assert!((slab_volume(&both) - alone).abs() < 1e-6);
    assert!((roof_volume(&both) - whole).abs() < 1e-6);
}

#[test]
fn the_slab_is_whole_again_when_the_roof_is_gone() {
    let alone = slab_volume(&made(&[slab(0.8)]));
    let mut s = made(&[roof(), slab(0.8)]);
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(ROOF)] }))])
        .unwrap();
    assert!((slab_volume(&s) - alone).abs() < 1e-6);
}

#[test]
fn the_core_of_a_slab_takes_the_finish_of_a_roof_and_nothing_else() {
    let whole = roof_volume(&made(&[roof()]));
    let both = made(&[roof(), slab(0.8)]);
    let left = roof_volume(&both);
    assert!(left < whole - 0.01, "{left} of {whole}");
    assert!(left > 0.8 * whole, "{left} of {whole}");
}
