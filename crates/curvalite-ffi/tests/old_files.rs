//! Files of earlier versions must look the same in this one.
//!
//! `old_files/<version>/<case>.json` holds what a version saved, and what it then showed: every shape, the
//! plan lines at some heights, the joints, the tables and the quantities. The files are never changed. A folder
//! is named after the commit that its package was made from. Files are only there when an object or its styles
//! were written in another way than in the folders of later versions. For a new package, see "Files of earlier
//! versions" in `docs/architecture.md`.

mod same_space;

use same_space::{corners, is_mitred, is_same_prism, reach};

use std::fs;
use std::path::{Path, PathBuf};

use curvalite::answer;
use serde_json::{Map, Value, json};

fn ask(request: &Value) -> Result<Value, String> {
    let a: Value = serde_json::from_str(&answer(request.to_string().as_bytes())).unwrap();
    match a.get("error") {
        Some(e) => Err(e.as_str().unwrap_or("?").into()),
        None => Ok(a["ok"].clone()),
    }
}

fn open() -> Value {
    let objects = concat!(env!("CARGO_MANIFEST_DIR"), "/../../opo");
    ask(&json!({"do": "open", "objects": objects})).unwrap()
}

fn id(n: u32) -> String {
    format!("00000000-0000-0000-0000-{n:012}")
}

const KINDS: [&str; 12] = [
    "roofs",
    "walls",
    "doors",
    "sections",
    "slabs",
    "members",
    "stairs",
    "railings",
    "curtain_walls",
    "spaces",
    "tags",
    "guides",
];

fn ids(saved: &Value) -> Vec<Value> {
    let records = KINDS.iter().filter_map(|k| saved[*k].as_array()).flatten();
    records.map(|r| r["id"].clone()).collect()
}

/// The request for a plan drawing that was saved with its levels. Rhino says how large the objects are; here
/// each is as large as the drawing.
fn plan_request(s: &Value, saved: &Value, plan: &Value) -> Value {
    let objects: Vec<Value> = ids(saved)
        .iter()
        .map(|id| json!({"id": id, "low": [-5, -5, 0], "high": [20, 25, 3], "shape": "a"}))
        .collect();
    json!({"do": "drawing", "session": s, "unit": 1, "written": 1, "saved": plan["levels"],
        "drawing": plan["drawing"], "objects": objects})
}

/// A new plan drawing with the levels that it is of, or nothing in a version without drawings.
fn new_plan(s: &Value, saved: &Value) -> Value {
    let levels = ask(&json!({"do": "levels", "unit": 1, "written": 1, "saved": null}));
    let Ok(levels) = levels.map(|l| l["list"].clone()) else {
        return Value::Null;
    };
    let level = &levels["buildings"][0]["levels"][0]["id"];
    let mut request = plan_request(s, saved, &json!({"levels": levels}));
    request["make"] = json!(true);
    request["edit"] = json!({"do": "new_plan", "level": level, "corners": [[-5, -5], [20, 25]]});
    ask(&request).map_or(
        Value::Null,
        |made| json!({"levels": levels, "drawing": made["drawing"]}),
    )
}

/// What the user sees of a file: what was loaded, all shapes, the plan at some heights.
fn look(saved: &Value, plan: &Value) -> Result<Value, String> {
    let s = open();
    let loaded = ask(&json!({"do": "load", "session": s, "file": saved}))?;
    let ids = ids(saved);
    let mut seen = Map::new();
    seen.insert("problems".into(), loaded["problems"].clone());
    seen.insert(
        "shapes".into(),
        ask(&json!({"do": "shapes", "session": s, "ids": ids}))?,
    );
    // The names of the styles that the file has then.
    let after = ask(&json!({"do": "save", "session": s}))?;
    let lists = after
        .as_object()
        .unwrap()
        .iter()
        .filter(|(k, _)| k.ends_with("styles"));
    let names = |list: &Value| -> Vec<Value> {
        let all = list["styles"].as_array().unwrap().iter();
        all.map(|s| s["name"].clone()).collect()
    };
    let names: Map<String, Value> = lists.map(|(k, v)| (k.clone(), names(v).into())).collect();
    seen.insert("names".into(), names.into());
    let mut add = |name: String, request: Value| {
        // Earlier versions did not have all of these.
        if let Ok(found) = ask(&request) {
            seen.insert(name, found);
        }
    };
    for z in [0.5, 1.2, 2.2] {
        add(
            format!("cut at {z}"),
            json!({"do": "cut_lines", "session": s, "z": z}),
        );
    }
    add(
        "overhead".into(),
        json!({"do": "overhead", "session": s, "z": 1.2, "top": null}),
    );
    add("joints".into(), json!({"do": "joints", "session": s}));
    add("sections".into(), json!({"do": "sections", "session": s}));
    for guide_view in [[1, 0], [0, 1]] {
        add(
            format!("guides looking {guide_view:?}"),
            json!({"do": "seen_guides", "session": s, "looks": guide_view}),
        );
    }
    for table in saved["tables"]["tables"].as_array().into_iter().flatten() {
        add(
            format!("table {}", table["id"]),
            json!({"do": "table", "session": s, "id": table["id"]}),
        );
    }
    if !plan.is_null() {
        add("plan".into(), plan_request(&s, saved, plan));
    }
    Ok(Value::Object(seen))
}

/// The same objects without lists of styles, as when they are pasted or imported: only the records say what they are.
fn pasted(saved: &Value) -> Value {
    let mut file = saved.clone();
    let all = file.as_object_mut().unwrap();
    all.retain(|k, _| !k.ends_with("styles") && k != "tables");
    file
}

/// A document whose styles were never changed has no list, and then Rhino's side gives the starting ones of now.
fn with_starting_styles(saved: &Value) -> Value {
    let defaults = ask(&json!({"do": "defaults"})).unwrap();
    let mut file = pasted(saved);
    for (name, list) in defaults.as_object().unwrap() {
        if name.ends_with("styles") {
            let name = if name == "wall_styles" {
                "styles"
            } else {
                name
            };
            file[name] = list.clone();
        }
    }
    older_windows(&mut file);
    file
}

/// These files were made when windows started with a frame of 70 mm, glass of 24 mm and no handle. A window of such a file keeps
/// them, so the starting list that goes with it is that of then.
fn older_windows(file: &mut Value) {
    let styles = file["window_styles"]["styles"].as_array_mut().unwrap();
    for style in styles {
        let style = style.as_object_mut().unwrap();
        for (key, value) in [
            ("frame_width", 0.07),
            ("frame_depth", 0.08),
            ("leaf_width", 0.06),
            ("leaf_depth", 0.07),
            ("glass_thickness", 0.024),
        ] {
            style.insert(key.into(), json!(value));
        }
        for key in ["handle", "handle_plate"] {
            style.remove(key);
        }
    }
}

/// The file as this version writes it after it was opened.
fn resaved(saved: &Value) -> Result<Value, String> {
    let s = open();
    ask(&json!({"do": "load", "session": s, "file": saved}))?;
    ask(&json!({"do": "save", "session": s}))
}

/// Where two answers differ. Values that only the new one has are no difference.
fn differences(at: &str, old: &Value, new: &Value, found: &mut Vec<String>) {
    match (old, new) {
        (Value::Number(a), Value::Number(b)) => {
            let (a, b) = (a.as_f64().unwrap(), b.as_f64().unwrap());
            // Lines between layers ran 0.01 mm too far where walls meet, before the engine joined core to core.
            let slack = if at.contains("layer_lines") || at.contains(".lines[") {
                3e-5
            } else {
                1e-6
            };
            if (a - b).abs() > slack * a.abs().max(1.0) {
                found.push(format!("{at}: {a} is now {b}"));
            }
        }
        (Value::Array(a), Value::Array(b)) if a.len() == b.len() => {
            for (i, (a, b)) in a.iter().zip(b).enumerate() {
                // A solid with a hole can now be one extrusion with a hole, where it was a difference: the same space.
                if a.get("kind").is_some() && a["kind"] != b["kind"] && reach(a) == reach(b) {
                    continue;
                }
                differences(&format!("{at}[{i}]"), a, b, found);
            }
        }
        (Value::Array(a), Value::Array(b)) => {
            found.push(format!("{at}: {} parts are now {}", a.len(), b.len()));
        }
        (Value::Object(a), Value::Object(b)) => {
            for (key, value) in a {
                // A drawing of walls whose lines moved by 0.014 mm is out of date, rightly.
                if key == "is_current" {
                    continue;
                }
                // A wall of layers can now come as two pieces that touch: the same space, in another form.
                if value.get("kind").is_some()
                    && b.get(key)
                        .is_some_and(|n| value["kind"] != n["kind"] && reach(value) == reach(n))
                {
                    continue;
                }
                // Since the engine of 22 December 2026 the round bars of a railing are mitred at a corner, and a straight
                // pane can be pulled another way to the same solid.
                if key == "body"
                    && b.get(key)
                        .is_some_and(|n| is_mitred(value, n) || is_same_prism(value, n))
                {
                    continue;
                }
                // The mitre takes away the little that two bars had in common at a corner.
                // Only a railing has its round bars mitred.
                let mitred = at.contains("railings")
                    && b.get("parts")
                        .and_then(Value::as_array)
                        .is_some_and(|parts| {
                            parts.iter().any(|p| p["body"]["kind"] == "difference")
                        });
                if key == "volume"
                    && mitred
                    && value
                        .as_f64()
                        .zip(b[key].as_f64())
                        .is_some_and(|(o, n)| (o - n).abs() < 0.01 * o)
                {
                    continue;
                }
                // The same faces can start at another corner or come in another order.
                if key == "outer" && corners(value) == b.get(key).map_or(vec![], corners) {
                    continue;
                }
                differences(
                    &format!("{at}.{key}"),
                    value,
                    &b.get(key).cloned().unwrap_or_default(),
                    found,
                );
            }
        }
        _ if old != new => found.push(format!("{at}: {old} is now {new}")),
        _ => {}
    }
}

/// The one thing that may look different: a plan now shows how far a door can open, where it showed how far
/// it stood open (see "Files of earlier versions" in `docs/architecture.md`). For each door that is not open as
/// far as it can be, the new swing takes the place of the old one, but only when it is exactly that.
fn expect_whole_swings(saved: &Value, old: &mut Value, new: &Value) {
    let empty = Vec::new();
    for door in saved["doors"].as_array().unwrap_or(&empty) {
        let settings = &door["settings"];
        let is_door = door["kind"].as_str().is_none_or(|k| k == "door");
        let (Some(maximum), Some(aperture)) = (
            settings["maximum_aperture"].as_f64(),
            settings["aperture"].as_f64(),
        ) else {
            continue;
        };
        if !is_door || aperture >= 100.0 {
            continue;
        }
        let plans = [
            "/cut at 0.5",
            "/cut at 1.2",
            "/cut at 2.2",
            "/plan/content/lines",
        ];
        for plan in plans {
            let (Some(Value::Array(before)), Some(Value::Array(now))) =
                (old.pointer_mut(plan), new.pointer(plan))
            else {
                continue;
            };
            let now = now.iter().find(|e| e["id"] == door["id"]);
            let before = before.iter_mut().find(|e| e["id"] == door["id"]);
            if let (Some(before), Some(now)) = (before, now)
                && is_whole_swing(&before["lines"], &now["lines"], 1.8 * maximum)
            {
                before["lines"] = now["lines"].clone();
                // A drawing that is placed already keeps its lines, so it now says that it is out of date.
                if plan.starts_with("/plan") {
                    old["plan"]["content"]["is_current"] = false.into();
                }
            }
        }
    }
}

/// Whether a leaf and its arc are those of before, turned so far around the same hinge.
fn is_whole_swing(old: &Value, new: &Value, degrees: f64) -> bool {
    type Lines = Vec<Vec<[f64; 3]>>;
    let read = |v: &Value| serde_json::from_value::<Lines>(v.clone()).unwrap_or_default();
    let (old, new) = (read(old), read(new));
    let ([old_leaf, old_arc], [leaf, arc]) = (old.as_slice(), new.as_slice()) else {
        return false;
    };
    let ([hinge, old_end], [new_hinge, end]) = (old_leaf.as_slice(), leaf.as_slice()) else {
        return false;
    };
    let near = |a: &[f64; 3], b: &[f64; 3]| a.iter().zip(b).all(|(a, b)| (a - b).abs() < 1e-6);
    let closed = old_arc[0];
    let from = [closed[0] - hinge[0], closed[1] - hinge[1]];
    // How far a point is turned from the closed leaf, and how far it is from the hinge.
    let turned = |p: &[f64; 3]| {
        let to = [p[0] - hinge[0], p[1] - hinge[1]];
        let across = from[0] * to[1] - from[1] * to[0];
        let along = from[0] * to[0] + from[1] * to[1];
        (across.atan2(along).to_degrees(), to[0].hypot(to[1]))
    };
    let side = turned(old_end).0;
    let last = turned(end).0;
    let angles: Vec<f64> = arc.iter().map(|p| turned(p).0.abs()).collect();
    near(hinge, new_hinge)
        && near(&arc[0], &closed)
        && near(&arc[arc.len() - 1], end)
        && (last.abs() - degrees).abs() < 1e-3
        && side * last >= 0.0
        && angles.is_sorted()
        && arc.iter().all(|p| {
            let on_side = turned(p).0 * last >= -1e-6;
            on_side
                && (turned(p).1 - from[0].hypot(from[1])).abs() < 1e-6
                && (p[2] - closed[2]).abs() < 1e-6
        })
}

fn folder() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("tests/old_files")
}

fn sorted(folder: &Path) -> Vec<PathBuf> {
    let mut all: Vec<PathBuf> = fs::read_dir(folder)
        .unwrap()
        .map(|e| e.unwrap().path())
        .collect();
    all.sort();
    all
}

#[test]
fn files_of_earlier_versions_look_the_same() {
    let mut wrong = Vec::new();
    let mut count = 0;
    for file in sorted(&folder()).iter().flat_map(|version| sorted(version)) {
        let name = file.strip_prefix(folder()).unwrap().display().to_string();
        let mut case: Value = serde_json::from_str(&fs::read_to_string(&file).unwrap()).unwrap();
        prepare(&mut case["seen"]);
        let saved = &case["saved"];
        let again = resaved(saved).unwrap_or_default();
        let ways = [
            ("", saved.clone()),
            (" saved again", again),
            (" with starting styles", with_starting_styles(saved)),
            (" pasted", pasted(saved)),
        ];
        for (way, saved) in ways {
            count += 1;
            match look(&saved, &case["plan"]) {
                Err(e) => wrong.push(format!("{name}{way}: {e}")),
                Ok(mut seen) => {
                    prepare(&mut seen);
                    if way == " with starting styles" {
                        forget_tables(&mut case["seen"]);
                        forget_tables(&mut seen);
                    }
                    if way == " pasted" {
                        // A style that is another one here gets a number after its name.
                        forget_names(&mut seen);
                        forget_names(&mut case["seen"]);
                    }
                    // Space and table styles: a new file starts with others, and an older list keeps its own beside them.
                    forget_new_styles(&mut seen);
                    forget_new_styles(&mut case["seen"]);
                    expect_whole_swings(&saved, &mut case["seen"], &seen);
                    let mut found = Vec::new();
                    differences("", &case["seen"], &seen, &mut found);
                    if name.ends_with("wall_layers_joined.json") {
                        // The cores of these walls now meet core to core (step 7): where walls meet, their shapes and the
                        // lines between layers are meant to change. Everything else in the case must stay.
                        found.retain(|d| !d.contains("shapes.walls[") && !d.contains("lines"));
                    }
                    if name.contains("zz_cut_") {
                        // Up to 0.1.4 the volume was that of the whole slab or wall. Now it is what the others leave of it.
                        found.retain(|d| !is_smaller_volume(d));
                    }
                    if ["zz_cut_openings", "zz_cut_wraps", "zz_cut_columns_beams"]
                        .iter()
                        .any(|case| name.contains(case))
                    {
                        // Up to 0.1.5 a wall lost twice what lies both in an opening and in the slab, column or beam
                        // that cuts it. The solids are compared as well, and they are the same.
                        found
                            .retain(|d| !(d.contains("shapes.walls[") && d.contains("].volume: ")));
                    }
                    if name.contains("zz_cut_slabs_each_other") {
                        // Since 0.1.6 level slabs of one style and height that touch have a joint, so that no line is drawn between them.
                        found.retain(|d| !d.ends_with("joints: 0 parts are now 1"));
                    }
                    // The step numbers of a stair are 120 mm high since 0.1.6, whatever the tread.
                    if name.contains("stair") {
                        found.retain(|d| !is_step_number(d));
                    }
                    let more = found.len().saturating_sub(6);
                    wrong.extend(found.into_iter().take(6).map(|d| format!("{name}{way}{d}")));
                    if more > 0 {
                        wrong.push(format!("{name}{way}: {more} more"));
                    }
                }
            }
        }
    }
    assert!(count > 0, "no files in {}", folder().display());
    assert!(wrong.is_empty(), "{}", wrong.join("\n"));
}

/// Whether a difference is the height of a step number: it followed the tread, and is 120 mm now, or 240 mm in a stair that
/// was made twice as large.
fn is_step_number(found: &str) -> bool {
    found.contains(".texts[")
        && found.contains("].height: ")
        && (found.ends_with(" is now 0.12") || found.ends_with(" is now 0.24"))
}

/// Whether a difference is a volume of a slab or a wall that is less than it was.
fn is_smaller_volume(found: &str) -> bool {
    let of = |one: &str| found.contains(one) && found.contains("].volume: ");
    let numbers = found
        .rsplit_once(": ")
        .and_then(|(_, n)| n.split_once(" is now "));
    let parsed = numbers.and_then(|(a, b)| a.parse::<f64>().ok().zip(b.parse::<f64>().ok()));
    (of("shapes.slabs[") || of("shapes.walls["))
        && parsed.is_some_and(|(old, new)| 0.0 <= new && new < old)
}

/// The first space and table styles are not those of earlier files (0.1.4), so the lists of names are not compared.
fn forget_new_styles(seen: &mut Value) {
    seen["names"]["space_styles"] = Value::Null;
    seen["names"]["table_styles"] = Value::Null;
}

/// Tables stay behind when objects are pasted, and one of a changed style is only in a file with a list.
fn forget_tables(seen: &mut Value) {
    seen["names"]["table_styles"] = Value::Null;
    seen["shapes"]["tables"] = Value::Null;
    seen.as_object_mut()
        .unwrap()
        .retain(|key, _| !key.starts_with("table "));
}

fn forget_names(seen: &mut Value) {
    seen["names"] = Value::Null;
    for object in seen["shapes"].as_object_mut().unwrap().values_mut() {
        for one in object.as_array_mut().into_iter().flatten() {
            one["record"] = Value::Null;
        }
    }
}

/// Leave out what may differ between versions: how a record is written is no part of how it looks.
fn prepare(seen: &mut Value) {
    match seen {
        Value::Object(all) => {
            // Lists of styles: their names are looked at apart.
            all.retain(|key, v| !key.ends_with("styles") || v.is_array());
            if let Some(record) = all.get_mut("record") {
                *record =
                    json!({"style": record["settings"]["style"], "tag": record["settings"]["tag"]});
            }
            all.values_mut().for_each(prepare);
        }
        Value::Array(all) => all.iter_mut().for_each(prepare),
        _ => {}
    }
}

#[test]
#[ignore = "only to write the files of a release"]
fn write_the_files_of_this_version() {
    let to =
        PathBuf::from(std::env::var("OLD_FILES").expect("OLD_FILES is the folder to write in"));
    fs::create_dir_all(&to).unwrap();
    for (name, edits) in cases().into_iter().chain(cut_cases()) {
        let s = open();
        // One at a time, as the user draws. What a version cannot do yet, it leaves out.
        for edit in edits {
            if let Err(e) = ask(&json!({"do": "apply", "session": s, "edits": [edit]})) {
                println!("{name}: {} left out: {e}", edit["do"]);
            }
        }
        let saved = ask(&json!({"do": "save", "session": s})).unwrap();
        if KINDS
            .iter()
            .all(|k| saved[*k].as_array().is_none_or(Vec::is_empty))
        {
            println!("{name}: nothing to write");
            continue;
        }
        let plan = new_plan(&s, &saved);
        let seen = look(&saved, &plan).unwrap();
        let text =
            serde_json::to_string(&json!({"saved": saved, "plan": plan, "seen": seen})).unwrap();
        fs::write(to.join(format!("{name}.json")), text).unwrap();
    }
}

fn wall(n: u32, from: [f64; 2], to: [f64; 2], settings: Value) -> Value {
    json!({"do": "add_wall", "id": id(n), "start": from, "end": to, "settings": settings})
}

fn door(n: u32, kind: &str, at: [f64; 3], settings: Value) -> Value {
    json!({"do": "add_door", "id": id(n), "kind": kind, "at": at, "settings": settings})
}

/// Four walls around a room of 5 by 4 m.
fn room(first: u32, settings: &Value) -> Vec<Value> {
    let c = [[0.0, 0.0], [5.0, 0.0], [5.0, 4.0], [0.0, 4.0]];
    (0..4)
        .map(|i| wall(first + i as u32, c[i], c[(i + 1) % 4], settings.clone()))
        .collect()
}

/// One of each object, with settings of its own and with values left open.
fn cases() -> Vec<(&'static str, Vec<Value>)> {
    let mirror = |ids: Vec<u32>| {
        let ids: Vec<String> = ids.into_iter().map(id).collect();
        json!({"do": "transform", "ids": ids, "by": {"kind": "mirror", "point": [0, 10], "direction": [1, 0]}})
    };
    let larger = |n: u32| json!({"do": "change_unit", "ids": [id(n)], "factor": 2.0});
    let layers = json!([
        {"name": "Boards", "thickness": 0.03, "kind": "finish"},
        {"name": "Blocks", "thickness": 0.2, "kind": "core"},
        {"name": "Insulation", "thickness": 0.1, "kind": "finish"},
        {"name": "Render", "thickness": 0.02, "kind": "finish"}]);
    let own_wall =
        json!({"do": "add_style", "style": {"name": "Own", "height": 3.1, "layers": layers}});
    let outside = "Outside wall 350 mm";
    let slab_at = |from: [f64; 2], to: [f64; 2]| json!({"kind": "rectangle", "from": from, "to": to, "along": [1, 0]});
    let slab = |n: u32, outline: Value, settings: Value| json!({"do": "add_slab", "id": id(n), "outline": outline, "settings": settings});
    let member = |n: u32, kind: &str, start: [f64; 3], end: Value, settings: Value| json!({"do": "add_member", "id": id(n), "kind": kind, "start": start, "end": end, "settings": settings});
    let stair = |n: u32, at: [f64; 3], turns: Value, towards: [f64; 2], settings: Value| json!({"do": "add_stair", "id": id(n), "start": at, "turns": turns, "towards": towards, "settings": settings});
    let railing = |n: u32, points: Value, settings: Value| json!({"do": "add_railing", "id": id(n), "points": points, "settings": settings});
    let curtain = |n: u32, from: [f64; 2], to: [f64; 2], settings: Value| json!({"do": "add_curtain_wall", "id": id(n), "start": from, "end": to, "settings": settings});
    let tag = |n: u32, of: u32, settings: Value| json!({"do": "add_tag", "id": id(n), "element": id(of), "settings": settings});
    let space = |n: u32, place: Value, settings: Value| json!({"do": "add_space", "id": id(n), "place": place, "z": 0.0, "settings": settings});
    let profile = |of: &str, name: &str, kind: &str| {
        json!({"do": "add_profile_style", "style": {"of": of, "height": 3.2, "name": name, "material": "steel", "profile":
            {"kind": kind, "width": 0.16, "depth": 0.24, "web_thickness": 0.01, "flange_thickness": 0.015, "wall_thickness": 0.009}}})
    };
    let window = json!({"name": "Own", "width": 1.6, "height": 1.1, "leaves": ["side_end", "tilt", "fixed"],
        "frame_width": 0.06, "frame_depth": 0.08, "frame_material": "painted_timber", "leaf_width": 0.05,
        "leaf_depth": 0.07, "glass_thickness": 0.024, "bar_rows": 1, "bar_columns": 2, "bar_width": 0.02,
        "interior_sill": true, "exterior_sill": false, "sill_projection": 0.06});
    let rail = json!({"name": "Own", "height": 0.95, "top_rail": null, "post_spacing": 0.9, "post_size": 0.04,
        "infill": "bars", "clear_gap": 0.12, "infill_diameter": 0.012, "bottom_gap": 0.08});
    let glass = json!({"name": "Own", "height": 4.0, "cell_width": 1.1, "storey_height": 2.8, "spandrel_height": 0.6,
        "mullion_width": 0.06, "mullion_depth": 0.14, "transom_width": 0.05, "transom_depth": 0.1,
        "mullion_caps": true, "transom_caps": false, "cap_depth": 0.03, "glass_thickness": 0.028,
        "glass_gap": 0.01, "through": "transoms"});
    // A changed copy of a starting style, for kinds with many values. Earlier versions do not have all kinds.
    let defaults = ask(&json!({"do": "defaults"})).unwrap();
    let changed = |list: &str, values: Value| {
        let mut style = defaults[list]["styles"][0].clone();
        for (key, value) in values.as_object().unwrap() {
            style[key] = value.clone();
        }
        style
    };
    let square = json!([[0.5, 0.5], [4.5, 0.5], [4.5, 3.5], [0.5, 3.5]]);
    vec![
        ("wall_plain", vec![
            wall(1, [0.0, 0.0], [4.0, 0.0], json!({})),
            wall(2, [0.0, 2.0], [4.0, 3.0], json!({"height": 3.0, "elevation": 0.4, "alignment": "right",
                "alignment_offset": 0.1, "load_bearing": false, "cleanup_radius": 0.0, "name": "A", "tag": "W1"})),
            wall(3, [0.0, 6.0], [4.0, 6.0], json!({"style": "Partition 100 mm", "height": null, "alignment": "left"})),
        ]),
        ("wall_layers", vec![
            wall(1, [0.0, 0.0], [4.0, 0.0], json!({"style": outside})),
            wall(2, [0.0, 2.0], [4.0, 2.0], json!({"style": outside, "alignment": "left", "height": null})),
            wall(3, [4.0, 5.0], [0.0, 4.0], json!({"style": outside, "alignment": "right", "alignment_offset": 0.05})),
            own_wall.clone(),
            wall(4, [0.0, 7.0], [4.0, 7.0], json!({"style": "Own", "height": null})),
        ]),
        ("wall_layers_joined", room(1, &json!({"style": outside, "alignment": "right"})).into_iter().chain([
            wall(5, [2.0, 0.0], [2.0, 4.0], json!({"style": "Partition 100 mm"})),
            door(6, "door", [1.0, 0.0, 0.0], json!({"width": 0.8, "height": 2.05, "alignment": "exterior", "aperture": 30.0})),
            door(7, "opening", [3.5, 0.0, 0.0], json!({"width": 1.0, "height": 1.2, "elevation": 0.9, "alignment": "interior", "cut_depth": 0.15})),
            door(8, "window", [5.0, 2.0, 0.0], json!({"style": "Two leaves", "width": null, "height": null, "elevation": 0.8, "alignment": "exterior"})),
        ]).collect()),
        ("wall_layers_of_one_size", vec![
            json!({"do": "add_style", "style": {"name": "Own", "height": 2.7, "layers": [
                {"name": "Outside board", "thickness": 0.02, "kind": "finish"}, {"name": "Studs", "thickness": 0.1, "kind": "core"},
                {"name": "Inside board", "thickness": 0.02, "kind": "finish"}]}}),
            wall(1, [0.0, 0.0], [4.0, 0.0], json!({"style": "Own"})),
        ]),
        ("wall_layers_mirrored", vec![
            wall(1, [0.0, 0.0], [4.0, 0.0], json!({"style": outside, "alignment": "left"})),
            door(2, "door", [1.5, 0.0, 0.0], json!({"width": 0.9, "height": 2.0, "aperture": 40.0})),
            mirror(vec![1]),
        ]),
        ("wall_layers_scaled", vec![
            own_wall.clone(),
            wall(1, [0.0, 0.0], [4.0, 0.0], json!({"style": "Own", "height": null, "alignment": "left"})),
            door(2, "window", [2.0, 0.0, 0.0], json!({"style": "One leaf", "width": null, "height": null, "elevation": 0.9})),
            json!({"do": "change_unit", "ids": [id(1), id(2)], "factor": 2.0}),
        ]),
        ("door", vec![
            wall(1, [0.0, 0.0], [9.0, 0.0], json!({})),
            door(2, "door", [1.0, 0.0, 0.0], json!({})),
            door(3, "door", [3.0, 0.0, 0.0], json!({"width": 0.7, "height": 2.0, "opens_to": "right", "hinge": "end",
                "aperture": 25.0, "maximum_aperture": 90.0, "alignment": "interior", "alignment_offset": 0.02, "tag": "D1"})),
            door(4, "door", [5.0, 0.0, 0.0], json!({"horizontal_alignment": "left", "vertical_alignment": "top", "elevation": 2.1})),
            door(5, "door", [0.0, 5.0, 0.0], json!({})),
        ]),
        ("door_mirrored", vec![
            wall(1, [0.0, 0.0], [6.0, 0.0], json!({})),
            door(2, "door", [1.0, 0.0, 0.0], json!({"aperture": 35.0, "hinge": "end"})),
            mirror(vec![1]),
            door(3, "door", [0.0, 5.0, 0.0], json!({"aperture": 35.0, "width": 0.8})),
            mirror(vec![3]),
        ]),
        ("opening", vec![
            wall(1, [0.0, 0.0], [6.0, 0.0], json!({})),
            door(2, "opening", [1.0, 0.0, 0.0], json!({})),
            door(3, "opening", [3.0, 0.0, 0.0], json!({"width": 0.6, "height": 1.7, "elevation": 0.5, "alignment": "exterior", "cut_depth": 0.1})),
            door(4, "opening", [5.0, 0.0, 0.0], json!({"width": 0.6, "height": 1.0, "elevation": 0.2, "cut_depth": 0.1})),
        ]),
        ("window", vec![
            wall(1, [0.0, 0.0], [9.0, 0.0], json!({})),
            door(2, "window", [1.0, 0.0, 0.0], json!({"style": "One leaf", "width": null, "height": null, "elevation": 0.9})),
            door(3, "window", [3.5, 0.0, 0.0], json!({"style": "Two leaves", "width": 1.5, "height": 1.2, "elevation": 0.9, "opens_to": "right"})),
            json!({"do": "add_window_style", "style": window}),
            door(4, "window", [6.5, 0.0, 0.0], json!({"style": "Own", "width": null, "height": null, "elevation": 0.8, "tag": "F2"})),
        ]),
        ("slab", vec![
            slab(1, slab_at([0.0, 0.0], [5.0, 4.0]), json!({})),
            slab(2, slab_at([6.0, 0.0], [9.0, 4.0]), json!({"alignment": "bottom", "elevation": 3.0, "name": "B"})),
            json!({"do": "add_slab_style", "style": {"name": "Own", "layers": [
                {"name": "Tiles", "thickness": 0.015, "kind": "finish"}, {"name": "Concrete", "thickness": 0.18, "kind": "core"}]}}),
            slab(3, json!({"kind": "area", "area": {"boundary": [[0, 6], [5, 6], [5, 8], [3, 8], [3, 10], [0, 10]],
                "holes": [[[1, 7], [2, 7], [2, 8], [1, 8]]]}}), json!({"style": "Own", "alignment": "centre"})),
            slab(4, slab_at([12.0, 0.0], [14.0, 2.0]), json!({"style": "Own"})),
            larger(4),
        ]),
        ("slab_own_layers", vec![
            json!({"do": "add_slab_style", "style": {"name": "Own", "layers": [
                {"name": "Tiles", "thickness": 0.015, "kind": "finish"}, {"name": "Screed", "thickness": 0.06, "kind": "finish"},
                {"name": "Concrete", "thickness": 0.18, "kind": "core"}]}}),
            slab(1, slab_at([0.0, 0.0], [5.0, 4.0]), json!({"style": "Own", "load_bearing": false, "link_to_level": false,
                "description": "Ground floor", "tag": "S1"})),
            json!({"do": "set_slab_layer", "ids": [id(1)], "layer": 1, "thickness": 0.09}),
            slab(2, slab_at([6.0, 0.0], [9.0, 4.0]), json!({"style": "Own", "alignment": "bottom"})),
            json!({"do": "set_slab_layer", "ids": [id(2)], "layer": 0, "thickness": 0.03}),
            json!({"do": "set_slab_layer", "ids": [id(2)], "layer": 2, "thickness": 0.25}),
            larger(2),
        ]),
        ("slab_pieces", vec![
            slab(1, slab_at([0.0, 0.0], [6.0, 4.0]), json!({})),
            json!({"do": "subtract_from_slabs", "ids": [id(1)], "areas": [
                {"boundary": [[2.5, -1], [3.5, -1], [3.5, 5], [2.5, 5]], "holes": []},
                {"boundary": [[1, 1], [2, 1], [2, 2], [1, 2]], "holes": []}]}),
            json!({"do": "add_to_slabs", "ids": [id(1)], "areas": [
                {"boundary": [[5, 3], [8, 3], [8, 6], [5, 6]], "holes": []}]}),
        ]),
        ("guide", vec![
            wall(1, [0.0, 0.0], [6.0, 0.0], json!({})),
            json!({"do": "add_guide", "id": id(2), "start": [0, -2], "end": [0, 6], "settings": {}}),
            json!({"do": "add_guide_style", "style": changed("guide_styles", json!({"name": "Own", "label": "hexagon",
                "text_height": 0.4, "text_place": "start", "text_direction": "along", "in_front": true}))}),
            json!({"do": "add_guide", "id": id(3), "start": [-2, 0], "end": [8, 1], "settings": {"style": "Own", "name": "K",
                "description": "Axis", "enabled": false, "top": 7.0, "bottom": -2.0, "elevation": 0.5}}),
            json!({"do": "add_guide", "id": id(4), "start": [-2, 5], "end": [8, 5], "settings": {"style": "Own",
                "text_direction": "horizontal", "text_place": "both"}}),
            json!({"do": "add_guide_grid", "ids": [id(5), id(6), id(7)], "from": [10, 0], "to": [14, 4],
                "rows": 1, "columns": 2, "first_row": "A", "first_column": "1"}),
            larger(4),
        ]),
        ("table", vec![
            wall(1, [0.0, 0.0], [9.0, 0.0], json!({})),
            door(2, "door", [1.0, 0.0, 0.0], json!({"tag": "D1", "width": 0.9, "height": 2.0})),
            door(3, "door", [3.0, 0.0, 0.0], json!({"tag": "D2", "width": 0.8, "height": 2.0})),
            door(4, "window", [6.0, 0.0, 0.0], json!({"style": "One leaf", "width": 0.9, "height": 1.0, "elevation": 0.9})),
            json!({"do": "add_table", "id": id(5), "settings": {}}),
            json!({"do": "add_table_style", "style": changed("table_styles", json!({"name": "Own"}))}),
            json!({"do": "add_table", "id": id(6), "settings": {"style": "Own", "name": "Picked", "dynamic": false, "objects": [id(3)]}}),
            json!({"do": "add_table", "id": id(7), "settings": {"style": "Windows", "styles": ["One leaf"]}}),
            json!({"do": "add_table", "id": id(8), "settings": {"style": "Windows"}}),
        ]),
        ("column_beam", vec![
            member(1, "column", [0.0, 0.0, 0.0], json!(null), json!({})),
            member(2, "column", [2.0, 0.0, 0.2], json!(null), json!({"width": 0.25, "depth": 0.4, "height": 2.4, "rotation": 30.0, "alignment": "bottom_left"})),
            profile("column", "Tube", "rect_hollow"),
            profile("column", "Round", "circ_hollow"),
            profile("column", "Full", "circle"),
            member(3, "column", [4.0, 0.0, 0.0], json!(null), json!({"style": "Tube", "height": null})),
            member(4, "column", [6.0, 0.0, 0.0], json!(null), json!({"style": "Round"})),
            member(5, "column", [8.0, 0.0, 0.0], json!(null), json!({"style": "Full"})),
            member(6, "beam", [0.0, 3.0, 2.7], json!([5, 3, 2.7]), json!({})),
            member(7, "beam", [0.0, 5.0, 2.7], json!([5, 6, 3.5]), json!({"style": "IPE 270", "rotation": 15.0, "horizontal_offset": 0.1, "vertical_offset": -0.05})),
            member(8, "beam", [0.0, 8.0, 2.7], json!([5, 8, 2.7]), json!({"style": "Glulam 140 x 400 mm", "width": 0.2, "alignment": "middle_centre"})),
            mirror(vec![7]),
            larger(3),
        ]),
        ("beams_joined", vec![
            member(1, "beam", [0.0, 0.0, 2.7], json!([5, 0, 2.7]), json!({})),
            member(2, "beam", [5.0, 0.0, 2.7], json!([5, 4, 2.7]), json!({})),
            member(3, "beam", [2.5, 0.0, 2.7], json!([2.5, 4, 2.7]), json!({})),
        ]),
        ("stair_steps_given", vec![
            stair(1, [0.0, 0.0, 0.0], json!([]), [5.0, 0.0], json!({"steps": 16, "height": 2.8, "tread": 0.28})),
            stair(2, [0.0, 3.0, 0.5], json!([[2.5, 3]]), [2.5, 9.0], json!({"steps": 18, "height": 3.0, "width": 1.2, "tread": 0.26, "alignment": "left"})),
        ]),
        ("stair_steps_open", [2.2, 2.7, 3.0, 3.4, 4.5].iter().enumerate().map(|(i, h)| {
            stair(i as u32 + 1, [0.0, 3.0 * i as f64, 0.0], json!([]), [9.0, 3.0 * i as f64], json!({"steps": null, "height": h, "tread": 0.28}))
        }).collect()),
        ("stair_steps_open_turn", vec![
            stair(1, [0.0, 0.0, 0.0], json!([[2.0, 0]]), [2.0, 9.0], json!({"steps": null, "height": 2.7, "tread": 0.25})),
            stair(2, [5.0, 0.0, 0.0], json!([]), [14.0, 0.0], json!({"steps": null, "height": 2.7, "tread": 0.28})),
            larger(2),
        ]),
        ("stair_style", vec![
            json!({"do": "add_stair_style", "style": {"name": "Own", "slab_thickness": 0.12, "shows_arrow": true,
                "shows_numbers": false, "comfort_rule": false}}),
            stair(1, [0.0, 0.0, 0.0], json!([]), [5.0, 0.0], json!({"style": "Own", "steps": 14, "height": 2.8, "tread": 0.25, "alignment": "right"})),
            slab(2, slab_at([-1.0, -2.0], [6.0, 2.0]), json!({"elevation": 2.8})),
            json!({"do": "subtract_stair", "id": id(2), "stair": id(1), "free_height": 2.1}),
        ]),
        ("railing", vec![
            railing(1, json!([[0, 0, 0], [3, 0, 0], [3, 2, 0]]), json!({})),
            json!({"do": "add_railing_style", "style": rail}),
            railing(2, json!([[0, 4, 0], [3, 4, 1]]), json!({"style": "Own", "height": null, "alignment": "left", "alignment_offset": 0.05})),
            railing(3, json!([[0, 6, 0], [3, 6, 0]]), json!({"style": "Horizontal bars", "height": 1.2, "elevation": 0.3})),
            railing(4, json!([[0, 8, 0], [3, 8, 0]]), json!({"style": "Own"})),
            larger(4),
        ]),
        ("curtain_wall", vec![
            curtain(1, [0.0, 0.0], [6.0, 0.0], json!({})),
            json!({"do": "add_curtain_wall_style", "style": glass}),
            curtain(2, [0.0, 3.0], [5.0, 4.0], json!({"style": "Own", "height": null, "alignment": "left", "alignment_offset": 0.1})),
            curtain(3, [0.0, 6.0], [5.0, 6.0], json!({"style": "Glass with spandrels", "height": 6.05, "elevation": 0.2, "alignment": "right"})),
            curtain(4, [0.0, 9.0], [5.0, 9.0], json!({"style": "Own", "height": null})),
            mirror(vec![4]),
            curtain(5, [0.0, 12.0], [3.0, 12.0], json!({"style": "Own"})),
            larger(5),
        ]),
        ("curtain_walls_joined", vec![
            curtain(1, [0.0, 0.0], [6.0, 0.0], json!({})),
            curtain(2, [6.0, 0.0], [6.0, 4.0], json!({})),
            wall(3, [0.0, 0.0], [0.0, 4.0], json!({"style": outside})),
        ]),
        ("space", room(1, &json!({"style": outside})).into_iter().chain([
            space(5, json!({"kind": "room", "at": [2, 2]}), json!({"name": "Hall", "height": 2.5})),
            json!({"do": "add_space_style", "style": {"name": "Own", "hatch": {"pattern": "Hatch1", "scale": 0.5, "rotation": 45.0,
                "colour": null}, "outline_in_plan": false, "outline_elsewhere": true, "text": "%<tag>%: %<perimeter>%",
                "text_height": 0.3, "border": true, "hatch_below_label": false}}),
            space(6, json!({"kind": "outline", "area": {"boundary": square, "holes": []}}), json!({"style": "Own", "height": 3.0,
                "tag": "R1", "area_type": "built"})),
            space(7, json!({"kind": "outline", "area": {"boundary": [[8, 0], [12, 0], [12, 3], [8, 3]], "holes": [[[9, 1], [10, 1], [10, 2], [9, 2]]]}}), json!({})),
            larger(7),
        ]).collect()),
        ("tag", vec![
            wall(1, [0.0, 0.0], [9.0, 0.0], json!({})),
            door(2, "door", [1.0, 0.0, 0.0], json!({"tag": "D1"})),
            door(3, "window", [5.0, 0.0, 0.0], json!({"style": "One leaf", "width": null, "height": null, "elevation": 0.9, "tag": "F1", "name": "Front"})),
            tag(4, 2, json!({})),
            json!({"do": "add_tag_style", "style": {"name": "Own", "text": "%<tag>% %<width>%", "text_height": 0.2, "frame": "hexagon"}}),
            tag(5, 3, json!({"style": "Own", "orientation": "vertical"})),
            tag(6, 3, json!({"fixed_position": true, "orientation": "aligned", "text": "Own text %<height>%"})),
        ]),
        ("section", vec![
            json!({"do": "add_section", "id": id(1), "start": [0, 0], "end": [6, 0], "towards": [3, 5]}),
            json!({"do": "add_section", "id": id(2), "start": [0, 5], "end": [6, 7], "towards": [3, 0],
                "settings": {"reference": "K", "name": "Long", "elevation": 1.0, "depth": 4.0}}),
        ]),
    ]
}

/// Walls and slabs that share space, so that a later change of the cuts is seen.
fn cut_cases() -> Vec<(&'static str, Vec<Value>)> {
    let outside = "Outside wall 350 mm";
    let slab_at = |from: [f64; 2], to: [f64; 2]| json!({"kind": "rectangle", "from": from, "to": to, "along": [1, 0]});
    let area = |b: Value| json!({"kind": "area", "area": {"boundary": b, "holes": []}});
    let slab = |n: u32, outline: Value, settings: Value| json!({"do": "add_slab", "id": id(n), "outline": outline, "settings": settings});
    let member = |n: u32, kind: &str, start: [f64; 3], end: Value, settings: Value| json!({"do": "add_member", "id": id(n), "kind": kind, "start": start, "end": end, "settings": settings});
    let defaults = ask(&json!({"do": "defaults"})).unwrap();
    let style_of = |name: &str| {
        defaults["wall_styles"]["styles"]
            .as_array()
            .unwrap()
            .iter()
            .find(|s| s["name"] == name)
            .unwrap()
            .clone()
    };
    let wrapped = |wrap: &str| {
        let mut style = style_of(outside);
        style["name"] = json!(format!("Wrap {wrap}"));
        style["layers"][3]["attributes"] =
            json!({ "colour": { "own": "#c04020" }, "layer": { "own": "Walls::Render" } });
        style["layers"][0]["attributes"] = json!({ "colour": { "own": "#20c040" } });
        style["attributes"] = json!({ "own": {} });
        style["layers"][3]["wrap"] = json!(wrap);
        style["layers"][0]["wrap"] = json!(wrap);
        json!({"do": "add_style", "style": style})
    };
    let two_cores = json!({"do": "add_slab_style", "style": {"name": "Two", "layers": [
        {"name": "Tiles", "thickness": 0.02, "kind": "finish"}, {"name": "Concrete", "thickness": 0.15, "kind": "core"},
        {"name": "Board", "thickness": 0.03, "kind": "finish"}]}});
    let all_finish = json!({"do": "add_slab_style", "style": {"name": "Soft", "layers": [
        {"name": "Screed", "thickness": 0.07, "kind": "finish"}, {"name": "Felt", "thickness": 0.04, "kind": "finish"}]}});
    let squares = |first: u32, z: f64, settings: Value| -> Vec<Value> {
        let c = [[0.0, 0.0], [6.0, 0.0], [6.0, 5.0], [0.0, 5.0]];
        (0..4)
            .map(|i| {
                wall(first + i as u32, c[i], c[(i + 1) % 4], {
                    let mut s = settings.clone();
                    s["elevation"] = json!(z);
                    s
                })
            })
            .collect()
    };
    vec![
        (
            "zz_cut_wall_through_slab",
            vec![
                wall(1, [0.0, 0.0], [5.0, 0.0], json!({"style": outside})),
                slab(
                    2,
                    slab_at([-1.0, -1.0], [6.0, 1.0]),
                    json!({"elevation": 1.5}),
                ),
                wall(
                    3,
                    [0.0, 4.0],
                    [5.0, 4.0],
                    json!({"style": "Partition 100 mm"}),
                ),
                slab(
                    4,
                    slab_at([-1.0, 3.0], [6.0, 5.0]),
                    json!({"elevation": 1.0, "alignment": "bottom"}),
                ),
                wall(5, [0.0, 8.0], [5.0, 8.0], json!({})),
                slab(
                    6,
                    slab_at([-1.0, 7.0], [6.0, 9.0]),
                    json!({"elevation": 2.0, "alignment": "centre"}),
                ),
            ],
        ),
        (
            "zz_cut_room_floor_roof",
            squares(1, -0.29, json!({"style": outside, "alignment": "right"}))
                .into_iter()
                .chain([
                    slab(5, slab_at([-0.4, -0.4], [6.4, 5.4]), json!({})),
                    slab(
                        6,
                        slab_at([-0.4, -0.4], [6.4, 5.4]),
                        json!({"elevation": 2.41}),
                    ),
                    wall(
                        7,
                        [3.0, 0.0],
                        [3.0, 5.0],
                        json!({"style": "Partition 100 mm", "elevation": -0.29}),
                    ),
                ])
                .collect(),
        ),
        (
            "zz_cut_room_inside",
            squares(1, -0.29, json!({"style": outside, "alignment": "left"}))
                .into_iter()
                .chain([
                    slab(5, slab_at([0.1, 0.1], [5.9, 4.9]), json!({})),
                    wall(6, [0.0, 2.0], [6.0, 2.0], json!({"elevation": -0.29})),
                ])
                .collect(),
        ),
        (
            "zz_cut_wraps",
            [wrapped("ends"), wrapped("both")]
                .into_iter()
                .chain(squares(1, -0.29, json!({"style": "Wrap ends"})))
                .chain([
                    wall(
                        5,
                        [0.0, 8.0],
                        [5.0, 8.0],
                        json!({"style": "Wrap both", "elevation": -0.29}),
                    ),
                    door(6, "door", [2.0, 8.0, 0.0], json!({})),
                    slab(7, slab_at([-1.0, -1.0], [7.0, 9.0]), json!({})),
                ])
                .collect(),
        ),
        (
            "zz_cut_openings",
            vec![
                wall(1, [0.0, 0.0], [9.0, 0.0], json!({"style": outside})),
                door(2, "door", [1.0, 0.0, 0.0], json!({})),
                door(3, "window", [4.0, 0.0, 0.0], json!({"elevation": 0.9})),
                door(
                    4,
                    "opening",
                    [7.0, 0.0, 0.0],
                    json!({"width": 1.0, "height": 1.2, "elevation": 0.6, "cut_depth": 0.15}),
                ),
                slab(
                    5,
                    slab_at([-1.0, -1.0], [10.0, 1.0]),
                    json!({"elevation": 1.0}),
                ),
            ],
        ),
        (
            "zz_cut_columns_beams",
            vec![
                wall(
                    1,
                    [0.0, 0.0],
                    [6.0, 0.0],
                    json!({"style": outside, "elevation": -0.29}),
                ),
                wall(
                    2,
                    [6.0, 0.0],
                    [6.0, 5.0],
                    json!({"style": outside, "elevation": -0.29}),
                ),
                slab(3, slab_at([-1.0, -1.0], [7.0, 6.0]), json!({})),
                member(4, "column", [0.1, 0.0, -0.29], json!(null), json!({})),
                member(
                    5,
                    "column",
                    [6.0, 2.5, 0.0],
                    json!(null),
                    json!({"width": 0.4, "depth": 0.4, "rotation": 20.0}),
                ),
                member(6, "beam", [0.0, 0.0, 2.4], json!([6, 5, 2.4]), json!({})),
                member(7, "beam", [3.0, -1.0, 0.0], json!([3, 6, 0.0]), json!({})),
            ],
        ),
        (
            "zz_cut_slabs_each_other",
            vec![
                two_cores.clone(),
                all_finish.clone(),
                slab(1, slab_at([0.0, 0.0], [5.0, 4.0]), json!({})),
                slab(
                    2,
                    slab_at([3.0, 1.0], [8.0, 5.0]),
                    json!({"style": "Two", "elevation": -0.05}),
                ),
                slab(
                    3,
                    slab_at([1.0, 2.0], [4.0, 6.0]),
                    json!({"style": "Soft", "elevation": 0.02}),
                ),
                slab(
                    4,
                    slab_at([2.0, -1.0], [2.5, 7.0]),
                    json!({"elevation": -0.1}),
                ),
                slab(
                    5,
                    slab_at([10.0, 0.0], [14.0, 4.0]),
                    json!({"style": "Soft"}),
                ),
                slab(
                    6,
                    slab_at([12.0, 2.0], [16.0, 6.0]),
                    json!({"style": "Soft"}),
                ),
                slab(
                    7,
                    slab_at([20.0, 0.0], [24.0, 4.0]),
                    json!({"style": "Two"}),
                ),
                slab(
                    8,
                    slab_at([20.0, 0.0], [24.0, 4.0]),
                    json!({"style": "Two"}),
                ),
            ],
        ),
        (
            "zz_cut_layers_scaled",
            vec![
                two_cores.clone(),
                wall(
                    1,
                    [0.0, 0.0],
                    [4.0, 0.0],
                    json!({"style": outside, "elevation": -0.5}),
                ),
                slab(
                    2,
                    slab_at([-1.0, -1.0], [5.0, 1.0]),
                    json!({"style": "Two"}),
                ),
                json!({"do": "set_slab_layer", "ids": [id(2)], "layer": 1, "thickness": 0.22}),
                json!({"do": "change_unit", "ids": [id(1), id(2)], "factor": 2.0}),
                wall(
                    3,
                    [0.0, 10.0],
                    [4.0, 10.0],
                    json!({"style": outside, "alignment": "left", "elevation": -0.3}),
                ),
                slab(
                    4,
                    slab_at([-1.0, 9.0], [5.0, 11.0]),
                    json!({"style": "Two", "alignment": "bottom", "elevation": -0.1}),
                ),
                json!({"do": "transform", "ids": [id(3)], "by": {"kind": "mirror", "point": [0, 10], "direction": [1, 0]}}),
            ],
        ),
        (
            "zz_cut_angled_holes",
            vec![
                wall(
                    1,
                    [0.0, 0.0],
                    [4.33, 2.5],
                    json!({"style": outside, "elevation": -0.29}),
                ),
                wall(
                    2,
                    [4.33, 2.5],
                    [2.0, 6.0],
                    json!({"style": "Generic 300 mm", "elevation": -0.29}),
                ),
                wall(
                    3,
                    [1.0, 3.0],
                    [3.0, 3.0],
                    json!({"style": "Partition 100 mm", "elevation": -0.29}),
                ),
                json!({"do": "add_slab", "id": id(4), "outline": {"kind": "area", "area": {"boundary": [[-1, -1], [6, 1], [5, 7], [0, 6]],
                "holes": [[[1.5, 2.5], [2.5, 2.5], [2.5, 3.5], [1.5, 3.5]]]}}, "settings": {}}),
                slab(
                    5,
                    area(json!([[2.0, 0.0], [3.0, 0.5], [2.6, 1.4]])),
                    json!({"elevation": 1.3, "style": "Floor 290 mm"}),
                ),
            ],
        ),
        (
            "zz_cut_slab_pieces",
            vec![
                wall(
                    1,
                    [0.0, 2.0],
                    [8.0, 2.0],
                    json!({"style": outside, "elevation": -0.29}),
                ),
                slab(2, slab_at([0.0, 0.0], [6.0, 4.0]), json!({})),
                json!({"do": "subtract_from_slabs", "ids": [id(2)], "areas": [
                {"boundary": [[2.5, -1], [3.5, -1], [3.5, 5], [2.5, 5]], "holes": []}]}),
                json!({"do": "add_to_slabs", "ids": [id(2)], "areas": [
                {"boundary": [[5, 3], [8, 3], [8, 6], [5, 6]], "holes": []}]}),
            ],
        ),
        (
            "zz_cut_two_storeys",
            squares(1, -0.29, json!({"style": outside}))
                .into_iter()
                .chain(squares(11, 2.71, json!({"style": outside})))
                .chain([
                    slab(5, slab_at([-0.4, -0.4], [6.4, 5.4]), json!({})),
                    slab(
                        6,
                        slab_at([-0.4, -0.4], [6.4, 5.4]),
                        json!({"elevation": 3.0}),
                    ),
                    slab(
                        7,
                        slab_at([-0.4, -0.4], [6.4, 5.4]),
                        json!({"elevation": 6.0}),
                    ),
                    wall(
                        8,
                        [3.0, 0.0],
                        [3.0, 5.0],
                        json!({"style": "Generic 300 mm", "elevation": -0.29, "height": 6.29}),
                    ),
                ])
                .collect(),
        ),
    ]
}
