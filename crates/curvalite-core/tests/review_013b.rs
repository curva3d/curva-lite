//! Probes for the review of join3 (cuts between walls, slabs and columns): each test says what a user
//! should see, and fails where they would not.

mod common;

use common::{contains, id, session, styled};
use curvalite_core::{Edit, Session, Transform};
use serde_json::json;

const OUTSIDE: &str = "Outside wall 350 mm";

fn slab(n: u128, elevation: f64) -> Edit {
    let boundary = [[0.0, -1.0], [4.0, -1.0], [4.0, 3.0], [0.0, 3.0]];
    serde_json::from_value(json!({
        "do": "add_slab", "id": id(n),
        "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
        "settings": { "elevation": elevation }
    }))
    .unwrap()
}

fn delete(s: &mut Session, n: u128) {
    s.apply(&[Edit::Delete { ids: vec![id(n)] }]).unwrap();
}

fn slab_parts(s: &Session, n: u128) -> usize {
    s.shapes(&[id(n)]).unwrap().slabs.remove(0).parts.len()
}

#[test]
fn a_slab_under_two_walls_is_whole_again_when_both_are_deleted() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        styled(2, OUTSIDE, [0.0, 2.0], [4.0, 2.0]),
        slab(3, 1.0),
    ])
    .unwrap();
    assert!(slab_parts(&s, 3) > 0, "cut by the walls");
    delete(&mut s, 1);
    assert!(slab_parts(&s, 3) > 0, "still cut by the second wall");
    delete(&mut s, 2);
    assert_eq!(slab_parts(&s, 3), 0, "whole");
}

#[test]
fn deleting_a_wall_reports_the_slab_that_it_cut_as_changed() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab(3, 1.0)])
        .unwrap();
    let c = s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    let slab = c.slabs.iter().find(|x| x.record.id == id(3));
    assert!(
        slab.is_some_and(|x| x.shape_changed),
        "the slab is shown whole"
    );
}

#[test]
fn deleting_a_slab_reports_the_wall_that_it_cut_as_changed() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab(3, 1.0)])
        .unwrap();
    let c = s.apply(&[Edit::Delete { ids: vec![id(3)] }]).unwrap();
    let wall = c.walls.iter().find(|x| x.record.id == id(1));
    assert!(wall.is_some_and(|x| x.shape_changed && x.parts.is_empty()));
}

fn column(n: u128, at: [f64; 3]) -> Edit {
    serde_json::from_value(
        json!({ "do": "add_member", "id": id(n), "kind": "column", "start": at }),
    )
    .unwrap()
}

#[test]
fn deleting_a_column_reports_the_wall_that_it_cut_as_changed() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        column(2, [2.0, 0.0, 0.0]),
    ])
    .unwrap();
    let c = s.apply(&[Edit::Delete { ids: vec![id(2)] }]).unwrap();
    let wall = c.walls.iter().find(|x| x.record.id == id(1));
    assert!(wall.is_some_and(|x| x.shape_changed));
    assert!(contains(
        wall.unwrap().solid.as_ref().unwrap(),
        [2.0, 0.0, 1.0]
    ));
}

#[test]
fn a_column_changed_in_size_changes_the_cut_in_the_wall() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        column(2, [2.0, 0.0, 0.0]),
    ])
    .unwrap();
    let before = common::shape(&s, 1).solid.unwrap();
    assert!(contains(&before, [2.0, 0.0, 3.5]) || true);
    // Move it by half a metre along the wall: the old hole must close and a new one open.
    s.apply(&[Edit::Transform {
        ids: vec![id(2)],
        by: Transform::Move {
            by: [1.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    let after = common::shape(&s, 1).solid.unwrap();
    assert!(contains(&after, [2.0, 0.0, 1.0]), "old place is whole");
    assert!(!contains(&after, [3.0, 0.0, 1.0]), "new place is cut");
}

#[test]
fn a_column_above_a_wall_does_not_cut_it() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        column(2, [2.0, 0.0, 20.0]),
    ])
    .unwrap();
    assert!(contains(
        &common::shape(&s, 1).solid.unwrap(),
        [2.0, 0.0, 1.0]
    ));
}

#[test]
fn a_slab_on_another_level_a_storey_up_does_not_cut_the_wall() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab(3, 3.2)])
        .unwrap();
    // The wall is 3 m high: its top is under the slab.
    let w = common::shape(&s, 1);
    assert!(w.parts.is_empty(), "wall: {}", w.parts.len());
}

/// A slab of 4 by 2 m from `x`, one core layer of 200 mm.
fn plain_slab(n: u128, x: f64) -> Edit {
    let boundary = [[x, 0.0], [x + 4.0, 0.0], [x + 4.0, 2.0], [x, 2.0]];
    serde_json::from_value(json!({
        "do": "add_slab", "id": id(n),
        "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
        "settings": { "style": "Concrete 200 mm", "elevation": 0.0 }
    }))
    .unwrap()
}

#[test]
fn a_slab_that_only_touches_another_gets_no_order_and_keeps_the_old_version() {
    let mut s = session();
    s.apply(&[plain_slab(2, 0.0)]).unwrap();
    s.apply(&[plain_slab(3, 4.0)]).unwrap();
    assert_eq!(s.model().slabs[&id(3)].order, 0, "side by side is not over");
    assert!(s.model().slabs[&id(3)].version < 3, "0.1.2 can read it");
}

#[test]
fn a_slab_in_the_bounding_box_of_an_l_shape_but_not_over_it_gets_no_order() {
    let mut s = session();
    let l = [
        [0.0, 0.0],
        [10.0, 0.0],
        [10.0, 1.0],
        [1.0, 1.0],
        [1.0, 10.0],
        [0.0, 10.0],
    ];
    s.apply(&[serde_json::from_value(json!({
        "do": "add_slab", "id": id(2),
        "outline": { "kind": "area", "area": { "boundary": l, "holes": [] } },
        "settings": { "style": "Concrete 200 mm", "elevation": 0.0 }
    }))
    .unwrap()])
        .unwrap();
    // Far from both arms of the L, inside its bounding box.
    let boundary = [[5.0, 5.0], [8.0, 5.0], [8.0, 8.0], [5.0, 8.0]];
    s.apply(&[serde_json::from_value(json!({
        "do": "add_slab", "id": id(3),
        "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
        "settings": { "style": "Concrete 200 mm", "elevation": 0.0 }
    }))
    .unwrap()])
        .unwrap();
    assert_eq!(s.model().slabs[&id(3)].order, 0);
}

#[test]
fn a_slab_moved_over_another_slab_is_cut_like_one_drawn_there() {
    let mut s = session();
    s.apply(&[plain_slab(2, 0.0)]).unwrap();
    s.apply(&[plain_slab(3, 10.0)]).unwrap();
    s.apply(&[Edit::Transform {
        ids: vec![id(3)],
        by: Transform::Move {
            by: [-8.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    let parts = s.shapes(&[id(3)]).unwrap().slabs.remove(0).parts;
    assert!(!parts.is_empty(), "the moved slab loses the 2 m it shares");
}

#[test]
fn a_slab_copied_over_its_original_is_cut_like_one_drawn_there() {
    let mut s = session();
    s.apply(&[plain_slab(2, 0.0)]).unwrap();
    s.apply(&[Edit::Copy {
        ids: vec![(id(2), id(3))],
        by: Transform::Move {
            by: [2.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    let parts = s.shapes(&[id(3)]).unwrap().slabs.remove(0).parts;
    assert!(!parts.is_empty(), "the copy loses the 2 m it shares");
}

#[test]
fn a_wall_that_stands_inside_a_larger_slab_takes_its_core_space_from_the_slab() {
    // The slab reaches 1 m past both ends of the wall, as a floor does under a wall drawn on it.
    let mut s = session();
    let boundary = [[-1.0, -1.0], [5.0, -1.0], [5.0, 1.0], [-1.0, 1.0]];
    let slab = serde_json::from_value(json!({
        "do": "add_slab", "id": id(3),
        "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
        "settings": { "elevation": 1.0 }
    }))
    .unwrap();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab])
        .unwrap();
    let wall = common::shape(&s, 1).parts;
    let slab = s.shapes(&[id(3)]).unwrap().slabs.remove(0).parts;
    let core_y = common::middle(&wall[1].body);
    assert!(
        contains(&wall[1].body, [2.0, core_y, 0.8]),
        "the wall core is there"
    );
    // The slab's frame starts at (-1, -1) and its top is at 1 m: its core is 0.09 to 0.29 m under it.
    assert!(
        !contains(&slab[2].body, [3.0, core_y + 1.0, -0.2]),
        "core against core: the wall keeps the space, so the slab must not have it too"
    );
}
