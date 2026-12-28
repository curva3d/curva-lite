//! Columns and beams: their shape, what the user can change, and what is refused.

mod common;

use common::{id, objects, session};
use curvalite_core::member_view::ChangedMember;
use curvalite_core::preview::{bounds, curve_line};
use curvalite_core::profile::{MemberKind, ProfileStyle};
use curvalite_core::{Edit, LevelEdit, LevelList, Member, Session};
use opo_engine::{Body, Loop};
use serde_json::{Value as Json, json};

type Space = [f64; 3];

const KINDS: [&str; 7] = [
    "rectangle",
    "i_section",
    "circle",
    "rect_hollow",
    "circ_hollow",
    "channel",
    "angle",
];
const ALIGNMENTS: [&str; 9] = [
    "top_left",
    "top_centre",
    "top_right",
    "middle_left",
    "middle_centre",
    "middle_right",
    "bottom_left",
    "bottom_centre",
    "bottom_right",
];

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn beam(n: u128, start: Space, end: Space, settings: &Json) -> Edit {
    edit(json!({
        "do": "add_member", "id": id(n), "kind": "beam", "start": start, "end": end,
        "settings": settings
    }))
}

fn column(n: u128, at: Space, settings: &Json) -> Edit {
    edit(json!({
        "do": "add_member", "id": id(n), "kind": "column", "start": at, "settings": settings
    }))
}

fn change(n: u128, settings: &Json) -> Edit {
    edit(json!({ "do": "change_members", "ids": [id(n)], "settings": settings }))
}

fn style(of: &str, name: &str, kind: &str) -> Json {
    let mut style = json!({
        "of": of, "name": name, "material": "steel",
        "profile": {
            "kind": kind, "width": 0.2, "depth": 0.4, "web_thickness": 0.01,
            "flange_thickness": 0.02, "wall_thickness": 0.015
        }
    });
    if of == "column" {
        style["height"] = json!(3.5);
    }
    style
}

fn add_style(style: &Json) -> Edit {
    edit(json!({ "do": "add_profile_style", "style": style }))
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn member(s: &Session, n: u128) -> &Member {
    &s.model().members[&id(n)]
}

fn shape(s: &Session, n: u128) -> ChangedMember {
    s.shapes(&[id(n)]).unwrap().members.remove(0)
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

fn refused(s: &mut Session, e: &Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(std::slice::from_ref(e)).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

fn points(l: &Loop) -> Vec<Space> {
    let curves = l.0.iter().map(curve_line);
    curves
        .flat_map(|c| c[..c.len() - 1].to_vec())
        .collect::<Vec<_>>()
}

/// A point of the frame in the model, as the C# side places it.
fn place(c: &ChangedMember, p: Space) -> Space {
    let f = &c.frame;
    let [x, y] = f.axes.unwrap_or([
        [f.x_axis[0], f.x_axis[1], 0.0],
        [-f.x_axis[1], f.x_axis[0], 0.0],
    ]);
    let z = cross(x, y);
    [0, 1, 2].map(|i| f.origin[i] + (p[0] * x[i] + p[1] * y[i] + p[2] * z[i]) * c.scale)
}

fn cross(a: Space, b: Space) -> Space {
    [
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    ]
}

/// The volume of an extrusion, positive when its loops run as they should.
fn volume(body: &Body) -> f64 {
    let (outer, holes, direction) = match body {
        Body::Extrusion {
            outer,
            holes,
            direction,
        } => (outer, holes, direction),
        Body::Union { of } => return of.iter().map(volume).sum(),
        Body::Revolution { .. } | Body::Loft { .. } => return body.volume(),
        Body::Difference { from, minus } => {
            return volume(from) - minus.iter().map(volume).sum::<f64>();
        }
        _ => return body.volume(),
    };
    let area = |l: &Loop| {
        let p = points(l);
        (1..p.len() - 1)
            .map(|i| {
                let side = |j: usize| [0, 1, 2].map(|k| p[j][k] - p[0][k]);
                let n = cross(side(i), side(i + 1));
                (0..3).map(|k| n[k] * direction[k]).sum::<f64>() / 2.0
            })
            .sum::<f64>()
    };
    area(outer) + holes.iter().map(area).sum::<f64>()
}

/// Every corner of the solid in the model, in an order that does not depend on how it was made.
fn corners(c: &ChangedMember) -> Vec<Space> {
    let Some(Body::Extrusion {
        outer,
        holes,
        direction: d,
    }) = &c.solid
    else {
        panic!("a profile is one extrusion: {:?}", c.solid);
    };
    let base = std::iter::once(outer).chain(holes).flat_map(points);
    let all = base.flat_map(|p| [p, [0, 1, 2].map(|i| p[i] + d[i])]);
    all.map(|p| place(c, p)).collect()
}

fn assert_same_corners(a: &[Space], b: &[Space], what: &str) {
    assert_eq!(a.len(), b.len(), "{what}");
    for p in a {
        let is_near = |q: &&Space| (0..3).all(|i| (p[i] - q[i]).abs() < 1e-6);
        assert!(b.iter().any(|q| is_near(&q)), "{what}: {p:?} is missing");
    }
}

/// The box of the solid in the model.
fn reach(s: &Session, n: u128) -> [Space; 2] {
    let all = corners(&shape(s, n));
    let side = |pick: fn(f64, f64) -> f64, from: f64| {
        [0, 1, 2].map(|i| all.iter().map(|p| p[i]).fold(from, pick))
    };
    [
        side(f64::min, f64::INFINITY),
        side(f64::max, -f64::INFINITY),
    ]
}

fn assert_reach(s: &Session, n: u128, low: Space, high: Space, what: &str) {
    let found = reach(s, n);
    let is_same = (0..3).all(|i| near(found[0][i], low[i]) && near(found[1][i], high[i]));
    assert!(is_same, "{what}: {found:?} is not {low:?} {high:?}");
}

#[test]
fn the_starting_styles_are_those_of_opo() {
    let read = |file: &str| -> Json {
        let path = objects().join("library/templates").join(file);
        serde_json::from_str(&std::fs::read_to_string(path).unwrap()).unwrap()
    };
    let check = |style: &ProfileStyle, value: &dyn Fn(&str) -> Option<Json>| {
        let own = json!(style.profile);
        for (name, own) in own.as_object().unwrap() {
            let name = if name == "kind" { "profile_kind" } else { name };
            if let Some(opo) = value(name) {
                assert_eq!(own, &opo, "{name} of {}", style.name);
            }
        }
        assert_eq!(value("material"), Some(json!(style.material)));
    };
    for (folder, kind) in [
        ("IfcColumn", MemberKind::Column),
        ("IfcBeam", MemberKind::Beam),
    ] {
        let object = read(&format!("{folder}/object.ifcx"));
        let data = object["data"].as_array().unwrap().iter();
        let parameters = data
            .filter_map(|d| d["attributes"]["opo::parameters"].as_array())
            .next()
            .unwrap();
        check(&kind.starting_styles()[0], &|name| {
            let found = parameters.iter().find(|p| p["name"] == name);
            found.map(|p| p["default"].clone())
        });
    }
    let examples = read("IfcBeam/layers/profiles-examples.ifcx");
    let examples: Vec<&Json> = examples["data"]
        .as_array()
        .unwrap()
        .iter()
        .map(|d| &d["attributes"]["opo::values"])
        .filter(|v| v["width"].is_number())
        .collect();
    let beams = MemberKind::Beam.starting_styles();
    assert_eq!(examples.len(), beams.len());
    for values in examples {
        let has_size = |b: &&ProfileStyle| values["width"] == json!(b.profile.width);
        let style = beams.iter().find(has_size).unwrap();
        check(style, &|name| values.get(name).cloned());
    }
}

#[test]
fn opo_says_which_profiles_and_sizes_there_are() {
    let s = session();
    let beams = s.profile_choices(MemberKind::Beam).unwrap();
    let keys: Vec<&str> = beams.kinds.iter().map(|k| k.key.as_str()).collect();
    assert_eq!(keys.len(), KINDS.len());
    assert!(KINDS.iter().all(|k| keys.contains(k)), "{keys:?}");
    let sizes = |key: &str| {
        let kind = beams.kinds.iter().find(|k| k.key == key).unwrap();
        kind.sizes.clone()
    };
    assert_eq!(sizes("rectangle"), ["width", "depth"]);
    assert_eq!(sizes("circle"), ["width"]);
    assert_eq!(sizes("circ_hollow"), ["width", "wall_thickness"]);
    let section = ["width", "depth", "web_thickness", "flange_thickness"];
    assert_eq!(sizes("i_section"), section);
    assert_eq!(beams.materials.len(), 3);
    let columns = s.profile_choices(MemberKind::Column).unwrap();
    assert_eq!((columns.kinds.len(), columns.materials.len()), (5, 2));
    assert!(columns.kinds.iter().all(|k| !k.label.is_empty()));
}

#[test]
fn a_column_and_a_beam_start_as_described() {
    let s = made(&[
        column(1, [1.0, 2.0, 0.5], &json!({})),
        beam(2, [0.0, 0.0, 3.0], [4.0, 0.0, 3.0], &json!({})),
    ]);
    let (c, b) = (shape(&s, 1), shape(&s, 2));
    assert!(c.record.settings.load_bearing && b.record.settings.load_bearing);
    assert!(near(c.volume, 0.09 * 3.0) && near(c.length, 3.0));
    assert!(near(b.volume, 0.125 * 4.0) && near(b.length, 4.0));
    // A column stands around its point, and the top of a beam is on its line.
    assert_reach(&s, 1, [0.85, 1.85, 0.5], [1.15, 2.15, 3.5], "column");
    assert_reach(&s, 2, [0.0, -0.125, 2.5], [4.0, 0.125, 3.0], "beam");
    assert!(near(b.record.settings.elevation, 3.0));
}

#[test]
fn every_kind_of_profile_has_its_size() {
    let mut s = session();
    let mut n = 0;
    for of in ["column", "beam"] {
        let choices = if of == "column" {
            &KINDS[..5]
        } else {
            &KINDS[..]
        };
        for kind in choices {
            n += 1;
            let settings = json!({ "style": kind });
            let (from, to) = ([0.0, 0.0, 0.0], [2.0, 0.0, 0.0]);
            let add = if of == "column" {
                column(n, from, &settings)
            } else {
                beam(n, from, to, &settings)
            };
            s.apply(&[add_style(&style(of, kind, kind)), add]).unwrap();
            let c = shape(&s, n);
            let solid = c.solid.as_ref().unwrap();
            // A round edge is a little shorter as straight pieces.
            let is_round = kind.starts_with("circ");
            let least = if is_round { 0.98 } else { 1.0 - 1e-6 };
            let part = volume(solid) / c.volume;
            assert!((least..1.0 + 1e-6).contains(&part), "{of} {kind}: {part}");
            assert_eq!(c.material, "steel");
            let [low, high] = bounds(solid).unwrap();
            let size = [0, 1, 2].map(|i| high[i] - low[i]);
            let depth = if is_round { 0.2 } else { 0.4 };
            let expected = if of == "column" {
                [0.2, depth, 3.5]
            } else {
                [2.0, 0.2, depth]
            };
            assert!((0..3).all(|i| near(size[i], expected[i])), "{size:?}");
        }
    }
    let message = refused(&mut s, &add_style(&style("column", "U", "channel")));
    assert!(message.contains("cannot have this profile"), "{message}");
}

#[test]
fn the_nine_alignments_put_their_place_on_the_line() {
    for (i, alignment) in ALIGNMENTS.iter().enumerate() {
        let settings = json!({
            "alignment": alignment, "width": 0.2, "depth": 0.6,
            "horizontal_offset": 0.05, "vertical_offset": 0.01
        });
        let s = made(&[
            beam(1, [0.0, 0.0, 0.0], [2.0, 0.0, 0.0], &settings),
            column(2, [0.0, 0.0, 0.0], &settings),
        ]);
        // From left to right, and from the top down.
        let (across, down) = ([0.0, 0.1, 0.2][i % 3], [0.0, 0.3, 0.6][i / 3]);
        let top = down + 0.01;
        // The left of a beam that runs along x is at a higher y.
        let left = across + 0.05;
        let (low, high) = ([0.0, left - 0.2, top - 0.6], [2.0, left, top]);
        assert_reach(&s, 1, low, high, alignment);
        let left = -across + 0.05;
        let (low, high) = ([left, top - 0.6, 0.0], [left + 0.2, top, 3.0]);
        assert_reach(&s, 2, low, high, alignment);
    }
}

#[test]
fn a_beam_can_slope_and_roll() {
    let s = made(&[beam(1, [1.0, 1.0, 5.0], [4.0, 5.0, 2.0], &json!({}))]);
    let c = shape(&s, 1);
    assert!(near(c.length, 34.0_f64.sqrt()) && near(c.record.settings.elevation, 2.0));
    assert_eq!(c.ends, [[1.0, 1.0, 5.0], [4.0, 5.0, 2.0]]);
    // Its ends are square to its line: every corner is at one of both ends.
    let way = [0, 1, 2].map(|i| (c.ends[1][i] - c.ends[0][i]) / c.length);
    for p in corners(&c) {
        let along: f64 = (0..3).map(|i| (p[i] - c.ends[0][i]) * way[i]).sum();
        assert!(near(along, 0.0) || near(along, c.length), "{along}");
        // Its sides stay upright.
        let aside = (p[0] - 1.0) * -0.8 + (p[1] - 1.0) * 0.6;
        assert!(near(aside.abs(), 0.125), "{aside}");
    }
    let level = [[0.0, 0.0, 0.0], [2.0, 0.0, 0.0]];
    let rolled = |angle: f64| {
        let settings = json!({ "rotation": angle, "alignment": "top_left" });
        made(&[beam(1, level[0], level[1], &settings)])
    };
    // A quarter turn lifts the left side: what went to the right goes down, and what went down left.
    let s = rolled(90.0);
    assert_reach(&s, 1, [0.0, 0.0, -0.25], [2.0, 0.5, 0.0], "a quarter turn");
    let s = rolled(-90.0);
    assert_reach(&s, 1, [0.0, -0.5, 0.0], [2.0, 0.0, 0.25], "the other way");
}

#[test]
fn a_beam_can_stand_upright() {
    let mut s = made(&[beam(1, [1.0, 1.0, 0.0], [1.0, 1.0, 3.0], &json!({}))]);
    let c = shape(&s, 1);
    assert!(near(c.length, 3.0) && near(c.volume, 3.0 * 0.125));
    let [low, high] = reach(&s, 1);
    assert!(near(high[2] - low[2], 3.0));
    s.apply(&[edit(json!({
        "do": "move_member_end", "id": id(1), "end": "start", "to": [1.0, 1.0, 1.0]
    }))])
    .unwrap();
    assert!(near(shape(&s, 1).length, 2.0));
}

/// Every way to place something that is not the same from all sides.
fn samples() -> Vec<Edit> {
    let mut edits = vec![add_style(&style("beam", "U", "channel"))];
    let ends: [[Space; 2]; 4] = [
        [[1.0, 2.0, 3.0], [4.0, 3.0, 3.0]],
        [[1.0, 2.0, 3.0], [4.0, 3.0, 4.5]],
        [[1.0, 2.0, 3.0], [1.0, 2.0, 5.0]],
        [[1.0, 2.0, 5.0], [1.0, 2.0, 3.0]],
    ];
    let mut n = 0;
    for rotation in [0.0, 30.0] {
        let settings = json!({
            "rotation": rotation, "alignment": "top_left", "horizontal_offset": 0.03,
            "vertical_offset": -0.07
        });
        let mut channel = settings.clone();
        channel["style"] = json!("U");
        for [start, end] in ends {
            n += 1;
            edits.push(beam(n, start, end, &channel));
        }
        n += 1;
        edits.push(column(n, [2.0, -1.0, 0.5], &settings));
    }
    edits
}

#[test]
fn moving_turning_and_mirroring_keep_the_shape() {
    let (sin, cos) = 40.0_f64.to_radians().sin_cos();
    let (mx, my) = (0.6, 0.8);
    type Map = Box<dyn Fn(Space) -> Space>;
    let ways: [(Json, Map); 4] = [
        (
            json!({ "kind": "move", "by": [1.0, 2.0, 3.0] }),
            Box::new(|p| [p[0] + 1.0, p[1] + 2.0, p[2] + 3.0]),
        ),
        (
            json!({ "kind": "rotate", "centre": [0.0, 0.0], "angle": 40.0 }),
            Box::new(move |p| [p[0] * cos - p[1] * sin, p[0] * sin + p[1] * cos, p[2]]),
        ),
        (
            json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [mx, my] }),
            Box::new(move |p| {
                let d = 2.0 * (p[0] * mx + p[1] * my);
                [d * mx - p[0], d * my - p[1], p[2]]
            }),
        ),
        (
            json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [1.0, 0.0] }),
            Box::new(|p| [p[0], -p[1], p[2]]),
        ),
    ];
    for (by, map) in ways {
        let mut s = made(&samples());
        let ids: Vec<_> = s.model().members.keys().copied().collect();
        let before = s.shapes(&ids).unwrap().members;
        s.apply(&[edit(json!({ "do": "transform", "ids": ids, "by": by }))])
            .unwrap();
        for (old, new) in before.iter().zip(s.shapes(&ids).unwrap().members) {
            let expected: Vec<Space> = corners(old).into_iter().map(&map).collect();
            let what = format!("{by} of {:?}", old.record);
            assert_same_corners(&corners(&new), &expected, &what);
            // A mirror image is a solid too, not one turned inside out.
            assert!(volume(new.solid.as_ref().unwrap()) > 0.0, "{what}");
        }
    }
}

#[test]
fn mirrored_turns_the_profile_in_its_place() {
    let settings = json!({ "style": "U", "alignment": "top_left" });
    let mut s = made(&[
        add_style(&style("beam", "U", "channel")),
        beam(1, [0.0, 0.0, 0.0], [2.0, 0.0, 0.0], &settings),
    ]);
    let before = reach(&s, 1);
    let old = corners(&shape(&s, 1));
    s.apply(&[change(1, &json!({ "mirrored": true }))]).unwrap();
    assert_reach(&s, 1, before[0], before[1], "the same place");
    let middle = before[0][1] + before[1][1];
    let mirrored: Vec<Space> = old.iter().map(|p| [p[0], middle - p[1], p[2]]).collect();
    assert_same_corners(&corners(&shape(&s, 1)), &mirrored, "mirrored");
}

#[test]
fn scaling_changes_the_length_and_not_the_profile() {
    let mut s = made(&[
        column(1, [1.0, 1.0, 1.0], &json!({})),
        beam(2, [0.0, 0.0, 1.0], [2.0, 0.0, 2.0], &json!({})),
    ]);
    let scale = |direction: Space| {
        edit(json!({
            "do": "transform", "ids": [id(1), id(2)],
            "by": { "kind": "scale", "centre": [0, 0, 0], "direction": direction, "factor": 2.0 }
        }))
    };
    s.apply(&[scale([1.0, 0.0, 0.0])]).unwrap();
    assert_eq!(member(&s, 1).start, [2.0, 1.0]);
    assert_eq!(member(&s, 1).height(), 3.0);
    assert_eq!(member(&s, 2).ends(), [[0.0, 0.0, 1.0], [4.0, 0.0, 2.0]]);
    s.apply(&[scale([0.0, 0.0, 1.0])]).unwrap();
    assert_eq!(member(&s, 1).ends(), [[2.0, 1.0, 2.0], [2.0, 1.0, 8.0]]);
    assert_eq!(member(&s, 2).ends(), [[0.0, 0.0, 2.0], [4.0, 0.0, 4.0]]);
    let c = shape(&s, 2);
    assert!(near(c.volume, 0.125 * 20.0_f64.sqrt()));
}

#[test]
fn control_points_move_ends_and_arrows_only_stretch() {
    let mut s = made(&[
        column(1, [0.0, 0.0, 0.0], &json!({})),
        beam(2, [0.0, 0.0, 3.0], [4.0, 0.0, 0.0], &json!({})),
    ]);
    let drag = |what: &str, n: u128, end: &str, to: Space| {
        edit(json!({ "do": what, "id": id(n), "end": end, "to": to }))
    };
    s.apply(&[
        drag("move_member_end", 1, "start", [2.0, 3.0, 1.0]),
        drag("stretch_member", 1, "end", [9.0, 9.0, 5.5]),
    ])
    .unwrap();
    assert_eq!(member(&s, 1).ends(), [[2.0, 3.0, 1.0], [2.0, 3.0, 5.5]]);
    // The cursor is beside the line, at 10 m from the start as the line runs.
    let to = [8.0 + 3.0, 1.0, -3.0 + 4.0];
    s.apply(&[drag("stretch_member", 2, "end", to)]).unwrap();
    let ends = member(&s, 2).ends();
    assert!(near(ends[1][0], 8.0) && near(ends[1][1], 0.0) && near(ends[1][2], -3.0));
    assert_eq!(ends[0], [0.0, 0.0, 3.0]);
    let past = drag("stretch_member", 2, "start", [9.0, 0.0, -4.0]);
    assert!(refused(&mut s, &past).contains("past its other end"));
    let onto = drag("move_member_end", 2, "end", [0.0, 0.0, 3.0]);
    assert!(refused(&mut s, &onto).contains("too short"));
    assert!(refused(&mut s, &change(2, &json!({ "height": 3.0 }))).contains("no setting"));
}

#[test]
fn one_object_can_have_its_own_size() {
    let mut s = made(&[
        column(1, [0.0, 0.0, 0.0], &json!({})),
        column(
            2,
            [5.0, 0.0, 0.0],
            &json!({ "width": 0.5, "depth": 0.2, "height": 4.0 }),
        ),
    ]);
    assert_reach(&s, 2, [4.75, -0.1, 0.0], [5.25, 0.1, 4.0], "its own");
    let mut larger = json!(MemberKind::Column.starting_styles()[0]);
    larger["profile"]["width"] = json!(0.4);
    larger["height"] = json!(5.0);
    s.apply(&[edit(json!({
        "do": "change_profile_style", "name": larger["name"], "style": larger
    }))])
    .unwrap();
    assert_reach(&s, 1, [-0.2, -0.15, 0.0], [0.2, 0.15, 5.0], "of the style");
    assert_reach(&s, 2, [4.75, -0.1, 0.0], [5.25, 0.1, 4.0], "still its own");
    let zero = change(2, &json!({ "width": 0.0 }));
    assert!(refused(&mut s, &zero).contains("more than zero"));
    assert!(!refused(&mut s, &change(2, &json!({ "width": 9.0 }))).is_empty());
    s.apply(&[change(
        2,
        &json!({ "width": null, "depth": null, "height": null }),
    )])
    .unwrap();
    assert_reach(
        &s,
        2,
        [4.8, -0.15, 0.0],
        [5.2, 0.15, 5.0],
        "the style's again",
    );
}

#[test]
fn impossible_sizes_are_refused_with_the_reason() {
    let mut s = session();
    let mut thick = style("beam", "Thick", "rect_hollow");
    thick["profile"]["wall_thickness"] = json!(0.11);
    let message = refused(&mut s, &add_style(&thick));
    assert_eq!(message, "The wall thickness is too large for the profile.");
    let mut flanges = style("column", "Flanges", "i_section");
    flanges["profile"]["depth"] = json!(0.03);
    let message = refused(&mut s, &add_style(&flanges));
    assert_eq!(message, "Flanges or web do not fit in the profile.");
    let mut wood = style("beam", "Wood", "rectangle");
    wood["material"] = json!("cheese");
    assert!(refused(&mut s, &add_style(&wood)).contains("cheese"));
    let mut flat = style("column", "Flat", "rectangle");
    flat.as_object_mut().unwrap().remove("height");
    assert!(refused(&mut s, &add_style(&flat)).contains("needs a height"));
    // One of a kind can have the name of one of the other kind.
    s.apply(&[
        add_style(&style("beam", "Same", "circle")),
        add_style(&style("column", "Same", "circle")),
        beam(1, [0.0; 3], [1.0, 0.0, 0.0], &json!({ "style": "Same" })),
    ])
    .unwrap();
    let delete = |of: &str, name: &str| {
        edit(json!({ "do": "delete_profile_style", "of": of, "name": name }))
    };
    assert!(refused(&mut s, &delete("beam", "Same")).contains("because a beam uses it"));
    let first = delete("column", "Concrete 300 x 300 mm");
    assert!(refused(&mut s, &first).contains("Its sizes can be changed"));
    s.apply(&[delete("column", "Same")]).unwrap();
    assert_eq!(s.model().column_styles.len(), 1);
}

#[test]
fn levels_take_columns_and_beams_along() {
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
    let two = level(
        &two,
        json!({ "do": "change_level", "id": id(2), "linked": true }),
    );
    let two = level(
        &two,
        json!({ "do": "change_level", "id": id(50), "linked": true }),
    );
    let mut s = made(&[
        column(1, [0.0; 3], &json!({})),
        column(2, [1.0, 0.0, 0.0], &json!({ "height": 2.0 })),
        column(3, [2.0, 0.0, 3.0], &json!({ "link_to_level": false })),
        beam(4, [0.0, 0.0, 4.0], [4.0, 0.0, 3.5], &json!({})),
    ]);
    let higher = level(
        &two,
        json!({ "do": "change_level", "id": id(50), "elevation": 3.4, "linked": true }),
    );
    s.apply(&[Edit::FollowLevels {
        before: two,
        after: higher,
    }])
    .unwrap();
    assert!(near(member(&s, 1).height(), 3.4), "as high as its level");
    assert!(near(member(&s, 2).height(), 2.0));
    assert!(near(member(&s, 3).settings.elevation, 3.0));
    let ends = member(&s, 4).ends();
    assert!(near(ends[0][2], 4.4) && near(ends[1][2], 3.9), "{ends:?}");
}

#[test]
fn another_unit_changes_the_size_and_going_back_restores_it() {
    let mut s = made(&samples());
    let ids: Vec<_> = s.model().members.keys().copied().collect();
    let before = s.model().clone();
    let old = s.shapes(&ids).unwrap().members;
    let unit = |factor: f64| edit(json!({ "do": "change_unit", "ids": ids, "factor": factor }));
    let changes = s.apply(&[unit(1000.0)]).unwrap();
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    for (old, new) in old.iter().zip(&changes.members) {
        assert!((new.volume / old.volume / 1e9 - 1.0).abs() < 1e-9);
        assert_eq!(new.scale, 1000.0);
        let larger: Vec<Space> = corners(old).iter().map(|p| p.map(|v| v * 1e3)).collect();
        let found = corners(new);
        for (a, b) in found.iter().zip(&larger) {
            assert!((0..3).all(|i| (a[i] - b[i]).abs() < 1e-3), "{a:?} {b:?}");
        }
    }
    s.apply(&[unit(0.001)]).unwrap();
    for (id, old) in &before.members {
        let now = &s.model().members[id];
        assert_eq!(now.scale, 1.0);
        assert!((0..3).all(|i| near(now.ends()[0][i], old.ends()[0][i])));
    }
}

#[test]
fn beams_of_one_style_join_where_they_meet() {
    let line =
        |n, a: [f64; 2], b: [f64; 2], z: f64| beam(n, [a[0], a[1], z], [b[0], b[1], z], &json!({}));
    let mut s = made(&[
        line(1, [0.0, 0.0], [4.0, 0.0], 3.0),
        // It goes on, it ends on the first one, and it crosses the second.
        line(2, [4.0, 0.0], [8.0, 0.0], 3.0),
        line(3, [2.0, 0.0], [2.0, 4.0], 3.0),
        line(4, [6.0, -2.0], [6.0, 2.0], 3.0),
        // Lower, beside it, and another style.
        line(5, [0.0, 0.0], [4.0, 0.0], 2.0),
        line(6, [0.0, 1.0], [1.0, 1.0], 3.0),
        beam(
            7,
            [1.0, 0.0, 3.0],
            [1.0, -3.0, 3.0],
            &json!({ "style": "IPE 270" }),
        ),
    ]);
    let pairs = |s: &Session| -> Vec<[u128; 2]> {
        s.joints()
            .iter()
            .map(|j| j.walls.map(|i| i.as_u128()))
            .collect()
    };
    assert_eq!(pairs(&s), [[1, 2], [1, 3], [2, 4]]);
    s.apply(&[edit(json!({
        "do": "transform", "ids": [id(3)], "by": { "kind": "move", "by": [0.0, 0.2, 0.0] }
    }))])
    .unwrap();
    assert_eq!(pairs(&s), [[1, 2], [2, 4]]);
}

#[test]
fn a_plan_shows_the_beams_above_its_cut() {
    let s = made(&[
        beam(1, [0.0, 0.0, 3.0], [4.0, 0.0, 3.0], &json!({})),
        beam(2, [0.0, 1.0, 6.0], [4.0, 1.0, 6.0], &json!({})),
        beam(
            3,
            [0.0, 2.0, 0.0],
            [4.0, 2.0, 3.0],
            &json!({ "alignment": "top_centre" }),
        ),
        beam(4, [0.0, 3.0, 1.4], [4.0, 3.0, 1.4], &json!({})),
        beam(
            5,
            [0.0, 4.0, 3.0],
            [4.0, 4.0, 3.0],
            &json!({ "alignment": "bottom_centre" }),
        ),
        column(6, [9.0, 9.0, 2.0], &json!({})),
    ]);
    let ids = |top| -> Vec<u128> {
        let all = s.overhead(1.2, top);
        all.iter().map(|o| o.id.as_u128()).collect()
    };
    assert_eq!(ids(Some(3.0)), [1, 3], "up to the next level");
    assert_eq!(ids(None), [1, 2, 3, 5], "without a next level");
    let all = s.overhead(1.2, Some(3.0));
    assert_eq!(all[0].lines, [vec![[0.0, 0.0, 3.0], [4.0, 0.0, 3.0]]]);
    let sloping = &all[1].lines[0];
    // At a slope of 3 in 4, half a metre of depth is 0.625 m straight down.
    assert!(near(sloping[0][2], 1.825), "{sloping:?}");
    assert_eq!(sloping[1], [4.0, 2.0, 3.0]);
}

#[test]
fn a_saved_model_comes_back_the_same() {
    let s = made(&samples());
    let members: Vec<&Member> = s.model().members.values().collect();
    let styles = json!({ "version": 1, "styles": s.model().beam_styles });
    let file = edit(json!({ "do": "restore", "members": members, "beam_styles": styles }));
    let mut other = session();
    let loaded = other.load_all(&file).unwrap();
    assert!(loaded.problems.is_empty());
    assert_eq!(other.model(), s.model());
    // Without the list, the styles come from the objects.
    let mut third = session();
    let file = edit(json!({ "do": "restore", "members": members }));
    third.load_all(&file).unwrap();
    assert_eq!(third.model(), s.model());
    let mut newer = json!(members[0]);
    newer["version"] = json!(curvalite_core::versions::reads::MEMBER + 1);
    let file = edit(json!({ "do": "restore", "members": [newer] }));
    assert!(
        third
            .load_all(&file)
            .unwrap_err()
            .0
            .contains("newer version")
    );
}

#[test]
fn copies_are_their_own_objects_and_can_be_deleted() {
    let mut s = made(&[column(1, [0.0; 3], &json!({ "name": "A" }))]);
    s.apply(&[edit(json!({
        "do": "copy", "ids": [[id(1), id(2)]], "by": { "kind": "move", "by": [3, 0, 0] }
    }))])
    .unwrap();
    assert_eq!(member(&s, 2).start, [3.0, 0.0]);
    assert_eq!(member(&s, 2).settings.name, "A");
    let gone = s
        .apply(&[edit(json!({ "do": "delete", "ids": [id(1)] }))])
        .unwrap();
    assert_eq!(gone.removed, [id(1)]);
    assert_eq!(s.model().members.len(), 1);
}
