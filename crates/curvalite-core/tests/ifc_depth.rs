//! A door or a window in a written IFC file stands where it stands in the model, wherever it is in the depth of its
//! wall: at either face, in the middle, opening to either side, in a wall at an angle, on another alignment or mirrored.

mod common;

use common::step::Step;
use common::*;
use curvalite_core::ifc_export::IfcOptions;
use curvalite_core::preview::bounds;
use curvalite_core::{Edit, LevelList, Session};
use serde_json::{Value as Json, json};

fn edit(v: Json) -> Edit {
    serde_json::from_value(v).unwrap()
}

/// The corners of the box of a door or window in the model.
fn in_model(s: &Session) -> [[f64; 3]; 2] {
    let door = s.shapes(&[id(2)]).unwrap().doors.remove(0);
    let (x, o) = (door.frame.x_axis, door.frame.origin);
    let mut all = [[f64::INFINITY; 3], [f64::NEG_INFINITY; 3]];
    for part in &door.parts {
        let [low, high] = bounds(&part.body).unwrap();
        for corner in 0..8 {
            let p = [0, 1, 2].map(|i| {
                if corner >> i & 1 == 0 {
                    low[i]
                } else {
                    high[i]
                }
            });
            let p = p.map(|v| v * door.scale);
            let world = [
                o[0] + p[0] * x[0] - p[1] * x[1],
                o[1] + p[0] * x[1] + p[1] * x[0],
                o[2] + p[2],
            ];
            for i in 0..3 {
                all[0][i] = all[0][i].min(world[i]);
                all[1][i] = all[1][i].max(world[i]);
            }
        }
    }
    all
}

/// How far a box reaches across the wall, from the start of its line.
fn across(s: &Session, b: [[f64; 3]; 2]) -> [f64; 2] {
    let wall = &s.model().walls[&id(1)];
    let d = wall.direction();
    let at = |x: f64, y: f64| -(x - wall.start[0]) * d[1] + (y - wall.start[1]) * d[0];
    // The middle of the box and half its size across, for a wall at an angle too.
    let middle = at(
        f64::midpoint(b[0][0], b[1][0]),
        f64::midpoint(b[0][1], b[1][1]),
    );
    let half = ((b[1][0] - b[0][0]) * d[1].abs() + (b[1][1] - b[0][1]) * d[0].abs()) / 2.0;
    [middle - half, middle + half]
}

/// The two faces of the wall, the same way.
fn in_wall(s: &Session) -> [f64; 2] {
    let wall = &s.model().walls[&id(1)];
    let thickness = wall.thickness().unwrap();
    let middle = curvalite_core::rules::middle_of_wall(&wall.settings, thickness);
    [middle - thickness / 2.0, middle + thickness / 2.0]
}

/// The box of the door or window of the written file, and that of the hole in its wall.
fn in_file(s: &Session) -> [[[f64; 3]; 2]; 2] {
    let path = std::env::temp_dir().join(format!(
        "curvalite-depth-{}-{:?}.ifc",
        std::process::id(),
        std::thread::current().id()
    ));
    s.export_ifc(&LevelList::starting(), &IfcOptions::default(), &path)
        .unwrap();
    let file = Step::read(&std::fs::read_to_string(&path).unwrap());
    let _ = std::fs::remove_file(&path);
    let found = file.of("IFCDOOR").chain(file.of("IFCWINDOW")).next();
    let (hole, _) = file.of("IFCOPENINGELEMENT").next().unwrap();
    [file.bounds(found.unwrap().0), file.bounds(hole)]
}

struct Case {
    wall: ([f64; 2], [f64; 2]),
    aligned: &'static str,
    window: bool,
    settings: Json,
    mirrored: bool,
}

fn session_of(case: &Case) -> Session {
    let mut s = session();
    let (a, b) = case.wall;
    let middle = [f64::midpoint(a[0], b[0]), f64::midpoint(a[1], b[1])];
    let kind = if case.window { "window" } else { "door" };
    let mut settings = case.settings.clone();
    if case.window {
        settings["style"] = json!("One leaf");
        settings["width"] = json!(null);
        settings["height"] = json!(null);
    }
    s.apply(&[
        edit(json!({ "do": "add_wall", "id": id(1), "start": a, "end": b,
            "settings": { "alignment": case.aligned } })),
        edit(json!({ "do": "add_door", "id": id(2), "kind": kind,
            "at": [middle[0], middle[1], 0.0], "settings": settings })),
    ])
    .unwrap();
    if case.mirrored {
        s.apply(&[edit(json!({ "do": "transform", "ids": [id(1), id(2)],
            "by": { "kind": "mirror", "point": [1.0, 2.0], "direction": [1.0, 0.3] } }))])
            .unwrap();
    }
    s
}

/// Every way to place it, with a word for each.
fn cases() -> Vec<(String, Case)> {
    let mut all = Vec::new();
    for wall in [([0.0, 0.0], [5.0, 0.0]), ([1.0, 1.0], [-2.0, 5.0])] {
        for aligned in ["centre", "left", "right"] {
            for window in [false, true] {
                for alignment in ["exterior", "centre", "interior"] {
                    for (opens, hinge) in [("left", "start"), ("right", "start"), ("right", "end")]
                    {
                        for mirrored in [false, true] {
                            let settings = json!({ "alignment": alignment, "opens_to": opens, "hinge": hinge });
                            let name = format!(
                                "{wall:?} wall {aligned}, window {window}, {alignment} {opens} {hinge}, mirrored {mirrored}"
                            );
                            all.push((
                                name,
                                Case {
                                    wall,
                                    aligned,
                                    window,
                                    settings,
                                    mirrored,
                                },
                            ));
                        }
                    }
                }
            }
        }
    }
    all
}

#[test]
fn a_door_or_window_stands_in_the_depth_of_its_wall_as_in_the_model() {
    let mut wrong = Vec::new();
    for (name, case) in cases() {
        let s = session_of(&case);
        let (model, [file, hole]) = (in_model(&s), in_file(&s));
        let wall = in_wall(&s);
        // The hole goes right through the wall, wherever the door is in it.
        let through = across(&s, hole);
        if through[0] > wall[0] + 0.001 || through[1] < wall[1] - 0.001 {
            wrong.push(format!(
                "{name}: the hole {through:?} does not go through {wall:?}"
            ));
        }
        // Across the wall the file may reach further on one side, by the handle that OPO makes, but one side agrees.
        let (m, f) = (across(&s, model), across(&s, file));
        let off = [(m[0] - f[0]).abs(), (m[1] - f[1]).abs()];
        let up = (model[0][2] - file[0][2])
            .abs()
            .max((model[1][2] - file[1][2]).abs());
        let far = off[0].max(off[1]);
        if off[0].min(off[1]) > 0.012 || far > 0.07 || up > 0.02 {
            wrong.push(format!(
                "{name}: {far:.3}\n model {model:?}\n file {file:?}"
            ));
        }
    }
    assert!(
        wrong.is_empty(),
        "{} wrong\n{}",
        wrong.len(),
        wrong
            .iter()
            .take(12)
            .cloned()
            .collect::<Vec<_>>()
            .join("\n")
    );
}

#[test]
fn the_message_names_a_window_that_is_turned_in_its_wall() {
    let said = cases()
        .iter()
        .filter(|(_, case)| case.window)
        .any(|(_, case)| {
            let path = std::env::temp_dir().join(format!("turned-{}.ifc", std::process::id()));
            let done = session_of(case)
                .export_ifc(&LevelList::starting(), &IfcOptions::default(), &path)
                .unwrap();
            let _ = std::fs::remove_file(&path);
            done.left_out
                .iter()
                .any(|line| line.starts_with("the side that 1 door or window opens to"))
        });
    assert!(said);
}
