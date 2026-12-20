//! Walls of different styles meet with a butt (docs/behaviour/03-layered-walls.md, "Where walls
//! meet"): one runs through and the other stops against it.

mod common;

use common::*;
use curvalite_core::opo::WallPlan;
use curvalite_core::styles::LayerKind::{Core, Finish};
use geo::{Area, BooleanOps};

fn wall(a: [f64; 2], b: [f64; 2], layers: &[(f64, curvalite_core::styles::LayerKind)]) -> WallPlan {
    WallPlan {
        line: [a, b],
        layers: layers.to_vec(),
        bottom: 0.0,
        height: 2.5,
        scale: 1.0,
    }
}

/// An L at (0, 0): the first wall is 0.2 m thick, the second one 0.4 m. Seen from above.
fn corner(first_is_thick: bool) -> (f64, f64, f64) {
    let thin = [(0.05, Finish), (0.1, Core), (0.05, Finish)];
    let thick = [(0.1, Finish), (0.2, Core), (0.1, Finish)];
    let (a, b) = if first_is_thick {
        (&thick, &thin)
    } else {
        (&thin, &thick)
    };
    let walls = [
        wall([0.0, 0.0], [5.0, 0.0], a),
        wall([0.0, 0.0], [0.0, 4.0], b),
    ];
    let e = engine();
    let first = flat_at(&e.wall_shape(&walls, 0).unwrap().solid, 1.0);
    let second = flat_at(&e.wall_shape(&walls, 1).unwrap().solid, 1.0);
    let shared = first.intersection(&second).unsigned_area();
    (first.unsigned_area(), second.unsigned_area(), shared)
}

#[test]
fn the_thicker_wall_runs_through_whichever_was_drawn_first() {
    // The thick wall, 0.4 m, runs through in steps: each of its three zones goes as far as the matching face of the thin wall.
    let (first, second, shared) = corner(false);
    assert!(shared < 1e-6, "{shared}");
    assert!((second - 1.615).abs() < 1e-4, "{second}");
    assert!(first > 0.9 && first < 0.999, "{first}");
    let (first, second, shared) = corner(true);
    assert!(shared < 1e-6, "{shared}");
    assert!((first - 2.015).abs() < 1e-4, "{first}");
    assert!(second > 0.7 && second < 0.8, "{second}");
}

#[test]
fn walls_of_one_style_still_meet_in_a_mitre() {
    let style = [(0.05, Finish), (0.1, Core), (0.05, Finish)];
    let walls = [
        wall([0.0, 0.0], [5.0, 0.0], &style),
        wall([0.0, 0.0], [0.0, 4.0], &style),
    ];
    let e = engine();
    let first = flat_at(&e.wall_shape(&walls, 0).unwrap().solid, 1.0);
    // A mitre of two walls of 0.2 m: the cut runs from the outer corner to the inner one, so each wall keeps 5 m by 0.2 m.
    assert!(
        (first.unsigned_area() - 1.0).abs() < 1e-4,
        "{}",
        first.unsigned_area()
    );
}

/// A wall whose middle layer is a finish has no core. Where it meets a wall with a core the one with the core runs
/// through, whichever is thicker or was drawn first (docs/behaviour/03, rule 1).
#[test]
fn a_wall_with_a_core_runs_through_one_without() {
    let no_core = [(0.2, Finish), (0.2, Finish), (0.2, Finish)]; // 0.6 m, thicker, drawn first
    let with_core = [(0.05, Finish), (0.1, Core), (0.05, Finish)]; // 0.2 m
    let walls = [
        wall([0.0, 0.0], [5.0, 0.0], &no_core),
        wall([0.0, 0.0], [0.0, 4.0], &with_core),
    ];
    let e = engine();
    let first = flat_at(&e.wall_shape(&walls, 0).unwrap().solid, 1.0);
    let second = flat_at(&e.wall_shape(&walls, 1).unwrap().solid, 1.0);
    println!("AREAS {} {}", first.unsigned_area(), second.unsigned_area());
    assert!(first.intersection(&second).unsigned_area() < 1e-6);
    // The wall with a core keeps its whole length and reaches 0.3 m below the other wall's axis at the outer corner.
    assert!(
        second.unsigned_area() > 0.2 * 4.0,
        "{}",
        second.unsigned_area()
    );
    assert!(
        first.unsigned_area() < 0.6 * 5.0,
        "{}",
        first.unsigned_area()
    );
}
