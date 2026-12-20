//! Own fields in the model: values of one object, the fields of the file, saving, and pasting into another file.
//! As docs/behaviour/32-own-fields.md says.

mod common;

use common::*;
use curvalite_core::field_edit::FieldEdit;
use curvalite_core::fields::{FieldDef, FieldKind, FieldList, FieldValue, ObjectValues};
use curvalite_core::saved::Saved;
use curvalite_core::{Edit, Wall};

fn values(pairs: &[(&str, FieldValue)]) -> ObjectValues {
    pairs
        .iter()
        .map(|(k, v)| ((*k).to_string(), v.clone()))
        .collect()
}

fn wall_with_session() -> curvalite_core::Session {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    s
}

#[test]
fn a_value_is_set_on_one_object_and_taken_away_when_emptied() {
    let mut s = wall_with_session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Fire rating", FieldKind::Text),
    })])
    .unwrap();
    let set = values(&[("Fire rating", FieldValue::Text("EI60".into()))]);
    s.apply(&[Edit::Field(FieldEdit::SetValues {
        id: id(1),
        values: set.clone(),
    })])
    .unwrap();
    assert_eq!(s.model().walls[&id(1)].fields, set);
    s.apply(&[Edit::Field(FieldEdit::SetValues {
        id: id(1),
        values: ObjectValues::new(),
    })])
    .unwrap();
    assert!(s.model().walls[&id(1)].fields.is_empty());
}

#[test]
fn a_value_that_does_not_fit_its_field_or_an_unknown_name_is_refused() {
    let mut s = wall_with_session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Price", FieldKind::Currency),
    })])
    .unwrap();
    let wrong = values(&[("Price", FieldValue::Text("lots".into()))]);
    assert!(
        s.apply(&[Edit::Field(FieldEdit::SetValues {
            id: id(1),
            values: wrong
        })])
        .is_err()
    );
    let unknown = values(&[("Colour", FieldValue::Text("red".into()))]);
    assert!(
        s.apply(&[Edit::Field(FieldEdit::SetValues {
            id: id(1),
            values: unknown
        })])
        .is_err()
    );
    assert!(
        s.model().walls[&id(1)].fields.is_empty(),
        "a refused edit changes nothing"
    );
}

#[test]
fn removing_a_field_removes_its_values_on_every_object() {
    let mut s = wall_with_session();
    s.apply(&[
        add_wall(2, [0.0, 2.0], [4.0, 2.0]),
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Supplier", FieldKind::Text),
        }),
        Edit::Field(FieldEdit::SetValues {
            id: id(1),
            values: values(&[("Supplier", FieldValue::Text("Acme".into()))]),
        }),
        Edit::Field(FieldEdit::SetValues {
            id: id(2),
            values: values(&[("Supplier", FieldValue::Text("Beta".into()))]),
        }),
    ])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::RemoveDocumentField {
        name: "Supplier".into(),
    })])
    .unwrap();
    assert!(s.model().document_fields.defs.is_empty());
    assert!(s.model().walls.values().all(|w| w.fields.is_empty()));
}

#[test]
fn renaming_a_field_moves_its_values_and_a_kind_that_does_not_fit_is_refused() {
    let mut s = wall_with_session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Note", FieldKind::Text),
    })])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::SetValues {
        id: id(1),
        values: values(&[("Note", FieldValue::Text("hello".into()))]),
    })])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::EditDocumentField {
        name: "Note".into(),
        field: FieldDef::new("Remark", FieldKind::Text),
    })])
    .unwrap();
    assert_eq!(
        s.model().walls[&id(1)].fields.get("Remark"),
        Some(&FieldValue::Text("hello".into()))
    );
    let as_number = FieldEdit::EditDocumentField {
        name: "Remark".into(),
        field: FieldDef::new("Remark", FieldKind::Number),
    };
    assert!(s.apply(&[Edit::Field(as_number)]).is_err());
    assert!(
        s.model().walls[&id(1)].fields.contains_key("Remark"),
        "the refused change leaves the value"
    );
}

#[test]
fn the_starting_value_of_the_file_is_kept() {
    let mut s = wall_with_session();
    s.apply(&[
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Height note", FieldKind::Integer),
        }),
        Edit::Field(FieldEdit::SetDocumentValue {
            name: "Height note".into(),
            value: Some(FieldValue::Integer(3)),
        }),
    ])
    .unwrap();
    assert_eq!(
        s.model().document_fields.values.get("Height note"),
        Some(&FieldValue::Integer(3))
    );
}

#[test]
fn fields_and_values_are_saved_and_read_back() {
    let mut s = wall_with_session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Fire rating", FieldKind::Text),
    })])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::SetValues {
        id: id(1),
        values: values(&[("Fire rating", FieldValue::Text("EI60".into()))]),
    })])
    .unwrap();
    let wall = s.model().walls[&id(1)].clone();
    let json = serde_json::to_string(&wall).unwrap();
    assert!(json.contains("EI60"));
    let back: Wall = serde_json::from_str(&json).unwrap();
    assert_eq!(back.fields, wall.fields);
}

#[test]
fn a_record_from_before_fields_reads_with_none() {
    let s = wall_with_session();
    let wall = s.model().walls[&id(1)].clone();
    let mut json: serde_json::Value = serde_json::to_value(&wall).unwrap();
    json.as_object_mut().unwrap().remove("fields");
    let back: Wall = serde_json::from_value(json).unwrap();
    assert!(back.fields.is_empty());
}

#[test]
fn a_pasted_object_brings_its_values_and_its_fields_are_made_in_the_file() {
    let mut source = FieldList::default();
    source
        .add(FieldDef::new("Fire rating", FieldKind::Text))
        .unwrap();
    source
        .add(FieldDef::new("Price", FieldKind::Currency))
        .unwrap();

    let mut s = session();
    let mut target_price = FieldDef::new("Price", FieldKind::Text);
    target_price.description = "already here".into();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: target_price,
    })])
    .unwrap();

    let mut wall = Wall::new(id(7), [0.0, 0.0], [3.0, 0.0]);
    wall.fields = values(&[
        ("Fire rating", FieldValue::Text("EI90".into())),
        ("Price", FieldValue::Number(12.5)),
    ]);
    let saved = Saved {
        walls: vec![wall],
        source_fields: Some(source),
        ..Saved::default()
    };
    s.apply(&[Edit::Restore(Box::new(saved))]).unwrap();

    let pasted = &s.model().walls[&id(7)];
    assert_eq!(
        pasted.fields.get("Fire rating"),
        Some(&FieldValue::Text("EI90".into()))
    );
    assert!(
        !pasted.fields.contains_key("Price"),
        "a field of another kind in the file drops its value"
    );
    assert!(
        s.model().document_fields.find("Fire rating").is_some(),
        "the missing field is made in the file"
    );
    assert_eq!(
        s.model().document_fields.find("Price").map(|d| d.kind),
        Some(FieldKind::Text)
    );
}

#[test]
fn undo_of_a_restore_brings_back_the_document_fields_it_saved() {
    let mut s = wall_with_session();
    let before = Saved {
        document_fields: Some(s.model().document_fields.clone()),
        ..Saved::default()
    };
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Extra", FieldKind::Text),
    })])
    .unwrap();
    assert!(s.model().document_fields.find("Extra").is_some());
    s.apply(&[Edit::Restore(Box::new(before))]).unwrap();
    assert!(s.model().document_fields.find("Extra").is_none());
}

#[test]
fn a_length_typed_in_millimetres_is_kept_in_metres_and_shown_in_millimetres() {
    use curvalite_core::field_view;
    let mut s = wall_with_session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Cover", FieldKind::Length),
    })])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::TypeValue {
        id: id(1),
        name: "Cover".into(),
        text: "250".into(),
        unit: 1000.0,
    })])
    .unwrap();
    assert_eq!(
        s.model().walls[&id(1)].fields.get("Cover"),
        Some(&FieldValue::Number(0.25))
    );
    let lines = field_view::object_lines(s.model(), &id(1), "Walls", 1000.0).unwrap();
    let cover = lines.iter().find(|l| l.def.name == "Cover").unwrap();
    assert_eq!(cover.shown, Some(FieldValue::Number(250.0)));
    assert_eq!(cover.own, Some(FieldValue::Number(250.0)));
}

#[test]
fn an_area_is_scaled_by_the_square_of_the_units() {
    use curvalite_core::field_view;
    let mut s = wall_with_session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Panel", FieldKind::Area),
    })])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::TypeValue {
        id: id(1),
        name: "Panel".into(),
        text: "1000000".into(),
        unit: 1000.0,
    })])
    .unwrap();
    assert_eq!(
        s.model().walls[&id(1)].fields.get("Panel"),
        Some(&FieldValue::Number(1.0))
    );
    let lines = field_view::object_lines(s.model(), &id(1), "Walls", 1000.0).unwrap();
    assert_eq!(lines[0].shown, Some(FieldValue::Number(1_000_000.0)));
}

#[test]
fn typing_empty_text_gives_the_value_back_and_bad_text_changes_nothing() {
    let mut s = wall_with_session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Count", FieldKind::Integer),
    })])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::TypeValue {
        id: id(1),
        name: "Count".into(),
        text: "3".into(),
        unit: 1.0,
    })])
    .unwrap();
    assert!(
        s.apply(&[Edit::Field(FieldEdit::TypeValue {
            id: id(1),
            name: "Count".into(),
            text: "x".into(),
            unit: 1.0
        })])
        .is_err()
    );
    assert_eq!(
        s.model().walls[&id(1)].fields.get("Count"),
        Some(&FieldValue::Integer(3))
    );
    s.apply(&[Edit::Field(FieldEdit::TypeValue {
        id: id(1),
        name: "Count".into(),
        text: "".into(),
        unit: 1.0,
    })])
    .unwrap();
    assert!(s.model().walls[&id(1)].fields.is_empty());
}

#[test]
fn the_panel_shows_only_the_fields_that_fit_the_object() {
    use curvalite_core::field_view;
    let mut s = wall_with_session();
    let mut doors_only = FieldDef::new("Lock", FieldKind::Text);
    doors_only.objects = vec!["door".into()];
    s.apply(&[
        Edit::Field(FieldEdit::AddDocumentField { field: doors_only }),
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Supplier", FieldKind::Text),
        }),
    ])
    .unwrap();
    let lines = field_view::object_lines(s.model(), &id(1), "Walls", 1.0).unwrap();
    let names: Vec<&str> = lines.iter().map(|l| l.def.name.as_str()).collect();
    assert_eq!(
        names,
        vec!["Supplier"],
        "a door-only field is not offered on a wall"
    );
}
