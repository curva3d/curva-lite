//! The volume of a slab or a wall that others have cut is that of the solid that is shown, in the properties and in
//! the text of a tag.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const WALL: u128 = 1;
const SLAB: u128 = 2;
const ROOF: u128 = 3;
const TAG: u128 = 9;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn wall() -> Edit {
    edit(
        json!({ "do": "add_wall", "id": id(WALL), "start": [1.0, 2.0], "end": [5.0, 2.0],
        "settings": { "height": 3.0 } }),
    )
}

fn slab(height: f64) -> Edit {
    let area = json!({ "boundary": [[0, 0], [8, 0], [8, 4.5], [0, 4.5]], "holes": [] });
    edit(
        json!({ "do": "add_slab", "id": id(SLAB), "outline": { "kind": "area", "area": area },
        "settings": { "elevation": height } }),
    )
}

fn roof() -> Edit {
    edit(
        json!({ "do": "add_roof", "id": id(ROOF), "settings": { "slope": 30.0 },
        "outline": { "kind": "rectangle", "from": [0, 0], "to": [10, 6], "along": [1, 0] } }),
    )
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

/// The volume in the properties and that of the solid.
fn volumes(s: &Session, n: u128) -> (f64, f64) {
    let c = s.shapes(&[id(n)]).unwrap();
    if n == WALL {
        let w = &c.walls[0];
        (w.volume, w.solid.as_ref().unwrap().volume())
    } else {
        let w = &c.slabs[0];
        (w.volume, w.solid.as_ref().unwrap().volume())
    }
}

/// What a tag says of the volume of an object.
fn tagged(s: &mut Session, n: u128) -> f64 {
    s.apply(&[edit(
        json!({ "do": "add_tag", "id": id(TAG), "element": id(n),
        "settings": { "text": "%<volume>%" } }),
    )])
    .unwrap();
    let tag = s.shapes(&[id(TAG)]).unwrap().tags.remove(0);
    tag.drawn.texts[0].text.parse().unwrap()
}

fn check(s: &mut Session, n: u128, whole: f64) {
    let (shown, solid) = volumes(s, n);
    assert!((shown - solid).abs() < 1e-6, "{shown} against {solid}");
    assert!(shown < whole - 0.01, "{shown} of {whole}");
    let said = tagged(s, n);
    assert!((said - shown).abs() < 0.01, "{said} against {shown}");
}

#[test]
fn a_slab_that_a_roof_cuts_shows_what_is_left() {
    let whole = volumes(&made(&[slab(0.8)]), SLAB).0;
    check(&mut made(&[roof(), slab(0.8)]), SLAB, whole);
}

#[test]
fn a_wall_and_a_slab_that_cut_each_other_show_what_is_left() {
    // The slab goes through the wall half way up, and the wall keeps the space of its core.
    let whole = volumes(&made(&[slab(1.5)]), SLAB).0;
    check(&mut made(&[wall(), slab(1.5)]), SLAB, whole);
}
