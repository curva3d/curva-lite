//! The hole of a window, at three depths of the wall (outer face, middle, inner face), in a thin and a thick wall.
//!
//! At the middle and the inner face the hole is exactly the order, 1.2 by 1.0 m. At the outer face it may be wider
//! only in the notch the exterior sill boards sit in, and there the boards must fill it, so no open slit shows from
//! outside. Nothing else may be open beyond the order.

mod common;

use common::*;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const WIDTH: f64 = 1.2;
const HEIGHT: f64 = 1.0;
const ELEVATION: f64 = 0.9;
const CENTRE: f64 = 3.0;
const STEP: f64 = 0.01;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A wall along x from 0 to 6 m, of the given style, with one window of the given opening kind at the middle.
fn placed(opening: &str, wall_style: &str) -> Session {
    let mut s = session();
    let mut style = json!(s.model().window_styles)[0].clone();
    style["opening"] = json!(opening);
    style["name"] = json!("Tried");
    s.apply(&[edit(json!({ "do": "add_window_style", "style": style }))])
        .unwrap();
    for (name, thickness) in [("Thin", 0.12), ("Thick", 0.5)] {
        let wall = json!({ "name": name, "height": 3.3, "layers": [
            { "name": "Blocks", "thickness": thickness, "kind": "core" }]});
        s.apply(&[edit(json!({ "do": "add_style", "style": wall }))])
            .unwrap();
    }
    s.apply(&[
        styled(1, wall_style, [0.0, 0.0], [6.0, 0.0]),
        edit(json!({
            "do": "add_door", "id": id(2), "kind": "window", "at": [CENTRE, 0.0, 0.0],
            "settings": { "style": "Tried", "width": WIDTH, "height": HEIGHT, "elevation": ELEVATION }
        })),
    ])
    .unwrap();
    s
}

/// The y of the middle of a wall.
fn middle_of(wall: &curvalite_core::session::ChangedWall) -> f64 {
    let ys: Vec<f64> = plan(wall)
        .0
        .iter()
        .flat_map(|p| p.exterior().0.iter().map(|c| c.y))
        .collect();
    let low = ys.iter().copied().fold(f64::INFINITY, f64::min);
    let high = ys.iter().copied().fold(f64::NEG_INFINITY, f64::max);
    f64::midpoint(low, high)
}

/// The 1 cm strip on the inner face that OPO's outside sill notch leaves open where the inside sill board is smaller: the
/// notch is 3 cm high and 0.63 m wide, the board 2 cm and 0.62 m, so a 1 cm strip is open under the board and past its
/// ends. Known and not ours to close until OPO repairs it (opo-format/opo-rs#473).
fn in_known_strip(x: f64, z: f64) -> bool {
    let dx = (x - CENTRE).abs();
    dx < 0.64 && z > ELEVATION - 0.035 && z < ELEVATION + 0.001
}
/// The checks for one opening kind in one wall style. Returns what is wrong, with a few points as evidence.
fn check(opening: &str, wall_style: &str, thickness: f64) -> Vec<String> {
    let s = placed(opening, wall_style);
    let what = format!("{opening} window in {wall_style}");
    let door = s.shapes(&[id(2)]).unwrap().doors.remove(0);
    let wall = shape(&s, 1);
    let solid = wall.solid.clone().unwrap();
    let mid = middle_of(&wall);
    let origin = door.frame.origin;
    let scale = door.scale;
    // The door's frame runs along -x here, a half turn about z, so the parts map to the world by a half turn.
    let to_local = |p: [f64; 3]| {
        [
            -(p[0] - origin[0]) / scale,
            -(p[1] - origin[1]) / scale,
            (p[2] - origin[2]) / scale,
        ]
    };
    let mut wrong = Vec::new();
    if door.frame.x_axis != [-1.0, 0.0] {
        wrong.push(format!(
            "{what}: the frame runs along {:?}, not -x",
            door.frame.x_axis
        ));
    }
    // Half-steps keep the samples off the edges of the order and of the wall.
    let xs: Vec<f64> = (-68..68)
        .map(|k| CENTRE + (f64::from(k) + 0.5) * STEP)
        .collect();
    let zs: Vec<f64> = (0..112)
        .map(|k| ELEVATION - 0.065 + (f64::from(k) + 0.5) * STEP)
        .collect();
    let inside_order = |x: f64, z: f64| {
        (x - CENTRE).abs() < WIDTH / 2.0 && z > ELEVATION && z < ELEVATION + HEIGHT
    };
    // Depths: the outer face, the middle and the inner face, a little in from each face.
    for (depth, y) in [
        ("outer face", mid - 0.49 * thickness),
        ("middle", mid),
        ("inner face", mid + 0.49 * thickness),
    ] {
        let mut slits = Vec::new();
        let mut wider = Vec::new();
        let mut known_strip = Vec::new();
        for &x in &xs {
            for &z in &zs {
                let open = !contains(&solid, [x, y, z]);
                if inside_order(x, z) {
                    if !open {
                        wrong.push(format!(
                            "{what}, {depth}: the order is closed at x {x:.3} z {z:.3}"
                        ));
                    }
                    continue;
                }
                if !open {
                    continue;
                }
                let covered = door
                    .parts
                    .iter()
                    .any(|p| contains(&p.body, to_local([x, y, z])));
                if depth == "outer face" {
                    if !covered {
                        slits.push(format!("x {x:.3} z {z:.3}"));
                    }
                } else if depth == "inner face" && in_known_strip(x, z) {
                    known_strip.push(format!("x {x:.3} z {z:.3}"));
                } else {
                    wider.push(format!("x {x:.3} z {z:.3}"));
                }
            }
        }
        if !slits.is_empty() {
            wrong.push(format!(
                "{what}, {depth}: open slit not filled by the sill boards, {} points, e.g. {}",
                slits.len(),
                slits[..slits.len().min(3)].join("; ")
            ));
        }
        if depth == "inner face" && known_strip.is_empty() {
            wrong.push(format!("{what}, {depth}: the known strip is gone, so close the exception in this test (opo-format/opo-rs#473)"));
        }
        if !wider.is_empty() {
            wrong.push(format!(
                "{what}, {depth}: open beyond the order, {} points, e.g. {}",
                wider.len(),
                wider[..wider.len().min(3)].join("; ")
            ));
        }
    }
    wrong
}

#[test]
fn a_sliding_window_hole_is_the_order_past_the_outer_face_and_the_boards_fill_the_notch() {
    let mut wrong = Vec::new();
    for (wall_style, thickness) in [("Thin", 0.12), ("Thick", 0.5)] {
        wrong.extend(check("sliding", wall_style, thickness));
    }
    assert!(wrong.is_empty(), "{}", wrong.join("\n"));
}

#[test]
fn a_hung_window_hole_is_the_order_past_the_outer_face_and_the_boards_fill_the_notch() {
    let mut wrong = Vec::new();
    for (wall_style, thickness) in [("Thin", 0.12), ("Thick", 0.5)] {
        wrong.extend(check("hung", wall_style, thickness));
    }
    assert!(wrong.is_empty(), "{}", wrong.join("\n"));
}
