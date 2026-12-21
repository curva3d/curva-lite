//! Own fields of styles, their versions, and where they show: tags, labels and tables.
//! As docs/behaviour/32-own-fields.md says.

mod common;

use common::curtain::edit;
use common::*;
use curvalite_core::field_edit::FieldEdit;
use curvalite_core::field_view;
use curvalite_core::fields::{FieldDef, FieldKind, FieldList, FieldValue};
use curvalite_core::saved::Saved;
use curvalite_core::styles::{WallStyle, starting_styles};
use curvalite_core::{Edit, Session, Wall};
use serde_json::json;

fn text(s: &str) -> FieldValue {
    FieldValue::Text(s.into())
}

/// A wall style `Rated` that has the field "Fire rating" with the value EI30.
fn rated_style() -> WallStyle {
    let mut style = starting_styles()[0].clone();
    style.name = "Rated".into();
    style
        .attributes
        .fields
        .add(FieldDef::new("Fire rating", FieldKind::Text))
        .unwrap();
    style
        .attributes
        .fields
        .set_value("Fire rating", Some(text("EI30")))
        .unwrap();
    style
}

/// Two walls of the style `Rated`, the first with a value of its own.
fn rated_walls() -> Session {
    let mut s = session();
    s.apply(&[
        Edit::AddStyle {
            style: rated_style(),
        },
        styled(1, "Rated", [0.0, 0.0], [4.0, 0.0]),
        styled(2, "Rated", [0.0, 3.0], [4.0, 3.0]),
    ])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::SetValues {
        id: id(1),
        values: [("Fire rating".to_string(), text("EI60"))].into(),
    })])
    .unwrap();
    s
}

fn tag_text(s: &mut Session, element: u128, text: &str) -> String {
    let add = json!({ "do": "add_tag", "id": id(77), "element": id(element), "settings": { "text": text } });
    s.apply(&[edit(add)]).unwrap();
    let texts = s.shapes(&[id(77)]).unwrap().tags.remove(0).drawn.texts;
    s.apply(&[Edit::Delete { ids: vec![id(77)] }]).unwrap();
    texts
        .into_iter()
        .map(|t| t.text)
        .collect::<Vec<_>>()
        .join("|")
}

#[test]
fn a_value_of_the_object_goes_before_that_of_its_style() {
    let s = rated_walls();
    let shown = |n| field_view::shown_value(s.model(), &id(n), "Walls", "Fire rating");
    assert_eq!(shown(1), Some(text("EI60")));
    assert_eq!(shown(2), Some(text("EI30")), "the style's value");
    let lines = field_view::object_lines(s.model(), &id(2), "Walls", 1.0).unwrap();
    assert_eq!(lines.len(), 1);
    assert_eq!(lines[0].own, None);
    assert_eq!(lines[0].shown, Some(text("EI30")));
}

#[test]
fn emptying_the_own_value_brings_back_the_value_of_the_style() {
    let mut s = rated_walls();
    s.apply(&[Edit::Field(FieldEdit::TypeValue {
        id: id(1),
        name: "Fire rating".into(),
        text: String::new(),
        unit: 1.0,
    })])
    .unwrap();
    let shown = field_view::shown_value(s.model(), &id(1), "Walls", "Fire rating");
    assert_eq!(shown, Some(text("EI30")));
}

#[test]
fn a_style_holds_a_value_of_a_field_of_the_file_for_all_its_objects() {
    let mut s = session();
    let mut style = starting_styles()[0].clone();
    style.name = "Painted".into();
    style
        .attributes
        .fields
        .values
        .insert("Finish".into(), text("white"));
    s.apply(&[
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Finish", FieldKind::Text),
        }),
        Edit::Field(FieldEdit::SetDocumentValue {
            name: "Finish".into(),
            value: Some(text("raw")),
        }),
        Edit::AddStyle { style },
        styled(1, "Painted", [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [0.0, 3.0], [4.0, 3.0]),
    ])
    .unwrap();
    let shown = |n| field_view::shown_value(s.model(), &id(n), "", "Finish");
    assert_eq!(shown(1), Some(text("white")), "style before file");
    assert_eq!(shown(2), Some(text("raw")));
}

#[test]
fn a_style_value_that_does_not_fit_its_field_is_refused() {
    let mut s = session();
    let mut style = rated_style();
    style
        .attributes
        .fields
        .values
        .insert("Fire rating".into(), FieldValue::Boolean(true));
    assert!(s.apply(&[Edit::AddStyle { style }]).is_err());
    let mut twice = rated_style();
    twice
        .attributes
        .fields
        .defs
        .push(FieldDef::new("fire rating", FieldKind::Text));
    assert!(s.apply(&[Edit::AddStyle { style: twice }]).is_err());
}

#[test]
fn a_field_limited_to_other_objects_does_not_show() {
    let mut s = session();
    let mut style = rated_style();
    style.attributes.fields.defs[0].objects = vec!["door".into()];
    s.apply(&[
        Edit::AddStyle { style },
        styled(1, "Rated", [0.0, 0.0], [4.0, 0.0]),
    ])
    .unwrap();
    assert_eq!(
        field_view::shown_value(s.model(), &id(1), "", "Fire rating"),
        None
    );
}

#[test]
fn tags_show_the_value_of_the_object_or_of_its_style_and_follow_changes() {
    let mut s = rated_walls();
    let own = r#"Rating %<element.parameters["Fire rating"]>%"#;
    let style = r#"Style %<element.style.parameters["Fire rating"]>%"#;
    assert_eq!(tag_text(&mut s, 1, own), "Rating EI60");
    assert_eq!(
        tag_text(&mut s, 2, own),
        "Rating EI30",
        "found from its style"
    );
    assert_eq!(tag_text(&mut s, 1, style), "Style EI30");
    let short = r#"%<parameters["Fire rating"]>%"#;
    assert_eq!(
        tag_text(&mut s, 1, short),
        "EI60",
        "the short form works too"
    );
    let missing = r#"A%<parameters["Nothing"]>%B"#;
    assert_eq!(
        tag_text(&mut s, 1, missing),
        "AB",
        "a missing field shows nothing"
    );

    // A tag follows when the value changes.
    s.apply(&[edit(
        json!({ "do": "add_tag", "id": id(77), "element": id(1), "settings": { "text": own } }),
    )])
    .unwrap();
    let changes = s
        .apply(&[Edit::Field(FieldEdit::TypeValue {
            id: id(1),
            name: "Fire rating".into(),
            text: "EI90".into(),
            unit: 1.0,
        })])
        .unwrap();
    let said = changes.tags.iter().find(|t| t.record.id == id(77)).unwrap();
    assert_eq!(said.drawn.texts[0].text, "Rating EI90");
    assert!(said.shape_changed);
}

#[test]
fn a_length_in_a_tag_is_written_in_the_units_of_the_file() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Reach", FieldKind::Length),
        }),
        Edit::Field(FieldEdit::TypeValue {
            id: id(1),
            name: "Reach".into(),
            text: "2.5".into(),
            unit: 1.0,
        }),
    ])
    .unwrap();
    assert_eq!(tag_text(&mut s, 1, r#"%<parameters["Reach"]>%"#), "2.5");
}

#[test]
fn records_with_own_values_have_the_newer_version_so_an_older_one_leaves_them_alone() {
    let s = rated_walls();
    // The wall with a value of its own, and the one that only has the style.
    assert_eq!(s.model().walls[&id(1)].version, 7);
    assert_eq!(s.model().walls[&id(2)].version, 7);

    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Mark", FieldKind::Text),
        }),
    ])
    .unwrap();
    let plain = s.model().walls[&id(1)].version;
    assert!(plain < 7, "nothing new without values");
    s.apply(&[Edit::Field(FieldEdit::TypeValue {
        id: id(1),
        name: "Mark".into(),
        text: "A".into(),
        unit: 1.0,
    })])
    .unwrap();
    assert_eq!(s.model().walls[&id(1)].version, 7);
    // Taking the value away gives the old version back.
    s.apply(&[Edit::Field(FieldEdit::TypeValue {
        id: id(1),
        name: "Mark".into(),
        text: String::new(),
        unit: 1.0,
    })])
    .unwrap();
    assert_eq!(s.model().walls[&id(1)].version, plain);
}

#[test]
fn a_style_list_with_fields_has_the_newer_version() {
    use curvalite_core::styles::StyleList;
    let plain = StyleList::new(starting_styles());
    let mut with = starting_styles().to_vec();
    with.push(rated_style());
    let with = StyleList::new(&with);
    assert!(with.version > plain.version);
    assert_eq!(with.version, 7);
}

#[test]
fn a_pasted_value_of_another_kind_is_dropped_with_a_message() {
    let mut s = session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Price", FieldKind::Text),
    })])
    .unwrap();
    let mut source = FieldList::default();
    source
        .add(FieldDef::new("Price", FieldKind::Currency))
        .unwrap();
    let mut wall = Wall::new(id(7), [0.0, 0.0], [3.0, 0.0]);
    wall.fields = [("Price".to_string(), FieldValue::Number(5.0))].into();
    let changes = s
        .apply(&[Edit::Restore(Box::new(Saved {
            walls: vec![wall],
            source_fields: Some(source),
            ..Saved::default()
        }))])
        .unwrap();
    assert!(s.model().walls[&id(7)].fields.is_empty());
    let said: Vec<_> = changes
        .problems
        .iter()
        .map(|p| p.message.as_str())
        .collect();
    assert!(
        said.iter()
            .any(|m| m.contains("Price") && m.contains("another kind"))
    );
}

#[test]
fn a_table_column_can_show_a_field_and_says_that_it_can_be_typed() {
    use curvalite_core::table::starting_table_styles;
    use curvalite_core::table_rows::TableView;
    let mut s = rated_walls();
    let mut style = starting_table_styles()[0].clone();
    style.name = "Ratings".into();
    style.kinds = vec!["wall".into()];
    style.columns.truncate(1);
    style.columns[0].title = "Rating".into();
    style.columns[0].value = r#"parameters["Fire rating"]"#.into();
    style.sort.clear();
    style.group.clear();
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(json!({ "do": "add_table", "id": id(60), "settings": { "style": "Ratings" } })),
    ])
    .unwrap();
    let t = s.table(&id(60), &TableView::default()).unwrap();
    let mut cells: Vec<&str> = t.rows.iter().map(|r| r.cells[0].as_str()).collect();
    cells.sort_unstable();
    assert_eq!(cells, ["EI30", "EI60"]);
    let key = r#"parameters["Fire rating"]"#;
    assert!(t.rows.iter().all(|r| r.keys[0].as_deref() == Some(key)));
}

/// A field "Fire rating" of the file, limited to the layer "Fire", with the value EI30, and a wall with a tag.
fn limited_to_a_layer() -> Session {
    let mut s = session();
    let mut def = FieldDef::new("Fire rating", FieldKind::Text);
    def.layers = vec!["Fire".into()];
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        Edit::Field(FieldEdit::AddDocumentField { field: def }),
    ])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::SetDocumentValue {
        name: "Fire rating".into(),
        value: Some(text("EI30")),
    })])
    .unwrap();
    s
}

fn layers(s: &mut Session, layer: &str) {
    let map = [(id(1), layer.to_string())].into();
    s.set_object_layers(map).unwrap();
}

#[test]
fn a_field_limited_to_a_layer_shows_in_tags_and_labels_only_on_that_layer() {
    let mut s = limited_to_a_layer();
    let show = "%<element.parameters[\"Fire rating\"]>%";
    layers(&mut s, "Fire");
    assert_eq!(tag_text(&mut s, 1, show), "EI30");
    layers(&mut s, "Other");
    assert_eq!(tag_text(&mut s, 1, show), "");
    // A tag that is there already is made again when the layer changes.
    let add =
        json!({ "do": "add_tag", "id": id(77), "element": id(1), "settings": { "text": show } });
    s.apply(&[edit(add)]).unwrap();
    let changes = s
        .set_object_layers([(id(1), "Fire".to_string())].into())
        .unwrap();
    assert_eq!(
        changes.tags.len(),
        1,
        "the tag follows the layer of its object"
    );
    assert_eq!(
        s.shapes(&[id(77)]).unwrap().tags[0].drawn.texts[0].text,
        "EI30"
    );
}

#[test]
fn a_style_column_shows_the_value_of_the_style_in_a_table_and_a_layer_limit_applies_there() {
    use curvalite_core::table::starting_table_styles;
    use curvalite_core::table_rows::TableView;
    let mut s = rated_walls();
    let mut style = starting_table_styles()[0].clone();
    style.name = "Ratings".into();
    style.kinds = vec!["wall".into()];
    style.columns.truncate(2);
    style.columns[0].title = "Own".into();
    style.columns[0].value = r#"parameters["Fire rating"]"#.into();
    style.columns[1].title = "Style".into();
    style.columns[1].value = r#"style.parameters["Fire rating"]"#.into();
    style.sort.clear();
    style.group.clear();
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(json!({ "do": "add_table", "id": id(60), "settings": { "style": "Ratings" } })),
    ])
    .unwrap();
    let t = s.table(&id(60), &TableView::default()).unwrap();
    let mut rows: Vec<(String, String)> = t
        .rows
        .iter()
        .map(|r| (r.cells[0].clone(), r.cells[1].clone()))
        .collect();
    rows.sort();
    assert_eq!(
        rows,
        [
            ("EI30".into(), "EI30".into()),
            ("EI60".into(), "EI30".into())
        ]
    );
}

#[test]
fn a_field_limited_to_a_layer_is_empty_in_a_table_for_objects_of_other_layers() {
    use curvalite_core::table::starting_table_styles;
    use curvalite_core::table_rows::TableView;
    let mut s = limited_to_a_layer();
    let mut style = starting_table_styles()[0].clone();
    style.name = "Ratings".into();
    style.kinds = vec!["wall".into()];
    style.columns.truncate(1);
    style.columns[0].value = r#"parameters["Fire rating"]"#.into();
    style.sort.clear();
    style.group.clear();
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(json!({ "do": "add_table", "id": id(60), "settings": { "style": "Ratings" } })),
    ])
    .unwrap();
    let cell =
        |s: &Session| s.table(&id(60), &TableView::default()).unwrap().rows[0].cells[0].clone();
    layers(&mut s, "Fire");
    assert_eq!(cell(&s), "EI30");
    layers(&mut s, "Other");
    assert_eq!(cell(&s), "");
}

#[test]
fn removing_a_field_of_the_file_also_takes_its_value_out_of_the_styles() {
    let mut s = session();
    let mut style = starting_styles()[0].clone();
    style.name = "Rated".into();
    style
        .attributes
        .fields
        .values
        .insert("Fire rating".into(), text("EI30"));
    s.apply(&[
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Fire rating", FieldKind::Text),
        }),
        Edit::AddStyle { style },
        styled(1, "Rated", [0.0, 0.0], [4.0, 0.0]),
    ])
    .unwrap();
    let held = |s: &Session| field_view::shown_value(s.model(), &id(1), "Layer", "Fire rating");
    assert_eq!(held(&s), Some(text("EI30")), "from the style");
    assert_eq!(
        curvalite_core::field_strip::style_uses(s.model(), "Fire rating"),
        1
    );
    s.apply(&[Edit::Field(FieldEdit::RemoveDocumentField {
        name: "Fire rating".into(),
    })])
    .unwrap();
    assert_eq!(held(&s), None);
    let own = s.model().walls[&id(1)].style().unwrap();
    assert!(
        own.attributes.fields.values.is_empty(),
        "also the copy in the wall"
    );
    assert!(
        s.model()
            .styles
            .iter()
            .all(|st| st.attributes.fields.values.is_empty())
    );
}

#[test]
fn renaming_a_field_of_the_file_renames_its_value_in_the_styles_and_in_the_copy_of_each_object() {
    let mut s = session();
    let mut style = starting_styles()[0].clone();
    style.name = "Rated".into();
    style
        .attributes
        .fields
        .values
        .insert("Fire rating".into(), text("EI30"));
    let mut floor = s.model().slab_styles[0].clone();
    floor.name = "Rated floor".into();
    floor
        .attributes
        .fields
        .values
        .insert("Fire rating".into(), text("EI60"));
    s.apply(&[
        Edit::Field(FieldEdit::AddDocumentField {
            field: FieldDef::new("Fire rating", FieldKind::Text),
        }),
        Edit::AddStyle { style },
        Edit::AddSlabStyle { style: floor },
        styled(1, "Rated", [0.0, 0.0], [4.0, 0.0]),
    ])
    .unwrap();
    s.apply(&[Edit::Field(FieldEdit::EditDocumentField {
        name: "Fire rating".into(),
        field: FieldDef::new("Resistance", FieldKind::Text),
    })])
    .unwrap();
    let held = |s: &Session, name: &str| field_view::shown_value(s.model(), &id(1), "Layer", name);
    assert_eq!(held(&s, "Resistance"), Some(text("EI30")), "from the style");
    assert_eq!(held(&s, "Fire rating"), None);
    let keys = |values: &std::collections::BTreeMap<String, FieldValue>| {
        values.keys().cloned().collect::<Vec<_>>()
    };
    let own = s.model().walls[&id(1)].style().unwrap();
    assert_eq!(
        keys(&own.attributes.fields.values),
        ["Resistance"],
        "the wall's copy"
    );
    assert!(
        s.model()
            .styles
            .iter()
            .all(|st| !st.attributes.fields.values.contains_key("Fire rating"))
    );
    let floor = s
        .model()
        .slab_styles
        .iter()
        .find(|d| d.name == "Rated floor")
        .unwrap();
    assert_eq!(
        keys(&floor.attributes.fields.values),
        ["Resistance"],
        "a slab style too"
    );
    // Another kind that does not fit the value is refused, and nothing changes.
    let before = s.model().clone();
    let error = s
        .apply(&[Edit::Field(FieldEdit::EditDocumentField {
            name: "Resistance".into(),
            field: FieldDef::new("Resistance", FieldKind::Number),
        })])
        .unwrap_err();
    assert!(error.0.contains("not a"), "{}", error.0);
    assert_eq!(*s.model(), before);
}
