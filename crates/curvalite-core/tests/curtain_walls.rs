//! Curtain walls: their grid, frame and panels, what the user can change, and what is refused.

mod common;

use common::curtain::{
    Piece, add_style, change, curtain, edit, extent, made, near, near_all, own, pieces, places,
    record, refused, shape, shared, style,
};
use common::{id, session};
use curvalite_core::{DoorSettings, Session};
use serde_json::{Value as Json, json};

const THREE: [f64; 2] = [3.0, 0.0];
const SIX: [f64; 2] = [6.0, 0.0];

fn of(all: &[Piece], material: &str) -> Vec<Piece> {
    let same = all.iter().filter(|p| p.material == material);
    same.cloned().collect()
}

/// The middles of the mullions, and the bottoms of the transoms.
fn grid(all: &[Piece]) -> [Vec<f64>; 2] {
    let frame = of(all, "aluminium");
    let middle = |p: &Piece| (p.low[0] + p.high[0]) / 2.0;
    let upright = frame.iter().filter(|p| p.is_upright());
    let level = frame.iter().filter(|p| !p.is_upright());
    [places(upright.map(middle)), places(level.map(|p| p.low[2]))]
}

#[test]
fn it_fills_its_length_and_height_with_equal_cells() {
    let s = made(&[curtain(1, [0.0, 0.0], SIX, &json!({}))]);
    let made = shape(&s, 1);
    let all = pieces(&made);
    // Five mullions and eight transoms with their caps, and four panes.
    assert_eq!((all.len(), of(&all, "glass").len()), (30, 4));
    let [low, high] = extent(&all);
    assert!(near_all(&low, &[0.0, -0.101, 0.0]), "{low:?}");
    assert!(near_all(&high, &[6.0, 0.101, 3.0]), "{high:?}");
    let [columns, rows] = grid(&all);
    assert!(near_all(&columns, &[0.025, 1.5125, 3.0, 4.4875, 5.975]));
    assert!(near_all(&rows, &[0.0, 2.95]));
    assert!(near(made.length, 6.0) && near(made.area, 18.0) && near(made.thickness, 0.202));
    assert!(shared(&all) < 1e-3);
    let box_of = |p: &Piece| (0..3).map(|i| p.size(i)).product::<f64>();
    assert!(near(made.volume, all.iter().map(box_of).sum()));
}

#[test]
fn the_cells_are_as_near_to_their_width_as_they_can_be() {
    for (length, width, columns) in [
        (0.2, 1.5, 1),
        (1.0, 1.5, 1),
        (2.3, 1.5, 2),
        (3.5, 1.5, 2),
        (3.7, 1.5, 3),
        (3.9, 1.5, 3),
        (6.0, 1.5, 4),
        (6.0, 0.6, 10),
        (30.0, 1.5, 20),
    ] {
        let all = pieces(&own(length, 3.0, &json!({ "cell_width": width })).unwrap());
        let panes = of(&all, "glass");
        assert_eq!(panes.len(), columns, "{length} {width}");
        let clear = (length - 0.05) / columns as f64 - 0.05;
        assert!(panes.iter().all(|p| near(p.size(0), clear)), "{length}");
        let [low, high] = extent(&all);
        assert!(near(low[0], 0.0) && near(high[0], length), "{length}");
    }
}

#[test]
fn what_is_left_over_is_a_lower_storey_at_the_top() {
    let heights = |height: f64, values: &Json| {
        let all = pieces(&own(1.5, height, values).unwrap());
        assert!(shared(&all) < 1e-3, "{height}");
        assert!(near(extent(&all)[1][2], height), "{height}");
        let mut panes = of(&all, "glass");
        panes.sort_by(|a, b| a.low[2].total_cmp(&b.low[2]));
        panes.iter().map(|p| p.size(2)).collect::<Vec<f64>>()
    };
    let plain = json!({});
    assert!(near_all(&heights(2.0, &plain), &[1.9]));
    assert!(near_all(&heights(3.05, &plain), &[2.95]));
    assert!(near_all(&heights(6.0, &plain), &[2.95, 2.9]));
    assert!(near_all(&heights(7.0, &plain), &[2.95, 2.95, 0.9]));
    let lower = json!({ "storey_height": 2.5 });
    assert!(near_all(&heights(7.0, &lower), &[2.45, 2.45, 1.9]));
    let spandrels = json!({ "spandrel_height": 0.9 });
    assert!(near_all(&heights(3.0, &spandrels), &[0.85, 2.0]));
    let two = heights(4.5, &spandrels);
    assert!(near_all(&two, &[0.85, 2.05, 0.85, 0.5]), "{two:?}");
    // Each spandrel has a panel behind its glass, and what is seen through has none.
    let all = pieces(&own(1.5, 4.5, &spandrels).unwrap());
    let behind = of(&all, "mineral_wool");
    assert_eq!(behind.len(), 2);
    assert!(behind.iter().all(|p| near(p.size(2), 0.85)));
}

#[test]
fn heights_without_room_for_a_panel_are_refused() {
    let high = |height: f64, values: &Json| own(1.5, height, values).err().unwrap_or_default();
    let spandrels = json!({ "spandrel_height": 0.9 });
    for height in [3.06, 3.5, 3.9, 4.0, 4.01] {
        let why = high(height, &spandrels);
        let says = "3050 mm high, or at least 4010.1 mm";
        assert!(why.contains(says), "{height}: {why}");
    }
    assert_eq!(high(4.011, &spandrels), "");
    assert_eq!(high(3.05, &spandrels), "");
    assert!(high(3.1, &json!({})).contains("3050 mm high, or at least 3110.1 mm"));
    assert_eq!(high(3.111, &json!({})), "");
    // Less than a thousandth of a storey goes to the one below it.
    assert_eq!(high(3.052, &json!({})), "");
    assert!(high(1.0, &spandrels).contains("at least 1010.1 mm"));
    assert!(high(0.1, &json!({})).contains("at least 110.1 mm"));
    let low = json!({ "spandrel_height": 0.05 });
    assert!(high(3.0, &low).contains("at least 60.1 mm high, or 0"));
}

#[test]
fn every_value_of_a_style_changes_the_shape() {
    let of_style = |values: &Json| own(3.0, 6.0, values).unwrap();
    let first = of_style(&json!({}));
    for (key, value) in [
        ("cell_width", json!(1.0)),
        ("storey_height", json!(2.5)),
        ("spandrel_height", json!(0.9)),
        ("mullion_width", json!(0.08)),
        ("mullion_depth", json!(0.2)),
        ("transom_width", json!(0.08)),
        ("transom_depth", json!(0.1)),
        ("mullion_caps", json!(false)),
        ("transom_caps", json!(false)),
        ("cap_depth", json!(0.05)),
        ("glass_thickness", json!(0.02)),
        ("glass_gap", json!(0.01)),
        ("through", json!("transoms")),
    ] {
        let other = of_style(&json!({ key: value }));
        assert_ne!(other.parts, first.parts, "{key}");
        let all = pieces(&other);
        assert!(shared(&all) < 1e-3, "{key}");
        let [low, high] = extent(&all);
        assert!(near(low[0], 0.0) && near(high[0], 3.0), "{key}");
        assert!(near(low[2], 0.0) && near(high[2], 6.0), "{key}");
    }
    assert!(near(first.thickness, 0.202));
    // With thin frames, the panel behind a spandrel is the deepest.
    let thin = json!({ "mullion_depth": 0.05, "transom_depth": 0.05, "spandrel_height": 0.9 });
    assert!(near(of_style(&thin).thickness, 0.036 + 0.016 + 0.12));
    let bare = json!({ "mullion_caps": false, "transom_caps": false });
    assert!(near(of_style(&bare).thickness, 0.032 + 0.15));
}

#[test]
fn caps_and_through_members_are_of_the_kind_that_was_chosen() {
    let of_style = |values: &Json| pieces(&own(3.0, 3.0, values).unwrap());
    // How many caps are upright, and how many are level.
    let caps = |values: &Json| {
        let all = of_style(values);
        let is_cap = |p: &&Piece| p.material == "aluminium" && near(p.size(1), 0.02);
        let caps: Vec<&Piece> = all.iter().filter(is_cap).collect();
        let upright = caps.iter().filter(|p| p.is_upright()).count();
        (upright, caps.len() - upright)
    };
    assert_eq!(caps(&json!({})), (3, 4));
    assert_eq!(caps(&json!({ "mullion_caps": false })), (0, 4));
    assert_eq!(caps(&json!({ "transom_caps": false })), (3, 0));
    let highest = |values: &Json| {
        let all = of_style(values);
        let upright = all.iter().filter(|p| p.is_upright());
        upright.map(|p| p.size(2)).fold(0.0, f64::max)
    };
    assert!(near(highest(&json!({})), 3.0));
    assert!(near(highest(&json!({ "through": "transoms" })), 2.9));
}

#[test]
fn sizes_that_do_not_fit_are_refused() {
    let mut s = session();
    for (key, value, why) in [
        (
            "cell_width",
            json!(0.5),
            "The width of the cells must be between 600 and 4000 mm",
        ),
        ("cell_width", json!(4.1), "between 600 and 4000"),
        ("storey_height", json!(2.3), "between 2400 and 6000"),
        ("spandrel_height", json!(2.1), "between 0 and 2000"),
        ("spandrel_height", json!(-0.1), "cannot be less than zero"),
        ("mullion_width", json!(0.21), "between 20 and 200"),
        ("mullion_depth", json!(0.02), "between 30 and 600"),
        ("transom_width", json!(0.01), "between 20 and 200"),
        ("transom_depth", json!(0.7), "between 30 and 600"),
        ("cap_depth", json!(0.2), "between 5 and 100"),
        ("glass_thickness", json!(0.1), "between 6 and 80"),
        ("glass_gap", json!(0.06), "between 0 and 50"),
        ("height", json!(0.0), "must be more than zero"),
        ("through", json!("both"), "cannot let “both” run through"),
    ] {
        let message = refused(&mut s, &add_style("Own", &json!({ key: value })));
        assert!(message.contains(why), "{key}: {message}");
    }
    let mut line = |to: [f64; 2]| refused(&mut s, &curtain(1, [0.0, 0.0], to, &json!({})));
    assert!(line([0.0, 0.0]).contains("too short"));
    assert!(line([0.11, 0.0]).contains("at least 110.1 mm"));
    assert!(line([1e9, 0.0]).contains("too far"));
    assert!(line([9000.0, 0.0]).contains("6000 panels"));
    made(&[curtain(1, [0.0, 0.0], [0.1102, 0.0], &json!({}))]);
    let unknown = curtain(1, [0.0, 0.0], THREE, &json!({ "style": "None" }));
    assert!(refused(&mut s, &unknown).contains("None"));
}

#[test]
fn its_front_is_to_the_right_and_alignment_moves_it_sideways() {
    // Where its front, the middle of its glass and its back are.
    let at = |alignment: &str, offset: f64| {
        let settings = json!({ "alignment": alignment, "alignment_offset": offset });
        let made = shape(&made(&[curtain(1, [0.0, 0.0], THREE, &settings)]), 1);
        let all = pieces(&made);
        let pane = &of(&all, "glass")[0];
        let [low, high] = extent(&all);
        let handles = made.handles;
        assert!(near_all(
            &handles.top,
            &[1.5, (low[1] + high[1]) / 2.0, 3.0]
        ));
        assert_eq!((handles.start, handles.end), ([0.0; 3], [3.0, 0.0, 0.0]));
        [low[1], (pane.low[1] + pane.high[1]) / 2.0, high[1]]
    };
    assert!(near_all(&at("centre", 0.0), &[-0.101, -0.065, 0.101]));
    assert!(near_all(&at("left", 0.0), &[-0.202, -0.166, 0.0]));
    assert!(near_all(&at("right", 0.0), &[0.0, 0.036, 0.202]));
    assert!(near_all(&at("right", 0.1), &[0.1, 0.136, 0.302]));
    assert!(near_all(&at("left", -0.1), &[-0.302, -0.266, -0.1]));
}

#[test]
fn its_points_and_arrows_change_it() {
    let settings = json!({ "elevation": 1.0 });
    let mut s = made(&[curtain(1, [0.0, 0.0], SIX, &settings)]);
    let end = |what: &str, end: &str, to: [f64; 2]| {
        edit(json!({ "do": what, "id": id(1), "end": end, "to": to }))
    };
    let line = |s: &Session| [record(s, 1).start, record(s, 1).end].concat();
    let (point, arrow) = ("move_curtain_wall_end", "stretch_curtain_wall");
    s.apply(&[end(point, "end", [4.0, 4.0])]).unwrap();
    assert!(near_all(&line(&s), &[0.0, 0.0, 4.0, 4.0]));
    s.apply(&[end(point, "start", [4.0, 1.0])]).unwrap();
    assert!(near_all(&line(&s), &[4.0, 1.0, 4.0, 4.0]));
    // An arrow only makes it longer or shorter.
    s.apply(&[end(arrow, "end", [9.0, 6.0])]).unwrap();
    s.apply(&[end(arrow, "start", [9.0, 2.0])]).unwrap();
    assert!(near_all(&line(&s), &[4.0, 2.0, 4.0, 6.0]));
    for past in [
        end(arrow, "end", [4.0, 2.1]),
        end(arrow, "start", [4.0, 7.0]),
    ] {
        assert!(refused(&mut s, &past).contains("past its other end"));
    }
    let height = |what: &str, z: f64| edit(json!({ "do": what, "id": id(1), "z": z }));
    s.apply(&[height("move_curtain_wall_top", 3.5)]).unwrap();
    assert_eq!(record(&s, 1).settings.height, Some(2.5));
    s.apply(&[height("move_curtain_wall_bottom", 0.5)]).unwrap();
    let [low, high] = extent(&pieces(&shape(&s, 1)));
    assert!(near(low[2], 0.5) && near(high[2], 3.0));
    let under = height("move_curtain_wall_top", 0.4);
    assert!(refused(&mut s, &under).contains("more than zero"));
    let gone = edit(json!({ "do": "move_curtain_wall_top", "id": id(9), "z": 1.0 }));
    assert!(refused(&mut s, &gone).contains("not in the model"));
}

#[test]
fn styles_change_every_curtain_wall_that_has_them() {
    let own = |more: Json| {
        let mut settings = json!({ "style": "Own" });
        settings["height"] = more;
        settings
    };
    let mut s = made(&[
        add_style("Own", &json!({})),
        curtain(1, [0.0, 0.0], THREE, &own(json!(null))),
        curtain(2, [0.0, 5.0], [3.0, 5.0], &own(json!(2.0))),
        curtain(3, [0.0, 9.0], [3.0, 9.0], &json!({})),
    ]);
    let give = |name: &str, style: Json| {
        edit(json!({ "do": "change_curtain_wall_style", "name": name, "style": style }))
    };
    let other = style("Other", &json!({ "height": 2.5, "cell_width": 1.0 }));
    let changes = s.apply(&[give("Own", other)]).unwrap();
    assert_eq!(changes.curtain_walls.len(), 2);
    assert_eq!(changes.curtain_wall_styles.unwrap().styles.len(), 3);
    assert!(near(record(&s, 1).height(), 2.5) && near(record(&s, 2).height(), 2.0));
    assert_eq!(of(&pieces(&shape(&s, 1)), "glass").len(), 3);
    let delete = |name: &str| edit(json!({ "do": "delete_curtain_wall_style", "name": name }));
    assert!(refused(&mut s, &delete("Other")).contains("Other"));
    s.apply(&[
        change(1, &json!({ "style": "Glass" })),
        change(2, &json!({ "style": "Glass", "height": null })),
        delete("Other"),
    ])
    .unwrap();
    assert!(near(record(&s, 2).height(), 3.0));
    assert_eq!(s.model().curtain_wall_styles.len(), 2);
    let low = give("Glass", style("Glass", &json!({ "height": 0.05 })));
    assert!(refused(&mut s, &low).contains("too low"));
}

#[test]
fn moving_turning_mirroring_and_copying_keep_the_parts() {
    let settings = json!({ "alignment": "left", "alignment_offset": 0.3 });
    let mut s = made(&[curtain(1, [0.0, 0.0], THREE, &settings)]);
    let first = pieces(&shape(&s, 1));
    let by = |how: Json| edit(json!({ "do": "transform", "ids": [id(1)], "by": how }));
    let turn = |angle: f64| json!({ "kind": "rotate", "centre": [0.0, 0.0], "angle": angle });
    let changes = s.apply(&[by(turn(90.0))]).unwrap();
    assert!(!changes.curtain_walls[0].shape_changed);
    let step = |way: [f64; 3]| json!({ "kind": "move", "by": way });
    s.apply(&[by(turn(-90.0)), by(step([1.0, 2.0, 0.5]))])
        .unwrap();
    for (a, b) in first.iter().zip(&pieces(&shape(&s, 1))) {
        let to = [a.low[0] + 1.0, a.low[1] + 2.0, a.low[2] + 0.5];
        assert!(near_all(&b.low, &to));
    }
    s.apply(&[by(step([-1.0, -2.0, -0.5]))]).unwrap();
    // The glass of a mirror image is on the other side.
    let mirror = json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [1.0, 0.0] });
    let copy = json!({ "do": "copy", "ids": [[id(1), id(2)]], "by": mirror });
    s.apply(&[edit(copy)]).unwrap();
    let mirrored = pieces(&shape(&s, 2));
    assert_eq!(mirrored.len(), first.len());
    for a in &first {
        let is_it = |b: &Piece| {
            b.material == a.material
                && near_all(&b.low, &[a.low[0], -a.high[1], a.low[2]])
                && near_all(&b.high, &[a.high[0], -a.low[1], a.high[2]])
        };
        assert!(mirrored.iter().any(is_it), "{a:?}");
    }
    let twice = |way: [f64; 3]| {
        let centre = [0.0, 0.0, 0.0];
        by(json!({ "kind": "scale", "centre": centre, "direction": way, "factor": 2.0 }))
    };
    s.apply(&[twice([1.0, 0.0, 0.0]), twice([0.0, 0.0, 1.0])])
        .unwrap();
    let all = pieces(&shape(&s, 1));
    let high = extent(&all)[1];
    assert!(near(high[0], 6.0) && near(high[2], 6.0));
    assert_eq!(of(&all, "glass").len(), 8);
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(1)] }))])
        .unwrap();
    assert_eq!(s.model().curtain_walls.len(), 1);
}

#[test]
fn another_unit_changes_the_size_and_going_back_restores_it() {
    let settings = json!({ "height": 4.0, "alignment": "left", "alignment_offset": 0.2 });
    let mut s = made(&[
        curtain(1, [1.0, 0.0], [4.0, 0.0], &settings),
        curtain(2, [4.0, 0.0], [4.0, 3.0], &settings),
    ]);
    let old = shape(&s, 1);
    let unit =
        |factor: f64| edit(json!({ "do": "change_unit", "ids": [id(1), id(2)], "factor": factor }));
    let changes = s.apply(&[unit(1000.0)]).unwrap();
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    let new = shape(&s, 1);
    assert_eq!((new.scale, new.parts.len()), (1000.0, old.parts.len()));
    assert!((new.volume / old.volume / 1e9 - 1.0).abs() < 1e-9);
    assert!(near(new.length, 3000.0) && near(new.area, 12e6));
    assert!(near(new.thickness, old.thickness * 1e3));
    for (a, b) in pieces(&new).iter().zip(&pieces(&old)) {
        assert!((0..3).all(|i| (a.high[i] - b.high[i] * 1e3).abs() < 1e-3));
    }
    s.apply(&[unit(0.001)]).unwrap();
    assert!(near(shape(&s, 1).volume, old.volume));
    assert!(near(record(&s, 1).scale, 1.0));
}

#[test]
fn a_saved_model_and_an_undo_bring_it_back() {
    let right = json!({ "style": "Own", "alignment": "right" });
    let front = json!({ "name": "Front", "height": 2.0 });
    let mut s = made(&[
        add_style("Own", &json!({ "through": "transoms", "glass_gap": 0.01 })),
        curtain(1, [0.0, 0.0], THREE, &right),
        curtain(2, [0.0, 5.0], [3.0, 5.0], &front),
    ]);
    let walls = json!(s.model().curtain_walls.values().collect::<Vec<_>>());
    let styles = json!({ "version": 1, "styles": s.model().curtain_wall_styles });
    let file = json!({ "do": "restore", "curtain_walls": walls, "curtain_wall_styles": styles });
    let mut other = session();
    assert!(other.load_all(&edit(file)).unwrap().problems.is_empty());
    assert_eq!(other.model(), s.model());
    // Without the list, the styles come from the objects.
    let mut third = session();
    let file = edit(json!({ "do": "restore", "curtain_walls": walls }));
    third.load_all(&file).unwrap();
    assert_eq!(
        third.model().curtain_wall_styles,
        s.model().curtain_wall_styles
    );
    let mut newer = walls[0].clone();
    newer["version"] = json!(curvalite_core::versions::reads::CURTAIN_WALL + 1);
    let file = edit(json!({ "do": "restore", "curtain_walls": [newer] }));
    assert!(other.load_all(&file).unwrap_err().0.contains("newer"));
    // A choice of a later version keeps its name, and cannot be drawn.
    let mut later = walls[0].clone();
    later["style"]["through"] = json!("both");
    let read: curvalite_core::CurtainWall = serde_json::from_value(later.clone()).unwrap();
    assert_eq!(json!(read), later);
    assert!(read.check().unwrap_err().0.contains("both"));
    // An undo restores the record and removes what was new.
    let before = s.model().clone();
    s.apply(&[
        change(1, &json!({ "height": 2.5 })),
        curtain(3, [0.0, 8.0], [3.0, 8.0], &json!({})),
    ])
    .unwrap();
    let undo = json!({ "do": "restore", "curtain_walls": [walls[0]], "removed": [id(3)] });
    s.apply(&[edit(undo)]).unwrap();
    assert_eq!(*s.model(), before);
}

#[test]
fn a_large_one_is_a_box_while_it_is_dragged() {
    let mut s = session();
    let seen = |s: &Session, to: [f64; 2], height: f64| {
        let e = curtain(1, [0.0, 0.0], to, &json!({ "height": height }));
        s.preview(&[e]).map(|p| p.objects[0].clone())
    };
    let small = seen(&s, SIX, 3.0).unwrap();
    assert!(small.lines.len() > 150, "{}", small.lines.len());
    assert_eq!(small.length, Some(6.0));
    let large = seen(&s, [30.0, 0.0], 12.0).unwrap();
    assert_eq!(large.lines.len(), 6);
    let points: Vec<[f64; 3]> = large.lines.into_iter().flatten().collect();
    let along = |i: usize| places(points.iter().map(|p| p[i]));
    assert!(near_all(&along(0), &[0.0, 30.0]) && near_all(&along(2), &[0.0, 12.0]));
    assert!(near_all(&along(1), &[-0.036, 0.166]));
    // What cannot be made is refused while it is dragged too.
    let refused = seen(&s, [30.0, 0.0], 12.08).unwrap_err();
    assert!(refused.0.contains("top storey"));
    // Moving a large one is no reason to leave its parts out.
    s.apply(&[curtain(
        1,
        [0.0, 0.0],
        [30.0, 0.0],
        &json!({ "height": 12.0 }),
    )])
    .unwrap();
    assert_eq!(of(&pieces(&shape(&s, 1)), "glass").len(), 80);
    let by = json!({ "kind": "move", "by": [1.0, 0.0, 0.0] });
    let moved = s.preview(&[edit(json!({ "do": "transform", "ids": [id(1)], "by": by }))]);
    assert!(moved.unwrap().objects[0].lines.len() > 1000);
}

#[test]
fn an_ordinary_wall_and_a_curtain_wall_do_not_see_each_other() {
    let walls = [
        common::add_wall(11, [0.0, 0.0], SIX),
        common::add_wall(12, SIX, [6.0, 4.0]),
    ];
    let alone = made(&walls);
    let mut s = made(&walls);
    let through = curtain(2, [5.0, 2.0], [8.0, 2.0], &json!({}));
    let changes = s
        .apply(&[
            // On one, through the other, and ending in the corner of both.
            curtain(1, [0.0, 0.0], SIX, &json!({})),
            through.clone(),
            curtain(3, SIX, [9.0, -2.0], &json!({ "alignment": "left" })),
        ])
        .unwrap();
    assert!(changes.walls.is_empty());
    let solids = |s: &Session| {
        let walls = s.shapes(&[id(11), id(12)]).unwrap().walls;
        walls.into_iter().map(|w| w.solid).collect::<Vec<_>>()
    };
    assert_eq!(solids(&s), solids(&alone));
    assert_eq!(s.joints(), alone.joints());
    assert_eq!(shape(&s, 2).parts, shape(&made(&[through]), 2).parts);
}

#[test]
fn doors_openings_and_windows_go_into_a_curtain_wall() {
    let mut s = made(&[curtain(1, [0.0, 0.0], SIX, &json!({}))]);
    let found = s.find_wall(
        [3.0, 0.0, 0.0],
        &DoorSettings::default(),
        Some(1.0),
        None,
        &[],
    );
    assert!(found.is_none());
    for kind in ["door", "opening", "window"] {
        let mut settings = json!(DoorSettings::default());
        if kind == "window" {
            settings["style"] = json!(s.model().window_styles[0].name);
        }
        let door = json!({
            "do": "add_door", "id": id(5), "kind": kind, "at": [3.0, 0.0, 0.0],
            "settings": settings,
        });
        s.apply(&[edit(door)]).unwrap();
        let placed = &s.model().doors[&id(5)];
        assert!(placed.host.is_none(), "{kind} is in no ordinary wall");
        assert!(
            placed
                .curtain
                .as_ref()
                .is_some_and(|h| h.curtain_wall == id(1)),
            "{kind} joins the curtain wall"
        );
        s.apply(&[edit(json!({ "do": "delete", "ids": [id(5)] }))])
            .unwrap();
    }
}

#[test]
fn it_goes_along_with_its_level() {
    use curvalite_core::{LevelEdit, LevelList};
    let first = LevelList::starting();
    let building = first.buildings[0].id;
    let with = |list: &LevelList, e: Json| {
        let e: LevelEdit = serde_json::from_value(e).unwrap();
        list.apply(&e).unwrap()
    };
    let add = json!({ "do": "add_level", "id": id(50), "building": building });
    let two = with(&first, add);
    let two = with(
        &two,
        json!({ "do": "change_level", "id": id(2), "linked": true }),
    );
    let levels = |z: f64| {
        let change = json!({ "do": "change_level", "id": id(50), "elevation": z, "linked": true });
        with(&two, change)
    };
    let upstairs = json!({ "elevation": 3.0 });
    let loose = json!({ "elevation": 3.0, "link_to_level": false });
    let mut s = made(&[
        curtain(1, [0.0, 0.0], THREE, &json!({})),
        curtain(2, [0.0, 5.0], [3.0, 5.0], &upstairs),
        curtain(3, [0.0, 9.0], [3.0, 9.0], &loose),
    ]);
    let follow = json!({ "do": "follow_levels", "before": levels(3.0), "after": levels(4.0) });
    s.apply(&[edit(follow)]).unwrap();
    assert!(near(record(&s, 1).height(), 4.0));
    assert!(near(record(&s, 2).settings.elevation, 4.0));
    assert!(near(record(&s, 2).height(), 3.0));
    assert!(near(record(&s, 3).settings.elevation, 3.0));
}

fn panes(length: f64, height: f64, split: Json) -> Result<usize, String> {
    let made = own(length, height, &json!({ "split": split }))?;
    Ok(of(&pieces(&made), "glass").len())
}

#[test]
fn a_split_wall_has_a_grid_in_each_part() {
    let parts = |a: Json, b: Json| json!([a, b]);
    let part = |size: Json, width: f64| json!({ "size": size, "cell_width": width });
    // One above the other: half of 6 m with cells of about 1.5 m, and what is left with 3 m ones.
    let stacked = json!({ "stacked": true, "parts": parts(
        part(json!({ "percent": 50.0 }), 1.5), part(json!({ "length": 1.0 }), 3.0)) });
    assert_eq!(panes(6.0, 6.0, stacked).unwrap(), 4 + 2);
    // Side by side: the first 3 m with cells of about 1.5 m, and the rest with one cell.
    let beside = json!({ "stacked": false, "parts": parts(
        part(json!({ "length": 3.0 }), 1.5), part(json!({ "percent": 10.0 }), 3.0)) });
    assert_eq!(panes(6.0, 3.0, beside).unwrap(), 2 + 1);
}

#[test]
fn parts_that_do_not_fit_or_are_not_two_are_refused() {
    let part = |size: Json| json!({ "size": size, "cell_width": 1.5 });
    let one = json!({ "stacked": true, "parts": [part(json!({ "percent": 50.0 }))] });
    assert!(panes(6.0, 6.0, one).is_err());
    let big = json!({ "stacked": true, "parts": [part(json!({ "length": 9.0 })), part(json!({ "percent": 10.0 }))] });
    assert!(panes(6.0, 6.0, big).unwrap_err().contains("do not fit"));
    let zero = json!({ "stacked": true, "parts": [part(json!({ "percent": 0.0 })), part(json!({ "percent": 10.0 }))] });
    assert!(panes(6.0, 6.0, zero).is_err());
}

#[test]
fn a_part_one_above_the_other_is_at_least_a_storey_high() {
    let part = |size: Json| json!({ "size": size, "cell_width": 1.5 });
    let low = json!({ "stacked": true, "parts": [part(json!({ "length": 1.0 })), part(json!({ "percent": 10.0 }))] });
    assert!(
        panes(6.0, 6.0, low)
            .unwrap_err()
            .contains("at least 2400 mm")
    );
}

#[test]
fn a_wall_made_longer_or_higher_keeps_the_size_of_its_cells_and_gets_more_of_them() {
    // Type 1, a fixed number of cells, waits on OPO (library issue 140): the number is not kept.
    let cells = |length: f64, height: f64| {
        let made = own(length, height, &json!({})).unwrap();
        let all = pieces(&made);
        let [columns, rows] = grid(&all);
        (columns.len() - 1, rows.len() - 1)
    };
    assert_eq!(cells(6.0, 3.0), (4, 1));
    assert_eq!(cells(12.0, 3.0), (8, 1));
    assert_eq!(cells(6.0, 6.0).0, 4);
    assert!(cells(6.0, 6.0).1 > 1);
}

#[test]
fn a_split_style_needs_the_version_that_an_older_curva_lite_refuses_and_nothing_else_changes() {
    use curvalite_core::styles::StyleList;
    let version = |s: &Session| {
        serde_json::to_value(&s.model().curtain_walls[&id(1)]).unwrap()["version"]
            .as_u64()
            .unwrap()
    };
    let mut s = made(&[curtain(1, [0.0, 0.0], SIX, &json!({}))]);
    assert_eq!(StyleList::new(&s.model().curtain_wall_styles).version, 1);
    let before = version(&s);
    assert_eq!(before, 1);
    let part = |size: Json| json!({ "size": size, "cell_width": 1.5 });
    let split = json!({ "stacked": false, "parts": [part(json!({ "length": 3.0 })), part(json!({ "percent": 10.0 }))] });
    s.apply(&[
        add_style("Own", &json!({ "split": split })),
        edit(
            json!({ "do": "change_curtain_walls", "ids": [id(1)], "settings": { "style": "Own" } }),
        ),
    ])
    .unwrap();
    assert_eq!(version(&s), 3);
    assert_eq!(StyleList::new(&s.model().curtain_wall_styles).version, 3);
    s.apply(&[
        edit(json!({ "do": "change_curtain_walls", "ids": [id(1)], "settings": { "style": "Glass" } })),
        edit(json!({ "do": "delete_curtain_wall_style", "name": "Own" })),
    ])
    .unwrap();
    assert_eq!(version(&s), before);
    assert_eq!(StyleList::new(&s.model().curtain_wall_styles).version, 1);
}
