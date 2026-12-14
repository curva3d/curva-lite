//! Two curtain walls that end in one point: when they share a corner, and when they stay apart.

mod common;

use common::curtain::{
    Piece, add_style, change, curtain, edit, extent, made, near, pieces, shape, shared,
};
use common::{id, session};
use curvalite_core::Session;
use serde_json::{Value as Json, json};

const CORNER: [f64; 2] = [4.0, 0.0];
const UP: [f64; 2] = [4.0, 3.0];

/// One along x to (4, 0), and one from there that turns this many degrees to the left.
fn turned(angle: f64, length: f64, settings: &Json) -> Session {
    let (sin, cos) = angle.to_radians().sin_cos();
    let end = [4.0 + length * cos, length * sin];
    made(&[
        curtain(1, [0.0, 0.0], CORNER, settings),
        curtain(2, CORNER, end, settings),
    ])
}

fn both(s: &Session) -> Vec<Piece> {
    [pieces(&shape(s, 1)), pieces(&shape(s, 2))].concat()
}

/// Whether the second of 3 m gave its first post to the first.
fn share_a_corner(s: &Session) -> bool {
    let alone = made(&[curtain(2, [0.0, 0.0], [3.0, 0.0], &json!({}))]);
    shape(s, 2).parts.len() < shape(&alone, 2).parts.len()
}

#[test]
fn the_frames_meet_in_one_post_at_an_outer_corner() {
    for angle in [1.0, 30.0, 45.0, 89.0, 90.0] {
        for alignment in ["left", "centre", "right"] {
            let settings = json!({ "alignment": alignment, "alignment_offset": 0.1 });
            let s = turned(angle, 3.0, &settings);
            assert!(share_a_corner(&s), "{angle}");
            let overlap = shared(&both(&s));
            assert!(overlap < 0.1, "{angle} {alignment}: {overlap} cm³");
        }
    }
    // The outer faces are where those of the two alone would meet.
    let s = turned(90.0, 3.0, &json!({ "alignment": "right" }));
    let [low, high] = extent(&both(&s));
    assert!(near(low[1], 0.0) && near(high[0], 4.0), "{low:?} {high:?}");
    assert!(near(low[0], 0.0) && near(high[1], 3.0), "{low:?} {high:?}");
}

#[test]
fn the_length_of_a_neighbour_changes_nothing() {
    let short = turned(60.0, 2.0, &json!({}));
    let long = turned(60.0, 20.0, &json!({}));
    assert_eq!(shape(&short, 1).parts, shape(&long, 1).parts);
    // In a ring of four, each has one post of its own.
    let square = [[0.0, 0.0], [3.0, 0.0], [3.0, 3.0], [0.0, 3.0]];
    let side = |i: usize| {
        let n = 1 + i as u128;
        curtain(n, square[i], square[(i + 1) % 4], &json!({}))
    };
    let s = made(&[side(0), side(1), side(2), side(3)]);
    let all: Vec<Piece> = (1..5).flat_map(|n| pieces(&shape(&s, n))).collect();
    let overlap = shared(&all);
    assert!(overlap < 0.1, "{overlap} cm³");
    let first = shape(&s, 1);
    for n in 2..5 {
        let other = shape(&s, n);
        assert_eq!(other.parts.len(), first.parts.len(), "{n}");
        assert!(near(other.volume, first.volume), "{n}");
    }
}

/// OPO lets the transoms run into the post of an inner corner. More than this would be our mistake.
#[test]
fn at_an_inner_corner_the_transoms_run_into_the_post() {
    for (angle, most) in [(-90.0, 2200.0), (-45.0, 1800.0), (-1.0, 1500.0)] {
        let s = turned(angle, 3.0, &json!({}));
        assert!(share_a_corner(&s), "{angle}");
        let overlap = shared(&both(&s));
        assert!(overlap < most, "{angle}: {overlap} cm³");
    }
}

#[test]
fn curtain_walls_that_differ_stay_as_they_are() {
    let alone = made(&[curtain(1, [0.0, 0.0], CORNER, &json!({}))]);
    let untouched = |why: &str, others: &[(u128, [f64; 2], [f64; 2], Json)]| {
        let mut edits = vec![
            add_style("Own", &json!({ "cell_width": 1.0 })),
            curtain(1, [0.0, 0.0], CORNER, &json!({})),
        ];
        edits.extend(others.iter().map(|(n, a, b, s)| curtain(*n, *a, *b, s)));
        let s = made(&edits);
        assert_eq!(shape(&s, 1).parts, shape(&alone, 1).parts, "{why}");
    };
    let one = |why: &str, a, b, settings: Json| untouched(why, &[(2, a, b, settings)]);
    one("another style", CORNER, UP, json!({ "style": "Own" }));
    one("another height", CORNER, UP, json!({ "height": 2.5 }));
    one("another elevation", CORNER, UP, json!({ "elevation": 0.1 }));
    one("another side", CORNER, UP, json!({ "alignment": "left" }));
    let further = json!({ "alignment_offset": 0.1 });
    one("another distance", CORNER, UP, further);
    one("the front on the other side", UP, CORNER, json!({}));
    one("straight on", CORNER, [7.0, 0.0], json!({}));
    one("too sharp", CORNER, [1.0, 1.0], json!({}));
    one("too short", CORNER, [4.0, 0.4], json!({}));
    one("a little apart", [4.001, 0.0], UP, json!({}));
    one("in its middle", [2.0, 0.0], [2.0, 3.0], json!({}));
    let three = [
        (2, CORNER, UP, json!({})),
        (3, CORNER, [7.0, -1.0], json!({})),
    ];
    untouched("three in one point", &three);
}

#[test]
fn the_other_follows_when_one_changes() {
    let mut s = turned(90.0, 3.0, &json!({}));
    let joined = shape(&s, 2).parts;
    // Both change, also when only one is edited.
    let changes = s.apply(&[change(1, &json!({ "height": 2.5 }))]).unwrap();
    assert_eq!(changes.curtain_walls.len(), 2);
    assert_ne!(shape(&s, 2).parts, joined);
    s.apply(&[change(1, &json!({ "height": null }))]).unwrap();
    assert_eq!(shape(&s, 2).parts, joined);
    let drag = edit(json!({
        "do": "move_curtain_wall_end", "id": id(1), "end": "end", "to": [3.5, 0.0],
    }));
    let preview = s.preview(std::slice::from_ref(&drag)).unwrap();
    assert_eq!(preview.objects.len(), 2);
    s.apply(&[drag]).unwrap();
    assert!(!share_a_corner(&s));
    let mut s = turned(90.0, 3.0, &json!({}));
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(1)] }))])
        .unwrap();
    assert!(!share_a_corner(&s));
}

#[test]
fn a_corner_is_kept_by_a_mirror_image_and_by_a_file() {
    let mut s = turned(90.0, 3.0, &json!({}));
    let by = json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [0.0, 1.0] });
    s.apply(&[edit(
        json!({ "do": "transform", "ids": [id(1), id(2)], "by": by }),
    )])
    .unwrap();
    assert!(shared(&both(&s)) < 0.1);
    let saved: Vec<_> = s.model().curtain_walls.values().collect();
    let mut again = session();
    again
        .load_all(&edit(json!({ "do": "restore", "curtain_walls": saved })))
        .unwrap();
    assert_eq!(shape(&again, 2).parts, shape(&s, 2).parts);
}
