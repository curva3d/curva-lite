//! A written IFC file read back as text, in place of a viewer: every reference exists, ids are not used twice, every
//! element hangs in a storey, the units are metres, and each kind stands where its object stands.

mod common;

use std::collections::{BTreeMap, BTreeSet};

use common::step::{Step, refs};
use common::*;
use curvalite_core::ifc_export::IfcOptions;
use curvalite_core::{Edit, LevelList, Session};
use serde_json::{Value as Json, json};

fn edit(v: Json) -> Edit {
    serde_json::from_value(v).unwrap()
}

const ELEMENTS: [&str; 10] = [
    "IFCWALL",
    "IFCDOOR",
    "IFCWINDOW",
    "IFCSLAB",
    "IFCROOF",
    "IFCCOLUMN",
    "IFCBEAM",
    "IFCSTAIR",
    "IFCRAILING",
    "IFCCURTAINWALL",
];

fn levels() -> LevelList {
    let mut list = json!(LevelList::starting());
    let mut upper = list["buildings"][0]["levels"][0].clone();
    upper["id"] = json!(id(500));
    upper["name"] = json!("Upper");
    upper["elevation"] = json!(3.0);
    let all = list["buildings"][0]["levels"].as_array_mut().unwrap();
    all.push(upper);
    LevelList::read(&list).unwrap()
}

/// One object of each kind, apart from each other, and a column on the upper level.
fn building() -> Session {
    let mut s = session();
    let window = edit(
        json!({ "do": "add_door", "id": id(4), "kind": "window", "at": [3.0, 0.0, 0.0],
        "settings": { "elevation": 0.9, "style": "One leaf", "width": null, "height": null, "opens_to": "right" } }),
    );
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_door(3, [1.0, 0.0]),
        window,
        edit(json!({ "do": "add_slab", "id": id(10), "settings": {},
            "outline": { "kind": "rectangle", "from": [0, 10], "to": [2, 13], "along": [1, 0] } })),
        edit(json!({ "do": "add_roof", "id": id(16), "settings": {},
            "outline": { "kind": "rectangle", "from": [0, 20], "to": [6, 24], "along": [1, 0] } })),
        edit(
            json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [8.0, 1.0, 0.0],
            "settings": { "height": 2.5 } }),
        ),
        edit(
            json!({ "do": "add_member", "id": id(12), "kind": "beam", "start": [0.0, 6.0, 0.0],
            "end": [4.0, 6.0, 0.0], "settings": { "elevation": 2.0 } }),
        ),
        edit(
            json!({ "do": "add_stair", "id": id(13), "start": [10.0, 0.0, 0.0],
            "towards": [15.0, 0.0], "settings": { "height": 2.8 } }),
        ),
        edit(json!({ "do": "add_railing", "id": id(14), "settings": {},
            "points": [[0.0, -5.0, 0.0], [4.0, -5.0, 0.0]] })),
        common::curtain::curtain(15, [0.0, -10.0], [5.0, -10.0], &json!({ "height": 2.6 })),
        edit(
            json!({ "do": "add_member", "id": id(17), "kind": "column", "start": [20.0, 1.0, 0.0],
            "settings": { "height": 2.0, "elevation": 3.0 } }),
        ),
    ])
    .unwrap();
    s
}

fn written() -> Step {
    let path = std::env::temp_dir().join(format!(
        "curvalite-file-{}-{:?}.ifc",
        std::process::id(),
        std::thread::current().id()
    ));
    let done = building()
        .export_ifc(&levels(), &IfcOptions::default(), &path)
        .unwrap();
    assert!(done.left_out.is_empty(), "{:?}", done.left_out);
    let text = std::fs::read_to_string(&path).unwrap();
    let _ = std::fs::remove_file(&path);
    Step::read(&text)
}

#[test]
fn every_reference_exists_and_no_identity_is_used_twice() {
    let file = written();
    for (id, (class, args)) in &file.0 {
        for r in args.iter().flat_map(|a| refs(a)) {
            assert!(file.0.contains_key(&r), "#{id} {class} names #{r}");
        }
    }
    let mut seen = BTreeSet::new();
    let rooted = file.0.values().filter_map(|(_, args)| {
        let first = args.first()?;
        (first.len() == 24 && first.starts_with('\'')).then_some(first)
    });
    let mut count = 0;
    for gid in rooted {
        count += 1;
        assert!(seen.insert(gid), "{gid} is used twice");
    }
    assert!(count > 20);
}

#[test]
fn the_units_are_metres_and_radians() {
    let file = written();
    let units: Vec<String> = file
        .of("IFCSIUNIT")
        .map(|(_, a)| a[1..].join(","))
        .collect();
    for unit in [
        ".LENGTHUNIT.,$,.METRE.",
        ".AREAUNIT.,$,.SQUARE_METRE.",
        ".VOLUMEUNIT.,$,.CUBIC_METRE.",
        ".PLANEANGLEUNIT.,$,.RADIAN.",
    ] {
        assert!(units.iter().any(|u| u == unit), "{unit}: {units:?}");
    }
    let (_, project) = file.of("IFCPROJECT").next().unwrap();
    assert_eq!(file.get(project.last().unwrap()).0, "IFCUNITASSIGNMENT");
}

#[test]
fn every_element_hangs_in_one_storey() {
    let file = written();
    let mut storeys = BTreeMap::new();
    for class in ELEMENTS {
        let all: Vec<u64> = file.of(class).map(|(id, _)| id).collect();
        assert!(!all.is_empty(), "no {class}");
        for id in all {
            let storey = file.storey_of(id);
            *storeys.entry(storey.0).or_insert(0) += 1;
        }
    }
    assert_eq!(storeys.len(), 2, "one for each level");
}

/// Whether two numbers are the same to a tenth of a metre, more than any profile or post is wide.
fn near(a: f64, b: f64, what: &str) {
    assert!((a - b).abs() < 0.25, "{what}: {a} and {b}");
}

#[test]
fn an_object_of_each_kind_stands_at_its_place_and_height() {
    let file = written();
    // Class, the plan box [x0, x1, y0, y1], and the lowest and highest points.
    let expected: [(&str, [f64; 4], [f64; 2]); 7] = [
        ("IFCWALL", [0.0, 4.0, 0.0, 0.0], [0.0, 2.7]),
        ("IFCSLAB", [0.0, 2.0, 10.0, 13.0], [-0.29, 0.0]),
        ("IFCCOLUMN", [8.0, 8.0, 1.0, 1.0], [0.0, 2.5]),
        ("IFCBEAM", [0.0, 4.0, 6.0, 6.0], [1.5, 2.0]),
        // The run of the stair is what its treads make, 3.5 m.
        ("IFCSTAIR", [10.0, 13.5, 0.0, 0.0], [0.0, 2.8]),
        ("IFCRAILING", [0.0, 4.0, -5.0, -5.0], [0.0, 1.0]),
        ("IFCCURTAINWALL", [0.0, 5.0, -10.0, -10.0], [0.0, 2.6]),
    ];
    for (class, [x0, x1, y0, y1], [low, high]) in expected {
        // The first column is the one on the ground.
        let (id, _) = file.of(class).next().unwrap();
        let [a, b] = file.bounds(id);
        near(f64::midpoint(a[0], b[0]), f64::midpoint(x0, x1), class);
        near(f64::midpoint(a[1], b[1]), f64::midpoint(y0, y1), class);
        near(a[2], low, class);
        near(b[2], high, class);
    }
    let (roof, _) = file.of("IFCROOF").next().unwrap();
    let [a, b] = file.bounds(roof);
    near(f64::midpoint(a[0], b[0]), 3.0, "roof x");
    near(f64::midpoint(a[1], b[1]), 22.0, "roof y");
    assert!(b[2] > 0.5 && a[2] > -1.0, "roof heights {a:?} {b:?}");
    // The column of the upper level stands on its own storey.
    let (upper, _) = file.of("IFCCOLUMN").nth(1).unwrap();
    let [a, b] = file.bounds(upper);
    near(a[2], 3.0, "upper column foot");
    near(b[2], 5.0, "upper column head");
    near(f64::midpoint(a[0], b[0]), 20.0, "upper column x");
}

/// Write a session, and give the message's left-out lines and the file.
fn export(s: &Session, name: &str) -> (Vec<String>, String) {
    let path = std::env::temp_dir().join(format!("curvalite-{name}-{}.ifc", std::process::id()));
    let done = s
        .export_ifc(&LevelList::starting(), &IfcOptions::default(), &path)
        .unwrap();
    let text = std::fs::read_to_string(&path).unwrap();
    let _ = std::fs::remove_file(&path);
    (done.left_out, text)
}

fn says(left_out: &[String], start: &str) {
    assert!(
        left_out.iter().any(|l| l.starts_with(start)),
        "{start}: {left_out:?}"
    );
}

/// Every reference of the file exists, and every element of these classes hangs in a storey.
fn right(text: &str) -> Step {
    let file = Step::read(text);
    for args in file.0.values().map(|e| &e.1) {
        for r in args.iter().flat_map(|a| refs(a)) {
            assert!(file.0.contains_key(&r), "#{r} is missing");
        }
    }
    for class in ELEMENTS {
        file.of(class).for_each(|(id, _)| {
            file.storey_of(id);
        });
    }
    file
}

/// The text of the file with the numbers of its entities taken away, to see whether two shapes are the same.
fn shapes_of(text: &str) -> Vec<String> {
    let mut all: Vec<String> = text
        .lines()
        .filter_map(|l| l.split_once('=').map(|(_, rest)| rest))
        .filter(|l| l.starts_with("IFCCARTESIAN") || l.starts_with("IFCEXTRUDED"))
        .map(|l| l.split('#').next().unwrap().to_string() + l)
        .collect();
    all.sort();
    all
}

/// A roof of 10 m by 6 m and a slab, with the style of windows going into roofs.
fn roof_and_slab(window: bool, opening: bool) -> Session {
    let mut s = session();
    let mut style = json!(
        s.model()
            .window_styles
            .iter()
            .find(|w| w.name == "One leaf")
            .unwrap()
    );
    style["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": false, "roofs": true });
    let mut hole = json!(s.model().opening_styles[0]);
    hole["goes_into"]["slabs"] = json!(true);
    s.apply(&[
        edit(json!({ "do": "change_window_style", "name": "One leaf", "style": style })),
        edit(json!({ "do": "change_opening_style", "name": "Standard", "style": hole })),
        edit(json!({ "do": "add_roof", "id": id(16), "settings": { "form": "gable", "slope": 30.0, "ridge_along": "first_edge" },
            "outline": { "kind": "rectangle", "from": [0, 0], "to": [10, 6], "along": [1, 0] } })),
        edit(json!({ "do": "add_slab", "id": id(10), "settings": {},
            "outline": { "kind": "rectangle", "from": [20, 0], "to": [30, 10], "along": [1, 0] } })),
    ])
    .unwrap();
    if window {
        // The corners lie on the slope of 30 degrees that rises from the first edge.
        let up = |x: f64, y: f64| [x, y, y * 30f64.to_radians().tan()];
        let mut settings = json!(curvalite_core::model::DoorKind::Window.starting_settings());
        settings["style"] = json!("One leaf");
        s.apply(&[edit(json!({ "do": "add_door_from_curve", "id": id(4), "kind": "window",
            "corners": [up(4.0, 1.0), up(5.0, 1.0), up(5.0, 2.0), up(4.0, 2.0)], "settings": settings }))])
        .unwrap();
        assert!(s.model().doors[&id(4)].roof.is_some());
    }
    if opening {
        let mut settings = json!(curvalite_core::model::DoorKind::Opening.starting_settings());
        settings["style"] = json!("Standard");
        s.apply(&[edit(
            json!({ "do": "add_door_from_curve", "id": id(5), "kind": "opening",
                "corners": [[24.0, 4.0, 0.0], [26.0, 4.0, 0.0], [26.0, 5.0, 0.0], [24.0, 5.0, 0.0]],
                "settings": settings }),
        )])
        .unwrap();
    }
    s
}

#[test]
fn the_holes_of_a_roof_and_a_slab_are_in_the_file() {
    let (_, plain) = export(&roof_and_slab(false, false), "plain");
    let (left, roof) = export(&roof_and_slab(true, false), "roof-hole");
    says(&left, "1 window: in a slab or roof");
    assert!(right(&roof).of("IFCWINDOW").next().is_none());
    assert_ne!(shapes_of(&plain), shapes_of(&roof), "the roof has its hole");
    let (left, slab) = export(&roof_and_slab(false, true), "slab-hole");
    says(&left, "1 opening: in a slab or roof");
    right(&slab);
    assert!(slab.contains("IFCARBITRARYPROFILEDEFWITHVOIDS"));
}

#[test]
fn a_hip_roof_over_an_l_is_written_over_both_arms() {
    let mut s = session();
    s.apply(&[edit(
        json!({ "do": "add_roof", "id": id(16), "settings": {}, "outline": { "kind": "area", "area": {
            "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 4.0], [4.0, 4.0], [4.0, 10.0], [0.0, 10.0]],
            "holes": [] } } }),
    )])
    .unwrap();
    let (left, text) = export(&s, "ell");
    assert!(left.is_empty(), "{left:?}");
    let file = right(&text);
    let (roof, _) = file.of("IFCROOF").next().unwrap();
    let [a, b] = file.bounds(roof);
    for (got, wanted) in [(a[0], 0.0), (a[1], 0.0), (b[0], 10.0), (b[1], 10.0)] {
        assert!((got - wanted).abs() < 0.7, "{a:?} {b:?}");
    }
    assert!(b[2] > 0.5, "the ridge rises: {b:?}");
}

#[test]
fn a_door_of_a_grasshopper_file_is_named_and_its_wall_is_written_whole() {
    let mut s = session();
    let mut style = json!(s.model().door_styles[0]);
    style["name"] = json!("Made");
    style["grasshopper"] = json!({ "file_name": "door.gh", "file": "AAAA",
        "pieces": [{ "name": "Frame" }], "outputs": [], "hole": "auto",
        "inputs": [{ "name": "Width", "kind": "slider", "editable": "object", "default": 1.0, "min": 0.5, "max": 2.0 }] });
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        edit(json!({ "do": "add_door_style", "style": style })),
        add_door(2, [2.0, 0.0]),
        edit(json!({ "do": "change_doors", "ids": [id(2)], "settings": { "style": "Made" } })),
    ])
    .unwrap();
    let (left, text) = export(&s, "made");
    says(&left, "1 door: made from a Grasshopper file");
    let file = right(&text);
    assert!(file.of("IFCDOOR").next().is_none());
    assert!(file.of("IFCOPENINGELEMENT").next().is_none());
    assert_eq!(file.of("IFCWALL").count(), 1);
}

/// A wall with a door and a window, after these changes of their styles.
fn styled(door: &Json, window: &Json, settings: &Json) -> (Vec<String>, String) {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        add_door(2, [1.5, 0.0]),
        edit(
            json!({ "do": "add_door", "id": id(4), "kind": "window", "at": [4.0, 0.0, 0.0],
            "settings": { "elevation": 0.9, "style": "One leaf", "width": null, "height": null, "opens_to": "right" } }),
        ),
    ])
    .unwrap();
    let mut style = json!(s.model().door_styles[0]);
    let name = s.model().door_styles[0].name.clone();
    let found = s
        .model()
        .window_styles
        .iter()
        .find(|w| w.name == "One leaf");
    let mut other = json!(found.unwrap());
    for (of, changes) in [(&mut style, door), (&mut other, window)] {
        for (key, value) in changes.as_object().unwrap() {
            of[key] = value.clone();
        }
    }
    s.apply(&[
        edit(json!({ "do": "change_door_style", "name": name, "style": style })),
        edit(json!({ "do": "change_window_style", "name": "One leaf", "style": other })),
        edit(json!({ "do": "change_doors", "ids": [id(2)], "settings": settings })),
    ])
    .unwrap();
    export(
        &s,
        &format!(
            "styled-{}",
            door.to_string().len() + settings.to_string().len()
        ),
    )
}

#[test]
fn what_is_done_to_a_door_or_window_after_opo_is_named() {
    let (left, plain) = styled(&json!({}), &json!({}), &json!({}));
    assert!(left.is_empty(), "{left:?}");
    let (left, _) = styled(
        &json!({ "frame": false, "leaf_place": "centre" }),
        &json!({ "glass": false }),
        &json!({ "cut_depth": 0.0, "aperture": 50.0 }),
    );
    says(
        &left,
        "the frame, glass or handle taken away from 2 doors and windows",
    );
    says(&left, "the place of the leaves of 1 door or window");
    says(&left, "the open leaves of 1 door or window");
    says(&left, "the cut depth of 1 door or window");
    let (left, wide) = styled(&json!({ "frame_width": 0.08 }), &json!({}), &json!({}));
    assert!(left.is_empty(), "{left:?}");
    assert_ne!(
        shapes_of(&plain),
        shapes_of(&wide),
        "the frame of the style is in the file"
    );
}
