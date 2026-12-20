//! Walls that join over only a part of their height.

mod common;

use common::*;
use curvalite_core::model::WallSettings;
use curvalite_core::plan::Point;
use curvalite_core::{Edit, Session};
use geo::{Area, BooleanOps};
use opo_engine::Body;

const T: f64 = 0.3;

fn add(n: u128, start: Point, end: Point, bottom: f64, height: f64, style: Option<&str>) -> Edit {
    let mut settings = WallSettings {
        elevation: bottom,
        height: Some(height),
        ..WallSettings::default()
    };
    if let Some(style) = style {
        settings.style = style.into();
    }
    Edit::AddWall {
        refuse_double: false,
        id: id(n),
        start,
        end,
        settings,
    }
}

fn drawn(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn area_at(s: &Session, n: u128, height: f64) -> f64 {
    plan_at(&shape(s, n), height).unsigned_area()
}

fn near(value: f64, wanted: f64) {
    assert!((value - wanted).abs() < 1e-6, "{value} is not {wanted}");
}

#[test]
fn a_corner_is_only_where_both_walls_are() {
    let s = drawn(&[
        add(1, [0.0, 0.0], [4.0, 0.0], 0.0, 3.0, None),
        add(2, [4.0, 0.0], [4.0, 3.0], 0.0, 2.0, None),
    ]);
    near(area_at(&s, 1, 1.0), 4.0 * T);
    near(area_at(&s, 1, 2.5), 4.0 * T);
    // Above the lower wall the end is square, and not cut at an angle.
    let reach = |z| {
        use geo::BoundingRect;
        plan_at(&shape(&s, 1), z).bounding_rect().unwrap().max().x
    };
    near(reach(1.0), 4.15);
    near(reach(2.5), 4.0);
}

#[test]
fn a_wall_on_a_high_one_joins_however_high_it_starts() {
    // 12 m is more than the base offset that OPO offers a user.
    for bottom in [0.5, 12.0] {
        let s = drawn(&[
            add(1, [0.0, 0.0], [4.0, 0.0], 0.0, 15.0, None),
            add(2, [2.0, 0.0], [2.0, 3.0], bottom, 2.0, None),
        ]);
        near(area_at(&s, 1, bottom + 1.0), 4.0 * T);
        near(area_at(&s, 2, 1.0), 2.85 * T);
    }
}

#[test]
fn three_walls_of_different_heights_share_nothing() {
    let heights = [(0.0, 3.0), (1.0, 4.0), (2.5, 2.0)];
    let ends = [[4.0, 0.0], [0.0, 3.0], [-3.0, -2.0]];
    let edits: Vec<Edit> = (0..3)
        .map(|i| {
            add(
                i as u128 + 1,
                [0.0, 0.0],
                ends[i],
                heights[i].0,
                heights[i].1,
                None,
            )
        })
        .collect();
    let s = drawn(&edits);
    for z in [0.5, 1.5, 2.7, 3.5, 4.7] {
        let there = (0..3).filter(|&i| heights[i].0 < z && z < heights[i].0 + heights[i].1);
        let plans: Vec<_> = there
            .map(|i| plan_at(&shape(&s, i as u128 + 1), z - heights[i].0))
            .collect();
        for (i, a) in plans.iter().enumerate() {
            assert!(a.unsigned_area() > 0.5, "wall {i} at {z}");
            for b in &plans[i + 1..] {
                assert!(a.intersection(b).unsigned_area() < 1e-6, "at {z}");
            }
        }
    }
}

#[test]
fn the_lines_of_the_layers_follow_what_joins_at_their_height() {
    const OUTSIDE: &str = "Outside wall 350 mm";
    let s = drawn(&[
        add(1, [0.0, 0.0], [4.0, 0.0], 0.0, 3.0, Some(OUTSIDE)),
        add(2, [4.0, 0.0], [4.0, 3.0], 0.0, 2.0, Some(OUTSIDE)),
    ]);
    let far = |z: f64| -> Vec<f64> {
        let cut = s.cut_lines(z).into_iter().find(|c| c.id == id(1)).unwrap();
        let mut ends: Vec<f64> = cut
            .lines
            .iter()
            .map(|l| l.iter().map(|p| p[0]).fold(0.0, f64::max))
            .collect();
        ends.sort_by(f64::total_cmp);
        ends
    };
    assert!(far(1.0)[0] < 3.9 && far(1.0)[2] > 4.1, "{:?}", far(1.0));
    assert!(
        far(2.5).iter().all(|x| (x - 4.0).abs() < 1e-6),
        "{:?}",
        far(2.5)
    );
    // What is drawn on top of the wall is what is there.
    let top = shape(&s, 1).layer_lines;
    assert!(
        top.iter()
            .flatten()
            .all(|p| p[2] == 3.0 && p[0] < 4.0 + 1e-6)
    );
}

#[test]
fn walls_of_one_height_stay_one_piece() {
    let s = drawn(&[
        add(1, [0.0, 0.0], [4.0, 0.0], 0.0, 3.0, None),
        add(2, [4.0, 0.0], [4.0, 3.0], -1.0, 5.0, None),
    ]);
    assert!(matches!(shape(&s, 1).solid, Some(Body::Extrusion { .. })));
    let Some(Body::Union { of }) = shape(&s, 2).solid else {
        panic!("one piece");
    };
    assert_eq!(of.len(), 3);
}
