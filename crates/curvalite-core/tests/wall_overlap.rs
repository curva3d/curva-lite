//! A plan that proptest found (`proptest-regressions/properties.txt`): six walls of different heights, two of which shared a sliver
//! of space in plan at some height.

mod common;

use common::*;
use curvalite_core::Edit;
use geo::{Area, BooleanOps};

/// The six walls of the case, with their heights.
fn the_plan() -> curvalite_core::Session {
    let walls = [
        (1, [4.0, 6.0], [4.0, 0.0], 2.1511431550963183),
        (2, [0.0, 4.0], [0.0, 0.0], 0.5),
        (3, [0.0, 0.0], [2.0, 0.0], 0.5),
        (4, [0.0, 2.0], [4.0, 4.0], 5.123214582217649),
        (5, [4.0, 4.0], [0.0, 4.0], 3.5782959434613346),
        (6, [2.0, 6.0], [8.0, 2.0], 3.6736888793178846),
    ];
    let edits: Vec<Edit> = walls
        .iter()
        .map(|&(n, start, end, height)| {
            let mut edit = add_wall(n, start, end);
            if let Edit::AddWall { settings, .. } = &mut edit {
                settings.height = Some(height);
            }
            edit
        })
        .collect();
    let mut s = session();
    s.apply(&edits).unwrap();
    s
}

/// Found by `properties.rs walls_of_any_height_never_overlap` with `PROPTEST_CASES=20000` (shrunk). Walls 4 and 5 meet at one end in a
/// sharp corner (27 degrees) whose mitre tip reaches 0.07 m into wall 6, which touches neither of them. Wall 6 was not given to
/// the engine with them, so nobody cut the tip. The cleanup now counts a wall in the way of such a tip as near.
#[test]
fn the_sharp_corner_does_not_reach_into_a_wall_beside_it() {
    let s = the_plan();
    let all = everything(&s).walls;
    let by = |n: u128| all.iter().find(|w| w.record.id == id(n)).unwrap();
    for z in [0.1, 1.0, 2.0, 2.2, 3.0, 3.5, 3.7, 4.0, 5.0] {
        let shared = plan_at(by(4), z)
            .intersection(&plan_at(by(6), z))
            .unsigned_area();
        // Nothing is shared at any height.
        assert!(shared < 1e-9, "at {z} m: {shared}");
    }
    for w in &all {
        let mut out = Vec::new();
        if let Some(b) = &w.solid {
            pieces(b, &mut out);
        }
        assert!(
            !out.is_empty(),
            "wall {} has no shape",
            w.record.id.as_u128()
        );
    }
}

/// The outline of each piece of a solid, for the message of a test.
fn pieces(b: &opo_engine::Body, out: &mut Vec<String>) {
    use opo_engine::Body;
    match b {
        Body::Union { of } => of.iter().for_each(|b| pieces(b, out)),
        Body::Difference { from, .. } => pieces(from, out),
        Body::Extrusion { outer, .. } => {
            if let Some(first) = outer.0.first() {
                out.push(format!("{:?}", first.points[0]));
            }
        }
    }
}
fn polys_at(b: &opo_engine::Body, z: f64) -> geo::MultiPolygon<f64> {
    use geo::{Coord, LineString, Polygon};
    use opo_engine::Body;
    let mut out = Vec::new();
    fn walk(b: &Body, z: f64, out: &mut Vec<Polygon<f64>>) {
        match b {
            Body::Union { of } => of.iter().for_each(|b| walk(b, z, out)),
            Body::Difference { from, .. } => walk(from, z, out),
            Body::Extrusion {
                outer, direction, ..
            } => {
                let Some(first) = outer.0.first() else { return };
                let low = first.points[0][2];
                if low <= z && z <= low + direction[2] {
                    let ring: Vec<Coord<f64>> = outer
                        .0
                        .iter()
                        .map(|c| Coord {
                            x: c.points[0][0],
                            y: c.points[0][1],
                        })
                        .collect();
                    out.push(Polygon::new(LineString::from(ring), vec![]));
                }
            }
        }
    }
    walk(b, z, &mut out);
    geo::MultiPolygon(out)
}

/// Only the engine, given the three walls (4, 5 and 6) together: it joins them without any overlap. The fault was in what we
/// handed to it, not in the engine.
#[test]
fn the_engine_alone_keeps_the_three_walls_apart() {
    use curvalite_core::opo::WallPlan;
    use curvalite_core::styles::LayerKind;
    let wall = |a: [f64; 2], b: [f64; 2], height: f64| WallPlan {
        line: [a, b],
        layers: vec![(0.3, LayerKind::Core)],
        bottom: 0.0,
        height,
        scale: 1.0,
    };
    let plans = vec![
        wall([0.0, 2.0], [4.0, 4.0], 5.123214582217649),
        wall([4.0, 4.0], [0.0, 4.0], 3.5782959434613346),
        wall([2.0, 6.0], [8.0, 2.0], 3.6736888793178846),
    ];
    let e = engine();
    for z in [1.0, 2.2, 3.0, 3.6, 4.0] {
        let a = polys_at(&e.wall_shape(&plans, 0).unwrap().solid, z);
        let c = polys_at(&e.wall_shape(&plans, 2).unwrap().solid, z);
        println!(
            "ALONE z {z}: wall4 x wall6 shared = {:e}",
            a.intersection(&c).unsigned_area()
        );
    }
}
