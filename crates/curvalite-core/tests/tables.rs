//! Tables: which objects they list, how rows are shared, sorted and added up, and the files they are written to.

mod common;

use std::time::Instant;

use common::curtain::edit;
use common::space::{add as add_space, room, walls};
use common::*;
use curvalite_core::saved::Saved;
use curvalite_core::table::{
    SortKey, TableList, TableStyle, legacy_table_styles, starting_table_styles,
};
use curvalite_core::table_export::Written;
use curvalite_core::table_rows::{TableContent, TableView};
use curvalite_core::{Edit, LevelList, Session};
use serde_json::{Value as Json, json};

const TABLE: u128 = 70;

fn mark(n: u128, tag: &str) -> Edit {
    edit(json!({ "do": "change_doors", "ids": [id(n)], "settings": { "tag": tag } }))
}

fn add_table(n: u128, settings: &Json) -> Edit {
    let mut settings = settings.clone();
    if settings.get("style").is_none() {
        settings["style"] = json!("Doors");
    }
    edit(json!({ "do": "add_table", "id": id(n), "settings": settings }))
}

/// A session with the table styles of files up to 0.1.3, which most of these tests are written for.
fn session() -> Session {
    let mut s = common::session();
    for style in legacy_table_styles() {
        s.apply(&[edit(json!({ "do": "add_table_style", "style": style }))])
            .unwrap();
    }
    s
}

/// A wall along x with doors at x = 1, 3 and 5: two of them D1 and one D2, given in that order.
fn three_doors() -> Session {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [8.0, 0.0]),
        add_door(2, [1.0, 0.0]),
        add_door(3, [3.0, 0.0]),
        add_door(4, [5.0, 0.0]),
        mark(2, "D2"),
        mark(3, "D1"),
        mark(4, "D1"),
    ])
    .unwrap();
    s
}

fn shown(s: &Session) -> TableContent {
    s.table(&id(TABLE), &TableView::default()).unwrap()
}

fn column(t: &TableContent, c: usize) -> Vec<&str> {
    t.rows.iter().map(|r| r.cells[c].as_str()).collect()
}

#[test]
fn a_door_table_has_a_row_for_each_mark_with_how_many_there_are() {
    let mut s = three_doors();
    s.apply(&[add_table(TABLE, &json!({}))]).unwrap();
    let t = shown(&s);
    assert_eq!(t.name, "Table 1");
    assert_eq!(t.titles, ["Mark", "Quantity", "Width", "Height", "Style"]);
    assert_eq!(column(&t, 0), ["D1", "D2"]);
    assert_eq!(column(&t, 1), ["2", "1"]);
    assert_eq!(t.rows[0].ids, [id(3), id(4)]);
    assert_eq!(t.total.as_ref().unwrap()[1], "Total: 3");
    assert_eq!(t.total.as_ref().unwrap()[0], "");
    // What the user can type in a row: the mark and the sizes, but never the quantity.
    assert_eq!(t.rows[0].keys[0].as_deref(), Some("tag"));
    assert_eq!(t.rows[0].keys[1], None);
}

#[test]
fn a_dynamic_table_takes_new_objects_and_a_picked_one_does_not() {
    let mut s = three_doors();
    let picked = json!({ "dynamic": false, "objects": [id(2), id(3), id(1)] });
    s.apply(&[add_table(TABLE, &json!({})), add_table(TABLE + 1, &picked)])
        .unwrap();
    s.apply(&[add_door(5, [7.0, 0.0]), mark(5, "D2")]).unwrap();
    assert_eq!(column(&shown(&s), 1), ["2", "2"]);
    let other = s.table(&id(TABLE + 1), &TableView::default()).unwrap();
    // The wall is not of a kind of the style, so it is left out.
    assert_eq!(column(&other, 0), ["D1", "D2"]);
    assert_eq!(column(&other, 1), ["1", "1"]);
}

#[test]
fn filters_leave_out_objects_by_layer_style_and_level() {
    let mut s = three_doors();
    let filter = json!({ "layers": ["Hidden"] });
    s.apply(&[add_table(TABLE, &filter)]).unwrap();
    let view = TableView {
        layers: [(id(2), "Hidden".to_owned())].into(),
        ..TableView::default()
    };
    let t = s.table(&id(TABLE), &view).unwrap();
    assert_eq!(column(&t, 0), ["D1"]);

    let change = |settings: Json| {
        edit(json!({ "do": "change_tables", "ids": [id(TABLE)], "settings": settings }))
    };
    s.apply(&[change(json!({ "layers": [], "styles": ["Door"] }))])
        .unwrap();
    let style = s.model().doors[&id(2)].settings.style.clone();
    s.apply(&[change(json!({ "styles": [style] }))]).unwrap();
    assert!(shown(&s).rows.is_empty(), "{:?}", shown(&s).rows);

    let levels = LevelList::starting();
    let ground = levels.places()[0].id;
    s.apply(&[change(json!({ "styles": [], "levels": [ground] }))])
        .unwrap();
    let view = TableView {
        levels: Some(levels),
        ..TableView::default()
    };
    assert!(s.table(&id(TABLE), &view).unwrap().rows.is_empty());
    // Without the levels nothing is known of them, so nothing is left out.
    assert_eq!(shown(&s).rows.len(), 2);
}

#[test]
fn a_click_on_a_header_sorts_by_it_and_another_turns_it_round() {
    let mut s = three_doors();
    s.apply(&[add_door(5, [7.0, 0.0]), mark(5, "D10")]).unwrap();
    s.apply(&[add_table(TABLE, &json!({}))]).unwrap();
    assert_eq!(column(&shown(&s), 0), ["D1", "D2", "D10"]);
    let by = |column, descending| TableView {
        sort: Some(SortKey { column, descending }),
        ..TableView::default()
    };
    let t = s.table(&id(TABLE), &by(1, true)).unwrap();
    assert_eq!(column(&t, 0)[0], "D1");
    let t = s.table(&id(TABLE), &by(0, true)).unwrap();
    assert_eq!(column(&t, 0), ["D10", "D2", "D1"]);
}

/// A style for rooms that shares a row between rooms of the same name.
fn rooms_by_name() -> TableStyle {
    let mut style = legacy_table_styles()[2].clone();
    style.name = "Rooms by name".into();
    style.columns.remove(0);
    let mut count = legacy_table_styles()[0].columns[1].clone();
    count.total = curvalite_core::table::Total::None;
    style.columns.insert(1, count);
    style.group = vec![0];
    style.sort = vec![SortKey {
        column: 0,
        descending: false,
    }];
    style
}

#[test]
fn rooms_that_share_a_row_add_up_their_areas_and_keep_only_what_they_have_alike() {
    let mut s = session();
    let mut edits = walls(1, [0.0, 0.0], [4.0, 3.0]);
    edits.extend(walls(5, [4.0, 0.0], [10.0, 3.0]));
    edits.extend(walls(9, [0.0, 3.0], [4.0, 8.0]));
    s.apply(&edits).unwrap();
    let named = |name: &str, height: f64| json!({ "name": name, "height": height });
    s.apply(&[
        add_space(20, &room([2.0, 1.5]), &named("Office", 2.5)),
        add_space(21, &room([7.0, 1.5]), &named("Office", 3.0)),
        add_space(22, &room([2.0, 5.0]), &named("Hall", 2.5)),
    ])
    .unwrap();
    let style = rooms_by_name();
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        add_table(TABLE, &json!({ "style": "Rooms by name" })),
    ])
    .unwrap();
    let t = shown(&s);
    assert_eq!(t.titles, ["Name", "Quantity", "Area", "Height"]);
    assert_eq!(column(&t, 0), ["Hall", "Office"]);
    assert_eq!(column(&t, 1), ["1", "2"]);
    let area = |name: &str| {
        s.model()
            .spaces
            .values()
            .filter(|r| r.settings.name == name)
            .map(|r| r.size())
            .sum::<f64>()
    };
    let written = |a: f64| format!("{} m²", (a * 100.0).round() / 100.0);
    assert_eq!(t.rows[1].cells[2], written(area("Office")));
    // The heights differ, so the shared row shows none.
    assert_eq!(column(&t, 3), ["2.5 m", ""]);
    let all = area("Office") + area("Hall");
    assert_eq!(t.total.unwrap()[2], format!("Total: {}", written(all)));
    // Both rooms can be renamed at once, but an area is worked out.
    assert_eq!(t.rows[1].keys[0].as_deref(), Some("name"));
    assert_eq!(t.rows[1].keys[2], None);
}

/// The labels beside it say ft² too, so both have to show the same numbers.
#[test]
fn areas_and_volumes_are_in_feet_in_a_file_in_inches() {
    use curvalite_core::placeholder::Format;
    let mut s = session();
    s.apply(&walls(1, [0.0, 0.0], [4.0, 3.0])).unwrap();
    s.apply(&[
        add_space(
            20,
            &room([2.0, 1.5]),
            &json!({ "name": "Hall", "height": 2.5 }),
        ),
        edit(json!({ "do": "add_table_style", "style": rooms_by_name() })),
        add_table(TABLE, &json!({ "style": "Rooms by name" })),
    ])
    .unwrap();
    let metres = s.model().spaces.values().next().unwrap().size();
    s.set_format(Format {
        decimals: 2,
        unit: 1.0 / 0.0254,
    })
    .unwrap();
    let t = shown(&s);
    let feet = metres / (0.3048 * 0.3048);
    let wanted = format!("{} ft²", (feet * 100.0).round() / 100.0);
    assert_eq!(t.rows[0].cells[2], wanted);
    assert_eq!(t.total.unwrap()[2], format!("Total: {wanted}"));
}

#[test]
fn a_style_change_reaches_its_tables_and_a_style_in_use_stays() {
    let mut s = three_doors();
    let mut copy = legacy_table_styles()[0].clone();
    copy.name = "Door copy".into();
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": copy.clone() })),
        add_table(TABLE, &json!({ "style": "Door copy" })),
    ])
    .unwrap();
    copy.name = "Door list".into();
    copy.columns[2].comma = true;
    copy.columns[2].unit = true;
    copy.columns[2].title = "W".into();
    let changed = edit(json!({ "do": "change_table_style", "name": "Door copy", "style": copy }));
    let changes = s.apply(&[changed]).unwrap();
    assert!(changes.table_styles.is_some());
    assert_eq!(
        changes.tables.unwrap().tables[0].settings.style,
        "Door list"
    );
    let t = shown(&s);
    assert_eq!(t.titles[2], "W");
    assert_eq!(t.rows[0].cells[2], "0,7 m");
    let gone = edit(json!({ "do": "delete_table_style", "name": "Windows" }));
    assert!(s.apply(&[gone]).is_ok());
    let in_use = edit(json!({ "do": "delete_table_style", "name": "Door list" }));
    assert!(s.apply(&[in_use]).is_err());
}

#[test]
fn a_style_that_cannot_be_used_is_refused() {
    let mut s = session();
    let mut style = legacy_table_styles()[0].clone();
    style.name = "Bad".into();
    style.group = vec![7];
    let added = edit(json!({ "do": "add_table_style", "style": style }));
    assert!(s.apply(&[added]).is_err());
    assert!(
        s.apply(&[add_table(TABLE, &json!({ "style": "None" }))])
            .is_err()
    );
}

#[test]
fn tables_come_back_with_their_file_and_after_undo() {
    let mut s = three_doors();
    s.apply(&[add_table(TABLE, &json!({ "name": "Doors floor 1" }))])
        .unwrap();
    let before = shown(&s);
    let saved = Saved {
        tables: Some(TableList::new(&s.model().tables)),
        table_styles: Some(curvalite_core::styles::StyleList::new(
            &s.model().table_styles,
        )),
        walls: s.model().walls.values().cloned().collect(),
        doors: s.model().doors.values().cloned().collect(),
        ..Saved::default()
    };
    let mut other = session();
    other
        .load_all(&Edit::Restore(Box::new(saved.clone())))
        .unwrap();
    assert_eq!(shown(&other), before);

    let removed = edit(json!({ "do": "delete_tables", "ids": [id(TABLE)] }));
    let changes = s.apply(&[removed]).unwrap();
    assert!(changes.tables.unwrap().tables.is_empty());
    assert!(s.table(&id(TABLE), &TableView::default()).is_err());
    let back = Saved {
        tables: saved.tables.clone(),
        ..Saved::default()
    };
    s.apply(&[Edit::Restore(Box::new(back))]).unwrap();
    assert_eq!(shown(&s), before);
}

#[test]
fn a_csv_file_opens_in_excel_with_a_decimal_point_or_comma() {
    let mut s = three_doors();
    s.apply(&[add_table(TABLE, &json!({}))]).unwrap();
    let folder = std::env::temp_dir().join(format!("curvalite-tables-{}", std::process::id()));
    std::fs::create_dir_all(&folder).unwrap();
    let path = folder.join("doors.csv");
    let view = TableView::default();
    let write = |units, comma, semicolon| {
        s.export_table(
            &id(TABLE),
            &view,
            &path,
            Written {
                units,
                comma,
                semicolon,
                ..Written::default()
            },
        )
        .unwrap();
        std::fs::read_to_string(&path).unwrap()
    };
    let point = write(true, false, false);
    assert!(point.starts_with('\u{feff}'));
    let lines: Vec<&str> = point.trim_start_matches('\u{feff}').lines().collect();
    assert_eq!(lines[0], "Mark,Quantity,Width,Height,Style,");
    assert!(lines[1].starts_with("D1,2,"), "{}", lines[1]);
    assert!(lines[1].contains(" m,"), "{}", lines[1]);
    assert_eq!(lines.last().unwrap().split(',').nth(1), Some("Total: 3"));
    let comma = write(false, true, true);
    let lines: Vec<&str> = comma.trim_start_matches('\u{feff}').lines().collect();
    assert_eq!(lines[0], "Mark;Quantity;Width;Height;Style;");
    assert_eq!(
        lines[1].split(';').nth(2),
        Some("\"0,7\""),
        "a decimal comma is quoted: {}",
        lines[1]
    );

    let excel = folder.join("doors.xlsx");
    s.export_table(
        &id(TABLE),
        &view,
        &excel,
        Written {
            units: true,
            ..Written::default()
        },
    )
    .unwrap();
    let bytes = std::fs::read(&excel).unwrap();
    assert!(bytes.starts_with(b"PK"));
    assert!(
        s.export_table(
            &id(TABLE),
            &view,
            &folder.join("no/such/folder.csv"),
            Written::default()
        )
        .is_err()
    );
    std::fs::remove_dir_all(&folder).unwrap();
}

#[test]
fn a_table_of_500_doors_is_worked_out_quickly() {
    let mut s = session();
    let mut edits = Vec::new();
    for row in 0..25u32 {
        let y = f64::from(row) * 4.0;
        let n = u128::from(row) * 100;
        edits.push(add_wall(n + 1, [0.0, y], [41.0, y]));
        for d in 0..20u32 {
            let door = n + 2 + u128::from(d);
            edits.push(add_door(door, [1.0 + f64::from(d) * 2.0, y]));
            edits.push(mark(door, &format!("D{}", d % 7)));
        }
    }
    s.apply(&edits).unwrap();
    s.apply(&[add_table(TABLE, &json!({}))]).unwrap();
    let view = TableView::default();
    let start = Instant::now();
    let t = s.table(&id(TABLE), &view).unwrap();
    let first = start.elapsed();
    assert_eq!(t.rows.len(), 7);
    assert_eq!(t.total.unwrap()[1], "Total: 500");
    s.apply(&[mark(2, "D99")]).unwrap();
    let start = Instant::now();
    let t = s.table(&id(TABLE), &view).unwrap();
    let again = start.elapsed();
    assert_eq!(t.rows.len(), 8);
    println!("A table of 500 doors: {first:?}, and after one door changed: {again:?}.");
    assert!(first.as_millis() < 2000 && again.as_millis() < 2000);
}

#[test]
fn a_table_with_a_description_has_the_newer_version_and_one_without_keeps_the_older() {
    let mut s = three_doors();
    s.apply(&[add_table(TABLE, &json!({}))]).unwrap();
    let list = |s: &Session| TableList::new(&s.model().tables);
    assert_eq!(list(&s).version, 1);
    assert_eq!(s.model().tables[0].version, 1);
    let saved = serde_json::to_value(&s.model().tables[0]).unwrap();
    assert!(
        saved["settings"].get("description").is_none(),
        "an older Curva Lite reads it whole"
    );
    let describe = json!({ "do": "change_tables", "ids": [id(TABLE)], "settings": { "description": "The doors of level 1" } });
    s.apply(&[edit(describe)]).unwrap();
    assert_eq!(
        s.model().tables[0].settings.description,
        "The doors of level 1"
    );
    assert_eq!(s.model().tables[0].version, 2);
    assert_eq!(list(&s).version, 2);
    let clear =
        json!({ "do": "change_tables", "ids": [id(TABLE)], "settings": { "description": "" } });
    s.apply(&[edit(clear)]).unwrap();
    assert_eq!(
        s.model().tables[0].version,
        1,
        "without anything new it is the older version again"
    );
    let described = json!({ "description": "Windows" });
    s.apply(&[add_table(TABLE + 1, &described)]).unwrap();
    let mut other = session();
    let file = Saved {
        tables: Some(list(&s)),
        ..Saved::default()
    };
    other.load_all(&Edit::Restore(Box::new(file))).unwrap();
    assert_eq!(other.model().tables.len(), 2);
    assert_eq!(other.model().tables[1].settings.description, "Windows");
}

#[test]
fn a_column_can_ask_for_a_border_around_its_total_and_a_style_without_one_stays_as_it_was() {
    let mut s = three_doors();
    s.apply(&[add_table(TABLE, &json!({}))]).unwrap();
    assert!(shown(&s).total_borders.is_empty());
    let mut style: TableStyle = legacy_table_styles()[0].clone();
    let old = serde_json::to_value(&style).unwrap();
    assert!(
        old["columns"][1].get("total_border").is_none(),
        "an older Curva Lite reads it whole"
    );
    style.name = "Framed".into();
    style.columns[1].total_border = true;
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(
            json!({ "do": "change_tables", "ids": [id(TABLE)], "settings": { "style": "Framed" } }),
        ),
    ])
    .unwrap();
    let t = shown(&s);
    assert_eq!(t.total_borders, [false, true, false, false, false]);
}

#[test]
fn a_column_can_show_another_value_for_one_style_and_that_line_wins_over_the_one_for_its_kind() {
    let mut s = three_doors();
    let mut style: TableStyle = legacy_table_styles()[0].clone();
    style.name = "By style".into();
    style.columns[0]
        .by_kind
        .insert("door".into(), "width".into());
    let mut one = style.columns[0].clone();
    assert_eq!(one.value_for("door", "Other"), "width");
    assert_eq!(one.value_for("wall", "Other"), one.value);
    one.by_kind.insert("door/Other".into(), "height".into());
    assert_eq!(one.value_for("door", "Other"), "height");
    assert_eq!(one.value_for("door", "Another"), "width");
    // The style of these doors has no name, which the line "door/" then asks for.
    style.columns[0]
        .by_kind
        .insert("door/".into(), "height".into());
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        add_table(TABLE, &json!({ "style": "By style" })),
    ])
    .unwrap();
    let heights: Vec<String> = shown(&s).rows.iter().map(|r| r.cells[0].clone()).collect();
    assert!(heights.iter().all(|h| !h.is_empty()), "{heights:?}");
    assert!(
        serde_json::to_value(&legacy_table_styles()[0]).unwrap()["columns"][0]["by_kind"]
            .as_object()
            .is_some_and(|o| o.is_empty()),
        "a style without a line for a style stays as it was"
    );
}

#[test]
fn a_table_style_can_have_a_font_and_one_without_keeps_the_older_version() {
    let mut s = three_doors();
    let mut style: TableStyle = legacy_table_styles()[0].clone();
    assert!(serde_json::to_value(&style).unwrap().get("font").is_none());
    style.name = "Courier".into();
    style.font = Some("Courier New".into());
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        add_table(TABLE, &json!({ "style": "Courier" })),
    ])
    .unwrap();
    assert_eq!(shown(&s).font.as_deref(), Some("Courier New"));
    s.apply(&[edit(
        json!({ "do": "change_tables", "ids": [id(TABLE)], "settings": { "style": "Doors" } }),
    )])
    .unwrap();
    assert_eq!(shown(&s).font, None);
}

#[test]
fn a_table_style_can_name_a_rhino_annotation_style_and_one_without_keeps_the_older_version() {
    let mut s = three_doors();
    let mut style: TableStyle = legacy_table_styles()[0].clone();
    assert!(
        serde_json::to_value(&style)
            .unwrap()
            .get("annotation_style")
            .is_none()
    );
    style.name = "Noted".into();
    style.annotation_style = Some("Notes 2.5".into());
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        add_table(TABLE, &json!({ "style": "Noted" })),
    ])
    .unwrap();
    assert_eq!(shown(&s).annotation_style.as_deref(), Some("Notes 2.5"));
}

#[test]
fn the_sum_and_the_average_of_a_column_of_text_show_nothing() {
    // Nothing is added up for text, and the count of the objects that have a value is the one total
    // that text has (VisualARQ counts objects, not different values: three doors, two marks, count 3).
    use curvalite_core::table::Total;
    let mut s = three_doors();
    for (name, total, wanted) in [
        ("Text sum", Total::Sum, ""),
        ("Text average", Total::Average, ""),
        ("Text count", Total::Count, "3"),
    ] {
        let mut style: TableStyle = legacy_table_styles()[0].clone();
        style.name = name.into();
        style.columns[0].total = total;
        style.columns[0].total_text = String::new();
        s.apply(&[
            edit(json!({ "do": "add_table_style", "style": style })),
            add_table(TABLE, &json!({ "style": name })),
        ])
        .unwrap();
        let t = shown(&s);
        assert_eq!(t.total.unwrap()[0], wanted, "{name}");
        s.apply(&[edit(json!({ "do": "delete_tables", "ids": [id(TABLE)] }))])
            .unwrap();
    }
}

/// A list of tables must be read at every version that saving one gives.
#[test]
fn a_saved_table_of_roofs_is_there_when_the_file_is_opened_again() {
    let json = serde_json::from_value::<Edit>;
    let mut s = session();
    let mut style = json!(s.model().table_styles[0]);
    style["name"] = json!("Roofs");
    style["kinds"] = json!(["roof"]);
    s.apply(&[
        json(json!({ "do": "add_table_style", "style": style })).unwrap(),
        json(json!({ "do": "add_table", "id": id(2), "settings": { "style": "Roofs" } })).unwrap(),
    ])
    .unwrap();
    let tables = s.model().tables.clone();
    let list = curvalite_core::table::TableList::new(&tables);
    assert_eq!(list.version, 3, "0.1.2 does not know roofs");
    let styles = curvalite_core::styles::StyleList::new(&s.model().table_styles);
    let mut other = session();
    let file = json(json!({ "do": "restore", "table_styles": styles, "tables": list })).unwrap();
    other.load_all(&file).unwrap();
    assert_eq!(other.model().tables, tables);
}

#[test]
fn each_kind_of_number_shows_its_unit_in_a_file_by_its_own_switch() {
    let mut s = session();
    s.apply(&walls(1, [0.0, 0.0], [4.0, 3.0])).unwrap();
    s.apply(&[
        add_space(
            20,
            &room([2.0, 1.5]),
            &json!({ "name": "Hall", "height": 2.5 }),
        ),
        edit(json!({ "do": "add_table_style", "style": rooms_by_name() })),
        add_table(TABLE, &json!({ "style": "Rooms by name" })),
    ])
    .unwrap();
    let folder = std::env::temp_dir().join(format!("curvalite-units-{}", std::process::id()));
    std::fs::create_dir_all(&folder).unwrap();
    let path = folder.join("rooms.csv");
    let write = |written: Written| {
        s.export_table(&id(TABLE), &TableView::default(), &path, written)
            .unwrap();
        std::fs::read_to_string(&path).unwrap()
    };
    let row = |text: &str| text.lines().nth(1).unwrap().to_string();
    // All off at the start: no unit anywhere.
    let none = row(&write(Written::default()));
    assert!(!none.contains(" m") && !none.contains('²'), "{none}");
    // Lengths only: the height has its unit, the area has not.
    let lengths = row(&write(Written {
        units: true,
        ..Written::default()
    }));
    assert!(
        lengths.contains(" m") && !lengths.contains('²'),
        "{lengths}"
    );
    // Areas only.
    let areas = row(&write(Written {
        areas: true,
        ..Written::default()
    }));
    assert!(areas.contains('²'), "{areas}");
    assert!(!areas.replace("m²", "").contains(" m"), "{areas}");
    std::fs::remove_dir_all(&folder).unwrap();
}

#[test]
fn a_new_file_starts_with_the_openings_and_spaces_styles_and_an_old_table_still_finds_its_own() {
    let names: Vec<_> = starting_table_styles()
        .iter()
        .map(|s| s.name.as_str())
        .collect();
    assert_eq!(names, ["Openings", "Spaces"]);
    // A new file: doors and windows are in one list, one row for those that are alike.
    let mut s = common::session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [8.0, 0.0]),
        add_door(2, [1.0, 0.0]),
        add_door(3, [3.0, 0.0]),
        add_door(4, [5.0, 0.0]),
        add_table(TABLE, &json!({ "style": "Openings" })),
    ])
    .unwrap();
    let t = shown(&s);
    assert_eq!(
        t.titles,
        [
            "Type",
            "Reference",
            "Width",
            "Height",
            "Elevation",
            "Quantity"
        ]
    );
    assert_eq!(column(&t, 5), ["3"]);
    assert_eq!(t.total.unwrap()[5], "Total: 3");
    // A table of an older file names a style that the file may not hold: it is found all the same.
    let mut old = common::session();
    old.apply(&[
        add_wall(1, [0.0, 0.0], [8.0, 0.0]),
        add_door(2, [1.0, 0.0]),
        add_table(TABLE, &json!({ "style": "Openings" })),
    ])
    .unwrap();
    let mut table = old.model().tables[0].clone();
    table.settings.style = "Doors".into();
    let mut other = common::session();
    other
        .apply(&[Edit::Restore(Box::new(Saved {
            walls: old.model().walls.values().cloned().collect(),
            doors: old.model().doors.values().cloned().collect(),
            tables: Some(TableList::new(&[table])),
            ..Saved::default()
        }))])
        .unwrap();
    let t = other.table(&id(TABLE), &TableView::default()).unwrap();
    assert_eq!(t.titles[0], "Mark");
}

#[test]
fn a_table_style_can_list_plain_rhino_objects_by_what_the_caller_says_of_them() {
    let mut s = common::session();
    let mut style = legacy_table_styles()[0].clone();
    style.name = "Plain".into();
    style.kinds = vec!["curve".into(), "block".into(), "point".into()];
    style.columns = serde_json::from_value(json!([
        { "title": "Name", "value": "name" },
        { "title": "Layer", "value": "layer" },
        { "title": "Length", "value": "length" },
        { "title": "Block", "value": "block.name" },
        { "title": "Quantity", "value": "quantity" }
    ]))
    .unwrap();
    style.sort = vec![SortKey {
        column: 0,
        descending: false,
    }];
    style.group = vec![0, 1, 2, 3];
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        add_table(TABLE, &json!({ "style": "Plain" })),
    ])
    .unwrap();
    assert_eq!(
        s.model().table_styles.last().unwrap().name,
        "Plain",
        "a style with plain kinds is accepted"
    );
    let row = |n: u128, kind: &str, name: &str, layer: &str, length: Option<f64>, block: &str| json!({ "id": id(n), "kind": kind, "name": name, "layer": layer, "length": length, "block": block });
    let view: TableView = serde_json::from_value(json!({ "plain": [
        row(201, "curve", "Edge", "Lines", Some(2.5), ""),
        row(202, "curve", "Edge", "Lines", Some(2.5), ""),
        row(203, "block", "Chair 1", "Furniture", None, "Chair"),
        row(204, "mesh", "Skipped", "Lines", None, ""),
    ]}))
    .unwrap();
    let t = s.table(&id(TABLE), &view).unwrap();
    assert_eq!(column(&t, 0), ["Chair 1", "Edge"]);
    assert_eq!(column(&t, 1), ["Furniture", "Lines"]);
    assert_eq!(column(&t, 3), ["Chair", ""]);
    assert_eq!(column(&t, 4), ["1", "2"]);
}

#[test]
fn a_table_shows_the_own_fields_of_plain_rhino_objects() {
    use curvalite_core::field_edit::FieldEdit;
    use curvalite_core::fields::{FieldDef, FieldKind};
    let mut s = common::session();
    s.apply(&[Edit::Field(FieldEdit::AddDocumentField {
        field: FieldDef::new("Finish", FieldKind::Text),
    })])
    .unwrap();
    let mut style = legacy_table_styles()[0].clone();
    style.name = "PlainFields".into();
    style.kinds = vec!["curve".into()];
    style.group = Vec::new();
    style.columns = serde_json::from_value(json!([
        { "title": "Name", "value": "name" },
        { "title": "Finish", "value": "parameters[\"Finish\"]" }
    ]))
    .unwrap();
    style.sort = vec![SortKey {
        column: 0,
        descending: false,
    }];
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        add_table(TABLE, &json!({ "style": "PlainFields" })),
    ])
    .unwrap();
    let view: TableView = serde_json::from_value(json!({ "plain": [
        { "id": id(301), "kind": "curve", "name": "Beam", "layer": "Lines", "length": 1.0, "block": "", "own": { "Finish": "Oak" } },
        { "id": id(302), "kind": "curve", "name": "Edge", "layer": "Lines", "length": 1.0, "block": "", "own": {} },
    ]}))
    .unwrap();
    let t = s.table(&id(TABLE), &view).unwrap();
    assert_eq!(column(&t, 0), ["Beam", "Edge"]);
    assert_eq!(column(&t, 1), ["Oak", ""]);
}

#[test]
fn an_xml_file_is_an_excel_2003_sheet_named_table_with_text_values() {
    let mut s = three_doors();
    s.apply(&[add_table(TABLE, &json!({}))]).unwrap();
    let folder = std::env::temp_dir().join(format!("curvalite-xml-{}", std::process::id()));
    std::fs::create_dir_all(&folder).unwrap();
    let path = folder.join("doors.xml");
    s.export_table(
        &id(TABLE),
        &TableView::default(),
        &path,
        Written {
            units: true,
            ..Written::default()
        },
    )
    .unwrap();
    let text = std::fs::read_to_string(&path).unwrap();
    assert!(text.starts_with("<?xml"));
    assert!(text.contains("<Worksheet ss:Name=\"Table\">"));
    assert!(
        text.contains("<Interior ss:Color=\"#008080\""),
        "the header fill"
    );
    assert!(text.contains("<Data ss:Type=\"String\">Mark</Data>"));
    assert!(!text.contains("ss:Type=\"Number\""), "every value is text");
    assert!(text.contains(" m</Data>"), "a length shows its unit");
}

#[test]
fn a_table_has_one_switch_for_its_total_row_and_it_is_on_at_the_start() {
    // VisualARQ's style has one "Show total row" tick for the whole table, and it is on when a style is made.
    let mut s = three_doors();
    assert!(legacy_table_styles()[0].show_total);
    let mut style: TableStyle = legacy_table_styles()[0].clone();
    style.name = "No total".into();
    style.show_total = false;
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        add_table(TABLE, &json!({ "style": "No total" })),
    ])
    .unwrap();
    assert!(shown(&s).total.is_none(), "the switch hides the total row");
}
