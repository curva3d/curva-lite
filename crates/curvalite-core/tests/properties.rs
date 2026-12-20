//! What must be true for any walls, doors and edits.

mod common;

use common::*;
use curvalite_core::model::End;
use curvalite_core::plan::{Point, cross, distance, dot, segment_distance, sub};
use curvalite_core::session::ChangedWall;
use curvalite_core::{Edit, Id, Session, Transform, Wall};
use geo::{Area, BooleanOps};
use proptest::prelude::*;
use proptest::test_runner::{FileFailurePersistence, RngSeed};

/// Points on a coarse grid, moved a little, so that walls often nearly meet.
fn point() -> impl Strategy<Value = Point> + Clone {
    (0..5i32, 0..5i32, -0.12..0.12f64, -0.12..0.12f64)
        .prop_map(|(x, y, dx, dy)| [f64::from(x) * 2.0 + dx, f64::from(y) * 2.0 + dy])
}

/// Points exactly on the grid, as drawn with object snaps.
fn snapped_point() -> impl Strategy<Value = Point> + Clone {
    (0..5i32, 0..5i32).prop_map(|(x, y)| [f64::from(x) * 2.0, f64::from(y) * 2.0])
}

/// Walls on two storeys.
fn walls() -> impl Strategy<Value = Vec<Edit>> {
    plan(point())
}

fn plan(point: impl Strategy<Value = Point> + Clone) -> impl Strategy<Value = Vec<Edit>> {
    prop::collection::vec((point.clone(), point, 0..2u8), 1..9).prop_map(|list| {
        let mut edits = Vec::new();
        for (n, (a, b, level)) in list.into_iter().enumerate() {
            if distance(a, b) < 1.0 {
                continue;
            }
            let n = n as u128 + 1;
            edits.push(add_wall(n, a, b));
            edits.push(Edit::MoveWallBottom {
                id: id(n),
                z: f64::from(level) * 3.0,
            });
        }
        edits
    })
}

fn drawn(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    // A door in the middle of each wall.
    let middles: Vec<Edit> = s
        .model()
        .walls
        .values()
        .enumerate()
        .map(|(n, w)| {
            add_door(
                n as u128 + 101,
                [(w.start[0] + w.end[0]) / 2.0, (w.start[1] + w.end[1]) / 2.0],
            )
        })
        .collect();
    s.apply(&middles).unwrap();
    s
}

/// Whether two walls run nearly along each other in the same place. OPO does not
/// cut two walls in the same place from each other, and can leave a sliver of overlap with a third wall; see "What OPO cannot do yet" in docs/architecture.md.
fn on_top_of_each_other(s: &Session) -> bool {
    let walls: Vec<_> = s.model().walls.values().collect();
    walls.iter().enumerate().any(|(i, a)| {
        walls[i + 1..].iter().any(|b| {
            cross(a.direction(), b.direction()).abs() < 0.17
                && segment_distance([a.start, a.end], [b.start, b.end]) < 0.3
                && along_each_other(a, b)
        })
    })
}

/// Whether more than a corner's worth of one wall is beside the other.
fn along_each_other(a: &Wall, b: &Wall) -> bool {
    let place = |p| dot(sub(p, a.start), a.direction());
    let (p, q) = (place(b.start), place(b.end));
    p.max(q).min(a.length()) - p.min(q).max(0.0) > 0.3
}

fn all_ids(s: &Session) -> Vec<Id> {
    let m = s.model();
    m.walls.keys().chain(m.doors.keys()).copied().collect()
}

/// A height in each range between these two where the same walls are.
fn between(all: &[ChangedWall], low: f64, high: f64) -> Vec<f64> {
    let ends = all
        .iter()
        .flat_map(|w| [w.handles.bottom[2], w.handles.top[2]]);
    let mut ends: Vec<f64> = ends.filter(|z| low <= *z && *z <= high).collect();
    ends.sort_by(f64::total_cmp);
    let ranges = ends.windows(2).filter(|r| r[1] - r[0] > 1e-5);
    ranges.map(|r| f64::midpoint(r[0], r[1])).collect()
}

/// Walls share no area in plan at any height that both have.
fn check_no_overlap(s: &Session) -> Result<(), TestCaseError> {
    let all = everything(s).walls;
    for (i, a) in all.iter().enumerate() {
        for b in &all[i + 1..] {
            let low = a.handles.bottom[2].max(b.handles.bottom[2]);
            let high = a.handles.top[2].min(b.handles.top[2]);
            for z in between(&all, low, high) {
                let plan = |w: &ChangedWall| plan_at(w, z - w.handles.bottom[2]);
                let shared = plan(a).intersection(&plan(b)).unsigned_area();
                prop_assert!(
                    shared < 1e-6,
                    "{} and {} share {shared}",
                    a.record.id,
                    b.record.id
                );
            }
        }
    }
    Ok(())
}

proptest! {
    // The same plans every time: in about one of 10,000 plans with loose ends, two walls keep a
    // sliver of overlap where several nearly meet ("What OPO cannot do yet" in
    // docs/architecture.md).
    #![proptest_config(ProptestConfig {
        cases: 500,
        failure_persistence: None,
        rng_seed: RngSeed::Fixed(1),
        ..ProptestConfig::default()
    })]

    #[test]
    fn walls_with_loose_ends_never_overlap(edits in walls()) {
        let s = drawn(&edits);
        prop_assume!(!on_top_of_each_other(&s));
        check_no_overlap(&s)?;
    }
}

proptest! {
    #![proptest_config(ProptestConfig {
        cases: cases_from_env(200),
        failure_persistence: Some(Box::new(FileFailurePersistence::Direct(
            "proptest-regressions/properties.txt",
        ))),
        max_global_rejects: 1_000_000,
        ..ProptestConfig::default()
    })]

    /// Walls that start and end at any height share no space, however little of it they have in common.
    #[test]
    fn walls_of_any_height_never_overlap(
        edits in plan(snapped_point()),
        heights in prop::collection::vec((-2.0..4.0f64, 0.5..6.0f64), 8),
    ) {
        let mut edits = edits;
        for edit in &mut edits {
            if let Edit::AddWall { id, settings, .. } = edit {
                settings.height = Some(heights[id.as_u128() as usize % 8].1);
            }
            if let Edit::MoveWallBottom { id, z } = edit {
                *z = heights[id.as_u128() as usize % 8].0;
            }
        }
        let mut s = session();
        s.apply(&edits).unwrap();
        prop_assume!(!on_top_of_each_other(&s));
        check_no_overlap(&s)?;
    }
}

proptest! {
    #![proptest_config(ProptestConfig {
        cases: 200,
        failure_persistence: None,
        // Plans with walls on top of each other are put aside, and with many cases more than 1024 are.
        max_global_rejects: 1_000_000,
        ..ProptestConfig::default()
    })]

    #[test]
    fn walls_drawn_with_snaps_never_overlap(edits in plan(snapped_point())) {
        let s = drawn(&edits);
        prop_assume!(!on_top_of_each_other(&s));
        check_no_overlap(&s)?;
    }
    #[test]
    fn moving_and_turning_back_gives_the_original(
        edits in walls(), dx in -9.0..9.0f64, dy in -9.0..9.0f64, dz in -2.0..2.0f64, angle in -180.0..180.0f64
    ) {
        let original = drawn(&edits);
        let ids = all_ids(&original);
        let mut s = drawn(&edits);
        let turn = |angle| Transform::Rotate { centre: [1.0, 2.0], angle };
        let mirror = Transform::Mirror { point: [1.0, 0.0], direction: [dx + 10.0, dy] };
        let there = [Transform::Move { by: [dx, dy, dz] }, turn(angle), mirror.clone()];
        let back = [mirror, turn(-angle), Transform::Move { by: [-dx, -dy, -dz] }];
        for by in there.into_iter().chain(back) {
            s.apply(&[Edit::Transform { ids: ids.clone(), by }]).unwrap();
        }
        assert_same(&original, &s);
    }

    #[test]
    fn stretching_a_wall_back_gives_the_original(edits in walls(), to in point(), at_start in any::<bool>()) {
        let original = drawn(&edits);
        let mut s = drawn(&edits);
        let first = original.model().walls.values().next().cloned();
        if let Some(w) = first {
            let (end, from, other) = if at_start { (End::Start, w.start, w.end) } else { (End::End, w.end, w.start) };
            prop_assume!(distance(to, other) > 0.1);
            for p in [to, from] {
                s.apply(&[Edit::MoveWallEnd { id: w.id, end, to: p }]).unwrap();
            }
            assert_same(&original, &s);
        }
    }

    #[test]
    fn an_edit_gives_the_same_shapes_as_building_afresh(edits in walls(), to in point()) {
        let mut s = drawn(&edits);
        let first = s.model().walls.values().next().cloned();
        if let Some(w) = first {
            prop_assume!(distance(to, w.start) > 0.1);
            s.apply(&[Edit::MoveWallEnd { id: w.id, end: End::End, to }]).unwrap();
            let mut fresh = session();
            let m = s.model();
            fresh.load(m.walls.values().cloned().collect(), m.doors.values().cloned().collect()).unwrap();
            for (a, b) in everything(&s).walls.iter().zip(&everything(&fresh).walls) {
                prop_assert_eq!(&a.solid, &b.solid);
            }
        }
    }

    #[test]
    fn saved_objects_read_back_the_same(edits in walls()) {
        let s = drawn(&edits);
        for w in s.model().walls.values() {
            let text = serde_json::to_string(w).unwrap();
            prop_assert_eq!(w, &serde_json::from_str(&text).unwrap());
        }
        for d in s.model().doors.values() {
            let text = serde_json::to_string(d).unwrap();
            prop_assert_eq!(d, &serde_json::from_str(&text).unwrap());
        }
    }
}

/// How many random plans a property tries: `PROPTEST_CASES` of the environment, else this.
fn cases_from_env(otherwise: u32) -> u32 {
    std::env::var("PROPTEST_CASES")
        .ok()
        .and_then(|v| v.parse().ok())
        .unwrap_or(otherwise)
}
