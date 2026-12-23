//! The versions that the published 0.1.3 reads, written here as numbers: what 0.1.3 does not know
//! must be saved above them.

mod common;

use common::*;
use curvalite_core::session::Session;
use curvalite_core::styles::{SlabStyle, Style, StyleList, WallStyle};
use curvalite_core::{Edit, model, versions};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn next<S: Style>() -> u32 {
    S::NEXT
}

#[test]
fn every_new_record_version_is_above_what_0_1_3_reads() {
    let read_by_0_1_3 = [
        (versions::WALL, 8),
        (versions::SLAB, 4),
        (versions::ROOF, 1),
        (versions::MEMBER, 2),
        (versions::STAIR, 3),
        (versions::RAILING, 3),
        (versions::CURTAIN_WALL, 3),
        (versions::SPACE, 3),
        (versions::TAG, 3),
        (versions::GUIDE, 3),
        (versions::FURNITURE, 1),
        (versions::SECTION, 2),
        (versions::DRAWING, 3),
        // 0.1.3 writes tables of roofs at 3.
        (versions::TABLE, 3),
        (versions::LEVELS, 2),
        (versions::DRAWING_STYLES, 1),
    ];
    for (now, then) in read_by_0_1_3 {
        assert_eq!(now, then + 1);
    }
    assert_eq!(model::VERSION + 1, versions::WALL);
}

#[test]
fn every_new_style_list_version_is_above_what_0_1_3_reads() {
    use curvalite_core::{
        curtain_wall::CurtainWallStyle, door_style::DoorStyle, elevation_style::ElevationStyle,
        furniture::FurnitureStyle, guide::GuideStyle, opening_style::OpeningStyle,
        own_profile::OwnProfile, profile::ProfileStyle, railing::RailingStyle,
        roof_style::RoofStyle, space::SpaceStyle, stair::StairStyle, table::TableStyle,
        tag::TagStyle, window::WindowStyle,
    };
    for (now, then) in [
        (next::<WallStyle>(), 7),
        (next::<SlabStyle>(), 2),
        (next::<RoofStyle>(), 2),
        (next::<CurtainWallStyle>(), 3),
        (next::<DoorStyle>(), 3),
        (next::<WindowStyle>(), 3),
        (next::<OpeningStyle>(), 2),
        (next::<ProfileStyle>(), 2),
        (next::<OwnProfile>(), 1),
        (next::<StairStyle>(), 2),
        (next::<RailingStyle>(), 3),
        (next::<SpaceStyle>(), 3),
        (next::<TagStyle>(), 3),
        (next::<GuideStyle>(), 3),
        (next::<TableStyle>(), 3),
        (next::<FurnitureStyle>(), 1),
        (next::<ElevationStyle>(), 1),
    ] {
        assert_eq!(now, then + 1);
    }
    // Nothing that 0.1.3 knows moves up.
    let walls = curvalite_core::styles::starting_styles();
    assert!(StyleList::new(walls).version <= 7);
}

/// What `restore` says to a record with this version.
fn restored(kind: &str, record: &Json, version: u32) -> Result<(), String> {
    let mut record = record.clone();
    record["version"] = json!(version);
    let mut other: Session = session();
    let file = edit(json!({ "do": "restore", kind: [record] }));
    other.load_all(&file).map(|_| ()).map_err(|e| e.0)
}

#[test]
fn a_record_of_the_new_version_is_read_and_one_above_it_is_refused() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(
            json!({ "do": "add_slab", "id": id(2), "outline": { "kind": "rectangle", "from": [0, 0], "to": [4, 3], "along": [1, 0] },
            "settings": {} }),
        ),
    ])
    .unwrap();
    let wall = json!(s.model().walls[&id(1)]);
    let slab = json!(s.model().slabs[&id(2)]);
    for (kind, record, newest) in [
        ("walls", &wall, versions::WALL_STEPPED),
        ("slabs", &slab, versions::SLAB_SLOPED),
    ] {
        assert_eq!(restored(kind, record, newest), Ok(()));
        assert!(
            restored(kind, record, newest + 1)
                .unwrap_err()
                .contains("newer")
        );
    }
}

#[test]
fn a_saved_list_of_tables_with_a_roof_is_read_again() {
    let mut s = session();
    s.apply(&[edit(json!({ "do": "add_roof", "id": id(1),
            "outline": { "kind": "rectangle", "from": [0, 0], "to": [6, 4], "along": [1, 0] } }))])
        .unwrap();
    let mut style = json!(s.model().table_styles[0]);
    style["name"] = json!("Roofs");
    style["kinds"] = json!(["roof"]);
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(json!({ "do": "add_table", "id": id(2), "settings": { "style": "Roofs" } })),
    ])
    .unwrap();
    let tables = s.model().tables.clone();
    assert_eq!(tables[0].version, 3);
    let styles = StyleList::new(&s.model().table_styles);
    let mut other = session();
    let file = edit(json!({ "do": "restore", "roofs": [s.model().roofs[&id(1)]],
        "table_styles": styles, "tables": { "version": 3, "tables": tables } }));
    other.load_all(&file).unwrap();
    assert_eq!(other.model().tables, tables);
}

#[test]
fn a_list_of_section_styles_is_read_at_the_new_version_and_not_above_it() {
    use curvalite_core::{section_style::SectionStyle, style_list};
    let mut list = json!(style_list::StyleList::<SectionStyle>::starting());
    list["version"] = json!(versions::DRAWING_STYLES);
    assert!(style_list::StyleList::<SectionStyle>::read(&list).is_ok());
    list["version"] = json!(versions::DRAWING_STYLES + 1);
    assert!(style_list::StyleList::<SectionStyle>::read(&list).is_err());
}

/// A record or a list as it is written into a file.
fn written<T: serde::Serialize>(value: &T) -> String {
    serde_json::to_string(value).unwrap()
}

/// A Grasshopper style for doors, with one input that each door sets for itself.
fn made_from_grasshopper(s: &Session) -> Json {
    let mut style = json!(s.model().door_styles[0]);
    style["name"] = json!("Made");
    style["grasshopper"] = json!({
        "file_name": "door.gh", "file": "AAAA", "pieces": [{"name": "Leaf"}], "outputs": [],
        "inputs": [{"name": "Width", "kind": "number", "editable": "object", "default": 1.0}],
    });
    style
}

#[test]
fn a_grasshopper_door_its_values_and_its_hole_are_refused_by_0_1_3() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [6.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    let style = made_from_grasshopper(&s);
    s.apply(&[edit(json!({ "do": "add_door_style", "style": style }))])
        .unwrap();
    let door = |s: &Session| written(&s.model().doors[&id(2)]);
    let wall = |s: &Session| written(&s.model().walls[&id(1)]);
    let (door_before, wall_before) = (door(&s), wall(&s));
    let chosen = s.model().doors[&id(2)].settings.style.clone();
    let of_style = |name: &str| {
        edit(json!({ "do": "change_doors", "ids": [id(2)], "settings": { "style": name } }))
    };
    s.apply(&[of_style("Made")]).unwrap();
    // 0.1.3 reads walls and doors up to 8 and lists of door styles up to 3.
    assert!(s.model().doors[&id(2)].version > 8);
    assert!(s.model().walls[&id(1)].version > 8);
    assert!(StyleList::new(&s.model().door_styles).version > 3);
    let made = door(&s);
    s.apply(&[edit(
        json!({ "do": "set_door_values", "ids": [id(2)], "values": { "Width": 1.4 } }),
    )])
    .unwrap();
    assert!(door(&s).contains("\"values\"") && s.model().doors[&id(2)].version > 8);
    s.apply(&[edit(
        json!({ "do": "set_door_values", "ids": [id(2)], "values": { "Width": null } }),
    )])
    .unwrap();
    assert_eq!(door(&s), made);
    s.apply(&[edit(
        json!({ "do": "set_hole_box", "id": id(2), "size": [1.2, 2.2] }),
    )])
    .unwrap();
    assert!(door(&s).contains("\"hole_box\"") && s.model().doors[&id(2)].version > 8);
    s.apply(&[of_style(&chosen)]).unwrap();
    assert_eq!(door(&s), door_before);
    assert_eq!(wall(&s), wall_before);
}

#[test]
fn a_grasshopper_window_style_is_refused_by_0_1_3() {
    let s = session();
    let mut style = s.model().window_styles[0].clone();
    let before = written(&StyleList::new(std::slice::from_ref(&style)));
    let definition = made_from_grasshopper(&s)["grasshopper"].clone();
    style.grasshopper = Some(serde_json::from_value(definition).unwrap());
    assert!(StyleList::new(std::slice::from_ref(&style)).version > 3);
    style.grasshopper = None;
    assert_eq!(written(&StyleList::new(&[style])), before);
}

#[test]
fn a_guide_that_does_not_hold_spaces_is_refused_by_0_1_3() {
    let mut s = session();
    s.apply(&[edit(
        json!({ "do": "add_guide", "id": id(1), "start": [0, 0], "end": [4, 0], "settings": {} }),
    )])
    .unwrap();
    let guide = |s: &Session| written(&s.model().guides[&id(1)]);
    let before = guide(&s);
    let style = json!(s.model().guide_styles[0]);
    let change = |style: &Json| {
        edit(json!({ "do": "change_guide_style", "name": style["name"], "style": style }))
    };
    let mut off = style.clone();
    off["holds"]["spaces"] = json!(false);
    s.apply(&[change(&off)]).unwrap();
    // 0.1.3 reads guides and lists of guide styles up to 3.
    assert!(s.model().guides[&id(1)].version > 3);
    assert!(StyleList::new(&s.model().guide_styles).version > 3);
    s.apply(&[change(&style)]).unwrap();
    assert_eq!(guide(&s), before);
}

#[test]
fn a_table_with_a_kind_or_a_value_that_0_1_3_lacks_is_refused_by_it() {
    let mut s = session();
    let mut style = json!(curvalite_core::table::legacy_table_styles()[0]);
    style["name"] = json!("Mine");
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(json!({ "do": "add_table", "id": id(1), "settings": { "style": "Mine" } })),
    ])
    .unwrap();
    let table = |s: &Session| written(&s.model().tables[0]);
    let mine = |s: &Session| {
        let styles = s.model().table_styles.iter();
        let mine: Vec<_> = styles.filter(|t| t.name == "Mine").cloned().collect();
        StyleList::new(&mine)
    };
    let (before, list) = (table(&s), written(&mine(&s)));
    let change =
        |style: &Json| edit(json!({ "do": "change_table_style", "name": "Mine", "style": style }));
    let mut plain = style.clone();
    plain["kinds"] = json!(["door", "point"]);
    let values = ["opens_to", "layer", "block.name"].map(|value| {
        let mut shown = style.clone();
        shown["columns"][0]["value"] = json!(value);
        shown
    });
    for new in std::iter::once(plain).chain(values) {
        s.apply(&[change(&new)]).unwrap();
        // 0.1.3 reads tables and lists of table styles up to 3.
        assert!(s.model().tables[0].version > 3, "{new}");
        assert!(mine(&s).version > 3, "{new}");
        s.apply(&[change(&style)]).unwrap();
        assert_eq!(table(&s), before);
        assert_eq!(written(&mine(&s)), list);
    }
}

#[test]
fn a_new_file_with_a_door_a_space_and_a_table_of_each_starting_style_is_read_by_0_1_3() {
    let mut s = session();
    let mut edits = vec![
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        add_door(2, [2.0, 0.0]),
        common::space::add(3, &common::space::room([2.0, 2.0]), &json!({})),
    ];
    edits.extend(common::space::walls(4, [0.0, 1.0], [4.0, 3.0]));
    let names = curvalite_core::table::starting_table_styles();
    for (n, style) in (10..).zip(names) {
        edits.push(edit(
            json!({ "do": "add_table", "id": id(n), "settings": { "style": style.name } }),
        ));
    }
    s.apply(&edits).unwrap();
    let model = s.model();
    assert_eq!(model.tables.len(), 2);
    // What 0.1.3 reads, written here as numbers.
    assert!(model.walls[&id(1)].version <= 8);
    assert!(model.doors[&id(2)].version <= 8);
    assert!(model.spaces[&id(3)].version <= 3);
    assert!(model.tables.iter().all(|t| t.version <= 3));
    assert!(curvalite_core::table::TableList::new(&model.tables).version <= 3);
    for (version, newest) in [
        (StyleList::new(&model.styles).version, 7),
        (StyleList::new(&model.door_styles).version, 3),
        (StyleList::new(&model.window_styles).version, 3),
        (StyleList::new(&model.opening_styles).version, 2),
        (StyleList::new(&model.space_styles).version, 3),
        (StyleList::new(&model.tag_styles).version, 3),
        (StyleList::new(&model.table_styles).version, 3),
        (StyleList::new(&model.guide_styles).version, 3),
    ] {
        assert!(version <= newest, "{version} above {newest}");
    }
}
