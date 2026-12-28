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
        through: None,
        layers: layers.to_vec(),
        bottom: 0.0,
        height: 2.5,
        scale: 1.0,
        id: None,
        wraps: Vec::new(),
        meets: Vec::new(),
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

// What the user chooses for a corner (docs/behaviour/26-curved-walls.md, "The kind of joint").

/// An L of two walls of one style at (0, 0), 0.3 m thick: wall 1 goes along x for 5 m, wall 2 along y for 4 m.
fn corner_session(kind: &str, order: u32) -> curvalite_core::Session {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        add_wall(2, [0.0, 0.0], [0.0, 4.0]),
    ])
    .unwrap();
    let settings =
        serde_json::json!({"joints": [{"walls": [id(1), id(2)], "kind": kind, "order": order}]});
    s.apply(&[curvalite_core::Edit::ChangeWalls {
        ids: vec![id(1), id(2)],
        settings: settings.as_object().unwrap().clone(),
    }])
    .unwrap();
    s
}

fn areas(s: &curvalite_core::Session) -> (f64, f64, f64) {
    let all = everything(s).walls;
    let by = |n: u128| all.iter().find(|w| w.record.id == id(n)).unwrap();
    let (a, b) = (plan_at(by(1), 1.0), plan_at(by(2), 1.0));
    (
        a.unsigned_area(),
        b.unsigned_area(),
        a.intersection(&b).unsigned_area(),
    )
}

#[test]
fn a_corner_of_one_style_is_a_mitre_until_it_is_chosen_otherwise() {
    let (a, b, shared) = areas(&corner_session("automatic", 1));
    assert!(
        (a - 5.0 * 0.3).abs() < 1e-3 && (b - 4.0 * 0.3).abs() < 1e-3,
        "{a} {b}"
    );
    assert!(shared < 1e-6);
}

#[test]
fn none_leaves_each_wall_to_the_end_of_its_own_line_and_they_overlap() {
    let (a, b, shared) = areas(&corner_session("none", 1));
    // Each wall ends square at its line end: the walls share the square of 0.15 m by 0.15 m.
    assert!(
        (a - 5.0 * 0.3).abs() < 1e-3 && (b - 4.0 * 0.3).abs() < 1e-3,
        "{a} {b}"
    );
    assert!((shared - 0.15 * 0.15).abs() < 1e-3, "{shared}");
}

#[test]
fn a_butt_lets_the_first_wall_run_through_and_the_order_swaps_them() {
    let (a, b, shared) = areas(&corner_session("butt", 1));
    assert!(shared < 1e-6);
    assert!((a - 5.15 * 0.3).abs() < 1e-3, "{a}");
    assert!((b - 3.85 * 0.3).abs() < 1e-3, "{b}");
    let (a, b, shared) = areas(&corner_session("butt", 2));
    assert!(shared < 1e-6);
    assert!((a - 4.85 * 0.3).abs() < 1e-3, "{a}");
    assert!((b - 4.15 * 0.3).abs() < 1e-3, "{b}");
}

#[test]
fn the_choice_stays_in_the_saved_wall_and_when_the_walls_are_moved_apart_and_back() {
    let mut s = corner_session("butt", 1);
    let saved = serde_json::to_string(&s.model().walls[&id(1)].settings).unwrap();
    assert!(saved.contains("\"joints\""));
    // Apart and back: the walls still hold the choice, so the butt comes back.
    s.apply(&[curvalite_core::Edit::Transform {
        ids: vec![id(2)],
        by: curvalite_core::Transform::Move {
            by: [20.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    s.apply(&[curvalite_core::Edit::Transform {
        ids: vec![id(2)],
        by: curvalite_core::Transform::Move {
            by: [-20.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    let (a, _, shared) = areas(&s);
    assert!(shared < 1e-6 && (a - 5.15 * 0.3).abs() < 1e-3, "{a}");
}

/// Three walls from (0, 0) with the third one going to `third`, joined by a butt of this sort
/// order: the area of each wall, and the most that two of them have in common.
fn three(third: [f64; 2], order: u32) -> (Vec<i64>, f64) {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        add_wall(2, [0.0, 0.0], [0.0, 4.0]),
        add_wall(3, [0.0, 0.0], third),
    ])
    .unwrap();
    let settings = serde_json::json!({"joints": [
        {"walls": [id(1), id(2), id(3)], "kind": "butt", "order": order}]});
    s.apply(&[curvalite_core::Edit::ChangeWalls {
        ids: vec![id(1), id(2), id(3)],
        settings: settings.as_object().unwrap().clone(),
    }])
    .unwrap();
    let all = everything(&s).walls;
    let plans: Vec<_> = (1..=3u128)
        .map(|n| plan_at(all.iter().find(|w| w.record.id == id(n)).unwrap(), 1.0))
        .collect();
    let most = [(0, 1), (0, 2), (1, 2)]
        .iter()
        .map(|&(i, j)| plans[i].intersection(&plans[j]).unsigned_area())
        .fold(0.0, f64::max);
    let areas = plans
        .iter()
        .map(|p| (p.unsigned_area() * 1000.0).round() as i64)
        .collect();
    (areas, most)
}

#[test]
fn the_sort_order_of_three_walls_at_square_angles_picks_who_runs_through() {
    let mut triples = Vec::new();
    for order in 1..=6 {
        let (areas, most) = three([0.0, -3.0], order);
        assert!(most < 1e-6, "order {order}: {most} in common");
        triples.push(areas);
    }
    triples.sort();
    triples.dedup();
    // Two of the walls are in line, so six orders give two different shapes: the line runs through, or the third wall does.
    assert_eq!(triples.len(), 2, "{triples:?}");
}

/// OPO's butt of three walls with one at 45° depends on the sort order, on engine 3b07de4: orders 1, 5 and 6 share
/// 0.0225 m² of plan, orders 2, 3 and 4 share none. The outline is the same in every order. This records what each
/// order gives, so the test fails when OPO changes it again. The gap stays open in docs/parity/01-walls.md until then.
/// See opo-format/opo-rs#452.
#[test]
fn gap_a_butt_of_three_walls_at_a_sharp_angle_depends_on_the_order() {
    let shared: Vec<bool> = (1..=6)
        .map(|order| {
            let (_, most) = three([-3.0, -3.0], order);
            assert!(most < 0.03, "order {order}: {most}");
            most > 1e-6
        })
        .collect();
    assert_eq!(
        shared,
        [true, false, false, false, true, true],
        "shared space by sort order (opo-rs#452)"
    );
}
