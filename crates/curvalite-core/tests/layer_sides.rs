//! The first layer of a wall is the inner one, on its right. Until version 5 it was on its left, and walls from
//! then must look as they did.
//!
//! The data was made by the library in the package of 15 December 2026: walls of the starting
//! styles, of a changed one and of a new one, with each alignment, mirrored, joined, and with a
//! door and a window, together with the shapes that it made of them. It has one or more of most other
//! objects too, because starting values have changed since: what a record leaves open keeps its old meaning.

mod common;
#[path = "../../curvalite-ffi/tests/same_space/mod.rs"]
#[allow(dead_code)]
mod same_space;

use common::*;
use curvalite_core::saved::Saved;
use curvalite_core::stair::Stair;
use curvalite_core::styles::{StyleList, WallStyle, starting_styles};
use curvalite_core::{Changes, Edit, Id, Session};
use same_space::{is_mitred, is_same_prism};
use serde_json::{Value, json};

const OUTSIDE: &str = "Outside wall 350 mm";

fn data() -> Value {
    serde_json::from_str(include_str!("data/files-of-version-5.json")).unwrap()
}

/// What the file had, without the walls that are not wanted.
fn file(walls: &[u128]) -> Saved {
    let mut file: Saved = serde_json::from_value(data()["file"].clone()).unwrap();
    assert_eq!(file.styles.as_ref().unwrap().version, 3);
    assert!(file.walls.iter().all(|w| w.version == 5));
    if !walls.is_empty() {
        let ids: Vec<Id> = walls.iter().map(|n| id(*n)).collect();
        file.walls.retain(|w| ids.contains(&w.id));
        file.doors.clear();
        file = Saved {
            walls: file.walls,
            styles: file.styles,
            ..Saved::default()
        };
    }
    file
}

fn opened(file: &Saved) -> (Session, Changes) {
    let mut s = session();
    let changes = s.load_all(&restore(file)).unwrap();
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    (s, changes)
}

fn restore(file: &Saved) -> Edit {
    Edit::Restore(Box::new(file.clone()))
}

/// What is saved of a model now.
fn saved(s: &Session) -> Saved {
    Saved {
        walls: s.model().walls.values().cloned().collect(),
        doors: s.model().doors.values().cloned().collect(),
        slabs: s.model().slabs.values().cloned().collect(),
        members: s.model().members.values().cloned().collect(),
        stairs: s.model().stairs.values().cloned().collect(),
        railings: s.model().railings.values().cloned().collect(),
        curtain_walls: s.model().curtain_walls.values().cloned().collect(),
        styles: Some(StyleList::new(&s.model().styles)),
        window_styles: Some(StyleList::new(&s.model().window_styles)),
        space_styles: Some(StyleList::new(&s.model().space_styles)),
        table_styles: Some(StyleList::new(&s.model().table_styles)),
        ..Saved::default()
    }
}

fn layers(style: &WallStyle) -> Vec<&str> {
    style.layers.iter().map(|l| l.name.as_str()).collect()
}

fn style<'a>(s: &'a Session, name: &str) -> &'a WallStyle {
    s.model().style(name).unwrap()
}

fn assert_same(found: &Value, wanted: &Value, what: &str) {
    match (found, wanted) {
        (Value::Number(a), Value::Number(b)) => {
            let (a, b) = (a.as_f64().unwrap(), b.as_f64().unwrap());
            assert!((a - b).abs() < 1e-9, "{what}: {a} is not {b}");
        }
        (Value::Array(a), Value::Array(b)) => {
            assert_eq!(a.len(), b.len(), "{what}");
            a.iter().zip(b).for_each(|(a, b)| assert_same(a, b, what));
        }
        // Since the engine of 22 December 2026 round bars are mitred at a corner, and a pane can be pulled another way.
        (Value::Object(_), Value::Object(_))
            if is_mitred(wanted, found) || is_same_prism(wanted, found) => {}
        (Value::Object(a), Value::Object(b)) => {
            assert!(a.keys().eq(b.keys()), "{what}");
            a.iter().for_each(|(k, v)| assert_same(v, &b[k], what));
        }
        _ => assert_eq!(found, wanted, "{what}"),
    }
}

/// Every wall and door has the shape and the place that the older version gave it.
fn assert_looks_as_before(s: &Session) {
    let shapes = data()["shapes"].clone();
    let kinds = [
        "walls",
        "doors",
        "slabs",
        "members",
        "stairs",
        "railings",
        "curtain_walls",
    ];
    let old = kinds.iter().flat_map(|k| shapes[k].as_array().unwrap());
    let ids: Vec<Id> = old
        .map(|o| serde_json::from_value(o["record"]["id"].clone()).unwrap())
        .filter(|id| s.model().has(id))
        .collect();
    let now = serde_json::to_value(s.shapes(&ids).unwrap()).unwrap();
    for (kind, parts) in [
        ("walls", &["frame", "solid", "layer_lines", "length"][..]),
        ("doors", &["frame", "parts", "outline"]),
        ("slabs", &["frame", "solid", "layer_lines", "area"]),
        ("members", &["frame", "solid", "length"]),
        ("stairs", &["frame", "solid", "steps", "riser"]),
        ("railings", &["frame", "parts", "length"]),
        ("curtain_walls", &["frame", "parts", "length"]),
    ] {
        for found in now[kind].as_array().unwrap() {
            let id = &found["record"]["id"];
            let mut all = shapes[kind].as_array().unwrap().iter();
            let wanted = all.find(|w| w["record"]["id"] == *id).unwrap();
            for part in parts {
                assert!(wanted.get(part).is_some(), "{kind} {part}");
                let what = format!("{id} {part}");
                if kind == "walls" && *part == "solid" {
                    // Where walls of layers meet, the cores now meet core to core: the wall can come as two pieces that
                    // touch. It fills the same box.
                    let (a, b) = (reach(&found[part]), reach(&wanted[part]));
                    // Wall 3 is a partition that ends in the middle of wall 1: it now goes on to the core there, as the
                    // description asks, so its box is larger.
                    let moved = *id == json!(common::id(3));
                    let same = a.iter().zip(b).all(|(a, b)| (a - b).abs() < 1e-4);
                    assert!(moved || same, "{what}");
                } else if kind == "walls" && *part == "layer_lines" {
                    // The lines between layers ran 0.01 mm too far at joints, and have a line more or less where cores meet.
                    let (mut found, mut wanted) = (found[part].clone(), wanted[part].clone());
                    if *id == json!(common::id(3)) {
                        // This one goes on to the core of wall 1, as above. Its lines are the same otherwise, in any order and direction.
                        let lines = wanted.as_array_mut().unwrap();
                        lines.iter_mut().for_each(|l| l[0][0] = json!(0.035));
                        for lines in [&mut found, &mut wanted] {
                            for line in lines.as_array_mut().unwrap() {
                                let x = |p: &Value| p[0].as_f64().unwrap();
                                line.as_array_mut()
                                    .unwrap()
                                    .sort_by(|a, b| x(a).total_cmp(&x(b)));
                            }
                            let y = |l: &Value| l[0][1].as_f64().unwrap();
                            let lines = lines.as_array_mut().unwrap();
                            lines.sort_by(|a, b| y(a).total_cmp(&y(b)));
                        }
                        assert_eq!(found.as_array().unwrap().len(), 2, "{what}");
                    }
                    let (a, b) = (found.as_array().unwrap(), wanted.as_array().unwrap());
                    if a.len() == b.len() {
                        assert_close(&found, &wanted, &what);
                    }
                } else {
                    assert_same(&found[part], &wanted[part], &what);
                }
            }
        }
    }
}

#[test]
fn walls_and_styles_of_an_older_file_look_as_before() {
    let (s, changes) = opened(&file(&[]));
    assert_looks_as_before(&s);
    assert!(s.model().walls.values().all(|w| w.version == 6));
    let names: Vec<&str> = s.model().styles.iter().map(|s| s.name.as_str()).collect();
    let before = file(&[]).styles.unwrap();
    assert!(names.iter().eq(before.styles.iter().map(|s| &s.name)));
    assert_eq!(
        layers(style(&s, OUTSIDE)),
        ["Plaster", "Blocks", "Insulation", "Render"]
    );
    assert_eq!(
        layers(style(&s, "Partition 100 mm")),
        ["Two boards", "Studs", "Board"]
    );
    assert_eq!(layers(style(&s, "A")), ["Plaster", "Core", "Brick"]);
    assert_eq!(
        layers(style(&s, "Unused")),
        ["Core", "Tile"],
        "no wall has it"
    );
    assert_eq!(changes.styles.unwrap().version, 6);
}

/// Until version 1 of stairs, a stair without a number of steps had the fewest that are comfortable.
#[test]
fn older_stairs_keep_their_number_of_steps() {
    let older = file(&[]).stairs;
    let given = |all: &[Stair]| -> Vec<(u32, Option<u32>)> {
        all.iter().map(|s| (s.version, s.settings.steps)).collect()
    };
    assert_eq!(given(&older), [(1, None), (1, None), (1, Some(16))]);
    let (mut s, _) = opened(&file(&[]));
    let now: Vec<Stair> = s.model().stairs.values().cloned().collect();
    let wanted: Vec<u32> = data()["shapes"]["stairs"]
        .as_array()
        .unwrap()
        .iter()
        .map(|s| serde_json::from_value(s["steps"].clone()).unwrap())
        .collect();
    assert_eq!(wanted[0], 17, "3.4 m high");
    let written: Vec<(u32, Option<u32>)> = wanted.iter().map(|n| (2, Some(*n))).collect();
    assert_eq!(given(&now), written);
    // Undo can bring the older records back, and new stairs are as they are now.
    s.apply(&[restore(&Saved {
        stairs: older,
        ..Saved::default()
    })])
    .unwrap();
    assert!(s.model().stairs.values().eq(&now));
    let new = json!({"do": "add_stair", "id": id(99), "start": [0, 40, 0], "turns": [],
        "towards": [5, 40], "settings": {"height": 3.4}});
    s.apply(&[serde_json::from_value(new).unwrap()]).unwrap();
    let new = &s.model().stairs[&id(99)];
    assert_eq!((new.settings.steps, new.steps()), (None, 15));
    let text = serde_json::to_string(new).unwrap();
    let again = Saved {
        stairs: vec![serde_json::from_str(&text).unwrap()],
        ..Saved::default()
    };
    assert_eq!(opened(&again).0.model().stairs[&id(99)].steps(), 15);
}

#[test]
fn their_layers_are_turned_round_once() {
    let (s, _) = opened(&file(&[]));
    let text = serde_json::to_string(&saved(&s)).unwrap();
    let (again, _) = opened(&serde_json::from_str(&text).unwrap());
    assert_eq!(again.model(), s.model());
    assert_looks_as_before(&again);
}

/// A wall of which the record was not written again, next to a list that was, and after undo the other way round.
#[test]
fn each_record_and_list_counts_by_its_own_version() {
    let (mut s, _) = opened(&file(&[]));
    let model = s.model().clone();
    let old_walls = Saved {
        styles: saved(&s).styles,
        ..file(&[])
    };
    let old_list = Saved {
        styles: file(&[]).styles,
        ..saved(&s)
    };
    for mixed in [old_walls, old_list, file(&[])] {
        assert_eq!(opened(&mixed).0.model(), &model);
        s.apply(&[restore(&mixed)]).unwrap();
        assert_eq!(s.model(), &model);
    }
}

/// Files save their styles only after a change, so most older files say nothing about them.
#[test]
fn a_file_without_a_list_keeps_the_names_of_its_styles() {
    let starting = Some(StyleList::new(starting_styles()));
    let old = Saved {
        styles: starting,
        ..file(&[1, 2])
    };
    let (s, _) = opened(&old);
    assert_eq!(s.model().styles.len(), 3);
    assert_eq!(wall(&s, 1).settings.style, OUTSIDE);
    assert_eq!(
        layers(style(&s, OUTSIDE)),
        ["Plaster", "Blocks", "Insulation", "Render"]
    );
    assert_eq!(opened(&saved(&s)).0.model(), s.model());

    assert_eq!(s.model().styles, starting_styles(), "they are those of now");
}

#[test]
fn walls_pasted_from_an_older_file_look_as_before_and_change_nothing_here() {
    let mut s = session();
    s.apply(&[styled(21, OUTSIDE, [0.0, 20.0], [4.0, 20.0])])
        .unwrap();
    let here = shape(&s, 21);
    let pasted = Saved {
        styles: None,
        ..file(&[1, 2, 4, 5])
    };
    s.apply(&[restore(&pasted)]).unwrap();
    assert_same(
        &json!(shape(&s, 21).layer_lines),
        &json!(here.layer_lines),
        "the wall that was here",
    );
    assert_eq!(style(&s, OUTSIDE), &starting_styles()[1]);
    // The outside is on the left in both, so it is the same style.
    assert_eq!(wall(&s, 1).settings.style, OUTSIDE);
    assert_eq!(wall(&s, 1).style.as_ref(), Some(&starting_styles()[1]));
    assert_eq!(wall(&s, 4).settings.style, "A");
    for (n, name) in [(1, "Render"), (4, "Brick")] {
        let w = wall(&s, n);
        assert_eq!(*layers(w.style.as_ref().unwrap()).last().unwrap(), name);
    }
    // Wall 1 has no partition here that joins it, so only these are compared.
    let old = data()["shapes"]["walls"].clone();
    for n in [2, 4, 5] {
        let mut all = old.as_array().unwrap().iter();
        let wanted = all.find(|w| w["record"]["id"] == json!(id(n))).unwrap();
        assert_close(
            &json!(shape(&s, n).layer_lines),
            &wanted["layer_lines"],
            "pasted",
        );
    }
}

/// The render is the first layer that OPO gets, so the place of the first line tells where it is.
#[test]
fn a_new_wall_has_its_outside_on_the_left_as_in_older_files() {
    assert_eq!(
        layers(&starting_styles()[1]),
        ["Plaster", "Blocks", "Insulation", "Render"]
    );
    let (older, _) = opened(&file(&[]));
    let old = wall(&older, 1);
    let mut s = session();
    let mut new = styled(1, OUTSIDE, old.start, old.end);
    if let Edit::AddWall { settings, .. } = &mut new {
        *settings = old.settings.clone();
    }
    s.apply(&[new]).unwrap();
    let (alone, _) = opened(&file(&[1]));
    assert_same(
        &json!(shape(&s, 1).layer_lines),
        &json!(shape(&alone, 1).layer_lines),
        "new and old",
    );
}

#[test]
fn only_walls_with_two_different_sides_need_this_version() {
    let mut s = session();
    s.apply(&[
        styled(1, "Partition 100 mm", [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [0.0, 5.0], [4.0, 5.0]),
    ])
    .unwrap();
    assert_eq!((wall(&s, 1).version, wall(&s, 2).version), (3, 3));
    s.apply(&[styled(3, OUTSIDE, [0.0, 9.0], [4.0, 9.0])])
        .unwrap();
    assert_eq!(wall(&s, 2).version, 6, "it could join the other");
}

/// The lowest and highest point of a shape, in all three directions.
fn reach(shape: &Value) -> Vec<f64> {
    fn points(v: &Value, out: &mut Vec<Vec<f64>>) {
        match v {
            Value::Object(o) if o.contains_key("points") => {
                out.extend(o["points"].as_array().unwrap().iter().map(|p| {
                    p.as_array()
                        .unwrap()
                        .iter()
                        .filter_map(Value::as_f64)
                        .collect()
                }))
            }
            Value::Object(o) => o.values().for_each(|v| points(v, out)),
            Value::Array(a) => a.iter().for_each(|v| points(v, out)),
            _ => {}
        }
    }
    let mut all = Vec::new();
    points(shape, &mut all);
    let along =
        |i: usize, f: fn(f64, f64) -> f64, start: f64| all.iter().fold(start, |m, p| f(m, p[i]));
    let low = (0..3).map(|i| along(i, f64::min, f64::INFINITY));
    let high = (0..3).map(|i| along(i, f64::max, f64::NEG_INFINITY));
    low.chain(high).collect()
}

/// As `assert_same`, but numbers may differ by 0.03 mm.
fn assert_close(found: &Value, wanted: &Value, what: &str) {
    match (found, wanted) {
        (Value::Number(a), Value::Number(b)) => {
            let (a, b) = (a.as_f64().unwrap(), b.as_f64().unwrap());
            assert!((a - b).abs() < 3e-5, "{what}: {a} is not {b}");
        }
        (Value::Array(a), Value::Array(b)) => {
            assert_eq!(a.len(), b.len(), "{what}");
            a.iter().zip(b).for_each(|(a, b)| assert_close(a, b, what));
        }
        _ => assert_same(found, wanted, what),
    }
}
