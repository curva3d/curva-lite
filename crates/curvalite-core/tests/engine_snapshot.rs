//! A snapshot of what the core makes, written to the file named in CURVA_SNAPSHOT, so two engine versions can be compared
//! line by line. Without that variable the test does nothing. It covers: corners, a T-join, the three-wall corner in
//! every sort order, a wall with a door, every starting wall style (one wall each), and every starting door and window
//! style placed in a wall. Walls give their volume, bounds and plan area; doors and windows give each part's volume and
//! bounds; the walls together give their union area.

mod common;

use common::*;
use curvalite_core::Session;
use curvalite_core::curtain_wall::starting_curtain_wall_styles;
use curvalite_core::door_style::starting_door_styles;
use curvalite_core::preview::{bounds, volume};
use curvalite_core::railing::starting_railing_styles;
use curvalite_core::session::Changes;
use curvalite_core::stair::starting_stair_styles;
use curvalite_core::styles::{starting_slab_styles, starting_styles};
use curvalite_core::window::starting_window_styles;
use opo_engine::Body;
use serde_json::json;

fn joints(order: u32, walls: [u128; 3]) -> curvalite_core::Edit {
    let settings = json!({"joints": [
        {"walls": [id(walls[0]), id(walls[1]), id(walls[2])], "kind": "butt", "order": order}]});
    curvalite_core::Edit::ChangeWalls {
        ids: walls.iter().map(|&n| id(n)).collect(),
        settings: settings.as_object().unwrap().clone(),
    }
}

fn edit(value: serde_json::Value) -> curvalite_core::Edit {
    serde_json::from_value(value).unwrap()
}

fn record_walls(out: &mut String, case: &str, all: &Changes) {
    for w in &all.walls {
        let (vol, bb) = match &w.solid {
            Some(b) => (volume(b), bounds(b)),
            None => (f64::NAN, None),
        };
        out.push_str(&format!(
            "{case} {:?} volume {vol:.6} bounds {bb:?} plan {:.6}\n",
            w.record.id,
            area(w)
        ));
    }
    out.push_str(&format!("{case} union {:.6}\n", union_area(&all.walls)));
}

fn record_doors(out: &mut String, case: &str, all: &Changes) {
    for d in &all.doors {
        for (i, p) in d.parts.iter().enumerate() {
            let vol = volume(&p.body);
            let bb = bounds(&p.body);
            out.push_str(&format!(
                "{case} {:?} part {i} {:?} volume {vol:.6} bounds {bb:?}\n",
                d.record.id,
                p.part.as_deref().unwrap_or("-")
            ));
        }
    }
}

/// One solid or part list per changed object of the other kinds: slabs, roofs and stairs by their solid, railings and
/// curtain walls by their parts.
fn record_others(out: &mut String, case: &str, all: &Changes) {
    let mut line = |kind: &str, id: String, body: &Body| {
        out.push_str(&format!(
            "{case} {kind} {id} volume {:.6} bounds {:?}\n",
            volume(body),
            bounds(body)
        ));
    };
    for s in &all.slabs {
        if let Some(b) = &s.solid {
            line("slab", format!("{:?}", s.record.id), b);
        }
    }
    for r in &all.roofs {
        if let Some(b) = &r.solid {
            line("roof", format!("{:?}", r.record.id), b);
        }
    }
    for s in &all.stairs {
        if let Some(b) = &s.solid {
            line("stair", format!("{:?}", s.record.id), b);
        }
    }
    for m in &all.members {
        if let Some(b) = &m.solid {
            line("member", format!("{:?}", m.record.id), b);
        }
        if let Some(b) = &m.coating {
            line("coating", format!("{:?}", m.record.id), b);
        }
    }
    for r in &all.railings {
        for p in &r.parts {
            line("railing", format!("{:?}", r.record.id), &p.body);
        }
    }
    for c in &all.curtain_walls {
        for p in &c.parts {
            line("curtain", format!("{:?}", c.record.id), &p.body);
        }
    }
}

/// Rhino's side builds extrusions, lofts, unions and differences (`SolidBuilder.cs`, and `EveryKindOfSolidIsBuilt` in its
/// tests). A solid of another kind would leave the old picture on the screen, so it must be added there first.
fn check_kinds(case: &str, value: &serde_json::Value) {
    match value {
        serde_json::Value::Object(fields) => {
            let kind = fields.get("kind").and_then(|k| k.as_str());
            let unknown = ["revolution", "face", "polyhedron"];
            assert!(
                !kind.is_some_and(|k| unknown.contains(&k)),
                "{case}: Rhino does not build the solid {kind:?}"
            );
            fields.values().for_each(|v| check_kinds(case, v));
        }
        serde_json::Value::Array(all) => all.iter().for_each(|v| check_kinds(case, v)),
        _ => {}
    }
}

fn record(out: &mut String, case: &str, s: &Session) {
    let all = everything(s);
    check_kinds(case, &serde_json::to_value(&all).unwrap());
    record_walls(out, case, &all);
    record_doors(out, case, &all);
    record_others(out, case, &all);
}

/// One object of the given kind with the given style, alone in an empty session.
fn one_object(kind: &str, style: &str) -> Result<Session, String> {
    let mut s = session();
    let value = match kind {
        "railing" => {
            json!({"do": "add_railing", "id": id(2), "points": [[0.0, 0.0, 0.0], [4.0, 0.0, 0.0]],
            "settings": {"style": style}})
        }
        "curtain" => {
            json!({"do": "add_curtain_wall", "id": id(2), "start": [0.0, 0.0], "end": [4.0, 0.0],
            "settings": {"style": style}})
        }
        "slab" => json!({"do": "add_slab", "id": id(2),
            "outline": {"kind": "rectangle", "from": [0.0, 0.0], "to": [4.0, 3.0], "along": [1.0, 0.0]},
            "settings": {"style": style}}),
        _ => {
            json!({"do": "add_stair", "id": id(2), "start": [0.0, 0.0, 0.0], "settings": {"style": style}})
        }
    };
    s.apply(&[edit(value)]).map_err(|e| format!("{e:?}"))?;
    Ok(s)
}

/// A 4 m wall along x, with the given style, and an opening of the given kind in it at 2 m (0.9 m up for a window).
fn with_opening(kind: &str, style: &str) -> Result<Session, String> {
    let mut s = session();
    let settings = if kind == "window" {
        json!({"style": style, "width": null, "height": null, "elevation": 0.9})
    } else {
        json!({"style": style, "width": 0.9, "height": 2.1})
    };
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({"do": "add_door", "id": id(2), "kind": kind, "at": [2.0, 0.0, 0.0], "settings": settings})),
    ])
    .map_err(|e| format!("{e:?}"))?;
    Ok(s)
}

#[test]
fn snapshot_of_walls_doors_and_windows() {
    if let Ok(path) = std::env::var("CURVA_SNAPSHOT") {
        std::fs::write(path, snapshot()).unwrap();
    }
}

#[test]
fn every_solid_is_of_a_kind_that_rhino_builds() {
    assert!(!snapshot().is_empty());
}

fn snapshot() -> String {
    let mut out = String::new();

    // A corner of two walls at 90°.
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        add_wall(2, [0.0, 0.0], [0.0, 4.0]),
    ])
    .unwrap();
    record(&mut out, "corner90", &s);

    // A T-join: a third wall ends on the middle of the first.
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        add_wall(2, [2.5, 0.0], [2.5, 4.0]),
    ])
    .unwrap();
    record(&mut out, "tjoin", &s);

    // The three-wall corner in every sort order, at a sharp angle, in line, and spread.
    for (name, third) in [
        ("sharp", [-3.0, -3.0]),
        ("line", [0.0, -3.0]),
        ("spread", [3.0, -3.0]),
    ] {
        for order in 1..=6u32 {
            let mut s = session();
            s.apply(&[
                add_wall(1, [0.0, 0.0], [5.0, 0.0]),
                add_wall(2, [0.0, 0.0], [0.0, 4.0]),
                add_wall(3, [0.0, 0.0], third),
            ])
            .unwrap();
            s.apply(&[joints(order, [1, 2, 3])]).unwrap();
            record(&mut out, &format!("three-{name}-order{order}"), &s);
        }
    }

    // A wall with a door in it.
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [5.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    record(&mut out, "door-in-wall", &s);

    // Every starting wall style: one wall of it.
    for style in starting_styles() {
        let case = format!("wallstyle-{}", style.name);
        let mut s = session();
        match s.apply(&[styled(1, &style.name, [0.0, 0.0], [5.0, 0.0])]) {
            Ok(_) => record(&mut out, &case, &s),
            Err(e) => out.push_str(&format!("{case} error {e:?}\n")),
        }
    }

    // Every starting door style, and every starting window style, in a wall.
    for style in starting_door_styles() {
        let case = format!("doorstyle-{}", style.name);
        match with_opening("door", &style.name) {
            Ok(s) => record(&mut out, &case, &s),
            Err(e) => out.push_str(&format!("{case} error {e}\n")),
        }
    }
    for style in starting_window_styles() {
        let case = format!("windowstyle-{}", style.name);
        match with_opening("window", &style.name) {
            Ok(s) => record(&mut out, &case, &s),
            Err(e) => out.push_str(&format!("{case} error {e}\n")),
        }
    }

    // Every starting roof style, one roof of it, alone.
    for style in curvalite_core::roof_style::starting_roof_styles() {
        let case = format!("roofstyle-{}", style.name);
        let roof: Result<curvalite_core::roof_edit::RoofEdit, _> = serde_json::from_value(json!({
            "do": "add_roof", "id": id(2),
            "outline": {"kind": "rectangle", "from": [0.0, 0.0], "to": [4.0, 3.0], "along": [1.0, 0.0]},
            "settings": {"style": style.name}}));
        let mut s = session();
        match roof.map_err(|e| format!("{e}")).and_then(|r| {
            s.apply(&[curvalite_core::Edit::Roof(r)])
                .map_err(|e| format!("{e:?}"))
        }) {
            Ok(_) => record(&mut out, &case, &s),
            Err(e) => out.push_str(&format!("{case} error {e}\n")),
        }
    }

    // Every starting column and beam style, alone. Furniture has no starting styles yet, so it is not here.
    for kind in [
        curvalite_core::profile::MemberKind::Column,
        curvalite_core::profile::MemberKind::Beam,
    ] {
        for style in kind.starting_styles() {
            let case = format!("memberstyle-{}-{}", kind.name(), style.name);
            let value = match kind {
                curvalite_core::profile::MemberKind::Column => {
                    json!({"do": "add_member", "id": id(2), "kind": "column",
                    "start": [0.0, 0.0, 0.0], "settings": {"style": style.name}})
                }
                _ => json!({"do": "add_member", "id": id(2), "kind": "beam",
                    "start": [0.0, 0.0, 2.7], "end": [4.0, 0.0, 2.7], "settings": {"style": style.name}}),
            };
            let mut s = session();
            match serde_json::from_value::<curvalite_core::edit::Edit>(value)
                .map_err(|e| format!("{e}"))
                .and_then(|e| s.apply(&[e]).map_err(|e| format!("{e:?}")))
            {
                Ok(_) => record(&mut out, &case, &s),
                Err(e) => out.push_str(&format!("{case} error {e}\n")),
            }
        }
    }

    // Every starting railing, curtain wall, slab and stair style, alone.
    for (kind, names) in [
        (
            "railing",
            starting_railing_styles()
                .iter()
                .map(|s| s.name.clone())
                .collect::<Vec<_>>(),
        ),
        (
            "curtain",
            starting_curtain_wall_styles()
                .iter()
                .map(|s| s.name.clone())
                .collect(),
        ),
        (
            "slab",
            starting_slab_styles()
                .iter()
                .map(|s| s.name.clone())
                .collect(),
        ),
        (
            "stair",
            starting_stair_styles()
                .iter()
                .map(|s| s.name.clone())
                .collect(),
        ),
    ] {
        for name in names {
            let case = format!("{kind}style-{name}");
            match one_object(kind, &name) {
                Ok(s) => record(&mut out, &case, &s),
                Err(e) => out.push_str(&format!("{case} error {e}\n")),
            }
        }
    }

    out
}
