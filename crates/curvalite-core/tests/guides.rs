//! Guides: which objects lie on one, what moving it does to them, their labels, and how they are
//! seen from aside.

mod common;

use std::time::Instant;

use common::curtain::edit;
use common::*;
use curvalite_core::guide_follow::PlainObject;
use curvalite_core::plan::Point;
use curvalite_core::saved::Saved;
use curvalite_core::{Edit, Guide, LevelEdit, LevelList, Session};
use serde_json::{Value as Json, json};

/// The guide of most tests: along y at x = 5.
const GUIDE: u128 = 100;
const X: f64 = 5.0;

fn add_guide(n: u128, start: Point, end: Point, settings: &Json) -> Edit {
    edit(json!({
        "do": "add_guide", "id": id(n), "start": start, "end": end, "settings": settings
    }))
}

/// The guide along y at x = 5, drawn after everything else.
fn with_guide(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s.apply(&[add_guide(GUIDE, [X, -10.0], [X, 10.0], &json!({}))])
        .unwrap();
    s
}

fn move_with(ids: &[u128], by: [f64; 3], free: &[u128]) -> Edit {
    let ids: Vec<_> = ids.iter().map(|n| id(*n)).collect();
    let free: Vec<_> = free.iter().map(|n| id(*n)).collect();
    edit(json!({
        "do": "move_with_guides", "ids": ids, "by": { "kind": "move", "by": by }, "free": free
    }))
}

/// Move the guide 2 along x.
fn shift(s: &mut Session) {
    s.apply(&[move_with(&[GUIDE], [2.0, 0.0, 0.0], &[])])
        .unwrap();
}

fn guide(s: &Session, n: u128) -> &Guide {
    &s.model().guides[&id(n)]
}

fn near(a: &[f64], b: &[f64]) -> bool {
    a.len() == b.len() && a.iter().zip(b).all(|(a, b)| (a - b).abs() < 1e-9)
}

fn ends(s: &Session, n: u128) -> [Point; 2] {
    let w = wall(s, n);
    [w.start, w.end]
}

fn member(n: u128, kind: &str, start: [f64; 3], end: Option<[f64; 3]>) -> Edit {
    edit(json!({ "do": "add_member", "id": id(n), "kind": kind, "start": start, "end": end }))
}

fn change_style(values: &Json) -> Edit {
    let mut style = json!({
        "name": "Guide", "text_direction": "horizontal", "text_place": "both",
        "label": "rounded", "text_height": 0.25
    });
    for (k, v) in values.as_object().unwrap() {
        style[k] = v.clone();
    }
    edit(json!({ "do": "change_guide_style", "name": "Guide", "style": style }))
}

#[test]
fn a_wall_whose_path_lies_on_a_guide_moves_with_it() {
    let mut s = with_guide(&[add_wall(1, [X, -3.0], [X, 3.0])]);
    shift(&mut s);
    assert_eq!(ends(&s, 1), [[7.0, -3.0], [7.0, 3.0]]);
    assert!(near(&guide(&s, GUIDE).start, &[7.0, -10.0]));
}

#[test]
fn a_wall_with_a_side_on_a_guide_moves_with_it() {
    let half = session_thickness() / 2.0;
    // Its line runs up, so its left side is towards smaller x.
    let x = X + half;
    let mut s = with_guide(&[add_wall(1, [x, -3.0], [x, 3.0])]);
    shift(&mut s);
    assert!(near(&ends(&s, 1).concat(), &[x + 2.0, -3.0, x + 2.0, 3.0]));
}

fn session_thickness() -> f64 {
    let mut s = session();
    s.apply(&[add_wall(9, [0.0, 0.0], [1.0, 0.0])]).unwrap();
    wall(&s, 9).thickness().unwrap()
}

#[test]
fn a_wall_with_an_end_on_a_guide_is_stretched_and_its_door_stays() {
    let mut s = with_guide(&[add_wall(1, [0.0, 0.0], [X, 0.0]), add_door(2, [2.0, 0.0])]);
    let door_before = door(&s, 2).point;
    shift(&mut s);
    assert_eq!(ends(&s, 1), [[0.0, 0.0], [7.0, 0.0]]);
    assert!(near(&door(&s, 2).point, &door_before));
}

#[test]
fn a_wall_beside_a_guide_stays() {
    let mut s = with_guide(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]);
    shift(&mut s);
    assert_eq!(ends(&s, 1), [[0.0, 0.0], [4.0, 0.0]]);
}

#[test]
fn a_curtain_wall_moves_or_is_stretched() {
    let along = common::curtain::curtain(1, [X, 0.0], [X, 4.0], &json!({}));
    let across = common::curtain::curtain(2, [0.0, -5.0], [X, -5.0], &json!({}));
    let mut s = with_guide(&[along, across]);
    shift(&mut s);
    let w = |n| {
        let w = common::curtain::record(&s, n);
        [w.start, w.end].concat()
    };
    assert!(near(&w(1), &[7.0, 0.0, 7.0, 4.0]));
    assert!(near(&w(2), &[0.0, -5.0, 7.0, -5.0]));
}

#[test]
fn a_beam_moves_or_is_stretched_and_a_column_moves() {
    let mut s = with_guide(&[
        member(1, "beam", [X, 0.0, 3.0], Some([X, 4.0, 3.0])),
        member(2, "beam", [0.0, -5.0, 3.0], Some([X, -5.0, 3.0])),
        member(3, "column", [X, 6.0, 0.0], None),
        member(4, "column", [4.0, 6.0, 0.0], None),
    ]);
    shift(&mut s);
    let m = |n| s.model().members[&id(n)].ends().concat();
    assert!(near(&m(1), &[7.0, 0.0, 3.0, 7.0, 4.0, 3.0]));
    assert!(near(&m(2), &[0.0, -5.0, 3.0, 7.0, -5.0, 3.0]));
    assert!(near(&s.model().members[&id(3)].start, &[7.0, 6.0]));
    assert!(near(&s.model().members[&id(4)].start, &[4.0, 6.0]));
}

#[test]
fn a_stair_on_a_guide_moves_as_a_whole() {
    let stair = edit(json!({
        "do": "add_stair", "id": id(1), "start": [X, 0.0, 0.0], "towards": [X, 5.0]
    }));
    let mut s = with_guide(&[stair]);
    let before = s.model().stairs[&id(1)].points().unwrap();
    shift(&mut s);
    let after = s.model().stairs[&id(1)].points().unwrap();
    let moved: Vec<[f64; 3]> = before.iter().map(|p| [p[0] + 2.0, p[1], p[2]]).collect();
    assert!(near(&after.concat(), &moved.concat()));
}

#[test]
fn a_railing_moves_or_has_its_points_on_the_guide_moved() {
    let railing =
        |n: u128, points: Json| edit(json!({ "do": "add_railing", "id": id(n), "points": points }));
    let mut s = with_guide(&[
        railing(1, json!([[X, 0.0, 0.0], [X, 3.0, 0.0]])),
        railing(2, json!([[0.0, -4.0, 0.0], [X, -4.0, 0.0], [X, -6.0, 0.0]])),
    ]);
    shift(&mut s);
    let r = |n| s.model().railings[&id(n)].points().concat();
    assert!(near(&r(1), &[7.0, 0.0, 0.0, 7.0, 3.0, 0.0]));
    assert!(near(
        &r(2),
        &[0.0, -4.0, 0.0, 7.0, -4.0, 0.0, 7.0, -6.0, 0.0]
    ));
}

fn slab(n: u128, corners: Json) -> Edit {
    edit(json!({
        "do": "add_slab", "id": id(n),
        "outline": { "kind": "area", "area": { "boundary": corners } }
    }))
}

#[test]
fn a_slab_with_an_edge_or_a_corner_on_a_guide_is_stretched() {
    let mut s = with_guide(&[
        slab(1, json!([[0.0, 0.0], [X, 0.0], [X, 4.0], [0.0, 4.0]])),
        slab(2, json!([[0.0, -6.0], [X, -5.0], [0.0, -4.0]])),
    ]);
    shift(&mut s);
    let corners = |n| s.model().slabs[&id(n)].area.boundary.concat();
    assert!(near(&corners(1), &[0.0, 0.0, 7.0, 0.0, 7.0, 4.0, 0.0, 4.0]));
    assert!(near(&corners(2), &[0.0, -6.0, 7.0, -5.0, 0.0, -4.0]));
}

#[test]
fn plain_objects_with_an_edge_or_a_corner_on_a_guide_move() {
    let s = with_guide(&[]);
    let plain = |n: u128, points: &[[f64; 3]]| PlainObject {
        id: id(n),
        points: points.to_vec(),
    };
    let objects = [
        plain(1, &[[X, 1.0, 0.0], [X, 2.0, 0.0]]),
        plain(2, &[[4.0, 1.0, 3.0], [X, 1.0, 3.0]]),
        plain(3, &[[4.0, 1.0, 0.0], [4.5, 1.0, 0.0]]),
        plain(4, &[[X, 1.0, 0.0]]),
    ];
    let model = s.model();
    let found = model.plain_on_guides(&[id(GUIDE)], &objects, &[id(4)]);
    assert_eq!(found, [id(1), id(2)]);
}

#[test]
fn what_lies_beyond_the_ends_of_a_guide_stays() {
    let mut s = with_guide(&[member(1, "column", [X, 11.0, 0.0], None)]);
    shift(&mut s);
    assert!(near(&s.model().members[&id(1)].start, &[X, 11.0]));
}

#[test]
fn a_disabled_guide_moves_alone() {
    let mut s = with_guide(&[add_wall(1, [X, -3.0], [X, 3.0])]);
    let off =
        json!({ "do": "change_guides", "ids": [id(GUIDE)], "settings": { "enabled": false } });
    s.apply(&[edit(off)]).unwrap();
    shift(&mut s);
    assert_eq!(ends(&s, 1), [[X, -3.0], [X, 3.0]]);
}

#[test]
fn a_style_holds_only_the_kinds_it_names() {
    let mut s = with_guide(&[
        add_wall(1, [X, -3.0], [X, 3.0]),
        member(2, "column", [X, 6.0, 0.0], None),
    ]);
    s.apply(&[change_style(&json!({ "holds": { "walls": false } }))])
        .unwrap();
    shift(&mut s);
    assert_eq!(ends(&s, 1), [[X, -3.0], [X, 3.0]]);
    assert!(near(&s.model().members[&id(2)].start, &[7.0, 6.0]));
}

#[test]
fn an_object_that_was_let_go_stays() {
    let mut s = with_guide(&[add_wall(1, [X, -3.0], [X, 3.0])]);
    s.apply(&[move_with(&[GUIDE], [2.0, 0.0, 0.0], &[1])])
        .unwrap();
    assert_eq!(ends(&s, 1), [[X, -3.0], [X, 3.0]]);
}

#[test]
fn a_selected_object_moves_only_once() {
    let mut s = with_guide(&[add_wall(1, [X, -3.0], [X, 3.0])]);
    s.apply(&[move_with(&[GUIDE, 1], [2.0, 0.0, 0.0], &[])])
        .unwrap();
    assert_eq!(ends(&s, 1), [[7.0, -3.0], [7.0, 3.0]]);
}

#[test]
fn a_wall_between_two_guides_that_move_together_moves() {
    let mut s = with_guide(&[add_wall(1, [0.0, 0.0], [X, 0.0])]);
    s.apply(&[add_guide(101, [0.0, -10.0], [0.0, 10.0], &json!({}))])
        .unwrap();
    s.apply(&[move_with(&[GUIDE, 101], [0.0, 1.0, 0.0], &[])])
        .unwrap();
    assert_eq!(ends(&s, 1), [[0.0, 1.0], [X, 1.0]]);
}

#[test]
fn a_tag_follows_an_object_that_a_guide_moves() {
    let mut s = with_guide(&[member(1, "column", [X, 6.0, 0.0], None)]);
    let tag = json!({ "do": "add_tag", "id": id(50), "element": id(1) });
    s.apply(&[edit(tag)]).unwrap();
    let before = s.model().tags[&id(50)].point;
    shift(&mut s);
    let after = s.model().tags[&id(50)].point;
    assert!(near(&after, &[before[0] + 2.0, before[1], before[2]]));
}

#[test]
fn dragging_an_end_or_transforming_a_guide_alone_moves_nothing() {
    let mut s = with_guide(&[add_wall(1, [X, -3.0], [X, 3.0])]);
    let drag = json!({ "do": "move_guide_end", "id": id(GUIDE), "end": "end", "to": [8.0, 10.0] });
    let alone = json!({ "do": "transform", "ids": [id(GUIDE)], "by": { "kind": "move", "by": [1.0, 0.0, 0.0] } });
    s.apply(&[edit(drag), edit(alone)]).unwrap();
    assert_eq!(ends(&s, 1), [[X, -3.0], [X, 3.0]]);
    assert!(near(&guide(&s, GUIDE).end, &[9.0, 10.0]));
}

#[test]
fn a_copy_of_a_guide_moves_nothing_and_gets_the_next_label() {
    let mut s = with_guide(&[add_wall(1, [X, -3.0], [X, 3.0])]);
    let copy = json!({
        "do": "copy", "ids": [[id(GUIDE), id(101)]], "by": { "kind": "move", "by": [3.0, 0.0, 0.0] }
    });
    s.apply(&[edit(copy)]).unwrap();
    assert_eq!(ends(&s, 1), [[X, -3.0], [X, 3.0]]);
    assert_eq!(guide(&s, 101).settings.name, "G2");
}

#[test]
fn new_guides_count_on() {
    let mut s = session();
    for n in 0..3 {
        let x = f64::from(n as u8);
        s.apply(&[add_guide(n, [x, 0.0], [x, 5.0], &json!({}))])
            .unwrap();
    }
    let names: Vec<String> = (0..3).map(|n| guide(&s, n).settings.name.clone()).collect();
    assert_eq!(names, ["G1", "G2", "G3"]);
    assert_eq!(s.model().next_guide_label(Some("2")), "3");
    assert_eq!(s.model().next_guide_label(Some("G3")), "G4");
    assert_eq!(s.model().next_guide_label(Some("A")), "B");
}

/// The guides reach a metre beyond the grid, so that the labels of the rows and the columns do
/// not lie on each other at its corners.
#[test]
fn a_grid_has_columns_and_rows_with_labels_in_the_direction_of_the_corners() {
    let mut s = session();
    let ids: Vec<_> = (1..=5).map(id).collect();
    let grid = json!({
        "do": "add_guide_grid", "ids": ids, "from": [10.0, 0.0], "to": [0.0, 6.0],
        "rows": 2, "columns": 3, "first_row": "A", "first_column": "1"
    });
    s.apply(&[edit(grid)]).unwrap();
    let all: Vec<(String, Point, Point)> = (1..=5)
        .map(|n| {
            let g = guide(&s, n);
            (g.settings.name.clone(), g.start, g.end)
        })
        .collect();
    assert_eq!(
        all,
        [
            ("1".into(), [10.0, -1.0], [10.0, 7.0]),
            ("2".into(), [5.0, -1.0], [5.0, 7.0]),
            ("3".into(), [0.0, -1.0], [0.0, 7.0]),
            ("A".into(), [11.0, 0.0], [-1.0, 0.0]),
            ("B".into(), [11.0, 6.0], [-1.0, 6.0]),
        ]
    );
}

#[test]
fn a_grid_needs_one_id_for_each_guide() {
    let mut s = session();
    let grid = json!({
        "do": "add_guide_grid", "ids": [id(1)], "from": [0.0, 0.0], "to": [6.0, 6.0],
        "rows": 2, "columns": 2, "first_row": "A", "first_column": "1"
    });
    assert!(s.apply(&[edit(grid)]).is_err());
}

#[test]
fn a_new_guide_reaches_from_below_the_lowest_level_to_above_the_highest() {
    let mut levels = LevelList::starting();
    let building = levels.buildings[0].id;
    levels = levels
        .apply(&LevelEdit::AddLevel {
            id: id(77),
            building,
        })
        .unwrap();
    let mut s = session();
    let add = json!({
        "do": "add_guide", "id": id(1), "start": [0.0, 0.0], "end": [0.0, 5.0], "levels": levels
    });
    s.apply(&[edit(add)]).unwrap();
    let highest = levels.places().iter().map(|p| p.z).fold(f64::MIN, f64::max);
    assert!(highest > 0.0);
    let g = guide(&s, 1);
    assert!(near(
        &[g.settings.top, g.settings.bottom],
        &[highest + 4.0, -1.0]
    ));
}

#[test]
fn a_guide_needs_a_length_and_a_top_above_its_bottom() {
    let mut s = session();
    assert!(
        s.apply(&[add_guide(1, [0.0, 0.0], [0.0, 0.0], &json!({}))])
            .is_err()
    );
    let low = json!({ "top": -2.0 });
    assert!(
        s.apply(&[add_guide(1, [0.0, 0.0], [0.0, 5.0], &low)])
            .is_err()
    );
}

#[test]
fn labels_lie_beyond_the_ends_and_follow_the_settings() {
    let mut s = with_guide(&[]);
    let shape = |s: &Session| s.shapes(&[id(GUIDE)]).unwrap().guides.remove(0);
    let both = shape(&s);
    assert_eq!(both.labels.len(), 2);
    let xs: Vec<f64> = both.labels.iter().map(|l| l.frame.origin[0]).collect();
    // The guide is 20 long, and the text runs across it: a label is twice as high as its letters.
    let up = 0.25;
    assert!(near(&xs, &[-up, 20.0 + up]));
    assert_eq!(both.labels[0].drawn.texts[0].text, "G1");
    // Horizontal text on a guide that runs up runs to the right of the frame.
    assert!(near(&both.labels[0].frame.x_axis, &[0.0, -1.0]));
    // A one-letter label keeps the widths below true; "G1" is wider.
    let rename = json!({ "do": "change_guides", "ids": [id(GUIDE)], "settings": { "name": "1" } });
    s.apply(&[edit(rename)]).unwrap();
    let start = json!({ "do": "change_guides", "ids": [id(GUIDE)],
        "settings": { "text_place": "start", "text_direction": "along" } });
    s.apply(&[edit(start)]).unwrap();
    let one = shape(&s);
    assert_eq!(one.labels.len(), 1);
    assert!(near(&one.labels[0].frame.x_axis, &[1.0, 0.0]));
    // Along the guide, the round ends are beside the text, which is 0.8 of its height wide, with
    // half a height of space on both sides.
    let half = 0.25 * (0.4 + 0.5 + 0.5);
    assert!((one.labels[0].frame.origin[0] + half).abs() < 1e-9);
    let back = json!({ "do": "change_guides", "ids": [id(GUIDE)], "settings": { "text_place": "by_style" } });
    s.apply(&[edit(back)]).unwrap();
    assert_eq!(shape(&s).labels.len(), 2);
    let saved = serde_json::to_value(guide(&s, GUIDE)).unwrap();
    assert_eq!(saved["settings"]["text_place"], "by_style");
    assert_eq!(saved["settings"]["text_direction"], "along");
}

#[test]
fn seen_from_aside_only_a_guide_that_runs_away_shows() {
    let s = with_guide(&[]);
    let model = s.model();
    assert!(model.seen_guides([1.0, 0.0], None).is_empty());
    let seen = model.seen_guides([0.0, 1.0], None);
    assert_eq!(seen.len(), 1);
    let g = &seen[0];
    // From its nearest end, between its bottom and top elevation.
    assert!(near(&g.lines[0].concat(), &[X, -10.0, -1.0, X, -10.0, 4.0]));
    let label = &g.labels[0];
    assert!(near(&label.frame.origin, &[X, -10.0, 4.25]));
    assert_eq!(label.drawn.texts[0].text, "G1");
    // Behind a live section, it starts at the cut.
    let cut = model.seen_guides([0.0, -1.0], Some([0.0, 2.0, 0.0]));
    assert!(near(&cut[0].lines[0][0], &[X, 2.0, -1.0]));
    assert!(
        model
            .seen_guides([0.0, 1.0], Some([0.0, 11.0, 0.0]))
            .is_empty()
    );
}

#[test]
fn a_guide_that_shows_nowhere_is_not_seen_from_aside() {
    let mut s = with_guide(&[]);
    s.apply(&[change_style(&json!({ "shows": "nowhere" }))])
        .unwrap();
    assert!(s.model().seen_guides([0.0, 1.0], None).is_empty());
}

#[test]
fn guides_come_back_from_a_file() {
    let s = with_guide(&[]);
    let mut other = session();
    let file = Saved {
        guides: s.model().guides.values().cloned().collect(),
        ..Saved::default()
    };
    let loaded = other.load_all(&Edit::Restore(Box::new(file))).unwrap();
    assert_eq!(loaded.guides.len(), 1);
    assert_eq!(other.model().guides, s.model().guides);
}

#[test]
fn another_unit_makes_a_guide_larger() {
    let mut s = with_guide(&[]);
    let unit = json!({ "do": "change_unit", "ids": [id(GUIDE)], "factor": 1000.0 });
    s.apply(&[edit(unit)]).unwrap();
    let g = guide(&s, GUIDE);
    assert!(near(
        &[g.start[0], g.settings.top, g.scale],
        &[5000.0, 4000.0, 1000.0]
    ));
}

/// 100 walls and 50 columns on one guide: half of the walls lie along it, the others end on it.
#[test]
fn moving_a_guide_with_many_objects_on_it_is_quick() {
    let mut edits = Vec::new();
    for i in 0..50 {
        let y = f64::from(i) * 4.0;
        edits.push(add_wall(1000 + i as u128, [X, y], [X, y + 1.0]));
        edits.push(add_wall(2000 + i as u128, [0.0, y + 2.0], [X, y + 2.0]));
        edits.push(member(3000 + i as u128, "column", [X, y + 3.0, 0.0], None));
    }
    let mut s = session();
    s.apply(&edits).unwrap();
    s.apply(&[add_guide(GUIDE, [X, -1.0], [X, 201.0], &json!({}))])
        .unwrap();
    let mut times = Vec::new();
    for _ in 0..5 {
        let start = Instant::now();
        s.apply(&[move_with(&[GUIDE], [0.5, 0.0, 0.0], &[])])
            .unwrap();
        times.push(start.elapsed().as_secs_f64() * 1000.0);
    }
    times.sort_by(f64::total_cmp);
    println!(
        "moving a guide with 100 walls and 50 columns: median {:.1} ms",
        times[2]
    );
    assert_eq!(ends(&s, 1000), [[7.5, 0.0], [7.5, 1.0]]);
    assert_eq!(ends(&s, 2000), [[0.0, 2.0], [7.5, 2.0]]);
}

/// How near an object has to be to lie on a guide is in the style. It starts as a millimetre, as before.
#[test]
fn the_snap_radius_of_a_style_says_how_near_an_object_must_be() {
    let near_by = [X + 0.005, 6.0, 0.0];
    let mut s = with_guide(&[member(2, "column", near_by, None)]);
    assert!((s.model().guides[&id(GUIDE)].style.snap_radius - 0.001).abs() < 1e-12);
    shift(&mut s);
    assert!(
        near(&s.model().members[&id(2)].start, &[X + 0.005, 6.0]),
        "5 mm is too far for 1 mm"
    );
    let mut s = with_guide(&[member(2, "column", near_by, None)]);
    s.apply(&[change_style(&json!({ "snap_radius": 0.01 }))])
        .unwrap();
    shift(&mut s);
    assert!(
        near(&s.model().members[&id(2)].start, &[X + 0.005 + 2.0, 6.0]),
        "but 10 mm is enough"
    );
    let refused = s.apply(&[change_style(&json!({ "snap_radius": 0.0 }))]);
    assert!(refused.unwrap_err().to_string().contains("snap radius"));
    // A style that has the starting radius is saved as it was, so that older versions read it.
    let saved = json!(s.model().guides[&id(GUIDE)].style);
    assert_eq!(saved["snap_radius"], 0.01);
    let plain: curvalite_core::guide::GuideStyle = serde_json::from_value(json!({
        "name": "G", "text_direction": "horizontal", "text_place": "both", "label": "rounded", "text_height": 0.25
    })).unwrap();
    assert!(json!(plain).get("snap_radius").is_none());
}

#[test]
fn the_labels_of_a_guide_take_the_font_of_its_style_and_a_style_without_one_stays_as_it_was() {
    let mut s = with_guide(&[]);
    let mut style = s.model().guide_styles[0].clone();
    let old = serde_json::to_value(&style).unwrap();
    assert!(
        old.get("font").is_none(),
        "an older Curva Lite reads it whole"
    );
    let shape = |s: &Session| s.shapes(&[id(GUIDE)]).unwrap().guides.remove(0);
    assert_eq!(shape(&s).labels[0].drawn.font, None);
    style.font = Some("Courier New".into());
    s.apply(&[edit(
        json!({ "do": "change_guide_style", "name": "Guide", "style": style }),
    )])
    .unwrap();
    assert_eq!(
        shape(&s).labels[0].drawn.font.as_deref(),
        Some("Courier New")
    );
}

#[test]
fn furniture_elements_and_annotations_on_a_guide_move_with_it_and_a_style_can_let_them_go() {
    let style = |of: &str, name: &str, z: f64| {
        edit(json!({ "do": "add_furniture_style", "style": {
            "of": of, "name": name, "size": [1.0, 1.0, z],
            "blocks": if of == "annotation" { json!({ "plan": "P" }) } else { json!({ "model": "B" }) } } }))
    };
    let item = |n: u128, kind: &str, name: &str| {
        edit(
            json!({ "do": "add_furniture", "id": id(n), "kind": kind, "point": [X, n as f64, 0.0],
            "settings": { "style": name } }),
        )
    };
    let edits = [
        style("furniture", "F", 1.0),
        style("element", "E", 1.0),
        style("annotation", "A", 0.0),
        item(1, "furniture", "F"),
        item(2, "element", "E"),
        item(3, "annotation", "A"),
    ];
    let mut s = with_guide(&edits);
    shift(&mut s);
    for n in 1..=3 {
        assert!(
            (s.model().furniture[&id(n)].point[0] - 7.0).abs() < 1e-9,
            "{n}"
        );
    }
    s.apply(&[change_style(
        &json!({ "holds": { "furniture": false, "annotations": false } }),
    )])
    .unwrap();
    shift(&mut s);
    assert!((s.model().furniture[&id(1)].point[0] - 7.0).abs() < 1e-9);
    assert!((s.model().furniture[&id(2)].point[0] - 9.0).abs() < 1e-9);
    assert!((s.model().furniture[&id(3)].point[0] - 7.0).abs() < 1e-9);
}

#[test]
fn the_labels_of_a_guide_can_take_a_rhino_annotation_style() {
    let mut s = with_guide(&[]);
    let mut style = s.model().guide_styles[0].clone();
    assert!(
        serde_json::to_value(&style)
            .unwrap()
            .get("annotation_style")
            .is_none()
    );
    style.annotation_style = Some("Notes 2.5".into());
    s.apply(&[edit(
        json!({ "do": "change_guide_style", "name": "Guide", "style": style }),
    )])
    .unwrap();
    let label = s.shapes(&[id(GUIDE)]).unwrap().guides.remove(0).labels[0]
        .drawn
        .annotation_style
        .clone();
    assert_eq!(label.as_deref(), Some("Notes 2.5"));
}

#[test]
fn a_space_with_its_own_outline_on_a_guide_moves_with_it_unless_the_style_or_the_user_lets_it_go() {
    let space = |n: u128, left: f64| {
        edit(json!({ "do": "add_space", "id": id(n), "z": 0.0,
            "place": { "kind": "outline", "area": { "boundary": [[left, 0.0], [left + 3.0, 0.0], [left + 3.0, 3.0], [left, 3.0]], "holes": [] } },
            "settings": {} }))
    };
    let corner = |s: &Session, n: u128| {
        s.model().spaces[&id(n)]
            .area
            .as_ref()
            .unwrap()
            .rings()
            .next()
            .unwrap()[0][0]
    };
    // Space 1 has a corner on the guide at x = 5, space 2 is far away, space 3 is let go.
    let mut s = with_guide(&[space(1, 5.0), space(2, -8.0), space(3, 5.0)]);
    s.apply(&[move_with(&[GUIDE], [2.0, 0.0, 0.0], &[3])])
        .unwrap();
    assert_eq!(
        (corner(&s, 1), corner(&s, 2), corner(&s, 3)),
        (7.0, -8.0, 5.0)
    );
    s.apply(&[change_style(&json!({ "holds": { "spaces": false } }))])
        .unwrap();
    shift(&mut s);
    assert_eq!(corner(&s, 1), 7.0);
}

#[test]
fn a_roof_with_an_edge_on_a_guide_is_stretched_and_stays_a_rectangle() {
    let mut s = with_guide(&[edit(json!({
        "do": "add_roof", "id": id(1),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [X, 4.0], "along": [1.0, 0.0] }
    }))]);
    shift(&mut s);
    let roof = &s.model().roofs[&id(1)];
    let corners = roof.area.boundary.concat();
    assert!(near(&corners, &[0.0, 0.0, 7.0, 0.0, 7.0, 4.0, 0.0, 4.0]));
    assert!(s.shapes(&[id(1)]).unwrap().roofs[0].solid.is_some());
}
