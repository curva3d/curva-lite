//! Extending a column up to a stair: its top is cut by the underside planes of the stair, and a column that misses
//! the stair keeps its own height.

mod common;

use common::{id, session};
use curvalite_core::edit_tools::ToolEdit;
use curvalite_core::extend::ExtendSide;
use curvalite_core::profile::MemberKind;
use curvalite_core::stair_layout::stair_undersides;
use curvalite_core::{Edit, Session};
use serde_json::{Map, Value as Json, json};

type Point = [f64; 2];

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A stair that turns once: a flight along x, a landing, then a flight along y.
fn stair_only() -> Session {
    let mut s = session();
    s.apply(&[edit(json!({
        "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [[2.5, 0.0]],
        "towards": [2.5, 3.0],
        "settings": { "steps": 14, "height": 3.0, "tread": 0.28, "width": 1.0 }
    }))])
    .unwrap();
    s
}

fn add_column(s: &mut Session, at: Point) {
    s.apply(&[Edit::AddMember {
        id: id(2),
        kind: MemberKind::Column,
        start: [at[0], at[1], 0.0],
        end: None,
        settings: Map::new(),
    }])
    .unwrap();
}

/// Extends the column to the stair, and gives back what the program says about it.
fn extend_column(s: &mut Session) -> Vec<String> {
    let edit = Edit::Tool(ToolEdit::Extend {
        ids: vec![id(2)],
        side: ExtendSide::Top,
        to: vec![id(1)],
        faces: Vec::new(),
    });
    let changes = s.apply(&[edit]).unwrap();
    changes.problems.into_iter().map(|p| p.message).collect()
}

/// The top of the column, in metres above the floor.
fn top(s: &Session) -> f64 {
    s.model().members[&id(2)].ends()[1][2]
}

fn centre(boundary: &[Point]) -> Point {
    let n = boundary.len() as f64;
    let sum = boundary
        .iter()
        .fold([0.0, 0.0], |a, q| [a[0] + q[0], a[1] + q[1]]);
    [sum[0] / n, sum[1] / n]
}

/// The corners that two outlines share, which is the joint between them.
fn joint(a: &[Point], b: &[Point]) -> Vec<Point> {
    a.iter()
        .filter(|p| {
            b.iter()
                .any(|q| (p[0] - q[0]).abs() < 1e-9 && (p[1] - q[1]).abs() < 1e-9)
        })
        .copied()
        .collect()
}

#[test]
fn a_column_under_a_flight_is_cut_by_the_underside_of_that_flight() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let at = centre(&planes[0].outline.boundary);
    add_column(&mut s, at);
    let said = extend_column(&mut s);
    assert!(said.is_empty(), "{said:?}");
    let expected = highest(&s, &planes[0]);
    assert!(
        (top(&s) - expected).abs() < 1e-9,
        "top {} expected {expected}",
        top(&s)
    );
}

/// The highest height of a plane over the section of the column, which is its top.
fn highest(s: &Session, plane: &curvalite_core::stair_layout::Underside) -> f64 {
    s.model().members[&id(2)]
        .section()
        .iter()
        .map(|q| plane.height(*q))
        .fold(f64::NEG_INFINITY, f64::max)
}

#[test]
fn a_column_under_the_landing_is_cut_by_the_underside_of_the_landing() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let at = centre(&planes[1].outline.boundary);
    add_column(&mut s, at);
    let said = extend_column(&mut s);
    assert!(said.is_empty(), "{said:?}");
    let expected = highest(&s, &planes[1]);
    assert!(
        (top(&s) - expected).abs() < 1e-9,
        "top {} expected {expected}",
        top(&s)
    );
}

/// A column on the joint between the flight and the landing does not reach either one: its section is partly under
/// each, and one plane has to cover all of it. It keeps its own height and says so.
#[test]
fn a_column_across_the_joint_keeps_its_height_and_says_so() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let shared = joint(&planes[0].outline.boundary, &planes[1].outline.boundary);
    assert!(
        shared.len() >= 2,
        "the flight and the landing share an edge: {shared:?}"
    );
    let at = [
        (shared[0][0] + shared[1][0]) / 2.0,
        (shared[0][1] + shared[1][1]) / 2.0,
    ];
    add_column(&mut s, at);
    let before = top(&s);
    let said = extend_column(&mut s);
    assert!(!said.is_empty(), "the column reaches nothing and says so");
    assert!(
        (top(&s) - before).abs() < 1e-9,
        "top {} was {before}",
        top(&s)
    );
}

/// The solid of the column is cut by the plane: below it is in the column, above it is not.
#[test]
fn the_solid_of_a_column_under_a_flight_is_cut_by_the_plane() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let at = centre(&planes[0].outline.boundary);
    add_column(&mut s, at);
    extend_column(&mut s);
    let body = s
        .shapes(&[id(2)])
        .unwrap()
        .members
        .remove(0)
        .solid
        .expect("the column has a solid");
    let h = planes[0].height(at);
    // The column stands at its start, and its solid is in its own frame, which is the same here.
    let p = |z: f64| [0.0, 0.0, z];
    assert!(
        common::contains(&body, p(h - 0.03)),
        "below the plane is in the column"
    );
    assert!(
        !common::contains(&body, p(h + 0.03)),
        "above the plane is not"
    );
}

#[test]
fn a_column_with_a_sloped_top_is_saved_as_the_new_version_and_loses_it_again() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let at = centre(&planes[0].outline.boundary);
    add_column(&mut s, at);
    extend_column(&mut s);
    assert_eq!(
        s.model().members[&id(2)].version,
        curvalite_core::versions::MEMBER_TOP
    );
    s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    assert_ne!(
        s.model().members[&id(2)].version,
        curvalite_core::versions::MEMBER_TOP
    );
}

#[test]
fn a_column_that_misses_the_stair_keeps_its_own_height() {
    let mut s = stair_only();
    add_column(&mut s, [-3.0, -3.0]);
    let before = top(&s);
    let said = extend_column(&mut s);
    assert!(!said.is_empty(), "the column reaches nothing and says so");
    assert!(
        (top(&s) - before).abs() < 1e-9,
        "top {} was {before}",
        top(&s)
    );
}

/// The height a column keeps when it is not extended to anything.
fn own_top(s: &Session) -> f64 {
    let column = &s.model().members[&id(2)];
    column.ends()[1][2]
}

#[test]
fn changing_the_stair_moves_the_top_of_the_column_with_it() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let at = centre(&planes[0].outline.boundary);
    add_column(&mut s, at);
    extend_column(&mut s);
    let before = top(&s);
    s.apply(&[edit(json!({
        "do": "change_stairs", "ids": [id(1)], "settings": { "height": 2.4 }
    }))])
    .unwrap();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let expected = highest(&s, &planes[0]);
    assert!(
        (top(&s) - expected).abs() < 1e-9,
        "top {} expected {expected}",
        top(&s)
    );
    assert!(
        (top(&s) - before).abs() > 1e-6,
        "the stair changed, so the top did"
    );
}

#[test]
fn deleting_the_stair_gives_back_the_own_height() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let at = centre(&planes[0].outline.boundary);
    add_column(&mut s, at);
    let own = own_top(&s);
    extend_column(&mut s);
    s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    assert!(s.model().members[&id(2)].extended.is_none());
    assert!(
        (own_top(&s) - own).abs() < 1e-9,
        "top {} was {own}",
        own_top(&s)
    );
}

#[test]
fn unextend_lets_go_of_the_stair() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let at = centre(&planes[0].outline.boundary);
    add_column(&mut s, at);
    let own = own_top(&s);
    extend_column(&mut s);
    s.apply(&[Edit::Tool(ToolEdit::Unextend {
        ids: vec![id(2)],
        to: Some(vec![id(1)]),
    })])
    .unwrap();
    assert!(s.model().members[&id(2)].extended.is_none());
    assert!(
        (own_top(&s) - own).abs() < 1e-9,
        "top {} was {own}",
        own_top(&s)
    );
}

/// Extends a wall to the stair.
fn extend_wall(s: &mut Session, n: u128) -> Vec<String> {
    let edit = Edit::Tool(ToolEdit::Extend {
        ids: vec![id(n)],
        side: ExtendSide::Top,
        to: vec![id(1)],
        faces: Vec::new(),
    });
    let changes = s.apply(&[edit]).unwrap();
    changes.problems.into_iter().map(|p| p.message).collect()
}

fn wall_top(s: &Session, n: u128) -> f64 {
    let w = common::wall(s, n);
    w.settings.elevation + w.height().unwrap()
}

/// A point of the world, in the frame of a wall that starts at `start` and runs along x.
fn in_wall(start: Point, p: [f64; 3]) -> [f64; 3] {
    [p[0] - start[0], p[1] - start[1], p[2]]
}

#[test]
fn a_wall_under_a_flight_goes_to_its_highest_end_and_is_cut_by_the_plane() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let a = centre(&planes[0].outline.boundary);
    let start = [a[0] - 0.3, a[1]];
    let end = [a[0] + 0.3, a[1]];
    s.apply(&[common::add_wall(3, start, end)]).unwrap();
    let said = extend_wall(&mut s, 3);
    assert!(said.is_empty(), "{said:?}");
    let expected = planes[0].height(start).max(planes[0].height(end));
    assert!(
        (wall_top(&s, 3) - expected).abs() < 1e-9,
        "top {} expected {expected}",
        wall_top(&s, 3)
    );
    assert_eq!(
        common::wall(&s, 3).version,
        curvalite_core::versions::WALL_TOP
    );
    let body = common::shape(&s, 3).solid.expect("the wall has a solid");
    let h = planes[0].height(a);
    assert!(
        common::contains(&body, in_wall(start, [a[0], a[1], h - 0.03])),
        "just under the plane is in the wall"
    );
    assert!(
        !common::contains(&body, in_wall(start, [a[0], a[1], h + 0.03])),
        "just above the plane is not"
    );
}

#[test]
fn deleting_the_stair_takes_the_sloped_top_from_the_wall_again() {
    let mut s = stair_only();
    let planes = stair_undersides(&s.model().stairs[&id(1)]).unwrap();
    let a = centre(&planes[0].outline.boundary);
    s.apply(&[common::add_wall(3, [a[0] - 0.3, a[1]], [a[0] + 0.3, a[1]])])
        .unwrap();
    let own = wall_top(&s, 3);
    extend_wall(&mut s, 3);
    s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    assert!(common::wall(&s, 3).extended.is_none());
    assert!((wall_top(&s, 3) - own).abs() < 1e-9);
    assert_ne!(
        common::wall(&s, 3).version,
        curvalite_core::versions::WALL_TOP
    );
}

#[test]
fn the_cutter_is_the_space_above_the_plane_over_its_line() {
    use curvalite_core::top_cut::{TopCut, cutter};
    let cut = TopCut {
        origin: [0.0, 0.0],
        way: [1.0, 0.0],
        at: 1.0,
        slope: 0.5,
    };
    let body = cutter(&cut, [[0.0, 0.0], [2.0, 0.0]]);
    // At x = 1 the plane is at 1.5.
    assert!(
        common::contains(&body, [1.0, 0.0, 1.6]),
        "above is in the cutter"
    );
    assert!(!common::contains(&body, [1.0, 0.0, 1.4]), "below is not");
}
