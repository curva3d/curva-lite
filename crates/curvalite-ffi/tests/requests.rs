//! The requests as C# makes them.

use curvalite::answer;
use serde_json::{Value, json};

fn ask(request: &Value) -> Value {
    serde_json::from_str(&answer(request.to_string().as_bytes())).unwrap()
}

fn ok(request: &Value) -> Value {
    let a = ask(request);
    assert!(a.get("error").is_none(), "{a}");
    a["ok"].clone()
}

fn open() -> Value {
    let objects = concat!(env!("CARGO_MANIFEST_DIR"), "/../../opo");
    ok(&json!({"do": "open", "objects": objects}))
}

const WALL: &str = "00000000-0000-0000-0000-000000000001";
const DOOR: &str = "00000000-0000-0000-0000-00000000000b";

fn draw(session: &Value) -> Value {
    ok(&json!({"do": "apply", "session": session, "edits": [
        {"do": "add_wall", "id": WALL, "start": [0, 0], "end": [4, 0]},
        {"do": "add_door", "id": DOOR, "at": [1.5, 0.1, 0], "opens_towards": [1.5, -1],
         "settings": {"width": 0.9}}
    ]}))
}

#[test]
fn a_wall_and_a_door_are_drawn_saved_and_read_back() {
    let s = open();
    let c = draw(&s);
    assert_eq!(c["walls"][0]["solid"]["kind"], "difference");
    assert_eq!(c["walls"][0]["material"], "concrete_block");
    assert_eq!(c["doors"][0]["in_wall"], true);
    assert_eq!(c["doors"][0]["record"]["settings"]["opens_to"], "right");
    let saved = ok(&json!({"do": "save", "session": s}));
    let other = open();
    let load = json!({"do": "load", "session": other, "file": saved});
    let loaded = ok(&load);
    assert_eq!(loaded["walls"][0]["solid"], c["walls"][0]["solid"]);
    assert_eq!(ok(&json!({"do": "save", "session": other})), saved);
}

#[test]
fn each_edit_is_read() {
    let s = open();
    draw(&s);
    let n = "00000000-0000-0000-0000-0000000000";
    for edit in [
        json!({"do": "change_walls", "ids": [WALL], "settings": {"height": null, "name": "A"}}),
        json!({"do": "change_doors", "ids": [DOOR], "settings": {"aperture": 25}}),
        json!({"do": "move_wall_end", "id": WALL, "end": "end", "to": [5, 1]}),
        json!({"do": "stretch_wall", "id": WALL, "end": "start", "to": [-1, 0]}),
        json!({"do": "move_wall_top", "id": WALL, "z": 3}),
        json!({"do": "move_wall_bottom", "id": WALL, "z": 1}),
        json!({"do": "open_door", "id": DOOR, "towards": [0, 5]}),
        json!({"do": "add_door", "id": format!("{n}0c"), "kind": "opening", "at": [3, 0, 0]}),
        json!({"do": "move_door_side", "id": format!("{n}0c"), "side": "top", "to": [0, 0, 1]}),
        json!({"do": "move_door", "id": DOOR, "to": [9, 9, 0]}),
        json!({"do": "turn_door", "id": DOOR, "towards": [9, 10]}),
        json!({"do": "transform", "ids": [WALL], "by": {"kind": "move", "by": [1, 0, 0]}}),
        json!({"do": "transform", "ids": [WALL], "by": {"kind": "rotate", "centre": [0, 0], "angle": 30}}),
        json!({"do": "transform", "ids": [WALL], "by": {"kind": "mirror", "point": [0, 0], "direction": [1, 0]}}),
        json!({"do": "transform", "ids": [WALL],
            "by": {"kind": "scale", "centre": [0, 0, 0], "direction": [0, 0, 1], "factor": 1.1}}),
        json!({"do": "copy", "ids": [[WALL, format!("{n}02")]], "by": {"kind": "move", "by": [0, 9, 0]}}),
        json!({"do": "delete", "ids": [DOOR]}),
        json!({"do": "restore", "removed": [WALL]}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
}

#[test]
fn styles_are_made_saved_and_read_back() {
    let s = open();
    let style = json!({"name": "A", "layers": [
        {"name": "Board", "thickness": 0.01, "kind": "finish"},
        {"name": "Studs", "thickness": 0.1, "kind": "core"}]});
    let mut renamed = style.clone();
    renamed["name"] = json!("B");
    let c = ok(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_style", "style": style},
        {"do": "add_wall", "id": WALL, "start": [0, 0], "end": [4, 0], "settings": {"style": "A"}},
        {"do": "change_style", "name": "A", "style": renamed},
        {"do": "delete_style", "name": "Partition 100 mm"}
    ]}));
    assert_eq!(c["walls"][0]["layer_lines"].as_array().unwrap().len(), 1);
    assert_eq!(c["styles"]["styles"][2]["name"], "B");
    let saved = ok(&json!({"do": "save", "session": s}));
    let load = json!({"do": "load", "session": open(), "file": saved});
    let loaded = ok(&load);
    assert_eq!(loaded["styles"], saved["styles"]);
    assert_eq!(loaded["walls"][0]["record"], c["walls"][0]["record"]);
}

#[test]
fn slabs_are_drawn_changed_saved_and_read_back() {
    let s = open();
    let slab = "00000000-0000-0000-0000-00000000005a";
    let square =
        |from: i32, to: i32| json!({"boundary": [[from, from], [to, from], [to, to], [from, to]]});
    let rectangle = json!({"kind": "rectangle", "from": [0, 0], "to": [6, 4], "along": [1, 0]});
    for edit in [
        json!({"do": "add_slab", "id": slab, "outline": rectangle, "settings": {"elevation": 3}}),
        json!({"do": "subtract_from_slabs", "ids": [slab], "areas": [square(1, 2)]}),
        json!({"do": "add_to_slabs", "ids": [slab], "areas": [square(-1, 1)]}),
        json!({"do": "move_slab_corner", "id": slab, "ring": 1, "corner": 0, "to": [1.2, 1.3]}),
        json!({"do": "add_slab_style", "style":
            {"name": "A", "layers": [{"name": "Slab", "thickness": 0.1, "kind": "core"}]}}),
        json!({"do": "change_slabs", "ids": [slab], "settings": {"style": "A", "alignment": "bottom"}}),
        json!({"do": "change_slab_style", "name": "A", "style":
            {"name": "B", "layers": [{"name": "Slab", "thickness": 0.15, "kind": "core"}]}}),
        json!({"do": "delete_slab_style", "name": "Concrete 200 mm"}),
        json!({"do": "transform", "ids": [slab], "by": {"kind": "rotate", "centre": [0, 0], "angle": 30}}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let saved = ok(&json!({"do": "save", "session": s}));
    assert_eq!(saved["slab_styles"]["styles"][1]["name"], "B");
    let load = json!({"do": "load", "session": open(), "file": saved});
    let loaded = ok(&load);
    assert_eq!(loaded["slab_styles"], saved["slab_styles"]);
    assert_eq!(loaded["slabs"][0]["record"], saved["slabs"][0]);
    assert_eq!(loaded["slabs"][0]["thickness"], 0.15);
    assert_eq!(loaded["slabs"][0]["corners"].as_array().unwrap().len(), 2);
}

#[test]
fn windows_are_drawn_changed_saved_and_read_back() {
    let s = open();
    let defaults = ok(&json!({"do": "defaults"}));
    let mut settings = defaults["window"].clone();
    settings["elevation"] = json!(0.9);
    // Without a size of its own it has the one of its style.
    (settings["width"], settings["height"]) = (Value::Null, Value::Null);
    let c = ok(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_wall", "id": WALL, "start": [0, 0], "end": [4, 0]},
        {"do": "add_door", "kind": "window", "id": DOOR, "at": [2, 0.1, 0], "settings": settings}
    ]}));
    let record = &c["doors"][0]["record"];
    assert_eq!(record["kind"], "window");
    // The starting window has a handle, which an older Curva Lite would leave out.
    assert_eq!(record["version"], 7);
    assert_eq!(record["settings"]["width"], Value::Null);
    assert!(record["settings"].get("aperture").is_none());
    assert_eq!(
        c["doors"][0]["handles"]["base"].as_array().unwrap().len(),
        3
    );
    let choices = ok(&json!({"do": "window_choices", "session": s}));
    let materials = choices["materials"].as_array().unwrap();
    assert!(materials.iter().any(|m| m["key"] == "painted_timber"));
    let styles = &defaults["window_styles"];
    let mut wide = styles["styles"][1].clone();
    (wide["name"], wide["width"]) = (json!("Wide"), json!(2));
    let c = ok(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_window_style", "style": wide},
        {"do": "change_doors", "ids": [DOOR], "settings": {"style": "Wide"}},
        {"do": "move_door", "id": DOOR, "to": [1, 0, 0], "grip": "left"},
        {"do": "delete_window_style", "name": "Fixed pane"}
    ]}));
    assert_eq!(c["window_styles"]["styles"].as_array().unwrap().len(), 3);
    let left = c["doors"][0]["handles"]["base"][0][0].as_f64().unwrap();
    assert!((left - 1.0).abs() < 1e-9, "{left}");
    let saved = ok(&json!({"do": "save", "session": s}));
    let other = open();
    ok(&json!({"do": "load", "session": other, "file": saved}));
    assert_eq!(ok(&json!({"do": "save", "session": other})), saved);
    wide["height"] = json!(0.1);
    let low = json!({"do": "change_window_style", "name": "Wide", "style": wide});
    let refused = ask(&json!({"do": "apply", "session": s, "edits": [low]}));
    assert!(!refused["error"].as_str().unwrap().is_empty());
}

#[test]
fn stairs_are_drawn_changed_saved_and_read_back() {
    let s = open();
    let (stair, slab) = (WALL, DOOR);
    let levels = ok(&json!({"do": "levels", "unit": 1, "written": 1}))["list"].clone();
    let settings = json!({"height": null, "width": 1.2});
    let facts = ok(
        &json!({"do": "stair_facts", "session": s, "settings": settings,
        "start": [0, 0, 0], "turns": [[2.5, 0]], "levels": levels}),
    );
    assert_eq!(
        (&facts["steps"], &facts["is_full"]),
        (&json!(15), &json!(false))
    );
    let rectangle = json!({"kind": "rectangle", "from": [-1, -1], "to": [6, 4], "along": [1, 0]});
    let style = json!({"name": "Thin", "slab_thickness": 0.1, "shows_arrow": true,
        "shows_numbers": false, "comfort_rule": true});
    let mut other = style.clone();
    other["name"] = json!("Other");
    let mut spare = style.clone();
    spare["name"] = json!("Spare");
    for edit in [
        json!({"do": "add_slab", "id": slab, "outline": rectangle, "settings": {"elevation": 3}}),
        json!({"do": "add_stair", "id": stair, "start": [0, 0, 0], "turns": [[2.5, 0]],
            "towards": [2.5, 3], "levels": levels, "settings": settings}),
        json!({"do": "add_stair_style", "style": style}),
        json!({"do": "change_stairs", "ids": [stair], "settings": {"style": "Thin", "steps": 16}}),
        json!({"do": "add_stair_style", "style": spare}),
        json!({"do": "delete_stair_style", "name": "Spare"}),
        json!({"do": "change_stair_style", "name": "Thin", "style": other}),
        json!({"do": "move_stair_point", "id": stair, "point": 1, "to": [2.5, 0.5]}),
        json!({"do": "subtract_stair", "id": slab, "stair": stair, "free_height": 2}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let cut = ok(&json!({"do": "cut_lines", "session": s, "z": 1.2}));
    assert_eq!(cut[0]["texts"], json!([]));
    let saved = ok(&json!({"do": "save", "session": s}));
    let again = open();
    let loaded = ok(&json!({"do": "load", "session": again, "file": saved}));
    assert_eq!(loaded["stairs"][0]["steps"], 16);
    assert_eq!(loaded["stairs"][0]["points"].as_array().unwrap().len(), 3);
    assert_eq!(loaded["stair_styles"]["styles"][1]["name"], "Other");
    assert_eq!(ok(&json!({"do": "save", "session": again})), saved);
}

#[test]
fn railings_go_through_every_request() {
    let s = open();
    let railing = "00000000-0000-4000-8000-0000000000a1";
    let d = ok(&json!({"do": "defaults"}));
    let mut settings = d["railing"].clone();
    settings["style"] = json!("Balusters");
    let mut bars = d["railing_styles"]["styles"][1].clone();
    bars["name"] = json!("Bars");
    bars["top_rail"] = json!(null);
    let mut other = bars.clone();
    other["name"] = json!("Other");
    let mut spare = bars.clone();
    spare["name"] = json!("Spare");
    for edit in [
        json!({"do": "add_railing", "id": railing, "points": [[0, 0, 0], [3, 0, 0], [3, 2, 0]], "settings": settings}),
        json!({"do": "add_railing_style", "style": bars}),
        json!({"do": "change_railings", "ids": [railing], "settings": {"style": "Bars", "height": 1.1}}),
        json!({"do": "add_railing_style", "style": spare}),
        json!({"do": "delete_railing_style", "name": "Spare"}),
        json!({"do": "change_railing_style", "name": "Bars", "style": other}),
        json!({"do": "move_railing_point", "id": railing, "point": 2, "to": [3, 2, 1]}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let saved = ok(&json!({"do": "save", "session": s}));
    let again = open();
    let loaded = ok(&json!({"do": "load", "session": again, "file": saved}));
    assert_eq!(
        loaded["railings"][0]["points"],
        json!([[0.0, 0.0, 0.0], [3.0, 0.0, 0.0], [3.0, 2.0, 1.0]])
    );
    assert_eq!(loaded["railing_styles"]["styles"][2]["name"], "Other");
    assert_eq!(ok(&json!({"do": "save", "session": again})), saved);
}

#[test]
fn curtain_walls_go_through_every_request() {
    let s = open();
    let wall = "00000000-0000-4000-8000-0000000000b1";
    let d = ok(&json!({"do": "defaults"}));
    let mut settings = d["curtain_wall"].clone();
    settings["style"] = json!("Glass");
    let mut own = d["curtain_wall_styles"]["styles"][1].clone();
    own["name"] = json!("Own");
    let mut other = own.clone();
    other["name"] = json!("Other");
    let mut spare = own.clone();
    spare["name"] = json!("Spare");
    for edit in [
        json!({"do": "add_curtain_wall", "id": wall, "start": [0, 0], "end": [6, 0], "settings": settings}),
        json!({"do": "add_curtain_wall_style", "style": own}),
        json!({"do": "change_curtain_walls", "ids": [wall], "settings": {"style": "Own", "height": 6.0}}),
        json!({"do": "add_curtain_wall_style", "style": spare}),
        json!({"do": "delete_curtain_wall_style", "name": "Spare"}),
        json!({"do": "change_curtain_wall_style", "name": "Own", "style": other}),
        json!({"do": "move_curtain_wall_end", "id": wall, "end": "end", "to": [5, 0]}),
        json!({"do": "stretch_curtain_wall", "id": wall, "end": "start", "to": [1, 1]}),
        json!({"do": "move_curtain_wall_top", "id": wall, "z": 5.0}),
        json!({"do": "move_curtain_wall_bottom", "id": wall, "z": 1.0}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let saved = ok(&json!({"do": "save", "session": s}));
    let again = open();
    let loaded = ok(&json!({"do": "load", "session": again, "file": saved}));
    let first = &loaded["curtain_walls"][0];
    assert_eq!(first["handles"]["start"], json!([1.0, 0.0, 1.0]));
    assert_eq!(first["area"], json!(20.0));
    assert_eq!(loaded["curtain_wall_styles"]["styles"][2]["name"], "Other");
    assert_eq!(ok(&json!({"do": "save", "session": again})), saved);
}

#[test]
fn spaces_go_through_every_request() {
    let s = open();
    let space = "00000000-0000-4000-8000-0000000000c1";
    let d = ok(&json!({"do": "defaults"}));
    assert!(d["space"]["height"].is_null());
    let mut settings = d["space"].clone();
    settings["name"] = json!("Hall");
    let mut own = d["space_styles"]["styles"][0].clone();
    own["name"] = json!("Own");
    let mut other = own.clone();
    other["name"] = json!("Other");
    let mut spare = own.clone();
    spare["name"] = json!("Spare");
    let square = [[0, 0], [4, 0], [4, 3], [0, 3]];
    let outline = json!({"kind": "outline", "area": {"boundary": square, "holes": []}});
    let room = json!({"kind": "room", "at": [1, 1]});
    let ring = json!({"low": 0, "high": 3, "rings": [], "lines": [[[0, 0], [5, 0], [5, 5], [0, 5], [0, 0]]]});
    let around = json!({"levels": null, "barriers": [ring]});
    for edit in [
        json!({"do": "add_space", "id": space, "place": outline, "z": 0.0, "settings": settings}),
        json!({"do": "add_space_style", "style": own}),
        json!({"do": "change_spaces", "ids": [space], "settings": {"style": "Own"}}),
        json!({"do": "add_space_style", "style": spare}),
        json!({"do": "delete_space_style", "name": "Spare"}),
        json!({"do": "change_space_style", "name": "Own", "style": other}),
        json!({"do": "move_space_corner", "id": space, "ring": 0, "corner": 2, "to": [5, 5]}),
        json!({"do": "set_space_outline", "id": space, "place": room, "around": around}),
        json!({"do": "move_space_point", "id": space, "to": [2, 2], "around": around}),
        json!({"do": "move_space_label", "id": space, "to": [3, 3]}),
        json!({"do": "update_spaces", "ids": [space], "around": around}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let format = json!({"decimals": 1, "unit": 1000.0});
    ok(&json!({"do": "format", "session": s, "format": format}));
    let saved = ok(&json!({"do": "save", "session": s}));
    let again = open();
    let loaded = ok(&json!({"do": "load", "session": again, "file": saved}));
    let first = &loaded["spaces"][0];
    assert!((first["area"].as_f64().unwrap() - 25.0).abs() < 1e-6);
    assert_eq!(first["drawn"]["texts"][0]["text"], "Hall");
    assert_eq!(loaded["space_styles"]["styles"][1]["name"], "Other");
    assert_eq!(ok(&json!({"do": "save", "session": again})), saved);
}

#[test]
fn tags_go_through_every_request() {
    let s = open();
    draw(&s);
    let tag = "00000000-0000-4000-8000-0000000000d1";
    let d = ok(&json!({"do": "defaults"}));
    let mut own = d["tag_styles"]["styles"][0].clone();
    assert_eq!(own["text"], "%<tag>%");
    own["name"] = json!("Own");
    let mut other = own.clone();
    other["name"] = json!("Other");
    let mut spare = own.clone();
    spare["name"] = json!("Spare");
    let mark = json!({"tag": "D3"});
    let place = json!({"position": [5.0, -2.0, 0.0], "orientation": "vertical"});
    for edit in [
        json!({"do": "add_tag", "id": tag, "element": DOOR, "levels": null, "settings": d["tag"]}),
        json!({"do": "change_doors", "ids": [DOOR], "settings": mark}),
        json!({"do": "add_tag_style", "style": own}),
        json!({"do": "change_tags", "ids": [tag], "settings": {"style": "Own"}}),
        json!({"do": "add_tag_style", "style": spare}),
        json!({"do": "delete_tag_style", "name": "Spare"}),
        json!({"do": "change_tag_style", "name": "Own", "style": other}),
        json!({"do": "change_tags", "ids": [tag], "settings": place}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let saved = ok(&json!({"do": "save", "session": s}));
    let again = open();
    let loaded = ok(&json!({"do": "load", "session": again, "file": saved}));
    let first = &loaded["tags"][0];
    assert_eq!(first["frame"]["origin"], json!([5.0, -2.0, 0.0]));
    assert_eq!(first["drawn"]["texts"][0]["text"], "D3");
    assert_eq!(loaded["tag_styles"]["styles"][1]["name"], "Other");
    assert_eq!(ok(&json!({"do": "save", "session": again})), saved);
}

#[test]
fn tables_go_through_every_request() {
    let s = open();
    draw(&s);
    let table = "00000000-0000-4000-8000-0000000000e1";
    let d = ok(&json!({"do": "defaults"}));
    assert_eq!(d["table"]["style"], "Openings");
    let mut own = d["table_styles"]["styles"][0].clone();
    own["name"] = json!("Own");
    let mut other = own.clone();
    other["name"] = json!("Other");
    for edit in [
        json!({"do": "add_table_style", "style": own}),
        json!({"do": "add_table", "id": table, "settings": {"style": "Own"}}),
        json!({"do": "change_tables", "ids": [table], "settings": {"name": "Doors"}}),
        json!({"do": "change_table_style", "name": "Own", "style": other}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let new = ok(&json!({"do": "table", "session": s, "settings": {"style": "Spaces"}}));
    assert_eq!(new["name"], "Table 1", "the first one has another name now");
    assert_eq!(new["rows"], json!([]));
    let shown = ok(
        &json!({"do": "table", "session": s, "id": table, "view": {"sort": {"column": 0, "descending": true}}}),
    );
    assert_eq!(shown["name"], "Doors");
    assert_eq!(shown["rows"][0]["ids"], json!([DOOR]));
    assert_eq!(shown["rows"][0]["keys"][2], "width");
    assert_eq!(shown["rows"][0]["cells"][2], "0.9");
    let path = std::env::temp_dir().join(format!("curvalite-ffi-{}.csv", std::process::id()));
    let export =
        json!({"do": "table_export", "session": s, "id": table, "path": path, "units": true});
    assert_eq!(ok(&export), Value::Null);
    assert!(std::fs::read_to_string(&path).unwrap().contains("0.9 m"));
    std::fs::remove_file(&path).unwrap();
    let saved = ok(&json!({"do": "save", "session": s}));
    assert_eq!(saved["tables"]["tables"][0]["settings"]["style"], "Other");
    let again = open();
    let loaded = ok(&json!({"do": "load", "session": again, "file": saved}));
    assert_eq!(loaded["tables"]["tables"][0]["id"], table);
    assert_eq!(ok(&json!({"do": "save", "session": again})), saved);
}

#[test]
fn guides_go_through_every_request() {
    let s = open();
    draw(&s);
    let guide = "00000000-0000-4000-8000-0000000000f1";
    let grid = [
        "00000000-0000-4000-8000-0000000000f2",
        "00000000-0000-4000-8000-0000000000f3",
    ];
    let d = ok(&json!({"do": "defaults"}));
    assert_eq!(d["guide"]["style"], "Guide");
    let mut own = d["guide_styles"]["styles"][0].clone();
    own["name"] = json!("Own");
    let mut other = own.clone();
    other["name"] = json!("Other");
    let by = json!({"kind": "move", "by": [0, 1, 0]});
    for edit in [
        json!({"do": "add_guide_style", "style": own}),
        json!({"do": "add_guide", "id": guide, "start": [-1, 0], "end": [5, 0],
               "settings": {"style": "Own"}}),
        json!({"do": "add_guide_grid", "ids": grid, "from": [10, 0], "to": [14, 4],
               "rows": 1, "columns": 1, "first_row": "A", "first_column": "1"}),
        json!({"do": "change_guides", "ids": [guide], "settings": {"description": "Axis"}}),
        json!({"do": "move_guide_end", "id": guide, "end": "end", "to": [6, 0]}),
        json!({"do": "move_guide_top", "id": guide, "z": 6}),
        json!({"do": "move_guide_bottom", "id": guide, "z": -2}),
        json!({"do": "change_guide_style", "name": "Own", "style": other}),
        json!({"do": "move_with_guides", "ids": [guide], "by": by}),
    ] {
        ok(&json!({"do": "preview", "session": s, "edits": [edit]}));
        ok(&json!({"do": "apply", "session": s, "edits": [edit]}));
    }
    let shapes = ok(&json!({"do": "shapes", "session": s, "ids": [WALL, guide]}));
    assert_eq!(shapes["walls"][0]["record"]["start"], json!([0.0, 1.0]));
    assert_eq!(shapes["guides"][0]["record"]["settings"]["name"], "G1");
    assert_eq!(shapes["guides"][0]["labels"].as_array().unwrap().len(), 2);
    let next = ok(&json!({"do": "guide_label", "session": s, "after": "G1"}));
    assert_eq!(next, "G2");
    let seen = ok(&json!({"do": "seen_guides", "session": s, "looks": [1, 0]}));
    assert_eq!(seen[0]["id"], guide);
    let plain = json!([{"id": DOOR, "points": [[3, 1, 0]]}]);
    let on =
        ok(&json!({"do": "plain_on_guides", "session": s, "guides": [guide], "objects": plain}));
    assert_eq!(on, json!([DOOR]));
    let saved = ok(&json!({"do": "save", "session": s}));
    assert_eq!(saved["guides"][0]["settings"]["style"], "Other");
    let again = open();
    let loaded = ok(&json!({"do": "load", "session": again, "file": saved}));
    assert_eq!(loaded["guides"].as_array().unwrap().len(), 3);
    assert_eq!(ok(&json!({"do": "save", "session": again})), saved);
}

#[test]
fn the_other_requests_answer() {
    let s = open();
    draw(&s);
    let found = ok(&json!({"do": "find_wall", "session": s, "point": [2, 0.2, 0]}));
    assert_eq!(found["wall"], WALL);
    let none = ok(&json!({"do": "find_wall", "session": s, "point": [2, 5, 0]}));
    assert!(none.is_null());
    let m = ok(&json!({"do": "materials", "session": s}));
    assert!(
        m.as_array()
            .unwrap()
            .iter()
            .any(|m| m["key"] == "concrete_block")
    );
    let edits = json!([{"do": "add_wall", "id": "00000000-0000-4000-8000-0000000000aa",
                        "start": [0, 0], "end": [3, 0]}]);
    let example = ok(&json!({"do": "example", "session": s, "edits": edits}));
    assert_eq!(example["objects"].as_array().unwrap().len(), 1);
    let shapes = ok(&json!({"do": "shapes", "session": s, "ids": [DOOR]}));
    assert_eq!(shapes["doors"].as_array().unwrap().len(), 1);
    ok(&json!({"do": "close", "session": s}));
    let gone = ask(&json!({"do": "save", "session": s}));
    assert_eq!(gone["error"], "This document is not open in Curva Lite.");
}

#[test]
fn the_starting_settings_are_those_of_each_kind() {
    let d = ok(&json!({"do": "defaults"}));
    assert_eq!(d["door"]["opens_to"], "left");
    assert_eq!(d["opening"]["width"], 0.9);
    assert_eq!(d["opening"]["height"], 1.0);
    assert!(d["opening"].get("opens_to").is_none());
    let styles = d["wall_styles"]["styles"].as_array().unwrap();
    assert_eq!((styles.len(), &styles[0]["name"]), (3, &d["wall"]["style"]));
    assert_eq!(d["shortest_wall"], 0.01);
    let floors = d["slab_styles"]["styles"].as_array().unwrap();
    assert_eq!((floors.len(), &floors[0]["name"]), (2, &d["slab"]["style"]));
}

#[test]
fn mistakes_are_explained() {
    let missing = ask(&json!({"do": "open", "objects": "no such folder"}));
    assert!(
        missing["error"]
            .as_str()
            .unwrap()
            .contains("Install Curva Lite again")
    );
    let s = open();
    let far = ask(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_wall", "id": WALL, "start": [0, 0], "end": [1e300, 0]}
    ]}));
    assert!(
        far["error"]
            .as_str()
            .unwrap()
            .contains("too far from the origin")
    );
}

#[test]
fn levels_are_changed_and_cut_lines_are_read() {
    let s = open();
    draw(&s);
    let cut = ok(&json!({"do": "cut_lines", "session": s, "z": 1.4}));
    assert_eq!(cut[0]["id"], DOOR);
    let first = ok(&json!({"do": "levels", "unit": 1, "written": 1, "saved": null}));
    let floor = &first["list"]["buildings"][0]["levels"][0];
    assert_eq!(floor["name"], "Floor 1");
    assert_eq!(first["places"][0]["height"], Value::Null);
    let edit =
        json!({"do": "add_level", "id": WALL, "building": first["list"]["buildings"][0]["id"]});
    assert!(ask(&json!({"do": "levels", "unit": 1, "written": 1, "saved": null, "edit": edit}))["error"].is_string());
    let edit =
        json!({"do": "add_level", "id": DOOR, "building": first["list"]["buildings"][0]["id"]});
    let two =
        ok(&json!({"do": "levels", "unit": 1, "written": 1, "saved": first["list"], "edit": edit}));
    assert_eq!(two["places"][0]["height"], 3.0);
    assert_eq!(
        ok(&json!({"do": "levels", "unit": 1, "written": 1, "saved": two["list"]})),
        two,
        "read back"
    );
}

#[test]
fn a_drawing_is_made_and_read_back() {
    let s = open();
    draw(&s);
    let first = ok(&json!({"do": "levels", "unit": 1, "written": 1, "saved": null}));
    let level = &first["list"]["buildings"][0]["levels"][0]["id"];
    let ask_drawing = |fields: Value| {
        let mut request = json!({"do": "drawing", "session": s, "unit": 1, "written": 1});
        let fields = fields.as_object().unwrap().clone();
        request.as_object_mut().unwrap().extend(fields);
        ask(&request)
    };
    let objects = json!([{"id": WALL, "low": [0, -0.2, 0], "high": [4, 0.2, 2.7], "shape": "a"}]);
    let edit = json!({"do": "new_plan", "level": level, "corners": [[-1, -1], [9, 9]]});
    let made = ask_drawing(json!({"edit": edit, "objects": objects, "make": true}))["ok"].clone();
    assert_eq!(made["content"]["shown"], json!([WALL]));
    assert_eq!(made["drawing"]["settings"]["title"], "Floor 1");
    assert_eq!(made["view"]["cut"]["keeps"], json!([0.0, 0.0, -1.0]));
    let read = ask_drawing(json!({"drawing": made["drawing"], "objects": objects}));
    assert_eq!(read["ok"], made, "read back");
    let larger = ask_drawing(json!({"drawing": made["drawing"], "factor": 2}));
    assert_eq!(larger["ok"]["view"]["width"], 20.0);
    assert!(
        ask_drawing(json!({}))["error"].is_string(),
        "nothing to draw"
    );
    let damaged = json!({"version": 1, "kind": "plan"});
    assert!(ask_drawing(json!({"drawing": damaged}))["error"].is_string());
}

#[test]
fn objects_follow_levels_and_a_view_hides_them() {
    let s = open();
    draw(&s);
    let levels = |saved: &Value, edit: Value| {
        ok(&json!({"do": "levels", "unit": 1, "written": 1, "saved": saved, "edit": edit}))["list"]
            .clone()
    };
    let first = levels(&Value::Null, Value::Null);
    let link = json!({"do": "change_level", "id": first["buildings"][0]["levels"][0]["id"], "linked": true});
    let before = levels(&first, link);
    let building = &before["buildings"][0];
    let raise = json!({"do": "change_building", "id": building["id"], "elevation": 2});
    let after = levels(&before, raise);
    let follow = json!({"do": "follow_levels", "before": before, "after": after});
    let changes = ok(&json!({"do": "apply", "session": s, "edits": [follow]}));
    assert_eq!(changes["walls"][0]["record"]["settings"]["elevation"], 2.0);
    assert_eq!(changes["doors"][0]["record"]["point"][2], 2.0);
    assert_eq!(changes["walls"][0]["shape_changed"], false);
    let floor = &building["levels"][0]["id"];
    let view = |view: Value, edit: Value| {
        ok(
            &json!({"do": "level_view", "unit": 1, "written": 1, "saved": before, "view": view,
            "edit": edit}),
        )
    };
    let cut = view(json!({"cut": floor}), Value::Null);
    assert_eq!(cut["bands"], json!([{"low": null, "high": 1.4}]));
    let hidden = view(
        json!({"current": floor}),
        json!({"do": "hide", "id": floor}),
    );
    assert_eq!(hidden["bands"], json!([]));
    assert_eq!(
        hidden["view"],
        json!({"hidden": [floor], "current": null, "cut": null})
    );
}

fn own_fields(session: &Value, unit: f64) -> Value {
    ok(&json!({"do": "fields", "session": session, "id": WALL, "layer": "Walls", "unit": unit}))
}

#[test]
fn a_field_is_made_typed_on_a_wall_read_and_saved() {
    let s = open();
    draw(&s);
    ok(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_document_field", "field": {"name": "Fire rating", "kind": "text"}},
        {"do": "add_document_field", "field": {"name": "Cover", "kind": "length"}},
        {"do": "type_value", "id": WALL, "name": "Fire rating", "text": "EI60", "unit": 1},
        {"do": "type_value", "id": WALL, "name": "Cover", "text": "250", "unit": 1000}
    ]}));
    let view = own_fields(&s, 1000.0);
    assert_eq!(view["document"].as_array().unwrap().len(), 2);
    let lines = view["object"].as_array().unwrap();
    let fire = lines.iter().find(|l| l["name"] == "Fire rating").unwrap();
    assert_eq!(fire["shown"], "EI60");
    let cover = lines.iter().find(|l| l["name"] == "Cover").unwrap();
    assert_eq!(
        cover["shown"], 250.0,
        "a length is shown in the units of the file"
    );
    assert_eq!(view["kinds"].as_array().unwrap().len(), 12);

    let saved = ok(&json!({"do": "save", "session": s}));
    let other = open();
    ok(&json!({"do": "load", "session": other, "file": saved}));
    let again = own_fields(&other, 1000.0);
    let fire = again["object"]
        .as_array()
        .unwrap()
        .iter()
        .find(|l| l["name"] == "Fire rating")
        .unwrap()
        .clone();
    assert_eq!(fire["shown"], "EI60");
}

#[test]
fn a_bad_typed_value_is_an_error_and_a_fitting_one_is_kept() {
    let s = open();
    draw(&s);
    ok(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_document_field", "field": {"name": "Count", "kind": "integer"}}
    ]}));
    let bad = ask(&json!({"do": "apply", "session": s, "edits": [
        {"do": "type_value", "id": WALL, "name": "Count", "text": "2.5", "unit": 1}
    ]}));
    assert!(bad.get("error").is_some(), "{bad}");
    assert!(
        own_fields(&s, 1.0)["object"][0]
            .get("own")
            .is_none_or(|v| v.is_null())
    );
}

#[test]
fn a_field_for_doors_only_is_not_offered_on_a_wall() {
    let s = open();
    draw(&s);
    ok(&json!({"do": "apply", "session": s, "edits": [
        {"do": "add_document_field", "field": {"name": "Lock", "kind": "text", "objects": ["door"]}}
    ]}));
    assert!(own_fields(&s, 1.0)["object"].as_array().unwrap().is_empty());
}
