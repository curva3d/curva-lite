//! Own fields on every kind of object, in one loop: a value of the object, one of the file, and the label text.

mod common;

use common::curtain::edit;
use common::space::{room, walls};
use common::*;
use curvalite_core::field_edit::FieldEdit;
use curvalite_core::field_view::{self, OBJECT_KINDS};
use curvalite_core::fields::{FieldDef, FieldKind, FieldValue};
use curvalite_core::{DoorSettings, Edit, Session};
use serde_json::json;

/// One object of every kind: its number, and the name of its kind as the fields give it.
const KINDS: [(u128, &str); 18] = [
    (1, "wall"),
    (5, "door"),
    (6, "opening"),
    (7, "window"),
    (10, "slab"),
    (23, "roof"),
    (11, "column"),
    (12, "beam"),
    (13, "stair"),
    (14, "railing"),
    (15, "curtain wall"),
    (16, "space"),
    (19, "tag"),
    (17, "section line"),
    (18, "guide"),
    (20, "furniture"),
    (21, "element"),
    (22, "annotation"),
];

fn everything_once() -> Session {
    let mut s = session();
    let square = json!([[0.0, 0.0], [2.0, 0.0], [2.0, 3.0], [0.0, 3.0]]);
    let mut edits = walls(1, [0.0, 10.0], [6.0, 14.0]);
    let window = s_window_style();
    for (n, kind) in [(5, "door"), (6, "opening"), (7, "window")] {
        let mut settings = json!(DoorSettings::default());
        if kind == "window" {
            settings["style"] = json!(window);
        }
        edits.push(edit(json!({ "do": "add_door", "id": id(n), "kind": kind,
            "at": [1.0 + n as f64, 10.0 + n as f64 * 2.0 / 3.0, 0.0], "settings": settings })));
    }
    edits.extend([
        edit(json!({ "do": "add_slab", "id": id(10), "settings": {},
            "outline": { "kind": "area", "area": { "boundary": square, "holes": [] } } })),
        edit(json!({ "do": "add_roof", "id": id(23), "settings": {},
            "outline": { "kind": "area", "area": { "boundary": square, "holes": [] } } })),
        edit(
            json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [0.0, 0.0, 0.0],
            "settings": { "height": 3.0 } }),
        ),
        edit(
            json!({ "do": "add_member", "id": id(12), "kind": "beam", "start": [0.0, 0.0, 0.0],
            "end": [4.0, 0.0, 0.0], "settings": {} }),
        ),
        edit(
            json!({ "do": "add_stair", "id": id(13), "start": [0.0, 0.0, 0.0],
            "towards": [5.0, 0.0], "settings": { "height": 2.8 } }),
        ),
        edit(json!({ "do": "add_railing", "id": id(14), "settings": {},
            "points": [[0.0, 0.0, 0.0], [4.0, 0.0, 0.0]] })),
        common::curtain::curtain(15, [0.0, 0.0], [5.0, 0.0], &json!({ "height": 3.0 })),
        common::space::add(16, &room([1.0, 11.0]), &json!({ "name": "Hall" })),
        edit(
            json!({ "do": "add_section", "id": id(17), "start": [0.0, 0.0], "end": [7.0, 0.0],
            "towards": [3.0, 2.0] }),
        ),
        edit(
            json!({ "do": "add_guide", "id": id(18), "start": [20.0, 0.0], "end": [20.0, 5.0],
            "settings": {} }),
        ),
    ]);
    let style = |of: &str| json!({ "do": "add_furniture_style", "style": { "of": of, "name": "S", "size": [1.0, 1.0, if of == "annotation" { 0.0 } else { 1.0 }], "blocks": if of == "annotation" { json!({ "plan": "P" }) } else { json!({ "model": "B" }) } } });
    for (n, kind) in [(20, "furniture"), (21, "element"), (22, "annotation")] {
        edits.push(edit(style(kind)));
        edits.push(edit(json!({ "do": "add_furniture", "id": id(n), "kind": kind, "point": [30.0, n as f64, 0.0], "settings": { "style": "S" } })));
    }
    s.apply(&edits).unwrap();
    s.apply(&[edit(
        json!({ "do": "add_tag", "id": id(19), "element": id(1), "settings": {} }),
    )])
    .unwrap();
    s
}

fn s_window_style() -> String {
    session().model().window_styles[0].name.clone()
}

fn field(name: &str, kind: FieldKind) -> Edit {
    Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new(name, kind),
    })
}

#[test]
fn the_list_of_kinds_is_the_list_the_loop_goes_through() {
    let names: Vec<&str> = KINDS.iter().map(|k| k.1).collect();
    assert_eq!(
        names,
        OBJECT_KINDS[..18],
        "the two kinds of drawing and the plain Rhino object, the last three, have no record in the model"
    );
    assert_eq!(OBJECT_KINDS.len(), 21);
    assert_eq!(
        OBJECT_KINDS[18..],
        ["plan drawing", "section drawing", field_view::PLAIN_KIND]
    );
}

#[test]
fn every_kind_of_object_has_a_value_of_its_own_and_one_of_the_file() {
    let mut s = everything_once();
    s.apply(&[field("Price", FieldKind::Integer)]).unwrap();
    s.apply(&[Edit::Field(FieldEdit::SetDocumentValue {
        name: "Price".into(),
        value: Some(FieldValue::Integer(7)),
    })])
    .unwrap();
    for (n, kind) in KINDS {
        let shown = |s: &Session| field_view::shown_value(s.model(), &id(n), "Layer", "Price");
        assert_eq!(field_view::object_kind(s.model(), &id(n)), Some(kind));
        assert_eq!(
            shown(&s),
            Some(FieldValue::Integer(7)),
            "{kind}: the file's"
        );
        s.apply(&[Edit::Field(FieldEdit::TypeValue {
            id: id(n),
            name: "Price".into(),
            text: "12".into(),
            unit: 1.0,
        })])
        .unwrap();
        assert_eq!(shown(&s), Some(FieldValue::Integer(12)), "{kind}: its own");
        let lines = field_view::object_lines(s.model(), &id(n), "Layer", 1.0).unwrap();
        assert_eq!(lines.len(), 1, "{kind}");
        assert_eq!(lines[0].own, Some(FieldValue::Integer(12)), "{kind}");
    }
}

#[test]
fn every_kind_that_can_be_tagged_shows_its_value_in_a_label_and_keeps_it_in_a_record() {
    let mut s = everything_once();
    s.apply(&[field("Price", FieldKind::Text)]).unwrap();
    for (n, kind) in KINDS {
        s.apply(&[Edit::Field(FieldEdit::TypeValue {
            id: id(n),
            name: "Price".into(),
            text: format!("P{n}"),
            unit: 1.0,
        })])
        .unwrap();
        if kind == "tag" || kind == "guide" {
            continue;
        }
        let add = json!({ "do": "add_tag", "id": id(77), "element": id(n),
            "settings": { "text": "%<element.parameters[\"Price\"]>%" } });
        s.apply(&[edit(add)]).unwrap();
        let texts = s.shapes(&[id(77)]).unwrap().tags.remove(0).drawn.texts;
        let said: Vec<String> = texts.into_iter().map(|t| t.text).collect();
        assert_eq!(said, vec![format!("P{n}")], "{kind}");
        s.apply(&[Edit::Delete { ids: vec![id(77)] }]).unwrap();
    }
}
