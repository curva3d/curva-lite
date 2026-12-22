//! Own fields on section line styles and on drawing styles (parity 06): they are kept with the style, they are saved with the next
//! version so that 0.1.2 leaves them alone, and a section line shows the value of its style.

mod common;

use common::*;
use curvalite_core::drawing::DrawingKind;
use curvalite_core::drawing_style::DrawingStyle;
use curvalite_core::field_view;
use curvalite_core::fields::{FieldDef, FieldKind, FieldValue};
use curvalite_core::section_style::SectionStyle;
use curvalite_core::style_list::{PlanStyle, StyleEdit, StyleList};
use curvalite_core::{Edit, SectionSettings, versions};
use serde_json::json;

fn with_field<T>(set: impl FnOnce(&mut curvalite_core::fields::FieldList) -> T) -> SectionStyle {
    let mut style = SectionStyle::default();
    set(&mut style.fields);
    style
}

fn fire(list: &mut curvalite_core::fields::FieldList) {
    list.add(FieldDef::new("Sheet", FieldKind::Text)).unwrap();
    list.set_value("Sheet", Some(FieldValue::Text("A-101".into())))
        .unwrap();
}

#[test]
fn a_style_without_fields_is_saved_as_before_and_one_with_fields_says_so() {
    let plain = serde_json::to_value(SectionStyle::default()).unwrap();
    assert!(plain.get("fields").is_none());
    let style = with_field(fire);
    assert_eq!(
        serde_json::to_value(&style).unwrap()["fields"]["defs"][0]["name"],
        "Sheet"
    );
    let drawing = DrawingStyle::starting(DrawingKind::Plan);
    assert!(
        serde_json::to_value(&drawing)
            .unwrap()
            .get("fields")
            .is_none()
    );
}

#[test]
fn a_list_with_own_fields_has_the_next_version_and_goes_back_when_they_go() {
    let list = StyleList::<SectionStyle>::starting();
    assert_eq!(list.version, 1);
    let before = serde_json::to_string(&list).unwrap();
    let mut style = with_field(fire);
    style.name = "Sheeted".into();
    let list = list.apply(&StyleEdit::Add { style }).unwrap();
    assert_eq!(list.version, versions::DRAWING_STYLES);
    // 0.1.3 reads lists of these styles up to 1.
    assert!(list.version > 1);
    // Read back, as it is saved.
    let saved = serde_json::to_value(&list).unwrap();
    assert_eq!(
        StyleList::<SectionStyle>::read(&saved)
            .unwrap()
            .styles
            .len(),
        2
    );
    let list = list
        .apply(&StyleEdit::Delete {
            name: "Sheeted".into(),
            used: vec![],
        })
        .unwrap();
    assert_eq!(list.version, 1);
    // Without the fields it is byte for byte as before.
    assert_eq!(serde_json::to_string(&list).unwrap(), before);
    // A list of a newer version is left alone.
    let newer = json!({ "version": 3, "styles": [] });
    assert!(StyleList::<SectionStyle>::read(&newer).is_err());
}

#[test]
fn a_drawing_style_keeps_its_fields_and_a_bad_one_is_refused() {
    let list = StyleList::<PlanStyle>::starting();
    let before = serde_json::to_string(&list).unwrap();
    let mut style = DrawingStyle::starting(DrawingKind::Plan);
    style.name = "Sheeted".into();
    fire(&mut style.fields);
    let list = list
        .apply(&StyleEdit::Add {
            style: PlanStyle(style),
        })
        .unwrap();
    assert_eq!(list.version, versions::DRAWING_STYLES);
    let without = list
        .apply(&StyleEdit::Delete {
            name: "Sheeted".into(),
            used: vec![],
        })
        .unwrap();
    assert_eq!(serde_json::to_string(&without).unwrap(), before);
    assert!(
        list.find("Sheeted")
            .unwrap()
            .0
            .fields
            .find("Sheet")
            .is_some()
    );
    let mut bad = DrawingStyle::starting(DrawingKind::Plan);
    bad.name = "Bad".into();
    bad.fields.defs.push(FieldDef::new("", FieldKind::Text));
    assert!(
        list.apply(&StyleEdit::Add {
            style: PlanStyle(bad)
        })
        .is_err()
    );
}

#[test]
fn a_section_line_shows_the_value_of_its_style_and_has_the_next_version() {
    let mut s = session();
    let add = |n: u128, style| Edit::AddSection {
        id: id(n),
        start: [0.0, 0.0],
        end: [4.0, 0.0],
        towards: Some([1.0, 3.0]),
        settings: SectionSettings::default(),
        jogs: Vec::new(),
        style,
    };
    s.apply(&[Edit::Field(
        curvalite_core::field_edit::FieldEdit::AddDocumentField {
            field: FieldDef::new("Sheet", FieldKind::Text),
        },
    )])
    .unwrap();
    s.apply(&[add(1, Some(with_field(fire))), add(2, None)])
        .unwrap();
    fn shown(s: &curvalite_core::Session, n: u128) -> Option<FieldValue> {
        field_view::shown_value(s.model(), &id(n), "Layer", "Sheet")
    }
    assert_eq!(shown(&s, 1), Some(FieldValue::Text("A-101".into())));
    assert_eq!(shown(&s, 2), None);
    // 0.1.3 reads section lines up to 2, so it refuses the one whose style has fields.
    assert_eq!(s.model().sections[&id(1)].version, versions::SECTION);
    assert!(s.model().sections[&id(1)].version > 2);
    // A line without them is byte for byte as in a file that never had any.
    let mut old = session();
    // As the second line, so that it gets the same reference.
    old.apply(&[add(1, None), add(2, None)]).unwrap();
    assert_eq!(
        serde_json::to_string(&s.model().sections[&id(2)]).unwrap(),
        serde_json::to_string(&old.model().sections[&id(2)]).unwrap()
    );
    // An own value of the line comes first.
    s.apply(&[Edit::Field(
        curvalite_core::field_edit::FieldEdit::SetValues {
            id: id(1),
            values: [("Sheet".to_string(), FieldValue::Text("B-2".into()))].into(),
        },
    )])
    .unwrap();
    assert_eq!(shown(&s, 1), Some(FieldValue::Text("B-2".into())));
}
