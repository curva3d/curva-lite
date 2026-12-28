//! Railings: where their posts, rails and infill stand, what the user can change, and what is
//! refused.

mod common;

use common::{id, session};
use curvalite_core::preview::bounds;
use curvalite_core::railing_view::ChangedRailing;
use curvalite_core::{Edit, LevelEdit, LevelList, Railing, Session};
use serde_json::{Value as Json, json};

type Space = [f64; 3];
type Box3 = [Space; 2];

/// The radius of a baluster or a bar of the first styles.
const THIN: f64 = 0.008;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn railing(n: u128, points: &[Space], settings: &Json) -> Edit {
    edit(json!({ "do": "add_railing", "id": id(n), "points": points, "settings": settings }))
}

fn straight(length: f64) -> [Space; 2] {
    [[0.0; 3], [length, 0.0, 0.0]]
}

/// Three metres along x and two along y.
const CORNER: [Space; 3] = [[0.0; 3], [3.0, 0.0, 0.0], [3.0, 2.0, 0.0]];

fn change(n: u128, settings: &Json) -> Edit {
    edit(json!({ "do": "change_railings", "ids": [id(n)], "settings": settings }))
}

fn drag(n: u128, point: usize, to: Space) -> Edit {
    edit(json!({ "do": "move_railing_point", "id": id(n), "point": point, "to": to }))
}

/// The first style with another name and some other values.
fn style(name: &str, values: &Json) -> Json {
    let mut style = json!(session().model().railing_styles[0]);
    style["name"] = json!(name);
    for (key, value) in values.as_object().unwrap() {
        assert!(
            style.get(key).is_some() || key == "panel_thickness",
            "{key}"
        );
        style[key] = value.clone();
    }
    style
}

fn add_style(name: &str, values: &Json) -> Edit {
    edit(json!({ "do": "add_railing_style", "style": style(name, values) }))
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

/// A railing of a style with these values.
fn styled(points: &[Space], values: &Json) -> ChangedRailing {
    let edits = [
        add_style("Own", values),
        railing(1, points, &json!({ "style": "Own" })),
    ];
    shape(&made(&edits), 1)
}

fn record(s: &Session, n: u128) -> &Railing {
    &s.model().railings[&id(n)]
}

fn shape(s: &Session, n: u128) -> ChangedRailing {
    s.shapes(&[id(n)]).unwrap().railings.remove(0)
}

/// The boxes around the parts of a kind, in the model. The frame must not be turned.
fn parts(of: &ChangedRailing, kind: &str) -> Vec<Box3> {
    assert_eq!(of.frame.x_axis, [1.0, 0.0]);
    let of_kind = |p: &&opo_engine::Part| p.part.as_deref() == Some(kind);
    let place = |p: Space| [0, 1, 2].map(|i| of.frame.origin[i] + p[i] * of.scale);
    let parts = of.parts.iter().filter(of_kind);
    parts.map(|p| bounds(&p.body).unwrap().map(place)).collect()
}

fn middles(boxes: &[Box3]) -> Vec<[f64; 2]> {
    let middle = |b: &Box3| [0, 1].map(|i| (b[0][i] + b[1][i]) / 2.0);
    boxes.iter().map(middle).collect()
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

fn near_points<const N: usize>(a: &[[f64; N]], b: &[[f64; N]]) -> bool {
    let same = |(p, q): (&[f64; N], &[f64; N])| (0..N).all(|i| near(p[i], q[i]));
    a.len() == b.len() && a.iter().zip(b).all(same)
}

fn refused(s: &mut Session, e: &Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(std::slice::from_ref(e)).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

#[test]
fn posts_and_balusters_are_spread_over_each_stretch() {
    let s = made(&[railing(1, &CORNER, &json!({}))]);
    let r = shape(&s, 1);
    let posts = parts(&r, "Posts");
    let expected = [
        [0.0, 0.0],
        [1.0, 0.0],
        [2.0, 0.0],
        [3.0, 0.0],
        [3.0, 1.0],
        [3.0, 2.0],
    ];
    assert!(near_points(&middles(&posts), &expected), "{posts:?}");
    assert!(
        posts
            .iter()
            .all(|p| near(p[0][2], 0.0) && near(p[1][2], 0.95))
    );
    assert!(near(posts[0][1][0] - posts[0][0][0], 0.05));
    let balusters = middles(&parts(&r, "Infill"));
    // 26 in three metres and 18 in two: never more than 100 mm of space between two.
    assert_eq!(balusters.len(), 26 + 18);
    for (i, b) in balusters.iter().enumerate() {
        let i = i as f64;
        let at = if i < 26.0 {
            [i * 3.0 / 26.0, 0.0]
        } else {
            [3.0, (i - 26.0) * 2.0 / 18.0]
        };
        assert!(near_points(&[*b], &[at]), "{i}: {b:?}");
    }
    for b in parts(&r, "Infill") {
        assert!(near(b[0][2], 0.05) && near(b[1][2], 0.95));
        assert!(near(b[1][0] - b[0][0], 2.0 * THIN));
    }
    let rail = parts(&r, "Top rail");
    assert_eq!(rail.len(), 2);
    assert!(near(rail[0][0][2], 0.95) && near(rail[0][1][2], 1.0));
    assert!(near(r.length, 5.0));
    assert_eq!(r.points, CORNER);
}

#[test]
fn the_volume_is_that_of_the_parts() {
    let r = shape(&made(&[railing(1, &straight(1.2), &json!({}))]), 1);
    let round = |d: f64| std::f64::consts::PI * d * d / 4.0;
    let posts = 2.0 * 0.05 * 0.05 * 0.95;
    let balusters = 11.0 * round(0.016) * 0.9;
    let expected = posts + balusters + round(0.05) * 1.2;
    assert!((r.volume / expected - 1.0).abs() < 1e-3, "{}", r.volume);
}

#[test]
fn bars_run_along_the_path_at_fixed_heights() {
    let settings = json!({ "style": "Horizontal bars" });
    let r = shape(&made(&[railing(1, &CORNER, &settings)]), 1);
    let bars = parts(&r, "Infill");
    assert_eq!(bars.len(), 7 * 2);
    for (i, pair) in bars.chunks(2).enumerate() {
        let z = 0.05 + i as f64 * 0.116;
        for bar in pair {
            assert!(near(bar[0][2], z) && near(bar[1][2], z + 0.016), "{bar:?}");
        }
        // Round bars are mitred at the corner, so each goes past it before it is cut.
        assert!(near(pair[0][1][0], 3.008) && near(pair[1][1][1], 2.0));
    }
    assert_eq!(parts(&r, "Posts").len(), 6);
}

#[test]
fn a_sloping_path_carries_everything_along() {
    let path = [[0.0, 0.0, 1.0], [2.0, 0.0, 2.0], [4.0, 0.0, 2.0]];
    for (name, count) in [("Balusters", 20 + 18), ("Horizontal bars", 7 * 2)] {
        let s = made(&[railing(1, &path, &json!({ "style": name }))]);
        let r = shape(&s, 1);
        assert!(near(record(&s, 1).settings.elevation, 1.0));
        assert!(near(r.length, 5.0_f64.sqrt() + 2.0));
        assert_eq!(parts(&r, "Infill").len(), count);
        // Upright parts start on the path, at its height there.
        let ground = |x: f64| 1.0 + x.min(2.0) / 2.0;
        for p in parts(&r, "Posts") {
            let z = ground(f64::midpoint(p[0][0], p[1][0]));
            assert!(near(p[0][2], z) && near(p[1][2], z + 0.95), "{p:?}");
        }
        if name == "Balusters" {
            for b in parts(&r, "Infill") {
                let z = ground(f64::midpoint(b[0][0], b[1][0]));
                assert!(near(b[0][2], z + 0.05) && near(b[1][2], z + 0.95));
            }
        }
    }
}

#[test]
fn every_value_of_a_style_changes_the_shape() {
    let path = straight(3.0);
    let posts = |v: Json| parts(&styled(&path, &v), "Posts");
    let infill = |v: Json| parts(&styled(&path, &v), "Infill");
    let rail = |v: Json| parts(&styled(&path, &v), "Top rail");
    assert!(near(rail(json!({ "height": 1.2 }))[0][1][2], 1.2));
    assert!(near(rail(json!({ "top_rail": 0.08 }))[0][0][2], 0.92));
    assert_eq!(posts(json!({ "post_spacing": 1.0 })).len(), 4);
    assert_eq!(posts(json!({ "post_spacing": 0.7 })).len(), 6);
    let thick = posts(json!({ "post_size": 0.1 }));
    assert!(near(thick[0][1][1] - thick[0][0][1], 0.1));
    assert_eq!(infill(json!({ "clear_gap": 0.05 })).len(), 46);
    assert_eq!(infill(json!({ "infill_diameter": 0.03 })).len(), 24);
    assert!(near(infill(json!({ "bottom_gap": 0.0 }))[0][0][2], 0.0));
    let bars = |v: Json| {
        let mut v = v;
        v["infill"] = json!("bars");
        styled(&path, &v)
    };
    assert_eq!(
        parts(&bars(json!({ "clear_gap": 0.05 })), "Infill").len(),
        13
    );
    assert_eq!(
        parts(&bars(json!({ "infill_diameter": 0.03 })), "Infill").len(),
        6
    );
    let lifted = parts(&bars(json!({ "bottom_gap": 0.1 })), "Infill");
    assert!(near(lifted[0][0][2], 0.1));
    let open = bars(json!({ "top_rail": null }));
    assert!(parts(&open, "Top rail").is_empty());
    assert!(near(parts(&open, "Posts")[0][1][2], 1.0));
}

#[test]
fn sizes_that_do_not_fit_are_refused() {
    let mut s = session();
    let cases = [
        (
            json!({ "height": 0.5 }),
            "height must be between 600 and 2500",
        ),
        (
            json!({ "post_spacing": 4.0 }),
            "posts must be between 300 and 3000",
        ),
        (
            json!({ "post_size": 0.2 }),
            "post must be between 20 and 150",
        ),
        (
            json!({ "top_rail": 0.2 }),
            "top rail must be between 20 and 100",
        ),
        (
            json!({ "clear_gap": 0.02 }),
            "The gap must be between 30 and 300",
        ),
        (
            json!({ "infill_diameter": 0.1 }),
            "infill must be between 8 and 50",
        ),
        (
            json!({ "bottom_gap": 0.3 }),
            "under the infill must be between 0 and 200",
        ),
        (json!({ "bottom_gap": -0.1 }), "less than zero"),
        (json!({ "top_rail": null }), "needs one"),
        (json!({ "infill": "bamboo" }), "cannot make the infill"),
    ];
    for (values, says) in cases {
        let message = refused(&mut s, &add_style("Own", &values));
        assert!(message.contains(says), "{values}: {message}");
    }
    s.apply(&[railing(1, &straight(2.0), &json!({}))]).unwrap();
    let message = refused(&mut s, &change(1, &json!({ "height": 3.0 })));
    assert!(message.contains("2500"), "{message}");
}

#[test]
fn paths_that_cannot_carry_a_railing_are_refused() {
    let mut s = session();
    let slope = |angle: f64| {
        let (sin, cos) = angle.to_radians().sin_cos();
        [[0.0; 3], [2.0 * cos, 0.0, 2.0 * sin]]
    };
    let steep = slope(82.0);
    let cases: [(&[Space], &str); 7] = [
        (&[[0.0; 3]], "at least two points"),
        (&[[0.0; 3], [0.0; 3]], "at least two points"),
        (&[[0.0; 3], [0.0, 0.0, 2.0]], "goes straight up"),
        (&steep, "too steep: it rises at 82°, where the balusters"),
        (&straight(0.049), "too short: its posts of 50 mm"),
        (
            &[[0.0; 3], [2.0, 0.0, 0.0], [1.0, 0.0, 0.0]],
            "turns back on itself",
        ),
        (
            &[[0.0; 3], [2.0, 0.0, 0.0], [2.0, 0.0, 1.0]],
            "goes straight up",
        ),
    ];
    for (points, says) in cases {
        let message = refused(&mut s, &railing(1, points, &json!({})));
        assert!(message.contains(says), "{points:?}: {message}");
    }
    let bars = json!({ "style": "Horizontal bars" });
    let message = refused(&mut s, &railing(1, &slope(83.0), &bars));
    assert!(message.contains("where the bars"), "{message}");
    s.apply(&[
        railing(1, &slope(81.0), &json!({})),
        railing(2, &slope(82.0), &bars),
        railing(3, &straight(0.05), &json!({})),
    ])
    .unwrap();
}

#[test]
fn alignment_and_offset_move_it_beside_its_path() {
    let posts = |settings: Json| {
        let r = shape(&made(&[railing(1, &CORNER, &settings)]), 1);
        assert_eq!(r.points, CORNER, "the path stays where it was drawn");
        assert!(near(r.length, 5.0));
        middles(&parts(&r, "Posts"))
    };
    let ends = |all: &[[f64; 2]]| [all[0], all[all.len() - 1]];
    // The left side of the railing is on the path, so its middle is to the right.
    let left = posts(json!({ "alignment": "left" }));
    assert!(near_points(&ends(&left), &[[0.0, -0.025], [3.025, 2.0]]));
    assert!(left.iter().any(|p| near_points(&[*p], &[[3.025, -0.025]])));
    let right = posts(json!({ "alignment": "right" }));
    assert!(near_points(&ends(&right), &[[0.0, 0.025], [2.975, 2.0]]));
    let moved = posts(json!({ "alignment_offset": 0.5 }));
    assert!(near_points(&ends(&moved), &[[0.0, 0.5], [2.5, 2.0]]));
    let mut s = made(&[railing(1, &CORNER, &json!({}))]);
    let message = refused(&mut s, &change(1, &json!({ "alignment_offset": 2.0 })));
    assert!(message.contains("beside its path"), "{message}");
}

#[test]
fn a_point_moves_to_every_side_and_up_and_down() {
    let mut s = made(&[railing(1, &CORNER, &json!({ "elevation": 0.5 }))]);
    let mut points = CORNER.map(|p| [p[0], p[1], 0.5]);
    assert_eq!(record(&s, 1).points(), points);
    for (which, to, lowest) in [
        (1, [4.0, 0.0, 0.5], 0.5),
        (2, [4.0, 2.0, 1.5], 0.5),
        (0, [0.0, 0.0, -0.5], -0.5),
        (0, [0.0, 0.0, 1.0], 0.5),
    ] {
        s.apply(&[drag(1, which, to)]).unwrap();
        points[which] = to;
        assert!(near_points(&record(&s, 1).points(), &points));
        assert!(near(record(&s, 1).settings.elevation, lowest));
    }
    assert!(refused(&mut s, &drag(1, 3, [0.0; 3])).contains("no such point"));
    let message = refused(&mut s, &drag(1, 0, [3.96, 0.0, 0.5]));
    assert!(message.contains("too short"), "{message}");
}

#[test]
fn it_keeps_its_own_height_until_that_is_taken_away() {
    let mut s = made(&[railing(1, &CORNER, &json!({ "height": 1.1 }))]);
    let top = |s: &Session| parts(&shape(s, 1), "Top rail")[0][1][2];
    assert!(near(top(&s), 1.1));
    s.apply(&[change(1, &json!({ "height": null }))]).unwrap();
    assert!(near(top(&s), 1.0));
}

#[test]
fn styles_change_every_railing_that_has_them() {
    let own = json!({ "style": "Own" });
    let mut s = made(&[
        add_style("Own", &json!({})),
        railing(1, &CORNER, &own),
        railing(2, &CORNER, &json!({})),
    ]);
    let wide = style("Wide", &json!({ "clear_gap": 0.2 }));
    let wider = json!({ "do": "change_railing_style", "name": "Own", "style": wide });
    let changes = s.apply(&[edit(wider)]).unwrap();
    assert_eq!(changes.railings.len(), 1);
    assert_eq!(changes.railing_styles.unwrap().styles.len(), 3);
    assert!(parts(&shape(&s, 1), "Infill").len() < 30);
    assert_eq!(record(&s, 1).settings.style, "Wide");
    let delete = |name: &str| edit(json!({ "do": "delete_railing_style", "name": name }));
    assert!(refused(&mut s, &delete("Wide")).contains("Wide"));
    assert!(refused(&mut s, &delete("Balusters")).contains("start with"));
    s.apply(&[
        change(1, &json!({ "style": "Horizontal bars" })),
        delete("Wide"),
    ])
    .unwrap();
    assert_eq!(parts(&shape(&s, 1), "Infill").len(), 14);
}

#[test]
fn moving_turning_mirroring_and_copying_keep_the_parts() {
    let (sin, cos) = 40.0_f64.to_radians().sin_cos();
    type Map = Box<dyn Fn(Space) -> Space>;
    let ways: [(Json, Map); 3] = [
        (
            json!({ "kind": "move", "by": [1.0, 2.0, 3.0] }),
            Box::new(|p| [p[0] + 1.0, p[1] + 2.0, p[2] + 3.0]),
        ),
        (
            json!({ "kind": "rotate", "centre": [0.0, 0.0], "angle": 40.0 }),
            Box::new(move |p| [p[0] * cos - p[1] * sin, p[0] * sin + p[1] * cos, p[2]]),
        ),
        (
            json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [1.0, 0.0] }),
            Box::new(|p| [p[0], -p[1], p[2]]),
        ),
    ];
    let path = [[0.0; 3], [3.0, 0.0, 0.0], [3.0, 2.0, 1.0]];
    let settings = json!({ "alignment": "left", "alignment_offset": 0.1, "name": "A" });
    let mut s = made(&[railing(1, &path, &settings)]);
    let places = |r: &ChangedRailing| -> Vec<Space> {
        let [ox, oy, oz] = r.frame.origin;
        let [x, y] = r.frame.x_axis;
        let middle = |p: &opo_engine::Part| {
            let b = bounds(&p.body).unwrap();
            let [u, v, w] = [0, 1, 2].map(|i| f64::midpoint(b[0][i], b[1][i]));
            [ox + u * x - v * y, oy + u * y + v * x, oz + w]
        };
        r.parts.iter().map(middle).collect()
    };
    let old = shape(&s, 1);
    for (by, map) in ways {
        let copy = edit(json!({ "do": "copy", "ids": [[id(1), id(2)]], "by": by }));
        s.apply(&[copy]).unwrap();
        let new = shape(&s, 2);
        let points: Vec<Space> = old.points.iter().map(|p| map(*p)).collect();
        assert!(near_points(&new.points, &points), "{by}");
        let expected: Vec<Space> = places(&old).into_iter().map(&map).collect();
        assert!(near_points(&places(&new), &expected), "{by}");
        assert!(near(new.volume, old.volume), "{by}");
        assert_eq!(new.record.settings.name, "A");
        s.apply(&[edit(json!({ "do": "delete", "ids": [id(2)] }))])
            .unwrap();
    }
    let move_it = json!({ "do": "transform", "ids": [id(1)],
        "by": { "kind": "move", "by": [1.0, 0.0, 0.0] } });
    let changes = s.apply(&[edit(move_it)]).unwrap();
    assert!(!changes.railings[0].shape_changed);
    let up = json!({ "kind": "scale", "centre": [0, 0, 0], "direction": [0, 0, 1], "factor": 2.0 });
    s.apply(&[edit(json!({ "do": "transform", "ids": [id(1)], "by": up }))])
        .unwrap();
    assert!(near(record(&s, 1).height(), 2.0));
    assert!(near(record(&s, 1).points()[2][2], 2.0));
}

#[test]
fn another_unit_changes_the_size_and_going_back_restores_it() {
    let settings = json!({ "height": 1.1, "alignment": "left", "alignment_offset": 0.2 });
    let mut s = made(&[railing(1, &CORNER, &settings)]);
    let before = s.model().clone();
    let old = shape(&s, 1);
    let unit = |factor: f64| edit(json!({ "do": "change_unit", "ids": [id(1)], "factor": factor }));
    let changes = s.apply(&[unit(1000.0)]).unwrap();
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    let new = shape(&s, 1);
    assert_eq!((new.scale, new.parts.len()), (1000.0, old.parts.len()));
    assert!((new.volume / old.volume / 1e9 - 1.0).abs() < 1e-9);
    assert!(near(new.length, 5000.0));
    let (a, b) = (parts(&new, "Posts"), parts(&old, "Posts"));
    for (a, b) in a.iter().zip(&b) {
        assert!((0..3).all(|i| (a[1][i] - b[1][i] * 1e3).abs() < 1e-3));
    }
    s.apply(&[unit(0.001)]).unwrap();
    assert!(near_points(&shape(&s, 1).points, &old.points));
    assert_eq!(record(&s, 1).scale, before.railings[&id(1)].scale);
}

#[test]
fn a_saved_model_and_an_undo_bring_it_back() {
    let mut s = made(&[
        add_style("Own", &json!({ "infill": "bars", "top_rail": null })),
        railing(1, &CORNER, &json!({ "style": "Own", "alignment": "right" })),
        railing(
            2,
            &[[0.0, 5.0, 1.0], [3.0, 5.0, 2.0]],
            &json!({ "load_bearing": true }),
        ),
    ]);
    let railings: Vec<&Railing> = s.model().railings.values().collect();
    let styles = json!({ "version": 1, "styles": s.model().railing_styles });
    let file = json!({ "do": "restore", "railings": railings, "railing_styles": styles });
    let mut other = session();
    assert!(other.load_all(&edit(file)).unwrap().problems.is_empty());
    assert_eq!(other.model(), s.model());
    // Without the list, the styles come from the objects.
    let mut third = session();
    third
        .load_all(&edit(json!({ "do": "restore", "railings": railings })))
        .unwrap();
    assert_eq!(third.model().railing_styles, s.model().railing_styles);
    let mut newer = json!(railings[0]);
    // 6 is now the railing version of a style that is a list of parts (versions.rs RAILING_PART_GAP), so one newer is 7.
    newer["version"] = json!(7);
    let file = edit(json!({ "do": "restore", "railings": [newer] }));
    assert!(other.load_all(&file).unwrap_err().0.contains("newer"));
    // An undo restores the record and removes what was new.
    let before = s.model().clone();
    s.apply(&[
        drag(1, 2, [4.5, 3.0, 1.0]),
        railing(3, &straight(2.0), &json!({})),
    ])
    .unwrap();
    let undo = json!({
        "do": "restore", "railings": [before.railings[&id(1)]], "removed": [id(3)]
    });
    s.apply(&[edit(undo)]).unwrap();
    assert_eq!(*s.model(), before);
}

#[test]
fn an_infill_of_a_later_version_keeps_its_name() {
    let s = made(&[railing(1, &CORNER, &json!({}))]);
    let mut saved = json!(record(&s, 1));
    assert_eq!(saved["style"]["infill"], "balusters");
    saved["style"]["infill"] = json!("bamboo");
    let read: Railing = serde_json::from_value(saved.clone()).unwrap();
    assert_eq!(json!(read), saved);
    assert!(read.check().unwrap_err().0.contains("bamboo"));
}

#[test]
fn a_preview_is_the_railing_that_will_be_there() {
    let s = session();
    let preview = s.preview(&[railing(1, &CORNER, &json!({}))]).unwrap();
    assert!(s.model().railings.is_empty());
    let object = &preview.objects[0];
    let top = object.lines.iter().flatten().map(|p| p[2]);
    assert!(near(top.fold(0.0, f64::max), 1.0));
    assert_eq!(object.length, Some(5.0));
    // One line for each baluster, and a box of six for each post.
    let upright =
        |l: &&Vec<Space>| l.len() == 2 && near(l[0][0], l[1][0]) && near(l[0][1], l[1][1]);
    assert_eq!(object.lines.iter().filter(upright).count(), 44 + 6 * 4);
    let first = &object.lines.iter().rev().find(upright).unwrap();
    assert!(near(first[0][0], 3.0) && near(first[0][2], 0.05) && near(first[1][2], 0.95));
}

#[test]
fn a_preview_has_a_line_for_each_mitred_bar() {
    let settings = json!({ "style": "Horizontal bars" });
    let preview = session()
        .preview(&[railing(1, &CORNER, &settings)])
        .unwrap();
    // Below the top rail.
    let level = |l: &&Vec<Space>| l.len() == 2 && near(l[0][2], l[1][2]) && l[0][2] < 0.9;
    let long = |l: &&Vec<Space>| (l[1][0] - l[0][0]).hypot(l[1][1] - l[0][1]) > 1.0;
    // Seven bars along each of the two pieces.
    let bars = preview.objects[0].lines.iter().filter(level).filter(long);
    assert_eq!(bars.count(), 14);
}

#[test]
fn it_goes_along_with_its_level() {
    let first = LevelList::starting();
    let building = first.buildings[0].id;
    let level = |list: &LevelList, e: Json| {
        let e: LevelEdit = serde_json::from_value(e).unwrap();
        list.apply(&e).unwrap()
    };
    let two = level(
        &first,
        json!({ "do": "add_level", "id": id(50), "building": building }),
    );
    let levels = |z: f64| {
        level(
            &two,
            json!({ "do": "change_level", "id": id(50), "elevation": z, "linked": true }),
        )
    };
    let on_level = [[0.0, 0.0, 3.0], [2.0, 0.0, 3.5]];
    let mut s = made(&[
        railing(1, &on_level, &json!({})),
        railing(2, &on_level, &json!({ "link_to_level": false })),
    ]);
    let follow = json!({ "do": "follow_levels", "before": levels(3.0), "after": levels(4.0) });
    s.apply(&[edit(follow)]).unwrap();
    assert!(near(record(&s, 1).points()[1][2], 4.5));
    assert!(near(record(&s, 2).points()[1][2], 3.5));
}

#[test]
fn a_panel_of_glass_or_mesh_fills_the_space_between_the_posts() {
    let straight = straight(3.0);
    for (name, infill) in [("Glass", "glass"), ("Mesh", "mesh")] {
        let s = made(&[
            add_style(name, &json!({ "infill": infill, "panel_thickness": 0.02 })),
            railing(1, &straight, &json!({ "style": name })),
        ]);
        let r = shape(&s, 1);
        let panels = parts(&r, "Infill");
        assert!(!panels.is_empty(), "{name} has a panel");
        // A panel is no round bar: it is as wide as the thickness that the style gives.
        for p in &panels {
            let thin = p[1][1] - p[0][1];
            assert!(thin > 0.019 || p[1][0] - p[0][0] > 0.5, "{name}: {p:?}");
        }
        assert!(r.volume > 0.0);
        assert!(!parts(&r, "Posts").is_empty());
    }
}

#[test]
fn the_thickness_of_a_panel_has_limits_and_the_old_styles_do_not_save_it() {
    let mut s = session();
    let bad = style(
        "Thin",
        &json!({ "infill": "glass", "panel_thickness": 0.0 }),
    );
    let e = edit(json!({ "do": "add_railing_style", "style": bad }));
    assert!(s.apply(&[e]).is_err());
    let text = json!(session().model().railing_styles[0]).to_string();
    assert!(!text.contains("panel_thickness"), "{text}");
}

#[test]
fn the_opening_under_the_top_rail_is_what_opo_leaves() {
    // OPO leaves one bar's pitch more than the gap under the top rail (the gap is 100 mm here), so
    // the opening there is larger than the gap that was set. Balusters reach the rail.
    let opening = |name: &str| {
        let s = made(&[railing(1, &straight(3.0), &json!({ "style": name }))]);
        let r = shape(&s, 1);
        let top = parts(&r, "Infill")
            .iter()
            .map(|b| b[1][2])
            .fold(f64::MIN, f64::max);
        let under = parts(&r, "Top rail")
            .iter()
            .map(|b| b[0][2])
            .fold(f64::MAX, f64::min);
        under - top
    };
    assert!(opening("Balusters").abs() < 1e-6);
    assert!((opening("Horizontal bars") - 0.188).abs() < 1e-6);
}

#[test]
fn a_panel_needs_the_version_that_an_older_curva_lite_refuses_and_nothing_else_changes() {
    use curvalite_core::styles::StyleList;
    let version = |s: &Session| {
        let saved = serde_json::to_value(&s.model().railings[&id(1)]).unwrap();
        saved["version"].as_u64().unwrap()
    };
    let mut s = made(&[railing(1, &straight(3.0), &json!({}))]);
    // Without panels it is as before: the styles that a file starts with, and the record.
    assert_eq!(StyleList::new(&s.model().railing_styles).version, 1);
    let before = version(&s);
    assert_eq!(before, 1);
    for (infill, thickness) in [("glass", 0.012), ("mesh", 0.012), ("balusters", 0.02)] {
        let mut own = style("Own", &json!({ "infill": infill }));
        own["panel_thickness"] = json!(thickness);
        s.apply(&[
            edit(json!({ "do": "add_railing_style", "style": own })),
            edit(
                json!({ "do": "change_railings", "ids": [id(1)], "settings": { "style": "Own" } }),
            ),
        ])
        .unwrap();
        assert_eq!(version(&s), 3, "{infill} {thickness}");
        assert_eq!(StyleList::new(&s.model().railing_styles).version, 3);
        // Taking the style off again brings the version back.
        s.apply(&[
            edit(json!({ "do": "change_railings", "ids": [id(1)], "settings": { "style": "Balusters" } })),
            edit(json!({ "do": "delete_railing_style", "name": "Own" })),
        ])
        .unwrap();
        assert_eq!(version(&s), before, "{infill} {thickness}");
        assert_eq!(StyleList::new(&s.model().railing_styles).version, 1);
    }
}

/// Two round bars that meet in a mitre are each as long as their middle lines, however far the pieces that
/// are cut off go on.
#[test]
fn a_mitred_round_bar_has_the_volume_up_to_its_corner() {
    let mut s = session();
    let made = s.apply(&[railing(1, &CORNER, &json!({}))]).unwrap();
    let rails: Vec<f64> = made.railings[0]
        .parts
        .iter()
        .filter(|p| json!(p)["part"] == "Top rail")
        .map(|p| curvalite_core::preview::volume(&p.body))
        .collect();
    let reach = made.railings[0]
        .parts
        .iter()
        .filter_map(|p| bounds(&p.body))
        .fold(0.0, |x: f64, b| x.max(b[1][0]));
    assert!(
        (reach - 3.025).abs() < 1e-9,
        "a preview ends at the corner, not at {reach}"
    );
    let area = std::f64::consts::PI * 0.025 * 0.025;
    assert_eq!(rails.len(), 2);
    for (volume, length) in rails.iter().zip([3.0, 2.0]) {
        assert!((volume - area * length).abs() < 1e-3 * volume, "{rails:?}");
    }
}
