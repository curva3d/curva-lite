//! Styles made from a Grasshopper file: what the core keeps, what it refuses and which values it runs with.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn style(editable_width: &str) -> Json {
    json!({
        "of": "column", "name": "Made", "material": "steel", "height": 3.0,
        "profile": {"kind": "rectangle", "width": 0.3, "depth": 0.3, "web_thickness": 0.008,
            "flange_thickness": 0.012, "wall_thickness": 0.008},
        "grasshopper": {
            "file_name": "box.gh", "file": "AAAA",
            "pieces": [{"name": "Box"}],
            "inputs": [
                {"name": "Width", "kind": "slider", "editable": editable_width, "default": 0.4, "min": 0.1, "max": 1.0},
                {"name": "Round", "kind": "toggle", "editable": "style", "default": false, "value": true},
                {"name": "Fixed", "kind": "number", "default": 2.0}
            ],
            "outputs": [{"name": "Volume", "shown": true}]
        }
    })
}

fn with(style: &Json) -> Session {
    let mut s = session();
    s.apply(&[
        edit(json!({"do": "add_profile_style", "style": style})),
        edit(
            json!({"do": "add_member", "id": id(1), "kind": "column", "start": [1.0, 2.0, 0.0],
            "settings": {"style": "Made"}}),
        ),
    ])
    .unwrap();
    s
}

fn run(s: &Session, n: u128) -> Json {
    let c = s.shapes(&[id(n)]).unwrap().members.remove(0);
    assert!(c.solid.is_none(), "Rhino makes the shape");
    serde_json::to_value(c.grasshopper.expect("a run")).unwrap()
}

#[test]
fn the_values_come_from_the_file_the_style_or_the_object() {
    let mut s = with(&style("object"));
    let first = run(&s, 1);
    assert_eq!(
        first["values"],
        json!({"Width": 0.4, "Round": true, "Fixed": 2.0})
    );
    s.apply(&[edit(
        json!({"do": "set_member_values", "ids": [id(1)], "values": {"Width": 0.6}}),
    )])
    .unwrap();
    let second = run(&s, 1);
    assert_eq!(second["values"]["Width"], json!(0.6));
    assert_ne!(first["key"], second["key"]);
    s.apply(&[edit(
        json!({"do": "set_member_values", "ids": [id(1)], "values": {"Width": null}}),
    )])
    .unwrap();
    assert_eq!(run(&s, 1), first);
}

#[test]
fn equal_columns_have_the_same_key() {
    let mut s = with(&style("object"));
    s.apply(&[edit(
        json!({"do": "add_member", "id": id(2), "kind": "column", "start": [5.0, 0.0, 0.0],
        "settings": {"style": "Made"}}),
    )])
    .unwrap();
    assert_eq!(run(&s, 1)["key"], run(&s, 2)["key"]);
}

#[test]
fn a_value_that_the_style_does_not_allow_is_refused() {
    let mut s = with(&style("object"));
    for (name, value) in [
        ("Width", json!(5.0)),
        ("Fixed", json!(1.0)),
        ("Round", json!(true)),
        ("Nope", json!(1.0)),
    ] {
        let before = s.model().clone();
        let e = edit(json!({"do": "set_member_values", "ids": [id(1)], "values": {name: value}}));
        assert!(s.apply(&[e]).is_err(), "{name}");
        assert_eq!(*s.model(), before);
    }
}

#[test]
fn a_style_value_changes_all_columns_and_a_closed_input_keeps_the_file_value() {
    let mut s = with(&style("definition"));
    assert_eq!(run(&s, 1)["values"]["Width"], json!(0.4));
    let mut changed = style("style");
    changed["grasshopper"]["inputs"][0]["value"] = json!(0.9);
    s.apply(&[edit(
        json!({"do": "change_profile_style", "name": "Made", "style": changed}),
    )])
    .unwrap();
    assert_eq!(run(&s, 1)["values"]["Width"], json!(0.9));
}

#[test]
fn bad_definitions_are_refused() {
    let mut s = session();
    let mut no_input = style("object");
    no_input["grasshopper"]["inputs"] = json!([]);
    let mut no_preview = style("object");
    no_preview["grasshopper"]["pieces"][0]["preview"] = json!(false);
    let mut two = style("object");
    two["grasshopper"]["inputs"][1]["name"] = json!("Width");
    for bad in [no_input, no_preview, two] {
        let e = edit(json!({"do": "add_profile_style", "style": bad}));
        assert!(s.apply(&[e]).is_err());
    }
}

#[test]
fn the_record_needs_the_newer_version_and_old_ones_do_not() {
    let s = with(&style("object"));
    let record = serde_json::to_value(&s.model().members[&id(1)]).unwrap();
    assert_eq!(record["version"], json!(2));
    assert!(record["style"]["grasshopper"]["file"].is_string());
    let mut plain = session();
    plain
        .apply(&[edit(
            json!({"do": "add_member", "id": id(3), "kind": "column", "start": [0.0, 0.0, 0.0]}),
        )])
        .unwrap();
    let old = serde_json::to_value(&plain.model().members[&id(3)]).unwrap();
    assert_eq!(old["version"], json!(1));
    assert!(old.get("values").is_none() && old["style"].get("grasshopper").is_none());
}

fn beam_style(length_by: &str) -> Json {
    let mut beam = style("object");
    beam["of"] = json!("beam");
    beam["name"] = json!("Made beam");
    beam["height"] = Json::Null;
    beam["grasshopper"]["inputs"] = json!([
        {"name": "Width", "kind": "slider", "editable": "object", "default": 0.4, "min": 0.1, "max": 1.0},
        {"name": "Length", "kind": "slider", "editable": length_by, "default": 1.0, "min": 0.1, "max": 50.0}
    ]);
    beam
}

fn beam_at(n: u128, end: f64) -> Edit {
    edit(
        json!({"do": "add_member", "id": id(n), "kind": "beam", "start": [0.0, 0.0, 3.0],
        "end": [end, 0.0, 3.0], "settings": {"style": "Made beam"}}),
    )
}

#[test]
fn a_beam_gets_its_length_and_equal_beams_share_a_run() {
    let mut s = session();
    s.apply(&[
        edit(json!({"do": "add_profile_style", "style": beam_style("definition")})),
        beam_at(1, 4.0),
        beam_at(2, 4.0),
        beam_at(3, 5.0),
    ])
    .unwrap();
    let (a, b, c) = (run(&s, 1), run(&s, 2), run(&s, 3));
    assert_eq!(a["values"]["Length"], json!(4.0));
    assert_eq!(c["values"]["Length"], json!(5.0));
    assert_eq!(a["key"], b["key"]);
    assert_ne!(a["key"], c["key"], "another length is another run");
}

#[test]
fn nobody_but_the_beam_sets_its_length() {
    let mut s = session();
    for by in ["object", "style"] {
        let e = edit(json!({"do": "add_profile_style", "style": beam_style(by)}));
        assert!(s.apply(&[e]).is_err(), "{by}");
    }
}

#[test]
fn a_value_list_gives_the_number_of_its_item() {
    let mut list = style("object");
    list["grasshopper"]["inputs"] = json!([
        {"name": "Shape", "kind": "list", "editable": "object", "default": 1.0, "min": 0.0, "max": 2.0,
            "items": ["Round", "Square", "Hex"]},
    ]);
    let mut s = with(&list);
    assert_eq!(run(&s, 1)["values"], json!({"Shape": 1.0}));
    s.apply(&[edit(
        json!({"do": "set_member_values", "ids": [id(1)], "values": {"Shape": 2.0}}),
    )])
    .unwrap();
    assert_eq!(run(&s, 1)["values"], json!({"Shape": 2.0}));
    for bad in [3.0, 0.5, -1.0] {
        let e = edit(json!({"do": "set_member_values", "ids": [id(1)], "values": {"Shape": bad}}));
        assert!(s.apply(&[e]).is_err(), "{bad}");
    }
}

#[test]
fn another_style_drops_the_values_that_it_does_not_allow() {
    let mut s = with(&style("object"));
    let mut closed = style("definition");
    closed["name"] = json!("Closed");
    s.apply(&[
        edit(json!({"do": "add_profile_style", "style": closed})),
        edit(json!({"do": "set_member_values", "ids": [id(1)], "values": {"Width": 0.6}})),
        edit(json!({"do": "change_members", "ids": [id(1)], "settings": {"style": "Closed"}})),
    ])
    .unwrap();
    assert!(s.model().members[&id(1)].values.is_empty());
    assert_eq!(run(&s, 1)["values"]["Width"], json!(0.4));
}

/// Any kind of object can hold a Grasshopper style by saying where its definition and its own values are.
struct Door {
    definition: Option<curvalite_core::grasshopper::GrasshopperStyle>,
    own: std::collections::BTreeMap<String, curvalite_core::grasshopper::Value>,
}

impl curvalite_core::grasshopper::Programmed for Door {
    fn definition(&self) -> Option<&curvalite_core::grasshopper::GrasshopperStyle> {
        self.definition.as_ref()
    }

    fn own_values(
        &self,
    ) -> &std::collections::BTreeMap<String, curvalite_core::grasshopper::Value> {
        &self.own
    }

    fn own_values_mut(
        &mut self,
    ) -> &mut std::collections::BTreeMap<String, curvalite_core::grasshopper::Value> {
        &mut self.own
    }
}

#[test]
fn an_object_that_is_no_column_runs_and_keeps_values_the_same_way() {
    use curvalite_core::grasshopper::{run, set_values};
    let definition = style("object")["grasshopper"].clone();
    let mut door = Door {
        definition: Some(serde_json::from_value(definition).unwrap()),
        own: Default::default(),
    };
    let first = run(&door).unwrap();
    assert_eq!(
        serde_json::to_value(&first.values).unwrap(),
        json!({"Width": 0.4, "Round": true, "Fixed": 2.0})
    );
    set_values(&mut door, json!({"Width": 0.6}).as_object().unwrap()).unwrap();
    let second = run(&door).unwrap();
    assert_ne!(first.key, second.key);
    assert_eq!(
        second.values["Width"],
        curvalite_core::grasshopper::Value::Number(0.6)
    );
    // A value that the style does not let an object have is refused and nothing changes.
    assert!(set_values(&mut door, json!({"Fixed": 3.0}).as_object().unwrap()).is_err());
    assert_eq!(run(&door).unwrap().key, second.key);
}

#[test]
fn an_insert_point_and_groups_are_kept_and_need_the_newer_version() {
    let mut newer = style("object");
    newer["grasshopper"]["insert_point"] = json!("Corner");
    newer["grasshopper"]["inputs"][0]["group"] = json!("Size");
    let s = with(&newer);
    let record = serde_json::to_value(&s.model().members[&id(1)]).unwrap();
    assert_eq!(record["style"]["grasshopper"]["insert_point"], "Corner");
    assert_eq!(record["style"]["grasshopper"]["inputs"][0]["group"], "Size");
    assert!(
        record["version"].as_u64() > Some(2),
        "0.1.3 does not know them"
    );

    // Another insert point is another shape, so the definition runs again.
    assert_ne!(run(&s, 1)["key"], run(&with(&style("object")), 1)["key"]);
}
