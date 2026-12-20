//! A plan that proptest found (`proptest-regressions/properties.txt`): six walls of different heights, two of which share a sliver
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

/// The walls that share the sliver, and how much: found by `properties.rs walls_of_any_height_never_overlap` with
/// `PROPTEST_CASES=20000` (case 52aefe49, shrunk). Walls 4 and 5 end in one point and are both brought to wall 6 by the
/// cleanup. From 2.15 m to 3.58 m wall 1 is gone, and the piece of wall 4 that OPO joins there reaches 0.0721 m past the face
/// of wall 6. The engine makes that piece, so the fault is OPO's; see the request in the report of 21 December 2026.
#[test]
fn the_found_plan_shares_only_a_sliver_and_nothing_is_empty() {
    let s = the_plan();
    let all = everything(&s).walls;
    let by = |n: u128| all.iter().find(|w| w.record.id == id(n)).unwrap();
    for z in [0.1, 1.0, 2.0, 2.2, 3.0, 3.5, 3.7, 4.0, 5.0] {
        let shared = plan_at(by(4), z)
            .intersection(&plan_at(by(6), z))
            .unsigned_area();
        // 8 cm² is what OPO leaves at the three heights from 2.15 to 3.58 m. It must not grow.
        assert!(shared < 0.001, "at {z} m: {shared}");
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
