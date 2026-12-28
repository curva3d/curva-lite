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

/// A sloped slab over the same 6 by 3 m, rising 2 m from `low` at x = 2 to `low` + 2 m at x = 8.
fn sloped(low: f64) -> Edit {
    let ring = json!([
        [2, 1.5, low],
        [8, 1.5, low + 2.0],
        [8, 4.5, low + 2.0],
        [2, 4.5, low]
    ]);
    edit(json!({ "do": "add_slab", "id": id(SLAB), "settings": {},
        "outline": { "kind": "sloped", "rings": [ring] } }))
}

#[test]
fn a_roof_takes_its_space_from_a_sloped_slab_that_goes_through_it() {
    let alone = slab_volume(&made(&[sloped(0.3)]));
    let both = made(&[roof(), sloped(0.3)]);
    let left = slab_volume(&both);
    assert!(left < alone - 0.05, "{left} of {alone}");
    assert!(left > 0.3 * alone, "{left} of {alone}");
}

/// A sloped slab of 4 by 3 m, its top rising along x from 1 m to 3 m.
fn ramp() -> Edit {
    edit(
        json!({ "do": "add_slab", "id": id(SLAB), "outline": { "kind": "sloped",
        "rings": [[[0, 0, 1], [4, 0, 3], [4, 3, 3], [0, 3, 1]]] } }),
    )
}

#[test]
fn a_roof_over_a_sloped_slab_is_the_same_when_drawn_after_it_as_when_both_come_in_one_go() {
    let mut step = session();
    step.apply(&[ramp()]).unwrap();
    step.apply(&[roof()]).unwrap();
    let mut together = session();
    together.apply(&[ramp(), roof()]).unwrap();
    let (a, b) = (slab_volume(&step), slab_volume(&together));
    assert!(
        (a - b).abs() < 1e-6,
        "the slab comes to {a} drawn after the roof, {b} with it"
    );
    let (c, d) = (roof_volume(&step), roof_volume(&together));
    assert!(
        (c - d).abs() < 1e-6,
        "the roof comes to {c} drawn after the slab, {d} with it"
    );
}

#[test]
fn a_roof_over_a_sloped_slab_gives_the_same_lines_and_parts_when_drawn_after_it() {
    let mut step = session();
    step.apply(&[ramp()]).unwrap();
    step.apply(&[roof()]).unwrap();
    let mut together = session();
    together.apply(&[ramp(), roof()]).unwrap();
    let a = &step.shapes(&[id(SLAB)]).unwrap().slabs[0];
    let b = &together.shapes(&[id(SLAB)]).unwrap().slabs[0];
    assert_eq!(a.layer_lines.len(), b.layer_lines.len(), "layer lines");
    assert_eq!(a.parts.len(), b.parts.len(), "parts");
    assert_eq!(a.holes, b.holes, "holes");
}

/// A sloped slab that starts below a roof, as in the Rhino test: 4 by 3 m, rising from -0.5 m to 1.5 m.
fn low_ramp() -> Edit {
    edit(
        json!({ "do": "add_slab", "id": id(SLAB), "outline": { "kind": "sloped",
        "rings": [[[0, 0, -0.5], [4, 0, 1.5], [4, 3, 1.5], [0, 3, -0.5]]] } }),
    )
}

/// A roof of 4 by 3 m at 30 degrees, from the ground up, as the Rhino test draws it.
fn small_roof() -> Edit {
    edit(
        json!({ "do": "add_roof", "id": id(ROOF), "settings": { "slope": 30.0 },
        "outline": { "kind": "rectangle", "from": [0, 0], "to": [4, 3], "along": [1, 0] } }),
    )
}

#[test]
fn a_roof_drawn_over_a_sloped_slab_that_it_reaches_cuts_it_and_is_reported() {
    let mut s = session();
    s.apply(&[low_ramp()]).unwrap();
    let before = slab_volume(&s);
    let changes = s.apply(&[small_roof()]).unwrap();
    let after = slab_volume(&s);
    assert!(
        after < before - 1e-6,
        "the roof cuts nothing: {before} before, {after} after"
    );
    let slab = changes
        .slabs
        .iter()
        .find(|c| c.record.id == id(SLAB))
        .expect("the slab is cut, so it is reported");
    assert!(
        slab.shape_changed,
        "the roof cuts the slab, so its block must be written again"
    );
}

#[test]
fn a_roof_over_a_low_sloped_slab_gives_the_same_solid_when_drawn_after_it() {
    let mut step = session();
    step.apply(&[low_ramp()]).unwrap();
    step.apply(&[small_roof()]).unwrap();
    let mut together = session();
    together.apply(&[low_ramp(), small_roof()]).unwrap();
    let a = &step.shapes(&[id(SLAB)]).unwrap().slabs[0];
    let b = &together.shapes(&[id(SLAB)]).unwrap().slabs[0];
    assert_eq!(
        serde_json::to_string(&a.solid).unwrap(),
        serde_json::to_string(&b.solid).unwrap(),
        "the solid differs with the roof drawn after the slab"
    );
    assert_eq!(a.layer_lines.len(), b.layer_lines.len(), "layer lines");
    assert_eq!(a.parts.len(), b.parts.len(), "parts");
}
