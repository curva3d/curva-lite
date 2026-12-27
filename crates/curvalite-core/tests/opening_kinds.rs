//! Doors and windows of every opening kind stand at their place in the wall, and their hole goes right through it.

mod common;

use common::*;
use curvalite_core::{Edit, Session};
use opo_engine::Body;
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// The lowest and the highest height of a solid.
fn heights(b: &Body, low_high: &mut [f64; 2]) {
    match b {
        Body::Extrusion {
            outer, direction, ..
        } => {
            for z in outer.0.iter().flat_map(|c| &c.points).map(|p| p[2]) {
                for z in [z, z + direction[2]] {
                    low_high[0] = low_high[0].min(z);
                    low_high[1] = low_high[1].max(z);
                }
            }
        }
        Body::Union { of } => of.iter().for_each(|b| heights(b, low_high)),
        Body::Difference { from, .. } => heights(from, low_high),
        _ => {}
    }
}

fn height(kind: &str) -> f64 {
    if kind == "door" { 2.1 } else { 1.5 }
}

fn placed(kind: &str, opening: &str, wall_style: &str, elevation: f64) -> Session {
    let mut s = session();
    let styles = if kind == "window" {
        json!(s.model().window_styles)
    } else {
        json!(s.model().door_styles)
    };
    let mut style = styles[0].clone();
    if opening != "swing" {
        style["opening"] = json!(opening);
    }
    style["name"] = json!("Tried");
    let settings =
        json!({ "style": "Tried", "width": 1.2, "height": height(kind), "elevation": elevation });
    s.apply(&[edit(
        json!({ "do": format!("add_{kind}_style"), "style": style }),
    )])
    .unwrap();
    for (name, thickness) in [("Thin", 0.12), ("Thick", 0.5)] {
        let wall = json!({ "name": name, "height": 3.3, "layers": [
            { "name": "Blocks", "thickness": thickness, "kind": "core" }]});
        s.apply(&[edit(json!({ "do": "add_style", "style": wall }))])
            .unwrap();
    }
    s.apply(&[
        styled(1, wall_style, [0.0, 0.0], [6.0, 0.0]),
        edit(json!({ "do": "add_door", "id": id(2), "kind": kind, "at": [3.0, 0.0, 0.0], "settings": settings })),
    ])
    .unwrap();
    s
}

/// The parts of the thing in the wall reach from its elevation to its top, and the wall is open there and closed around it.
fn check(
    kind: &str,
    opening: &str,
    wall_style: &str,
    thickness: f64,
    elevation: f64,
) -> Vec<String> {
    let s = placed(kind, opening, wall_style, elevation);
    let what = format!("{opening} {kind} in {wall_style}");
    let mut wrong = Vec::new();
    let door = s.shapes(&[id(2)]).unwrap().doors.remove(0);
    let mut seen = [f64::INFINITY, f64::NEG_INFINITY];
    door.parts.iter().for_each(|p| heights(&p.body, &mut seen));
    let [low, high] = seen.map(|z| z * door.scale + door.frame.origin[2]);
    // A sill or a track may reach a little beyond the hole.
    if (low - elevation).abs() > 0.15 || (high - elevation - height(kind)).abs() > 0.15 {
        wrong.push(format!("{what}: parts from {low:.3} to {high:.3}"));
    }
    let wall = shape(&s, 1);
    let mid = middle_of(&wall);
    let solid = wall.solid.unwrap();
    for side in [-0.49, 0.0, 0.49] {
        let y = mid + side * thickness;
        for (z, is_open) in [
            (elevation + 0.05, true),
            (elevation + height(kind) - 0.05, true),
            (elevation + height(kind) + 0.1, false),
        ] {
            if contains(&solid, [3.0, y, z]) == is_open {
                wrong.push(format!(
                    "{what}: the wall at y {y:.3} and height {z:.2} should be open: {is_open}"
                ));
            }
        }
    }
    wrong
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

const KINDS: [(&str, &[&str], f64); 2] = [
    (
        "window",
        &[
            "swing",
            "sliding",
            "hung",
            "top_bottom_hung",
            "awning",
            "hopper",
        ],
        0.9,
    ),
    (
        "door",
        &["swing", "sliding", "folding", "double_swing", "pocket"],
        0.0,
    ),
];

#[test]
fn every_kind_stands_at_its_height_and_its_hole_goes_through_the_wall() {
    let mut wrong = Vec::new();
    for (kind, openings, elevation) in KINDS {
        for opening in openings {
            for (wall_style, thickness) in [("Thin", 0.12), ("Thick", 0.5)] {
                wrong.extend(check(kind, opening, wall_style, thickness, elevation));
            }
        }
    }
    assert!(wrong.is_empty(), "{}", wrong.join("\n"));
}
