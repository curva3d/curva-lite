//! Finding the room around a point.

mod common;

use common::curtain::{curtain, edit};
use common::space::{add, fill, near, room, size, space, walls};
use common::*;
use curvalite_core::plan::Point;
use curvalite_core::{Edit, Space};
use serde_json::{Value as Json, json};

fn filled(edits: &[Edit], at: Point) -> Space {
    fill(edits, at, &json!({})).unwrap()
}

fn built(edits: &[Edit], at: Point) -> Space {
    fill(edits, at, &json!({ "area_type": "built" })).unwrap()
}

fn column(n: u128, at: Point, elevation: f64) -> Edit {
    edit(json!({
        "do": "add_member", "id": id(n), "kind": "column", "start": [at[0], at[1], 0.0],
        "settings": { "elevation": elevation, "height": 3.0 },
    }))
}

/// A space with what the caller knows about the surroundings.
fn around(edits: &[Edit], at: Point, around: &Json) -> Result<Space, String> {
    let mut s = session();
    s.apply(edits).map_err(|e| e.0)?;
    s.apply(&[edit(json!({
        "do": "add_space", "id": id(900), "place": room(at), "z": 0.0, "around": around,
    }))])
    .map_err(|e| e.0)?;
    Ok(space(&s, 900).clone())
}

fn levels(heights: &[f64]) -> Json {
    let level = |(i, z): (usize, &f64)| {
        json!({ "id": id(500 + i as u128), "name": format!("L{i}"), "elevation": z,
                "cut_plane_height": 1.2, "linked": true })
    };
    let all: Vec<Json> = heights.iter().enumerate().map(level).collect();
    json!({ "version": 1, "buildings": [
        { "id": id(499), "name": "House", "elevation": 0.0, "levels": all },
    ] })
}

#[test]
fn four_walls_make_a_room() {
    let space = filled(&walls(1, [0.0, 0.0], [5.0, 4.0]), [2.0, 2.0]);
    let (place, corners) = size(space.area.as_ref().unwrap());
    assert_eq!(corners, 4);
    for (found, expected) in place.iter().zip([0.15, 0.15, 4.85, 3.85]) {
        assert!(near(*found, expected), "{place:?}");
    }
    assert!(near(space.size(), 4.7 * 3.7));
    assert!(near(space.perimeter(), 2.0 * (4.7 + 3.7)));
    assert!(near(space.volume(), 4.7 * 3.7 * 3.0));
}

#[test]
fn a_room_is_the_same_far_from_the_origin() {
    let far = [700_000.0, 5_000_000.0];
    let high = [far[0] + 5.0, far[1] + 4.0];
    let space = filled(&walls(1, far, high), [far[0] + 2.0, far[1] + 2.0]);
    assert!(near(space.size(), 4.7 * 3.7), "{}", space.size());
    assert_eq!(space.area.unwrap().boundary.len(), 4);
}

#[test]
fn doors_and_openings_do_not_open_a_room() {
    let mut edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    edits.push(add_door(20, [2.0, 0.0]));
    let space = filled(&edits, [2.0, 2.0]);
    assert!(near(space.size(), 4.7 * 3.7));
    assert_eq!(space.area.unwrap().boundary.len(), 4);
}

#[test]
fn outside_and_beside_an_open_side_there_is_no_room() {
    let closed = walls(1, [0.0, 0.0], [5.0, 4.0]);
    for (edits, at) in [
        (&closed[..], [9.0, 2.0]),
        (&closed[..], [-0.151, 2.0]),
        (&closed[..3], [2.0, 2.0]),
        (&closed[..0], [2.0, 2.0]),
    ] {
        let space = filled(edits, at);
        assert_eq!(space.area, None, "{at:?}");
        assert_eq!([space.size(), space.perimeter(), space.volume()], [0.0; 3]);
        assert_eq!(space.point, Some(at));
    }
}

#[test]
fn a_point_in_a_wall_or_a_column_is_refused() {
    let mut edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    edits.push(column(20, [2.0, 2.0], 0.0));
    for at in [[0.0, 2.0], [0.0, 0.0], [2.0, 2.0]] {
        let refused = fill(&edits, at, &json!({})).unwrap_err();
        assert!(refused.contains("Click inside a room"), "{refused}");
    }
}

#[test]
fn a_point_on_the_edge_of_a_room_is_in_it() {
    let edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    for at in [
        [0.15, 2.0],
        [0.15, 0.15],
        [0.1505, 2.0],
        [4.85, 3.85],
        [0.155, 3.845],
    ] {
        assert!(near(filled(&edits, at).size(), 4.7 * 3.7), "{at:?}");
    }
}

#[test]
fn small_gaps_count_as_closed() {
    // The last two walls stop short of their neighbours by this much.
    let with_gap = |gap: f64| {
        let mut edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
        edits.truncate(3);
        edits.push(add_wall(4, [0.0, 3.85 - gap], [0.0, 0.15 + gap]));
        let settings = json!({ "cleanup_radius": 0.0, "maximum_extension": 0.0 });
        edits.push(edit(json!({
            "do": "change_walls", "ids": [id(4)], "settings": settings,
        })));
        edits
    };
    for gap in [0.0, 1e-4, 0.005, 0.015] {
        let space = filled(&with_gap(gap), [2.0, 2.0]);
        assert!(space.area.is_some(), "{gap}");
        assert!((space.size() - 4.7 * 3.7).abs() < 0.01, "{}", space.size());
    }
    assert_eq!(filled(&with_gap(0.05), [2.0, 2.0]).area, None);
}

#[test]
fn layered_walls_close_off_up_to_their_inner_layer() {
    let mut s = session();
    let style = s.model().styles[1].clone();
    let corners = [[0.0, 0.0], [5.0, 0.0], [5.0, 4.0], [0.0, 4.0]];
    let wall = |i: usize| styled(1 + i as u128, &style.name, corners[i], corners[(i + 1) % 4]);
    s.apply(&(0..4).map(wall).collect::<Vec<_>>()).unwrap();
    let thickness = style.thickness();
    s.apply(&[
        add(900, &room([2.0, 2.0]), &json!({})),
        add(901, &room([3.0, 2.0]), &json!({ "area_type": "built" })),
    ])
    .unwrap();
    let inner = (5.0 - thickness) * (4.0 - thickness);
    assert!(near(space(&s, 900).size(), inner));
    let outer = (5.0 + thickness) * (4.0 + thickness);
    assert!(
        near(space(&s, 901).size(), outer),
        "{}",
        space(&s, 901).size()
    );
}

#[test]
fn what_stands_in_a_room_is_left_out_of_its_area() {
    let mut edits = walls(1, [0.0, 0.0], [10.0, 8.0]);
    edits.push(column(20, [2.0, 2.0], 0.0));
    edits.extend(walls(30, [5.0, 3.0], [7.0, 5.0]));
    // A column in the small room that those walls make.
    edits.push(column(40, [6.0, 4.0], 0.0));
    let space = filled(&edits, [1.0, 6.0]);
    let holes = &space.area.as_ref().unwrap().holes;
    assert_eq!(holes.len(), 2, "{holes:?}");
    let alone = filled(&edits[..5], [1.0, 6.0]);
    let of_column = 9.7 * 7.7 - alone.size();
    assert!(of_column > 0.01 && of_column < 0.3, "{of_column}");
    assert!(near(space.size(), 9.7 * 7.7 - of_column - 2.3 * 2.3));
    assert!(space.perimeter() > 2.0 * (9.7 + 7.7) + 9.2);
    let small = filled(&edits, [5.3, 3.3]);
    assert!(near(small.size(), 1.7 * 1.7 - of_column));
}

#[test]
fn a_column_against_a_wall_takes_a_bite() {
    let mut edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    edits.push(column(20, [0.15, 2.0], 0.0));
    let space = filled(&edits, [2.0, 2.0]);
    let area = space.area.as_ref().unwrap();
    assert!(area.holes.is_empty());
    assert_eq!(area.boundary.len(), 8, "{:?}", area.boundary);
    assert!(space.size() < 4.7 * 3.7 - 0.01);
}

#[test]
fn a_curtain_wall_and_columns_close_off_too() {
    let mut edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    edits.truncate(3);
    edits.push(curtain(10, [0.0, 4.0], [0.0, 0.0], &json!({})));
    let space = filled(&edits, [2.0, 2.0]);
    let left = size(space.area.as_ref().unwrap()).0[0];
    assert!((0.0..0.2).contains(&left), "{left}");
}

#[test]
fn only_what_is_on_the_same_floor_counts() {
    let mut edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    edits.push(add_wall(10, [0.0, 2.0], [5.0, 2.0]));
    let raise = |z: f64| {
        edit(json!({
            "do": "change_walls", "ids": [id(10)], "settings": { "elevation": z },
        }))
    };
    let split = 4.7 * 1.7;
    for (z, expected) in [
        (0.0, split),
        (0.5, split),
        (3.0, 4.7 * 3.7),
        (-3.0, 4.7 * 3.7),
    ] {
        let mut with = edits.clone();
        with.push(raise(z));
        let space = around(&with, [2.0, 1.0], &json!({})).unwrap();
        assert!(near(space.size(), expected), "{z}: {}", space.size());
    }
    // Without a level above, a floor is 3 m high.
    let mut with = edits.clone();
    with.push(raise(3.5));
    let high = json!({ "levels": levels(&[0.0, 4.0]) });
    let space = around(&with, [2.0, 1.0], &high).unwrap();
    assert!(near(space.size(), split));
    assert!(near(space.settings.height, 4.0));
}

fn arc(centre: Point, radius: f64, from: f64, to: f64) -> Vec<Point> {
    let at = |i: i32| {
        let angle = (from + (to - from) * f64::from(i) / 32.0).to_radians();
        [
            centre[0] + radius * angle.cos(),
            centre[1] + radius * angle.sin(),
        ]
    };
    (0..=32).map(at).collect()
}

#[test]
fn curves_and_outlines_that_the_caller_gives_close_off() {
    let three = &walls(1, [0.0, 0.0], [5.0, 4.0])[..3];
    // A half circle that closes the open side.
    let line = arc([0.0, 2.0], 2.0, 90.0, 270.0);
    let barrier = json!({ "low": 0.0, "high": 2.5, "lines": [line] });
    let space = around(three, [2.0, 2.0], &json!({ "barriers": [barrier] })).unwrap();
    let left = size(space.area.as_ref().unwrap()).0[0];
    assert!(near(left, -2.0), "{left}");
    let half = std::f64::consts::PI * 2.0;
    assert!(
        (space.size() - (4.85 * 3.7 + half)).abs() < 0.15,
        "{}",
        space.size()
    );

    // The same one storey higher does nothing.
    let above = json!({ "low": 3.0, "high": 5.5, "lines": [arc([0.0, 2.0], 2.0, 90.0, 270.0)] });
    let space = around(three, [2.0, 2.0], &json!({ "barriers": [above] })).unwrap();
    assert_eq!(space.area, None);

    // A round thing in the room is a hole.
    let mut ring = arc([2.0, 2.0], 0.5, 0.0, 360.0);
    ring.pop();
    let round = json!({ "low": 0.0, "high": 1.0, "rings": [ring] });
    let space = around(
        &walls(1, [0.0, 0.0], [5.0, 4.0]),
        [4.0, 2.0],
        &json!({ "barriers": [round] }),
    )
    .unwrap();
    let area = space.area.as_ref().unwrap();
    assert_eq!(area.holes.len(), 1);
    assert_eq!(area.holes[0].len(), 32);
}

#[test]
fn a_thin_line_has_a_room_on_each_side() {
    let edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    let line = json!({ "low": 0.0, "high": 1.0, "lines": [[[0.0, 2.0], [5.0, 2.0]]] });
    for (y, low) in [(1.999, 0.15), (2.001, 2.0)] {
        let space = around(&edits, [2.0, y], &json!({ "barriers": [line] })).unwrap();
        let place = size(space.area.as_ref().unwrap()).0;
        assert!(near(place[1], low), "{y}: {place:?}");
        assert!(near(space.size(), 4.7 * 1.85));
    }
}

#[test]
fn built_area_goes_to_the_outer_side_of_the_walls() {
    let mut edits = walls(1, [0.0, 0.0], [5.0, 4.0]);
    let space = built(&edits, [2.0, 2.0]);
    assert!(near(space.size(), 5.3 * 4.3), "{}", space.size());
    assert_eq!(space.area.unwrap().boundary.len(), 4);

    // With a wall that divides them, both rooms count that wall, and no more of the others.
    edits.push(add_wall(10, [3.0, 0.0], [3.0, 4.0]));
    let left = built(&edits, [2.0, 2.0]);
    assert!(near(left.size(), 3.3 * 4.3), "{}", left.size());
    let right = built(&edits, [4.0, 2.0]);
    assert!(near(right.size(), 2.3 * 4.3), "{}", right.size());

    // A column in the wall or against it does not change that.
    edits.push(column(20, [0.15, 2.0], 0.0));
    let left = built(&edits, [2.0, 2.0]);
    assert!(near(left.size(), 3.3 * 4.3), "{}", left.size());

    // One in the middle is left out.
    edits.push(column(21, [1.5, 2.0], 0.0));
    let with = built(&edits, [2.5, 3.0]);
    assert_eq!(with.area.as_ref().unwrap().holes.len(), 1);
    assert!(with.size() < 3.3 * 4.3 - 0.01);
}

#[test]
fn built_area_of_a_room_that_is_not_a_rectangle() {
    let corners = [
        [0.0, 0.0],
        [6.0, 0.0],
        [6.0, 3.0],
        [3.0, 3.0],
        [3.0, 6.0],
        [0.0, 6.0],
    ];
    let wall = |i: usize| add_wall(1 + i as u128, corners[i], corners[(i + 1) % 6]);
    let edits: Vec<Edit> = (0..6).map(wall).collect();
    let space = built(&edits, [1.0, 1.0]);
    assert_eq!(space.area.as_ref().unwrap().boundary.len(), 6);
    let expected = 6.3 * 3.3 + 3.3 * 3.0;
    assert!(near(space.size(), expected), "{}", space.size());

    // And one with a slanted side.
    let corners = [[0.0, 0.0], [6.0, 0.0], [4.0, 4.0], [0.0, 4.0]];
    let wall = |i: usize| add_wall(1 + i as u128, corners[i], corners[(i + 1) % 4]);
    let edits: Vec<Edit> = (0..4).map(wall).collect();
    let [inside, outside] = [filled(&edits, [1.0, 1.0]), built(&edits, [1.0, 1.0])];
    assert_eq!(outside.area.as_ref().unwrap().boundary.len(), 4);
    let middle = (6.0 + 4.0) / 2.0 * 4.0;
    // The line of the walls is halfway, so only the corners differ: each by twice the square of half
    // the thickness, times the tangent of half its turn.
    let turns = 2.0 + 5.0_f64.sqrt();
    let both = outside.size() + inside.size() - 2.0 * middle;
    assert!(near(both, 2.0 * 0.15 * 0.15 * turns), "{both}");
}

#[test]
fn walls_that_run_on_do_not_spoil_the_built_area() {
    // The long walls go on past the room on both sides.
    let edits = [
        add_wall(1, [-3.0, 0.0], [8.0, 0.0]),
        add_wall(2, [-3.0, 4.0], [8.0, 4.0]),
        add_wall(3, [0.0, 0.0], [0.0, 4.0]),
        add_wall(4, [5.0, 0.0], [5.0, 4.0]),
    ];
    let space = built(&edits, [2.0, 2.0]);
    assert!(near(space.size(), 5.3 * 4.3), "{}", space.size());
}

#[test]
fn a_ring_shaped_object_has_a_room_in_it() {
    let square = |a: f64, b: f64| json!([[a, a], [b, a], [b, b], [a, b]]);
    let ring = json!({ "low": 0.0, "high": 3.0, "rings": [square(0.0, 5.0), square(0.3, 4.7)] });
    let space = around(&[], [2.0, 2.0], &json!({ "barriers": [ring] })).unwrap();
    assert!(near(space.size(), 4.4 * 4.4), "{}", space.size());
    let outside = around(&[], [6.0, 2.0], &json!({ "barriers": [ring] })).unwrap();
    assert_eq!(outside.area, None);
    let refused = around(&[], [0.1, 2.0], &json!({ "barriers": [ring] })).unwrap_err();
    assert!(refused.contains("Click inside a room"));
}

#[test]
fn a_flat_curve_counts_on_the_floor_that_it_lies_on() {
    let square = json!([[0.0, 0.0], [5.0, 0.0], [5.0, 5.0], [0.0, 5.0], [0.0, 0.0]]);
    let at = |z: f64| {
        let line = json!({ "low": z, "high": z, "lines": [square] });
        let space = around(&[], [2.0, 2.0], &json!({ "barriers": [line] })).unwrap();
        space.area.is_some()
    };
    assert!(at(0.0) && at(1.0));
    assert!(!at(3.0) && !at(-0.5));
}
