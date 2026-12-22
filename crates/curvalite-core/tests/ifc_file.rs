//! A written IFC file read back as text, in place of a viewer: every reference exists, ids are not used twice, every
//! element hangs in a storey, the units are metres, and each kind stands where its object stands.

mod common;

use std::collections::{BTreeMap, BTreeSet};

use common::*;
use curvalite_core::ifc_export::IfcOptions;
use curvalite_core::{Edit, LevelList, Session};
use serde_json::{Value as Json, json};

fn edit(v: Json) -> Edit {
    serde_json::from_value(v).unwrap()
}

/// The entities of a file by their number: the class and the text of each argument.
struct Step(BTreeMap<u64, (String, Vec<String>)>);

/// Split at the commas that are not in a string or in brackets.
fn split(text: &str) -> Vec<String> {
    let (mut all, mut one, mut depth, mut quoted) = (Vec::new(), String::new(), 0, false);
    for c in text.chars() {
        match c {
            '\'' => quoted = !quoted,
            '(' if !quoted => depth += 1,
            ')' if !quoted => depth -= 1,
            ',' if !quoted && depth == 0 => {
                all.push(std::mem::take(&mut one));
                continue;
            }
            _ => {}
        }
        one.push(c);
    }
    all.push(one);
    all
}

/// Every `#n` outside strings.
fn refs(text: &str) -> Vec<u64> {
    let outside: String = text.split('\'').step_by(2).collect();
    outside
        .split('#')
        .skip(1)
        .map(|after| {
            let digits: String = after.chars().take_while(char::is_ascii_digit).collect();
            digits.parse().unwrap()
        })
        .collect()
}

fn number(text: &str) -> f64 {
    text.parse().unwrap_or_else(|_| panic!("no number: {text}"))
}

/// The items of a list such as `(a,b)`.
fn items(list: &str) -> Vec<String> {
    split(&list[1..list.len() - 1])
}

impl Step {
    fn read(text: &str) -> Step {
        let mut all = BTreeMap::new();
        for line in text.lines().filter(|l| l.starts_with('#')) {
            let (id, rest) = line.split_once('=').unwrap();
            let (class, args) = rest.split_once('(').unwrap();
            let args = args.strip_suffix(");").unwrap();
            let id: u64 = id[1..].parse().unwrap();
            let old = all.insert(id, (class.to_string(), split(args)));
            assert!(old.is_none(), "#{id} is used twice");
        }
        Step(all)
    }

    fn get(&self, reference: &str) -> (&str, &[String]) {
        let id = refs(reference)[0];
        let (class, args) = &self.0[&id];
        (class, args)
    }

    fn of<'a>(&'a self, class: &'a str) -> impl Iterator<Item = (u64, &'a [String])> + 'a {
        let all = self.0.iter().filter(move |(_, e)| e.0 == class);
        all.map(|(id, e)| (*id, e.1.as_slice()))
    }

    fn point(&self, reference: &str) -> [f64; 3] {
        let (_, args) = self.get(reference);
        let v: Vec<f64> = items(&args[0]).iter().map(|v| number(v)).collect();
        [v[0], v[1], v.get(2).copied().unwrap_or(0.0)]
    }

    /// The points of a curve of a profile, in the profile's own plane.
    fn curve(&self, reference: &str, out: &mut Vec<[f64; 2]>) {
        let (class, args) = self.get(reference);
        match class {
            "IFCINDEXEDPOLYCURVE" => {
                let (_, list) = self.get(&args[0]);
                for p in items(&list[0]) {
                    let v: Vec<f64> = items(&p).iter().map(|v| number(v)).collect();
                    out.push([v[0], v[1]]);
                }
            }
            "IFCPOLYLINE" => items(&args[0]).iter().for_each(|p| {
                let q = self.point(p);
                out.push([q[0], q[1]]);
            }),
            "IFCCOMPOSITECURVE" => items(&args[0])
                .iter()
                .for_each(|s| self.curve(&self.get(s).1[2], out)),
            "IFCBSPLINECURVEWITHKNOTS" | "IFCRATIONALBSPLINECURVEWITHKNOTS" => {
                items(&args[1]).iter().for_each(|p| {
                    let q = self.point(p);
                    out.push([q[0], q[1]]);
                })
            }
            other => panic!("a curve this test does not know: {other}"),
        }
    }

    /// Corner points of a solid, seen from its storey. A round one is taken at steps.
    fn solid(&self, reference: &str, out: &mut Vec<[f64; 3]>) {
        let (class, args) = self.get(reference);
        match class {
            "IFCBOOLEANRESULT" => {
                self.solid(&args[1], out);
                if args[0] == ".UNION." {
                    self.solid(&args[2], out);
                }
            }
            "IFCCSGSOLID" => self.solid(&args[0], out),
            "IFCEXTRUDEDAREASOLID" | "IFCREVOLVEDAREASOLID" => {
                let (_, place) = self.get(&args[1]);
                let origin = self.point(&place[0]);
                let (z, x) = (self.point(&place[1]), self.point(&place[2]));
                let y = cross(z, x);
                let to = |p: [f64; 3]| {
                    [0, 1, 2].map(|i| origin[i] + p[0] * x[i] + p[1] * y[i] + p[2] * z[i])
                };
                let mut flat = Vec::new();
                self.curve(&self.get(&args[0]).1[2], &mut flat);
                if class == "IFCEXTRUDEDAREASOLID" {
                    let (along, depth) = (self.point(&args[2]), number(&args[3]));
                    for [a, b] in flat {
                        out.push(to([a, b, 0.0]));
                        out.push(to([0, 1, 2].map(|i| [a, b, 0.0][i] + along[i] * depth)));
                    }
                } else {
                    let (_, axis) = self.get(&args[2]);
                    let (c, k) = (self.point(&axis[0]), self.point(&axis[1]));
                    let angle = number(&args[3]);
                    for step in 0..=32 {
                        let turned = angle * f64::from(step) / 32.0;
                        flat.iter().for_each(|[a, b]| {
                            out.push(to(turn([*a, *b, 0.0], c, k, turned)));
                        });
                    }
                }
            }
            other => panic!("a solid this test does not know: {other}"),
        }
    }

    /// The lowest and highest corners of an element with its parts, in the model.
    fn bounds(&self, element: u64) -> [[f64; 3]; 2] {
        let mut points = Vec::new();
        let (_, args) = &self.0[&element];
        if args[6] != "$" {
            let (_, shape) = self.get(&args[6]);
            for rep in items(&shape[2]) {
                let (_, rep) = self.get(&rep);
                if rep[1] == "'Body'" {
                    items(&rep[3])
                        .iter()
                        .for_each(|i| self.solid(i, &mut points));
                }
            }
        }
        let floor = self.storey_of(element).1;
        let mut all = [[f64::INFINITY; 3], [f64::NEG_INFINITY; 3]];
        for mut p in points {
            p[2] += floor;
            for i in 0..3 {
                all[0][i] = all[0][i].min(p[i]);
                all[1][i] = all[1][i].max(p[i]);
            }
        }
        for part in self.parts(element) {
            let [low, high] = self.bounds_of_part(part, floor);
            for i in 0..3 {
                all[0][i] = all[0][i].min(low[i]);
                all[1][i] = all[1][i].max(high[i]);
            }
        }
        all
    }

    fn bounds_of_part(&self, part: u64, floor: f64) -> [[f64; 3]; 2] {
        let mut points = Vec::new();
        let (_, shape) = self.get(&self.0[&part].1[6]);
        for rep in items(&shape[2]) {
            let (_, rep) = self.get(&rep);
            items(&rep[3])
                .iter()
                .for_each(|i| self.solid(i, &mut points));
        }
        let mut all = [[f64::INFINITY; 3], [f64::NEG_INFINITY; 3]];
        for p in points {
            let p = [p[0], p[1], p[2] + floor];
            for i in 0..3 {
                all[0][i] = all[0][i].min(p[i]);
                all[1][i] = all[1][i].max(p[i]);
            }
        }
        all
    }

    fn parts(&self, of: u64) -> Vec<u64> {
        self.of("IFCRELAGGREGATES")
            .filter(|(_, a)| refs(&a[4]) == [of])
            .flat_map(|(_, a)| refs(&a[5]))
            .collect()
    }

    /// The storey that holds an element, and its elevation.
    fn storey_of(&self, element: u64) -> (u64, f64) {
        let holds: Vec<u64> = self
            .of("IFCRELCONTAINEDINSPATIALSTRUCTURE")
            .filter(|(_, a)| refs(&a[4]).contains(&element))
            .map(|(_, a)| refs(&a[5])[0])
            .collect();
        assert_eq!(holds.len(), 1, "#{element} hangs in {} places", holds.len());
        let (class, args) = &self.0[&holds[0]];
        assert_eq!(class, "IFCBUILDINGSTOREY");
        (holds[0], number(args.last().unwrap()))
    }
}

fn cross(a: [f64; 3], b: [f64; 3]) -> [f64; 3] {
    [0, 1, 2].map(|i| {
        let (j, k) = ((i + 1) % 3, (i + 2) % 3);
        a[j] * b[k] - a[k] * b[j]
    })
}

/// `p` turned about the line through `c` along `k` by an angle in radians.
fn turn(p: [f64; 3], c: [f64; 3], k: [f64; 3], angle: f64) -> [f64; 3] {
    let length = k.iter().map(|v| v * v).sum::<f64>().sqrt();
    let k = k.map(|v| v / length);
    let v = [0, 1, 2].map(|i| p[i] - c[i]);
    let across = cross(k, v);
    let along: f64 = (0..3).map(|i| k[i] * v[i]).sum();
    let (sin, cos) = angle.sin_cos();
    [0, 1, 2].map(|i| c[i] + v[i] * cos + across[i] * sin + k[i] * along * (1.0 - cos))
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
        "settings": { "elevation": 0.9, "style": "One leaf", "width": null, "height": null } }),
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
            "settings": { "elevation": 0.9, "style": "One leaf", "width": null, "height": null } }),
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
