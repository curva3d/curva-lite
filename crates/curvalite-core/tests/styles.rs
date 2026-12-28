//! Wall styles and the lines between their layers, as docs/behaviour/03-layered-walls.md says.

mod common;

use common::*;
use curvalite_core::model::{End, Horizontal, Side};
use curvalite_core::plan::{Point, distance, offset};
use curvalite_core::saved::Saved;
use curvalite_core::styles::{Layer, LayerKind, StyleList, WALL_STYLE, WallStyle, starting_styles};
use curvalite_core::{Edit, Id, Session, Transform};
use serde_json::json;

const OUTSIDE: &str = "Outside wall 350 mm";
const PARTITION: &str = "Partition 100 mm";

fn drawn(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn style(name: &str, layers: &[(f64, LayerKind)]) -> WallStyle {
    WallStyle {
        name: name.into(),
        height: 2.7,
        layers: layers
            .iter()
            .map(|&(thickness, kind)| Layer {
                name: "Layer".into(),
                thickness,
                kind,
                attributes: std::collections::BTreeMap::new(),
                wrap: curvalite_core::styles::Wrap::None,
                function: Default::default(),
            })
            .collect(),
        attributes: curvalite_core::attributes::StyleAttributes::default(),
        grasshopper: None,
    }
}

/// 10 mm of finish, 100 mm of core and 20 mm of finish.
fn three(name: &str) -> WallStyle {
    use LayerKind::{Core, Finish};
    style(name, &[(0.01, Finish), (0.1, Core), (0.02, Finish)])
}

fn names(s: &Session) -> Vec<&str> {
    s.model().styles.iter().map(|s| s.name.as_str()).collect()
}

fn settings(v: &serde_json::Value) -> serde_json::Map<String, serde_json::Value> {
    v.as_object().unwrap().clone()
}

/// The layer lines of a wall in the world, each with the end of the lowest x (then y) first.
fn lines(s: &Session, n: u128) -> Vec<[Point; 2]> {
    let w = shape(s, n);
    let place = |p: &[f64; 3]| {
        let o = w.frame.origin;
        offset([o[0], o[1]], w.frame.x_axis, p[0], p[1]).map(|v| (v * 1e4).round() / 1e4)
    };
    let mut out: Vec<[Point; 2]> = w
        .layer_lines
        .iter()
        .map(|l| {
            let mut ends = [place(&l[0]), place(&l[1])];
            ends.sort_by(|a, b| a.partial_cmp(b).unwrap());
            ends
        })
        .collect();
    out.sort_by(|a, b| a.partial_cmp(b).unwrap());
    out
}

fn assert_lines(s: &Session, n: u128, wanted: &[[Point; 2]]) {
    let found = lines(s, n);
    let same = |a: &[Point; 2], b: &[Point; 2]| (0..2).all(|i| distance(a[i], b[i]) < 2e-4);
    assert_eq!(found.len(), wanted.len(), "{found:?}");
    for w in wanted {
        assert!(
            found.iter().any(|f| same(f, w)),
            "{w:?} is not in {found:?}"
        );
    }
}

#[test]
fn a_file_starts_with_one_plain_and_two_layered_styles() {
    let s = session();
    assert_eq!(names(&s), [WALL_STYLE, OUTSIDE, PARTITION]);
    let thickness: Vec<f64> = starting_styles().iter().map(WallStyle::thickness).collect();
    for (found, wanted) in thickness.iter().zip([0.3, 0.35, 0.1]) {
        assert!((found - wanted).abs() < 1e-12);
    }
}

#[test]
fn a_wall_of_one_layer_is_as_it_was() {
    let s = drawn(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]);
    let w = shape(&s, 1);
    assert!(w.layer_lines.is_empty());
    assert_eq!(w.material, "concrete_block");
    let record = serde_json::to_value(&w.record).unwrap();
    assert!(record.get("style").is_none());
    assert_eq!(record["version"], 1);
}

#[test]
fn the_style_gives_the_thickness_and_the_first_layer_is_on_the_right() {
    let mut s = drawn(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])]);
    assert!((area(&shape(&s, 1)) - 4.0 * 0.35).abs() < 1e-6);
    let line = |y: f64| [[0.0, y], [4.0, y]];
    assert_lines(&s, 1, &[line(-0.165), line(0.035), line(0.155)]);
    for l in &shape(&s, 1).layer_lines {
        assert!(l.iter().all(|p| (p[2] - 2.7).abs() < 1e-9), "on top");
    }
    let end = Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: settings(&json!({"style": PARTITION, "height": 3.0})),
    };
    s.apply(&[end]).unwrap();
    assert!((area(&shape(&s, 1)) - 0.4).abs() < 1e-6);
    assert_lines(&s, 1, &[line(0.035), line(-0.035)]);
}

#[test]
fn an_unknown_style_is_refused() {
    let error = session()
        .apply(&[styled(1, "Straw", [0.0, 0.0], [4.0, 0.0])])
        .unwrap_err();
    assert!(error.0.contains("no wall style named “Straw”"));
}

#[test]
fn the_layers_run_round_a_corner() {
    let s = drawn(&[
        styled(1, PARTITION, [0.0, 0.0], [4.0, 0.0]),
        styled(2, PARTITION, [4.0, 0.0], [4.0, 3.0]),
    ]);
    let (a, b) = (0.035, -0.035);
    assert_lines(&s, 1, &[[[0.0, a], [4.0 - a, a]], [[0.0, b], [4.0 - b, b]]]);
    assert_lines(
        &s,
        2,
        &[
            [[4.0 - a, a], [4.0 - a, 3.0]],
            [[4.0 - b, b], [4.0 - b, 3.0]],
        ],
    );
}

/// The finishes run round outside the cores: 20 mm of one wall meets 10 mm of the other. How the
/// cores themselves meet is in layers.rs.
#[test]
fn the_finishes_run_round_a_corner_of_walls_with_opposite_layers() {
    let both = Edit::AddStyle { style: three("A") };
    let s = drawn(&[
        both,
        styled(1, "A", [0.0, 0.0], [4.0, 0.0]),
        styled(2, "A", [4.0, 3.0], [4.0, 0.0]),
    ]);
    // The core of the first wall runs through to the far face of the other core, which stops against it.
    assert_lines(
        &s,
        1,
        &[
            [[0.0, -0.055], [4.045, -0.055]],
            [[0.0, 0.045], [3.945, 0.045]],
        ],
    );
    assert_lines(
        &s,
        2,
        &[
            [[3.945, 0.045], [3.945, 3.0]],
            [[4.045, -0.055], [4.045, 3.0]],
        ],
    );
}

#[test]
fn a_door_interrupts_no_lines_and_an_opening_to_the_top_does() {
    let mut s = drawn(&[
        styled(1, PARTITION, [0.0, 0.0], [4.0, 0.0]),
        add_door(11, [2.0, 0.0]),
    ]);
    assert_eq!(openings(&s, 1), 1);
    assert_eq!(lines(&s, 1).len(), 2, "the wall goes on above the door");
    let low = Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: settings(&json!({"height": 1.9})),
    };
    s.apply(&[low]).unwrap();
    let width = door(&s, 11).size().0 / 2.0;
    let (l, r) = (2.0 - width, 2.0 + width);
    let halves = |y: f64| [[[0.0, y], [l, y]], [[r, y], [4.0, y]]];
    assert_lines(&s, 1, &[halves(0.035), halves(-0.035)].concat());
}

#[test]
fn the_preview_shows_the_layers() {
    let s = session();
    let p = s
        .preview(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    assert_eq!(p.objects[0].details.len(), 3);
}

#[test]
fn changing_a_style_changes_every_wall_that_has_it() {
    let mut s = drawn(&[
        styled(1, PARTITION, [0.0, 0.0], [4.0, 0.0]),
        styled(2, PARTITION, [0.0, 5.0], [4.0, 5.0]),
        add_wall(3, [0.0, 9.0], [4.0, 9.0]),
    ]);
    let c = s
        .apply(&[Edit::ChangeStyle {
            name: PARTITION.into(),
            style: three(" Thin "),
        }])
        .unwrap();
    let changed: Vec<bool> = c.walls.iter().map(|w| w.shape_changed).collect();
    assert_eq!(
        changed,
        [true, true, false],
        "the last one gets another version only"
    );
    assert_eq!(names(&s), [WALL_STYLE, OUTSIDE, "Thin"]);
    assert_eq!(c.styles.unwrap().styles[2].name, "Thin");
    for n in [1, 2] {
        assert_eq!(wall(&s, n).settings.style, "Thin");
        assert!((area(&shape(&s, n)) - 4.0 * 0.13).abs() < 1e-6);
    }
    // The first style can change its layers too, and then its walls need the new version.
    let mut generic = three(WALL_STYLE);
    generic.layers.truncate(1);
    s.apply(&[Edit::ChangeStyle {
        name: WALL_STYLE.into(),
        style: generic,
    }])
    .unwrap();
    assert!((area(&shape(&s, 3)) - 4.0 * 0.01).abs() < 1e-6);
    assert!(wall(&s, 3).style.is_some());
}

#[test]
fn a_style_that_cannot_be_used_changes_nothing() {
    let mut s = drawn(&[styled(1, PARTITION, [0.0, 0.0], [4.0, 0.0])]);
    let before = s.model().clone();
    let core = LayerKind::Core;
    let add = |style| Edit::AddStyle { style };
    let change = |name: &str, style| Edit::ChangeStyle {
        name: name.into(),
        style,
    };
    for (edit, reason) in [
        (add(style("  ", &[(0.1, core)])), "needs a name"),
        (add(style("A", &[])), "at least one layer"),
        (add(style("A", &[(0.0, core)])), "between 0.1 mm and 10 m"),
        (add(style("A", &[(f64::NAN, core)])), "between 0.1 mm"),
        (add(three("generic 300 MM")), "already a wall style"),
        (change(PARTITION, three(OUTSIDE)), "already a wall style"),
        (change(WALL_STYLE, three("B")), "keeps its name"),
        (change("Straw", three("B")), "no wall style named"),
        (
            Edit::DeleteStyle {
                name: PARTITION.into(),
            },
            "a wall uses it",
        ),
        (
            Edit::DeleteStyle {
                name: WALL_STYLE.into(),
            },
            "cannot be",
        ),
    ] {
        let error = s.apply(&[edit]).unwrap_err();
        assert!(error.0.contains(reason), "{error}");
        assert_eq!(s.model(), &before);
    }
    s.apply(&[
        Edit::DeleteStyle {
            name: OUTSIDE.into(),
        },
        change(PARTITION, three("PARTITION 100 mm")),
    ])
    .unwrap();
    assert_eq!(names(&s), [WALL_STYLE, "PARTITION 100 mm"]);
}

/// Version 2 knows one style only, so it must leave everything in such a model alone.
#[test]
fn a_model_with_another_style_needs_a_newer_version() {
    let mut s = drawn(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        Edit::AddStyle { style: three("A") },
    ]);
    assert_eq!(wall(&s, 1).version, 1, "no wall has the new style");
    s.apply(&[styled(2, "A", [0.0, 5.0], [4.0, 5.0])]).unwrap();
    assert_eq!((wall(&s, 1).version, wall(&s, 2).version), (6, 6));
    s.apply(&[Edit::Delete { ids: vec![id(2)] }]).unwrap();
    assert_eq!(wall(&s, 1).version, 1);
}

fn restore(walls: Vec<curvalite_core::Wall>, styles: Option<StyleList>) -> Edit {
    Edit::Restore(Box::new(Saved {
        walls,
        styles,
        ..Saved::default()
    }))
}

#[test]
fn a_saved_file_opens_with_its_styles() {
    let s = drawn(&[
        Edit::AddStyle { style: three("A") },
        styled(1, "A", [0.0, 0.0], [4.0, 0.0]),
    ]);
    let text = serde_json::to_string(&(
        s.model().walls.values().collect::<Vec<_>>(),
        StyleList::new(&s.model().styles),
    ))
    .unwrap();
    let (walls, styles) = serde_json::from_str(&text).unwrap();
    let mut opened = session();
    opened
        .load_with(walls, Vec::new(), Vec::new(), Some(styles))
        .unwrap();
    assert_eq!(opened.model(), s.model());
    assert_eq!(shape(&opened, 1).layer_lines, shape(&s, 1).layer_lines);
}

#[test]
fn undo_puts_back_the_style_and_its_walls() {
    let mut s = drawn(&[styled(1, PARTITION, [0.0, 0.0], [4.0, 0.0])]);
    let before = s.model().clone();
    s.apply(&[Edit::ChangeStyle {
        name: PARTITION.into(),
        style: three("A"),
    }])
    .unwrap();
    let walls = before.walls.values().cloned().collect();
    s.apply(&[restore(walls, Some(StyleList::new(&before.styles)))])
        .unwrap();
    assert_eq!(s.model(), &before);
}

#[test]
fn a_style_comes_along_with_its_walls_and_gets_a_number_where_its_name_is_taken() {
    let other = drawn(&[
        Edit::AddStyle { style: three("A") },
        styled(1, "A", [0.0, 0.0], [4.0, 0.0]),
        styled(2, "A", [0.0, 5.0], [4.0, 5.0]),
    ]);
    let walls: Vec<_> = other.model().walls.values().cloned().collect();
    let mut s = session();
    let c = s.apply(&[restore(walls.clone(), None)]).unwrap();
    assert_eq!(names(&s), [WALL_STYLE, OUTSIDE, PARTITION, "A"]);
    assert!(c.styles.is_some(), "the list is saved");
    let again = s.apply(&[restore(walls.clone(), None)]).unwrap();
    assert!(again.styles.is_none());

    // This file has another style named A, and one named A 2.
    let mut s = drawn(&[
        Edit::AddStyle {
            style: style("a", &[(0.2, LayerKind::Core)]),
        },
        Edit::AddStyle {
            style: style("A 2", &[(0.2, LayerKind::Core)]),
        },
    ]);
    s.apply(&[restore(walls, None)]).unwrap();
    assert_eq!(names(&s)[3..], ["a", "A 2", "A 3"]);
    for n in [1, 2] {
        assert_eq!(wall(&s, n).settings.style, "A 3");
        assert!((area(&shape(&s, n)) - 4.0 * 0.13).abs() < 1e-6);
    }
}

#[test]
fn damaged_styles_are_left_out_and_the_first_one_is_always_there() {
    let list = StyleList {
        version: 6,
        styles: vec![style("Bad", &[]), three("A"), three("a")],
    };
    let mut s = session();
    s.load_with(Vec::new(), Vec::new(), Vec::new(), Some(list.clone()))
        .unwrap();
    assert_eq!(names(&s), [WALL_STYLE, "A"]);
    let newer = StyleList {
        version: <WallStyle as curvalite_core::styles::Style>::V016 + 1,
        ..list
    };
    let error = s
        .load_with(Vec::new(), Vec::new(), Vec::new(), Some(newer))
        .unwrap_err();
    assert!(error.0.contains("newer version"));
}

/// The places of the layers in the mirror image, with the door still the same one.
#[test]
fn the_mirror_image_has_its_layers_the_other_way_round() {
    let mut s = drawn(&[
        Edit::AddStyle { style: three("A") },
        styled(1, "A", [0.0, 1.0], [4.0, 1.0]),
        add_door(11, [1.0, 1.0]),
    ]);
    let ids: Vec<Id> = vec![id(1)];
    let before = (wall(&s, 1), door(&s, 11));
    let mirror = Edit::Transform {
        ids,
        by: Transform::Mirror {
            point: [0.0, 0.0],
            direction: [1.0, 0.0],
        },
    };
    let found = lines(&s, 1);
    s.apply(std::slice::from_ref(&mirror)).unwrap();
    let wanted: Vec<[Point; 2]> = found.iter().map(|l| l.map(|p| [p[0], -p[1]])).collect();
    assert_lines(&s, 1, &wanted);
    let d = door(&s, 11);
    assert!(distance([d.point[0], d.point[1]], [before.1.point[0], -1.0]) < 1e-9);
    // The line runs the other way now, so the start of the wall is at the other end of the door.
    assert_ne!(d.settings.hinge, before.1.settings.hinge);
    assert_eq!(d.settings.opens_to, before.1.settings.opens_to);
    s.apply(&[mirror]).unwrap();
    assert_eq!((wall(&s, 1), door(&s, 11)), before);
}

#[test]
fn a_turned_door_keeps_its_place() {
    use curvalite_core::rules::turn_door;
    let mut d = curvalite_core::DoorSettings {
        horizontal_alignment: Horizontal::Left,
        hinge: End::Start,
        opens_to: Side::Left,
        ..Default::default()
    };
    let before = d.clone();
    turn_door(&mut d);
    assert_eq!(
        (d.horizontal_alignment, d.hinge, d.opens_to),
        (Horizontal::Right, End::End, Side::Right)
    );
    turn_door(&mut d);
    assert_eq!(d, before);
}

#[test]
fn joints_and_crossings_have_lines_inside_their_own_wall_only() {
    for (start, end) in [([2.0, 0.0], [2.0, 3.0]), ([2.0, -2.0], [2.0, 2.0])] {
        let s = drawn(&[
            styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
            styled(2, PARTITION, start, end),
        ]);
        let first = lines(&s, 1);
        println!("{first:?}\n{:?}", lines(&s, 2));
        for (n, across, half) in [(1, 1, 0.175), (2, 0, 0.05)] {
            let middle = if n == 1 { 0.0 } else { 2.0 };
            for l in lines(&s, n) {
                let away = l.iter().map(|p| (p[across] - middle).abs());
                assert!(away.fold(0.0, f64::max) < half + 1e-4, "{n}: {l:?}");
            }
        }
    }
}

/// A style that cannot be used does not go from the list of a file without a word.
#[test]
fn a_damaged_style_of_a_file_is_left_out_with_a_message_that_names_it() {
    let mut s = session();
    let mut damaged = s.model().styles[0].clone();
    damaged.name = "Broken".into();
    damaged.height = -1.0;
    let list = StyleList::new(&[s.model().styles[0].clone(), damaged]);
    let loaded = s.load_with(vec![], vec![], vec![], Some(list)).unwrap();
    assert!(s.model().styles.iter().all(|style| style.name != "Broken"));
    let told: Vec<&String> = loaded.problems.iter().map(|p| &p.message).collect();
    assert!(
        told.len() == 1 && told[0].contains("wall style “Broken”"),
        "{told:?}"
    );
    // The message comes once.
    let plain = StyleList::new(&s.model().styles);
    let again = s.load_with(vec![], vec![], vec![], Some(plain)).unwrap();
    assert!(again.problems.is_empty(), "{:?}", again.problems);
}
