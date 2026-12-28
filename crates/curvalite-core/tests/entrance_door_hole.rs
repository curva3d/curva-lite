//! An entrance door is cut through its wall with its frame inside the hole, for a thin and a thick wall, and it is made at
//! the size the user types.

mod common;

use common::*;
use curvalite_core::preview::bounds;
use curvalite_core::versions::DOOR_ENTRANCE;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A wall of this thickness along x, with an entrance of the given width and height cut into it at x = 3.
fn with_entrance(thickness: f64, width: f64, height: f64) -> Session {
    let mut s = session();
    let wall = json!({ "name": "Wall", "height": 3.3, "layers": [
        { "name": "Blocks", "thickness": thickness, "kind": "core" }]});
    s.apply(&[edit(json!({ "do": "add_style", "style": wall }))])
        .unwrap();
    let mut style = json!(s.model().door_styles[0].clone());
    style["name"] = json!("Entrance");
    style["opening"] = json!("entrance");
    style["sizes"] = json!([{ "name": "Default", "width": 1.6, "height": 2.2 }]);

    s.apply(&[edit(json!({ "do": "add_door_style", "style": style }))])
        .unwrap();
    s.apply(&[
        styled(1, "Wall", [0.0, 0.0], [6.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "door", "at": [3.0, 0.0, 0.0],
            "settings": { "style": "Entrance", "profile": null, "width": width, "height": height }
        })),
    ])
    .unwrap();
    s
}

/// The box that holds all these boxes, as lower and upper corners.
fn hull(boxes: impl Iterator<Item = [[f64; 3]; 2]>) -> [[f64; 3]; 2] {
    let mut lo = [f64::MAX; 3];
    let mut hi = [f64::MIN; 3];
    for b in boxes {
        for k in 0..3 {
            lo[k] = lo[k].min(b[0][k]);
            hi[k] = hi[k].max(b[1][k]);
        }
    }
    [lo, hi]
}
fn check(thickness: f64) {
    let s = with_entrance(thickness, 1.6, 2.2);
    let d = s.shapes(&[id(2)]).unwrap().doors.remove(0);
    let wall = s
        .shapes(&[id(1)])
        .unwrap()
        .walls
        .remove(0)
        .solid
        .expect("the wall has a solid");
    let parts = hull(d.parts.iter().filter_map(|p| bounds(&p.body)));
    // The entrance is as wide as the typed size, plus its frame, which is outside the opening.
    let width = parts[1][0] - parts[0][0];
    assert!(
        (1.6 - 1e-6..2.0).contains(&width),
        "thickness {thickness}: width {width}"
    );
    // Just inside the outer edge of the frame, on both jambs, the head and the sill, through the depth of the wall, the
    // wall is cut: no wall stands where the frame stands.
    // The door stands at x = 3 in the wall, and its parts are centred on it: the wall is sampled in the world.
    let (z0, z1) = (parts[0][2], parts[1][2]);
    let (xc, zm, half) = (3.0, (z0 + z1) / 2.0, width / 2.0);
    let inset = 0.005;
    let ys = [-thickness / 2.0 + 0.01, 0.0, thickness / 2.0 - 0.01];
    for y in ys {
        for p in [
            [xc - half + inset, y, zm],
            [xc + half - inset, y, zm],
            [xc, y, z1 - inset],
            [xc, y, z0 + inset],
        ] {
            assert!(
                !contains(&wall, p),
                "thickness {thickness}: wall stands in the frame at {p:?}"
            );
        }
    }
}
#[test]
fn an_entrance_hole_holds_its_frame_in_a_thin_wall() {
    check(0.12);
}

#[test]
fn an_entrance_hole_holds_its_frame_in_a_thick_wall() {
    check(0.5);
}

#[test]
fn an_entrance_is_saved_at_a_number_that_0_1_5_does_not_read() {
    // 0.1.5 reads doors up to 12, so the entrance kind is refused there by its number, not misread.
    const _: () = assert!(DOOR_ENTRANCE > 12);
    let s = with_entrance(0.12, 1.6, 2.2);
    assert_eq!(door(&s, 2).version, DOOR_ENTRANCE);
}

#[test]
fn a_style_whose_default_is_0_9_metres_is_refused_as_an_entrance_the_object_cannot_make() {
    let mut s = session();
    let wall = json!({ "name": "Wall", "height": 3.3, "layers": [
        { "name": "Blocks", "thickness": 0.12, "kind": "core" }]});
    s.apply(&[edit(json!({ "do": "add_style", "style": wall }))])
        .unwrap();
    // The starting door style has a default of 0.9 m: that is what the entrance is checked at.
    let mut style = json!(s.model().door_styles[0].clone());
    style["name"] = json!("Narrow");
    style["opening"] = json!("entrance");
    assert!(
        s.apply(&[edit(json!({ "do": "add_door_style", "style": style }))])
            .is_err()
    );
}
