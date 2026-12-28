//! Windows: they behave as doors, with a size and leaves that come from their style.

mod common;

use common::*;
use curvalite_core::model::{End, Side, VERSION_OF_LOOKS as VERSION};
use curvalite_core::preview::bounds;
use curvalite_core::session::ChangedDoor;
use curvalite_core::{Changes, Edit, Result, Session, Transform};
use serde_json::{Value as Json, json};

const ONE: &str = "One leaf";
const TWO: &str = "Two leaves";
const FIXED: &str = "Fixed pane";
const OUTSIDE: &str = "Outside wall 350 mm";

const WAYS: [(Side, End); 4] = [
    (Side::Left, End::Start),
    (Side::Left, End::End),
    (Side::Right, End::Start),
    (Side::Right, End::End),
];

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A window at a point, with these settings besides the starting ones.
fn add_window(n: u128, at: [f64; 3], settings: Json) -> Edit {
    let mut all = json!({ "style": ONE, "width": null, "height": null });
    all.as_object_mut()
        .unwrap()
        .extend(settings.as_object().unwrap().clone());
    edit(json!({ "do": "add_door", "id": id(n), "kind": "window", "at": at, "settings": all }))
}

fn set(n: u128, settings: Json) -> Edit {
    edit(json!({ "do": "change_doors", "ids": [id(n)], "settings": settings }))
}

/// A session whose window styles are those that these tests were written for.
fn session() -> Session {
    let mut s = common::session();
    older_window_styles(&mut s);
    s
}

/// A wall along x of 4 m, with a window in it at 2 m, 0.9 m up.
fn with_window(settings: Json) -> Session {
    let mut s = session();
    let mut all = json!({ "elevation": 0.9 });
    all.as_object_mut()
        .unwrap()
        .extend(settings.as_object().unwrap().clone());
    let wall = add_wall(1, [0.0, 0.0], [4.0, 0.0]);
    s.apply(&[wall, add_window(2, [2.0, 0.0, 0.0], all)])
        .unwrap();
    s
}

/// The starting style with this name, with other values.
fn style(name: &str, values: &Json) -> Json {
    let s = session();
    let found = s.model().window_styles.iter().find(|s| s.name == name);
    let mut style = json!(found.unwrap());
    style
        .as_object_mut()
        .unwrap()
        .extend(values.as_object().unwrap().clone());
    style
}

fn change_style(name: &str, values: &Json) -> Edit {
    edit(json!({ "do": "change_window_style", "name": name, "style": style(name, values) }))
}

fn add_style(values: &Json) -> Edit {
    edit(json!({ "do": "add_window_style", "style": style(ONE, values) }))
}

fn window(s: &Session, n: u128) -> ChangedDoor {
    s.shapes(&[id(n)]).unwrap().doors.remove(0)
}

/// The lowest and highest place in the world of the parts with this name, one by one.
fn parts(s: &Session, n: u128, name: &str) -> Vec<[[f64; 3]; 2]> {
    let w = window(s, n);
    let named = w.parts.iter().filter(|p| p.part.as_deref() == Some(name));
    let place = |p: [f64; 3]| {
        let (o, x) = (w.frame.origin, w.frame.x_axis);
        let p = p.map(|v| v * w.scale);
        [
            o[0] + x[0] * p[0] - x[1] * p[1],
            o[1] + x[1] * p[0] + x[0] * p[1],
            o[2] + p[2],
        ]
    };
    let in_world = |b: [[f64; 3]; 2]| {
        let (a, b) = (place(b[0]), place(b[1]));
        [
            [a[0].min(b[0]), a[1].min(b[1]), a[2]],
            [a[0].max(b[0]), a[1].max(b[1]), b[2]],
        ]
    };
    named
        .filter_map(|p| bounds(&p.body))
        .map(in_world)
        .collect()
}

fn all_of(boxes: &[[[f64; 3]; 2]]) -> [[f64; 3]; 2] {
    let all = boxes.iter().copied().reduce(|a, b| {
        [
            std::array::from_fn(|i| a[0][i].min(b[0][i])),
            std::array::from_fn(|i| a[1][i].max(b[1][i])),
        ]
    });
    all.expect("parts")
}

fn near(a: f64, b: f64) {
    assert!((a - b).abs() < 1e-6, "{a} is not {b}");
}

fn refused(s: &mut Session, edit: Edit) -> String {
    let before = s.model().clone();
    let error = s.apply(&[edit]).map(|_| ()).expect_err("refused").0;
    assert_eq!(*s.model(), before, "nothing changed");
    error
}

#[test]
fn a_new_file_has_three_window_styles() {
    let names: Vec<_> = session()
        .model()
        .window_styles
        .iter()
        .map(|s| s.name.clone())
        .collect();
    assert_eq!(names, [ONE, TWO, FIXED]);
}

#[test]
fn a_window_snaps_into_a_wall_and_cuts_its_size() {
    let s = with_window(json!({}));
    assert_eq!(door(&s, 2).host.unwrap().at, 2.0);
    assert_eq!(openings(&s, 1), 1);
    near(opening_bottoms(&s, 1)[0], 0.9);
    let [low, high] = all_of(&parts(&s, 2, "Frame"));
    // OPO leaves 10 mm between the frame and the wall.
    near(high[0] - low[0], 1.2 - 0.02);
    near(high[2] - low[2], 1.35 - 0.02);
    near(low[2], 0.91);
}

#[test]
fn a_window_away_from_walls_stands_free() {
    let mut s = session();
    let wall = add_wall(1, [0.0, 0.0], [4.0, 0.0]);
    s.apply(&[wall, add_window(2, [2.0, 3.0, 0.0], json!({}))])
        .unwrap();
    assert!(door(&s, 2).host.is_none());
    assert_eq!(openings(&s, 1), 0);
    assert!(!window(&s, 2).in_wall);
    assert!(!window(&s, 2).parts.is_empty());
}

#[test]
fn a_window_takes_the_size_of_its_style_until_it_has_its_own() {
    let mut s = with_window(json!({}));
    let width = |s: &Session| {
        let [low, high] = all_of(&parts(s, 2, "Frame"));
        high[0] - low[0] + 0.02
    };
    s.apply(&[change_style(ONE, &json!({ "width": 0.9 }))])
        .unwrap();
    near(width(&s), 0.9);
    s.apply(&[set(2, json!({ "width": 1.0 }))]).unwrap();
    s.apply(&[change_style(ONE, &json!({ "width": 0.8, "height": 1.0 }))])
        .unwrap();
    near(width(&s), 1.0);
    let [low, high] = all_of(&parts(&s, 2, "Frame"));
    near(high[2] - low[2], 0.98);
    s.apply(&[set(2, json!({ "width": null }))]).unwrap();
    near(width(&s), 0.8);
}

/// The side of the leaves where the hinges are, and the side they open to, from the lines in plan.
fn hinges_and_tips(s: &Session) -> Vec<([f64; 2], [f64; 2])> {
    let cut = s.cut_lines(1.5).into_iter().find(|c| c.id == id(2));
    let cut = cut.expect("a swing");
    let place = |p: [f64; 3]| {
        let (o, x) = (cut.frame.origin, cut.frame.x_axis);
        [
            o[0] + x[0] * p[0] - x[1] * p[1],
            o[1] + x[1] * p[0] + x[0] * p[1],
        ]
    };
    // OPO draws the swing as short lines. The open leaf is the long one.
    let is_leaf = |l: &&Vec<[f64; 3]>| {
        let (a, b) = (l[0], l[l.len() - 1]);
        l.len() == 2 && (a[0] - b[0]).hypot(a[1] - b[1]) > 0.5
    };
    let leaves = cut.lines.iter().filter(is_leaf);
    leaves.map(|l| (place(l[0]), place(l[1]))).collect()
}

#[test]
fn a_leaf_opens_to_the_side_the_user_chose_with_its_hinges_where_they_are() {
    for (side, end) in WAYS {
        let s = with_window(json!({ "opens_to": side, "hinge": end }));
        let all = hinges_and_tips(&s);
        assert_eq!(all.len(), 1, "one leaf");
        let (hinge, tip) = all[0];
        let along = if end == End::Start { -1.0 } else { 1.0 };
        let out = if side == Side::Left { 1.0 } else { -1.0 };
        assert!((hinge[0] - 2.0) * along > 0.4, "{side:?} {end:?} {hinge:?}");
        assert!((tip[1] - hinge[1]) * out > 0.8, "{side:?} {end:?} {tip:?}");
    }
}

#[test]
fn the_leaves_keep_their_order_along_the_wall_on_both_sides() {
    let leaves = json!({ "name": "Odd", "leaves": ["side_start", "fixed", "tilt"], "width": 2.4 });
    for (side, end) in WAYS {
        let mut s = session();
        let wall = add_wall(1, [0.0, 0.0], [4.0, 0.0]);
        let settings = json!({ "style": "Odd", "opens_to": side, "hinge": end, "elevation": 0.9 });
        let window = add_window(2, [2.0, 0.0, 0.0], settings);
        s.apply(&[wall, add_style(&leaves), window]).unwrap();
        // Each leaf has four pieces. The middle one is fixed, so it has none.
        let pieces = parts(&s, 2, "Sash");
        assert_eq!(pieces.len(), 8, "{side:?} {end:?}");
        assert!(pieces.iter().all(|b| b[1][0] < 1.7 || b[0][0] > 2.3));
        let all = hinges_and_tips(&s);
        assert_eq!(all.len(), 1, "a tilting leaf has no swing in plan");
        let along = if end == End::Start { -1.0 } else { 1.0 };
        assert!((all[0].0[0] - 2.0) * along > 0.9, "{side:?} {end:?}");
    }
}

#[test]
fn the_inside_sill_is_on_the_side_the_window_opens_to() {
    // A board of 20 mm inside, and one of 30 mm outside.
    for (side, out) in [(Side::Left, 1.0), (Side::Right, -1.0)] {
        for (alignment, _) in [("centre", 0), ("exterior", 1), ("interior", 2)] {
            let s = with_window(json!({ "opens_to": side, "alignment": alignment }));
            let sills = parts(&s, 2, "Sill");
            assert_eq!(sills.len(), 2);
            for sill in sills {
                let is_inside = (sill[1][2] - sill[0][2] - 0.02).abs() < 1e-6;
                let way = if is_inside { out } else { -out };
                let edge = if way > 0.0 { sill[1][1] } else { -sill[0][1] };
                // 40 mm past the face of a wall of 300 mm, wherever the frame is.
                near(edge, 0.15 + 0.04);
            }
        }
    }
}

#[test]
fn the_frame_goes_where_the_alignment_says() {
    let middle = |alignment: &str| {
        let s = with_window(json!({ "alignment": alignment }));
        let [low, high] = all_of(&parts(&s, 2, "Frame"));
        (low[1], high[1])
    };
    near(middle("exterior").1, 0.15);
    near(middle("interior").0, -0.15);
    near(middle("centre").0, -0.04);
    // The hole goes right through, wherever the window is.
    for alignment in ["exterior", "centre", "interior"] {
        let s = with_window(json!({ "alignment": alignment }));
        let hole = match shape(&s, 1).solid.unwrap() {
            opo_engine::Body::Difference { minus, .. } => bounds(&minus[0]).unwrap(),
            _ => panic!("a hole"),
        };
        assert!(hole[0][1] < -0.15 && hole[1][1] > 0.15, "{alignment}");
    }
}

#[test]
fn sills_can_be_left_out() {
    let mut s = with_window(json!({}));
    for (inside, outside, count) in [(true, false, 1), (false, true, 1), (false, false, 0)] {
        let sills = json!({ "interior_sill": inside, "exterior_sill": outside });
        s.apply(&[change_style(ONE, &sills)]).unwrap();
        assert_eq!(parts(&s, 2, "Sill").len(), count);
    }
}

#[test]
fn a_sill_that_the_frame_leaves_no_room_for_is_not_made() {
    // The frame is flush with one face, and the sill there does not stick out.
    let mut s = with_window(json!({ "alignment": "interior", "opens_to": "right" }));
    s.apply(&[change_style(ONE, &json!({ "sill_projection": 0.0 }))])
        .unwrap();
    assert_eq!(parts(&s, 2, "Sill").len(), 1);
}

#[test]
fn glazing_bars_are_where_the_glass_is() {
    let mut s = with_window(json!({}));
    assert_eq!(parts(&s, 2, "Glazing bars").len(), 0);
    s.apply(&[change_style(
        ONE,
        &json!({ "bar_rows": 2, "bar_columns": 1 }),
    )])
    .unwrap();
    assert!(!parts(&s, 2, "Glazing bars").is_empty());
}

#[test]
fn handles_come_when_the_style_has_one_and_sit_at_their_height() {
    let mut s = with_window(json!({}));
    assert!(parts(&s, 2, "Hardware").is_empty());
    s.apply(&[change_style(ONE, &json!({ "handle": true }))])
        .unwrap();
    let middle = all_of(&parts(&s, 2, "Hardware"));
    s.apply(&[change_style(
        ONE,
        &json!({ "handle": true, "handle_height": 0.3 }),
    )])
    .unwrap();
    let low = all_of(&parts(&s, 2, "Hardware"));
    assert!(low[0][2] < middle[0][2] - 0.1, "{low:?} {middle:?}");
    assert_eq!(
        door(&s, 2).version,
        VERSION,
        "an older one would not draw it"
    );
}

#[test]
fn sizes_that_opo_gets_wrong_are_refused() {
    let mut s = with_window(json!({}));
    for (settings, word) in [
        (json!({ "width": 0.3 }), "too narrow"),
        (json!({ "height": 0.3 }), "too low"),
        (json!({ "height": 0.05 }), "frame"),
        (json!({ "width": 60.0 }), "Width"),
        (json!({ "width": 0.0 }), "more than zero"),
    ] {
        let error = refused(&mut s, set(2, settings));
        assert!(error.contains(word), "{error}");
    }
    for (values, word) in [
        (
            json!({ "glass_thickness": 0.075, "frame_depth": 0.1 }),
            "thicker than the leaf",
        ),
        (
            json!({ "glass_thickness": 0.06, "frame_depth": 0.05, "leaves": ["fixed"] }),
            "thicker than the frame",
        ),
        (json!({ "leaves": [] }), "one to three leaves"),
        (
            json!({ "leaves": ["fixed", "fixed", "fixed", "fixed"] }),
            "one to three leaves",
        ),
        (
            json!({ "bar_columns": 8, "width": 0.5 }),
            "too close together",
        ),
        (json!({ "frame_width": 0.5 }), "Frame width"),
        (json!({ "leaf_width": 0.01 }), "Sash width"),
        (
            json!({ "bar_rows": 50 }),
            "Glazing bar rows must be between 0 and 8.",
        ),
        (json!({ "frame_material": "cheese" }), "cheese"),
    ] {
        let error = refused(&mut s, change_style(ONE, &values));
        assert!(error.contains(word), "{error}");
    }
    // Bars on the leaf: a style with them uses the casement that has them on the leaf, so a frame that is deep for the glass is
    // no longer refused, and the bars are drawn.
    s.apply(&[change_style(
        ONE,
        &json!({ "bar_rows": 1, "frame_depth": 0.2 }),
    )])
    .unwrap();
    assert!(!parts(&s, 2, "Glazing bars").is_empty());
}

#[test]
fn a_style_that_no_window_has_is_checked_too() {
    let mut s = session();
    let error = refused(&mut s, add_style(&json!({ "name": "Low", "height": 0.25 })));
    assert!(error.contains("too low"), "{error}");
}

#[test]
fn a_low_fixed_window_is_possible() {
    let mut s = with_window(json!({ "style": FIXED }));
    s.apply(&[set(2, json!({ "height": 0.3 }))]).unwrap();
    assert_eq!(parts(&s, 2, "Glazing").len(), 1);
}

#[test]
fn the_apertures_of_a_window_are_saved_only_when_they_are_not_the_starting_ones() {
    let mut s = with_window(json!({}));
    for name in ["aperture", "maximum_aperture"] {
        assert!(json!(door(&s, 2))["settings"].get(name).is_none());
    }
    assert!(window(&s, 2).not_shown.is_empty());
    s.apply(&[set(2, json!({ "aperture": 40 }))]).unwrap();
    assert_eq!(json!(door(&s, 2))["settings"]["aperture"], json!(40.0));
    assert_eq!(
        window(&s, 2).not_shown,
        ["aperture"],
        "the leaf is not drawn open yet"
    );
}

#[test]
fn control_points_are_those_of_a_door_and_both_ends_of_the_base() {
    let s = with_window(json!({}));
    let handles = window(&s, 2).handles;
    let [left, centre, right] = handles.base.expect("the ends of its base");
    near(left[0], 1.4);
    near(right[0], 2.6);
    near(centre[0], 2.0);
    near(left[2], 0.9);
    assert!(handles.opening_side.unwrap()[1] > 0.0);
    assert!(handles.sides.is_none());
}

#[test]
fn a_window_can_be_moved_by_an_end_of_its_base() {
    let go = |grip: &str, to: [f64; 3]| {
        edit(json!({ "do": "move_door", "id": id(2), "to": to, "grip": grip }))
    };
    // One that stands free stays at its height.
    let mut s = with_window(json!({}));
    for _ in 0..2 {
        s.apply(&[go("centre", [2.0, 3.0, 0.9])]).unwrap();
        assert!(door(&s, 2).host.is_none());
        near(window(&s, 2).frame.origin[2], 0.9);
    }
    for alignment in ["left", "centre", "right"] {
        let mut s = with_window(json!({ "horizontal_alignment": alignment }));
        let ends = |s: &Session| window(s, 2).handles.base.unwrap();
        s.apply(&[go("left", [0.5, 0.0, 0.0])]).unwrap();
        near(ends(&s)[0][0], 0.5);
        s.apply(&[go("right", [3.5, 0.1, 0.0])]).unwrap();
        near(ends(&s)[2][0], 3.5);
        near(ends(&s)[0][0], 2.3);
        // Into a wall that runs the other way, where the left is on the other side.
        s.apply(&[
            add_wall(3, [4.0, 5.0], [0.0, 5.0]),
            go("right", [3.0, 5.0, 0.0]),
        ])
        .unwrap();
        assert_eq!(door(&s, 2).host.unwrap().wall, id(3));
        let [a, _, b] = ends(&s);
        near(a[0].max(b[0]), 3.0);
        near(a[0].min(b[0]), 1.8);
    }
}

#[test]
fn a_mirrored_window_is_the_mirror_image() {
    let leaves = json!({ "leaves": ["side_start", "fixed"], "width": 1.6 });
    let mut s = with_window(json!({}));
    s.apply(&[change_style(ONE, &leaves)]).unwrap();
    let before = hinges_and_tips(&s);
    let by = Transform::Mirror {
        point: [2.0, 0.0],
        direction: [0.0, 1.0],
    };
    let ids = vec![id(1), id(2)];
    s.apply(&[Edit::Transform { ids, by }]).unwrap();
    let after = hinges_and_tips(&s);
    for (a, b) in [(before[0].0, after[0].0), (before[0].1, after[0].1)] {
        near(a[0] + b[0], 4.0);
        near(a[1], b[1]);
    }
}

#[test]
fn scaling_a_window_gives_it_a_size_of_its_own_and_keeps_its_frame() {
    let mut s = with_window(json!({}));
    let by = |factor: f64| {
        edit(json!({ "do": "transform", "ids": [id(2)],
            "by": { "kind": "scale", "centre": [2.0, 0.0, 0.9], "direction": [1.0, 0.0, 0.0], "factor": factor } }))
    };
    s.apply(&[by(1.5)]).unwrap();
    let d = door(&s, 2);
    near(d.settings.width.unwrap(), 1.8);
    assert_eq!(
        d.settings.height, None,
        "the height stays that of the style"
    );
}

#[test]
fn another_unit_makes_everything_larger() {
    let mut s = with_window(json!({}));
    s.apply(&[Edit::ChangeUnit {
        ids: vec![id(1), id(2)],
        factor: 1000.0,
    }])
    .unwrap();
    let [low, high] = all_of(&parts(&s, 2, "Frame"));
    assert!((high[0] - low[0] - 1180.0).abs() < 1e-3);
    assert_eq!(openings(&s, 1), 1);
    // Its own width does not bring the thickness of its frame back to that of the style.
    s.apply(&[set(2, json!({ "width": 1500.0 }))]).unwrap();
    let [low, high] = all_of(&parts(&s, 2, "Frame"));
    assert!((high[0] - low[0] - 1480.0).abs() < 1e-3);
    assert!((high[1] - low[1] - 80.0).abs() < 1e-3);
}

fn load(record: &Json) -> Result<Changes> {
    let mut s = session();
    let file = json!({ "do": "restore", "doors": [record] });
    s.load_all(&edit(file))
}

#[test]
fn a_window_brings_its_style_to_another_file() {
    let mut s = with_window(json!({}));
    let mine = json!({ "name": "Mine", "width": 1.0 });
    s.apply(&[add_style(&mine), set(2, json!({ "style": "Mine" }))])
        .unwrap();
    let record = json!(door(&s, 2));
    let styles = load(&record).unwrap().window_styles.unwrap().styles;
    assert_eq!(styles.len(), 4);
    assert_eq!((styles[3].name.as_str(), styles[3].width), ("Mine", 1.0));
}

#[test]
fn a_style_in_use_cannot_be_deleted_and_the_first_keeps_its_name() {
    let mut s = with_window(json!({ "style": TWO }));
    let delete = |name: &str| edit(json!({ "do": "delete_window_style", "name": name }));
    assert!(refused(&mut s, delete(TWO)).contains("a window uses it"));
    assert!(refused(&mut s, delete(ONE)).contains("new windows start with"));
    s.apply(&[delete(FIXED)]).unwrap();
    assert_eq!(s.model().window_styles.len(), 2);
}

#[test]
fn older_versions_leave_a_model_with_a_window_alone() {
    let mut s = with_window(json!({}));
    assert_eq!((wall(&s, 1).version, door(&s, 2).version), (5, 5));
    assert_eq!(
        VERSION, 7,
        "the last one is about attributes and new kinds of windows"
    );
    s.apply(&[Edit::Delete { ids: vec![id(2)] }]).unwrap();
    assert_eq!(wall(&s, 1).version, 1);
}

#[test]
fn a_window_above_or_below_a_cut_has_no_swing_there() {
    let s = with_window(json!({}));
    let has = |z| s.cut_lines(z).iter().any(|c| c.id == id(2));
    assert!(has(1.2));
    assert!(!has(0.5));
    assert!(!has(2.5));
}

#[test]
fn a_window_in_a_layered_wall_interrupts_its_layers() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        add_window(2, [2.0, 0.0, 0.0], json!({ "elevation": 0.9 })),
    ])
    .unwrap();
    let length = |z| {
        let cut = s.cut_lines(z).into_iter().find(|c| c.id == id(1)).unwrap();
        cut.lines
            .iter()
            .map(|l| (l[1][0] - l[0][0]).abs())
            .sum::<f64>()
    };
    near(length(0.5) - length(1.5), 3.0 * 1.2);
}

#[test]
fn damaged_windows_do_not_crash() {
    let good = json!(door(&with_window(json!({})), 2));
    for (path, value) in [
        ("/style/leaves", json!([])),
        ("/style/width", json!(-1.0)),
        ("/style/bar_rows", json!(4_000_000_000_u32)),
        ("/settings/width", json!(1e300)),
        ("/settings/elevation", json!(1e300)),
        ("/style", json!(null)),
    ] {
        let mut record = good.clone();
        *record.pointer_mut(path).unwrap() = value;
        // Either a reason or an object without a shape, but never a panic.
        if let Ok(changes) = load(&record) {
            assert!(
                path == "/style" || !changes.problems.is_empty(),
                "{path}: no problem was reported"
            );
        }
    }
}

#[test]
fn leaves_can_slide_or_hang_at_the_top_or_the_bottom() {
    for leaf in ["sliding_start", "sliding_end", "awning", "tilt"] {
        let mut s = with_window(json!({}));
        s.apply(&[change_style(
            ONE,
            &json!({ "leaves": [leaf], "handle": true }),
        )])
        .unwrap();
        assert!(!parts(&s, 2, "Frame").is_empty(), "{leaf}");
        assert!(!parts(&s, 2, "Hardware").is_empty(), "{leaf}");
        assert_eq!(openings(&s, 1), 1, "{leaf}");
        assert_eq!(door(&s, 2).version, VERSION, "{leaf}");
    }
}

#[test]
fn an_awning_and_a_hopper_are_hinged_at_opposite_edges() {
    let handle_height = |leaf: &str| {
        let mut s = with_window(json!({}));
        s.apply(&[change_style(
            ONE,
            &json!({ "leaves": [leaf], "handle": true }),
        )])
        .unwrap();
        all_of(&parts(&s, 2, "Hardware"))[0][2]
    };
    // The handle is on the edge that swings.
    assert!(handle_height("tilt") > handle_height("awning") + 0.5);
}

/// A house shape, upright in the plane y = 0.
fn house() -> Vec<[f64; 3]> {
    vec![
        [1.0, 0.0, 1.0],
        [2.4, 0.0, 1.0],
        [2.4, 0.0, 2.0],
        [1.7, 0.0, 2.5],
        [1.0, 0.0, 2.0],
        [1.0, 0.0, 1.0],
    ]
}

fn from_curve(n: u128, corners: &[[f64; 3]], settings: Json) -> Edit {
    let mut all = json!({ "style": ONE, "width": null, "height": null });
    all.as_object_mut()
        .unwrap()
        .extend(settings.as_object().unwrap().clone());
    edit(
        json!({ "do": "add_door_from_curve", "id": id(n), "kind": "window", "corners": corners, "settings": all }),
    )
}

#[test]
fn an_upright_curve_in_a_wall_gives_a_window_with_its_shape_and_its_hole() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        from_curve(2, &house(), json!({})),
    ])
    .unwrap();
    let d = door(&s, 2);
    assert!(d.host.is_some());
    assert!(d.shape.is_some());
    near(d.host.as_ref().unwrap().at, 1.7);
    near(d.settings.elevation, 1.0);
    assert_eq!(d.size(), (1.4, 1.5));
    assert_eq!(openings(&s, 1), 1);
    assert!(!parts(&s, 2, "Frame").is_empty());
    // The point of the roof is in the hole, and what is beside it is wall.
    let [_, top] = all_of(&parts(&s, 2, "Frame"));
    near(top[2], 2.5);
    assert_eq!(d.version, VERSION);
}

#[test]
fn a_level_curve_gives_a_free_window_that_cuts_nothing() {
    let level: Vec<[f64; 3]> = house().iter().map(|p| [p[0], p[2], 0.0]).collect();
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        from_curve(2, &level, json!({})),
    ])
    .unwrap();
    assert!(door(&s, 2).host.is_none());
    assert_eq!(openings(&s, 1), 0);
}

#[test]
fn a_curve_that_cannot_be_a_window_is_refused() {
    let mut s = session();
    let slanted = [[0.0, 0.0, 0.0], [1.0, 0.0, 0.0], [1.0, 1.0, 1.0]];
    let error = refused(&mut s, from_curve(2, &slanted, json!({})));
    assert!(error.contains("neither level nor upright"), "{error}");
    let line = [[0.0, 0.0, 0.0], [1.0, 0.0, 0.0], [2.0, 0.0, 0.0]];
    assert!(!refused(&mut s, from_curve(2, &line, json!({}))).is_empty());
}

#[test]
fn a_style_with_a_shape_gives_every_window_of_it_that_shape_at_its_own_size() {
    let mut s = with_window(json!({}));
    let tent = [[-0.5, 0.0], [0.5, 0.0], [0.5, 0.6], [0.0, 1.0], [-0.5, 0.6]];
    s.apply(&[change_style(ONE, &json!({ "shape": tent }))])
        .unwrap();
    let style = s.model().window_styles[0].clone();
    assert_eq!((style.width, style.height), (1.0, 1.0));
    let [low, high] = all_of(&parts(&s, 2, "Frame"));
    near(high[2] - low[2], 1.0);
    s.apply(&[set(2, json!({ "width": 2.0, "height": 2.0 }))])
        .unwrap();
    let [low, high] = all_of(&parts(&s, 2, "Frame"));
    near(high[0] - low[0], 2.0);
    near(high[2] - low[2], 2.0);
}

#[test]
fn a_window_can_be_cut_only_part_of_the_way_into_its_wall() {
    let hole = |settings: Json| {
        let s = with_window(settings);
        match shape(&s, 1).solid.unwrap() {
            opo_engine::Body::Difference { minus, .. } => bounds(&minus[0]).unwrap(),
            _ => panic!("a hole"),
        }
    };
    let through = hole(json!({ "alignment": "exterior" }));
    let part = hole(json!({ "alignment": "exterior", "cut_depth": 0.1 }));
    assert!(through[0][1] < -0.15, "{through:?}");
    assert!(part[0][1] > 0.0 && part[0][1] < 0.1, "{part:?}");
    assert!(part[1][1] > 0.15, "{part:?}");
    assert!(
        refused(
            &mut with_window(json!({})),
            set(2, json!({ "cut_depth": -1.0 }))
        )
        .contains("cut depth")
    );
}

#[test]
fn a_cut_depth_of_none_leaves_the_wall_whole_behind_the_window() {
    let volume_of_hole = |settings: Json| {
        let s = with_window(settings);
        match shape(&s, 1).solid.unwrap() {
            opo_engine::Body::Difference { minus, .. } => minus.len(),
            _ => 0,
        }
    };
    assert_eq!(volume_of_hole(json!({})), 1, "through");
    assert_eq!(volume_of_hole(json!({ "cut_depth": 0.0 })), 0, "none");
    assert!(
        !parts(&with_window(json!({ "cut_depth": 0.0 })), 2, "Frame").is_empty(),
        "the window is still there"
    );
}

#[test]
fn a_knob_an_embedded_grip_and_a_plate_are_handles_too() {
    let mut s = with_window(json!({}));
    let look = |s: &mut Session, extra: Json| {
        let mut style = json!({ "handle": true });
        style
            .as_object_mut()
            .unwrap()
            .extend(extra.as_object().unwrap().clone());
        s.apply(&[change_style(ONE, &style)]).unwrap();
        parts(s, 2, "Hardware")
    };
    let lever = look(&mut s, json!({}));
    let knob = look(&mut s, json!({ "handle_kind": "knob" }));
    let grip = look(&mut s, json!({ "handle_kind": "embedded" }));
    let plated = look(&mut s, json!({ "handle_plate": "square" }));
    let level = look(
        &mut s,
        json!({ "handle_plate": "rectangle", "handle_plate_direction": "level" }),
    );
    let upright = look(&mut s, json!({ "handle_plate": "rectangle" }));
    let (lever, knob, grip) = (all_of(&lever), all_of(&knob), all_of(&grip));
    let width = |b: [[f64; 3]; 2], axis: usize| b[1][axis] - b[0][axis];
    assert!((width(knob, 0) - 0.04).abs() < 1e-6, "{knob:?}");
    assert!(width(grip, 1) < 0.02 && width(grip, 2) > 0.1, "{grip:?}");
    assert!(width(lever, 1) > 0.0);
    assert_eq!(
        plated.len(),
        2 * lever_count(&mut s),
        "a plate for each handle"
    );
    let (level, upright) = (all_of(&level), all_of(&upright));
    assert!(width(level, 0) > width(level, 2) && width(upright, 2) > width(upright, 0));
    assert_eq!(door(&s, 2).version, VERSION);
}

fn lever_count(s: &mut Session) -> usize {
    s.apply(&[change_style(ONE, &json!({ "handle": true }))])
        .unwrap();
    parts(s, 2, "Hardware").len()
}

#[test]
fn a_window_placed_after_its_style_gets_bars_on_the_leaf() {
    let mut s = with_window(json!({}));
    s.apply(&[change_style(
        ONE,
        &json!({ "bar_rows": 1, "bar_columns": 1, "bar_width": 0.02, "glass_thickness": 0.024 }),
    )])
    .unwrap();
    s.apply(&[add_window(3, [3.0, 0.0, 0.0], json!({ "elevation": 0.9 }))])
        .unwrap();
    assert!(
        !parts(&s, 3, "Glazing bars").is_empty(),
        "a window placed after the style has its bars"
    );
}
