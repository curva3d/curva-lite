//! What tables and tags show of a door or window: where its leaves stand, whether it has its frame, its aperture, and the
//! own fields of its style.

mod common;

use common::curtain::edit;
use common::*;
use curvalite_core::field_view;
use curvalite_core::fields::{FieldDef, FieldKind, FieldValue};
use curvalite_core::styles::StyleList;
use curvalite_core::table_rows::TableView;
use curvalite_core::{Session, versions};
use serde_json::{Value as Json, json};

fn window() -> Session {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(
            json!({ "do": "add_door", "id": id(2), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "style": "One leaf", "elevation": 0.9, "aperture": 25.0 } }),
        ),
    ])
    .unwrap();
    s
}

fn change_window_style(s: &mut Session, change: impl FnOnce(&mut Json)) {
    let mut style = json!(s.model().doors[&id(2)])["style"].clone();
    change(&mut style);
    let name = style["name"].clone();
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": name, "style": style }),
    )])
    .unwrap();
}

/// The cells of the one row of a table of windows with these values as columns.
fn row(s: &mut Session, values: &[&str]) -> Vec<String> {
    let mut style = json!(s.model().table_styles[0]);
    style["name"] = json!("Probe");
    style["kinds"] = json!(["window"]);
    style["columns"] = values
        .iter()
        .map(|v| json!({ "title": v, "value": v }))
        .collect::<Vec<_>>()
        .into();
    style["sort"] = json!([]);
    style["group"] = json!([]);
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(json!({ "do": "add_table", "id": id(60), "settings": { "style": "Probe" } })),
    ])
    .unwrap();
    let t = s.table(&id(60), &TableView::default()).unwrap();
    t.rows[0].cells.clone()
}

#[test]
fn a_table_shows_the_leaf_place_the_frame_and_the_apertures_and_0_1_3_refuses_it() {
    let mut s = window();
    change_window_style(&mut s, |style| {
        style["leaf_place"] = json!("exterior");
        style["frame"] = json!(false);
    });
    let cells = row(
        &mut s,
        &["leaf_place", "frame", "aperture", "maximum_aperture"],
    );
    assert_eq!(cells, ["Exterior", "No", "25", "50"]);
    assert_eq!(s.model().tables[0].version, versions::TABLE);
}

#[test]
fn a_tag_style_that_names_a_new_value_is_saved_above_what_0_1_3_reads() {
    let mut s = window();
    let mut style = json!(s.model().tag_styles[0]);
    style["name"] = json!("Probe");
    style["text"] = json!("%<frame>% %<leaf_place>%");
    let before = StyleList::new(&s.model().tag_styles).version;
    s.apply(&[edit(json!({ "do": "add_tag_style", "style": style }))])
        .unwrap();
    let now = StyleList::new(&s.model().tag_styles).version;
    assert!(now > before && now > 3, "{before} {now}");
}

#[test]
fn a_field_of_a_window_style_shows_in_a_table() {
    let mut s = window();
    let mut fields = window().model().window_styles[0].attributes.fields.clone();
    fields
        .add(FieldDef::new("Fire rating", FieldKind::Text))
        .unwrap();
    fields.values = [("Fire rating".to_string(), FieldValue::Text("EI30".into()))].into();
    change_window_style(&mut s, |style| {
        style["attributes"]["fields"] = json!(fields);
    });
    assert!(!field_view::parameters_of(s.model(), &id(2)).is_empty());
    assert_eq!(row(&mut s, &[r#"parameters["Fire rating"]"#]), ["EI30"]);
}
