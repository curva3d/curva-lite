//! Furniture, elements and annotations, and styles drawn from blocks of the file.

mod common;

use common::curtain::edit;
use common::space::near;
use common::*;
use curvalite_core::block_source::BlockSource;
use curvalite_core::furniture::Furniture;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const TABLE: u128 = 10;

fn table_style() -> Json {
    json!({ "do": "add_furniture_style", "style": {
        "of": "furniture", "name": "Table", "size": [1.2, 0.6, 0.75],
        "blocks": { "model": "Table 3D", "plan": "Table plan" } } })
}

fn element_style() -> Json {
    json!({ "do": "add_furniture_style", "style": {
        "of": "element", "name": "Tree", "size": [2.0, 2.0, 6.0], "blocks": { "model": "Tree" } } })
}

fn annotation_style(blocks: Json) -> Json {
    json!({ "do": "add_furniture_style", "style": {
        "of": "annotation", "name": "North", "size": [1.0, 1.0, 0.0], "blocks": blocks } })
}

fn place(n: u128, kind: &str, style: &str, point: [f64; 3]) -> Json {
    json!({ "do": "add_furniture", "id": id(n), "kind": kind, "point": point,
        "settings": { "name": "A", "style": style } })
}

fn with_table() -> Session {
    let mut s = session();
    s.apply(&[
        edit(table_style()),
        edit(place(TABLE, "furniture", "Table", [2.0, 3.0, 0.0])),
    ])
    .unwrap();
    s
}

fn object(s: &Session, n: u128) -> Furniture {
    s.model().furniture[&id(n)].clone()
}

fn near_all(a: [f64; 3], b: [f64; 3]) -> bool {
    a.iter().zip(b).all(|(x, y)| near(*x, y))
}

#[test]
fn furniture_takes_its_size_from_the_style() {
    let s = with_table();
    let table = object(&s, TABLE);
    assert_eq!(table.point, [2.0, 3.0, 0.0]);
    assert!(near(table.volume(), 1.2 * 0.6 * 0.75));
    assert!(
        near_all(table.base_offset(), [0.0; 3]),
        "base point and bottom are the starting values"
    );
}

#[test]
fn centre_and_top_move_the_base_point_back_by_half_the_size() {
    let mut s = with_table();
    s.apply(&[edit(json!({ "do": "change_furniture", "ids": [id(TABLE)],
        "settings": { "alignment": "centre", "vertical": "top" } }))])
        .unwrap();
    assert!(near_all(
        object(&s, TABLE).base_offset(),
        [-0.6, -0.3, -0.75]
    ));
}

#[test]
fn middle_height_alignment_is_half_the_height() {
    let mut s = with_table();
    s.apply(&[edit(json!({ "do": "change_furniture", "ids": [id(TABLE)],
        "settings": { "vertical": "middle" } }))])
        .unwrap();
    assert!(near(object(&s, TABLE).base_offset()[2], -0.375));
}

#[test]
fn turning_turns_the_outline_with_the_block() {
    let mut s = with_table();
    s.apply(&[edit(json!({ "do": "change_furniture", "ids": [id(TABLE)],
        "settings": { "alignment": "upper_right", "rotation": 90.0 } }))])
        .unwrap();
    // The upper right corner is (-1.2, -0.6) from the position; a quarter turn gives (0.6, -1.2).
    assert!(near_all(object(&s, TABLE).base_offset(), [0.6, -1.2, 0.0]));
}

#[test]
fn a_position_in_the_settings_moves_the_object() {
    let mut s = with_table();
    s.apply(&[edit(json!({ "do": "change_furniture", "ids": [id(TABLE)],
        "settings": { "position": [5.0, 6.0, 0.5] } }))])
        .unwrap();
    assert_eq!(object(&s, TABLE).point, [5.0, 6.0, 0.5]);
}

#[test]
fn an_element_is_furniture_with_another_name() {
    let mut s = session();
    s.apply(&[
        edit(element_style()),
        edit(place(20, "element", "Tree", [0.0, 0.0, 0.0])),
    ])
    .unwrap();
    let tree = object(&s, 20);
    assert_eq!(tree.kind.name(), "element");
    assert!(near(tree.volume(), 2.0 * 2.0 * 6.0));
    assert!(
        s.model().furniture_styles.is_empty(),
        "elements keep their own styles"
    );
}

#[test]
fn an_annotation_has_no_height_and_only_a_plan_block() {
    let mut s = session();
    let model_block = annotation_style(json!({ "model": "North 3D" }));
    assert!(
        s.apply(&[edit(model_block)]).is_err(),
        "an annotation takes a plan block only"
    );
    s.apply(&[edit(annotation_style(json!({ "plan": "North" })))])
        .unwrap();
    s.apply(&[edit(place(30, "annotation", "North", [1.0, 1.0, 0.0]))])
        .unwrap();
    assert!(near(object(&s, 30).volume(), 0.0));
    let scaled = json!({ "do": "change_furniture", "ids": [id(30)], "settings": { "scale": [1.0, 1.0, 2.0] } });
    assert!(
        s.apply(&[edit(scaled)]).is_err(),
        "an annotation has no scale in height"
    );
}

#[test]
fn a_style_needs_a_block() {
    let mut s = session();
    let none = json!({ "do": "add_furniture_style", "style": {
        "of": "furniture", "name": "Empty", "size": [1.0, 1.0, 1.0], "blocks": {} } });
    assert!(s.apply(&[edit(none)]).is_err());
}

#[test]
fn a_style_in_use_cannot_be_deleted_until_nothing_uses_it() {
    let mut s = with_table();
    let delete = json!({ "do": "delete_furniture_style", "kind": "furniture", "name": "Table" });
    assert!(s.apply(&[edit(delete.clone())]).is_err());
    s.apply(&[Edit::Delete {
        ids: vec![id(TABLE)],
    }])
    .unwrap();
    s.apply(&[edit(delete)]).unwrap();
    assert!(s.model().furniture_styles.is_empty());
}

#[test]
fn changing_a_style_changes_the_objects_that_have_it() {
    let mut s = with_table();
    let bigger = json!({ "do": "change_furniture_style", "kind": "furniture", "name": "Table", "style": {
        "of": "furniture", "name": "Table", "size": [2.0, 1.0, 0.75], "blocks": { "model": "Table 3D" } } });
    s.apply(&[edit(bigger)]).unwrap();
    assert!(near(object(&s, TABLE).volume(), 2.0 * 1.0 * 0.75));
}

#[test]
fn a_furniture_object_round_trips_through_its_saved_form() {
    let s = with_table();
    let table = object(&s, TABLE);
    let back: Furniture = serde_json::from_value(serde_json::to_value(&table).unwrap()).unwrap();
    assert_eq!(back, table);
}

#[test]
fn a_column_can_be_drawn_from_blocks_and_a_beam_cannot() {
    let mut s = session();
    let column = |of: &str, blocks: Json| {
        json!({ "do": "add_profile_style", "style": {
            "of": of, "name": "Round", "material": "reinforced_concrete", "height": 3.0,
            "profile": { "kind": "rectangle", "width": 0.3, "depth": 0.3, "web_thickness": 0.008,
                "flange_thickness": 0.012, "wall_thickness": 0.008 },
            "blocks": blocks } })
    };
    assert!(
        s.apply(&[edit(column("column", json!({ "model": "Col" })))])
            .is_ok()
    );
    assert!(
        s.apply(&[edit(column("beam", json!({ "model": "Col" })))])
            .is_err()
    );
}

#[test]
fn a_window_style_takes_a_block() {
    let mut s = session();
    let mut style = s.model().window_styles[0].clone();
    style.blocks = BlockSource {
        model: Some("Window 3D".into()),
        plan: None,
    };
    s.apply(&[Edit::ChangeWindowStyle {
        name: style.name.clone(),
        style: style.clone(),
    }])
    .unwrap();
    assert_eq!(s.model().window_styles[0].blocks, style.blocks);
    style.blocks = BlockSource {
        model: Some(" ".into()),
        plan: None,
    };
    assert!(
        s.apply(&[Edit::ChangeWindowStyle {
            name: style.name.clone(),
            style
        }])
        .is_err()
    );
}

fn with_origin() -> Session {
    let mut s = session();
    s.apply(&[
        edit(json!({ "do": "add_furniture_style", "style": {
            "of": "furniture", "name": "Chair", "size": [0.4, 0.5, 0.9], "origin": [-0.2, -0.1, 0.0],
            "blocks": { "model": "Chair" } } })),
        edit(place(TABLE, "furniture", "Chair", [1.0, 1.0, 0.0])),
    ])
    .unwrap();
    s
}

#[test]
fn alignment_counts_from_the_outline_of_the_block_not_from_its_base_point() {
    let mut s = with_origin();
    // The base point is 0.2 from the left side and 0.1 from the lower side of the outline.
    s.apply(&[edit(json!({ "do": "change_furniture", "ids": [id(TABLE)],
        "settings": { "alignment": "lower_left" } }))])
        .unwrap();
    assert!(near_all(object(&s, TABLE).base_point(), [1.2, 1.1, 0.0]));
    s.apply(&[edit(json!({ "do": "change_furniture", "ids": [id(TABLE)],
        "settings": { "alignment": "centre" } }))])
        .unwrap();
    assert!(near_all(object(&s, TABLE).base_point(), [1.0, 0.85, 0.0]));
}

#[test]
fn the_answer_has_the_frame_the_blocks_and_the_box() {
    let s = with_table();
    let all = s.shapes(&[id(TABLE)]).unwrap();
    let [changed] = &all.furniture[..] else {
        panic!("one object");
    };
    assert_eq!(changed.blocks.model.as_deref(), Some("Table 3D"));
    assert_eq!(changed.blocks.plan.as_deref(), Some("Table plan"));
    assert_eq!(changed.frame.origin, [2.0, 3.0, 0.0]);
    assert_eq!(changed.lines.len(), 6, "top, bottom and four edges");
    assert!(near(changed.volume, 1.2 * 0.6 * 0.75));
}

#[test]
fn turning_mirroring_and_stretching_follow_the_object() {
    let mut s = with_table();
    let moved = |t: Json| Edit::Transform {
        ids: vec![id(TABLE)],
        by: serde_json::from_value(t).unwrap(),
    };
    s.apply(&[moved(
        json!({ "kind": "rotate", "centre": [0.0, 0.0], "angle": 90.0 }),
    )])
    .unwrap();
    let t = object(&s, TABLE);
    assert!(near_all(t.point, [-3.0, 2.0, 0.0]));
    assert!(near(t.settings.rotation, 90.0));
    s.apply(&[moved(
        json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [0.0, 1.0] }),
    )])
    .unwrap();
    let t = object(&s, TABLE);
    assert!(near_all(t.point, [3.0, 2.0, 0.0]));
    assert!(t.mirrored, "a mirror image has its block flipped");
    s.apply(&[moved(json!({ "kind": "scale", "centre": [0.0, 0.0, 0.0],
        "direction": [0.0, 0.0, 1.0], "factor": 2.0 }))])
        .unwrap();
    assert!(near(object(&s, TABLE).settings.scale[2], 2.0));
}

#[test]
fn a_column_from_a_block_has_a_newer_record_and_list_and_a_plain_one_keeps_them() {
    let mut s = session();
    let plain = s.model().column_styles[0].clone();
    let at = |n: u128, style: &str| {
        edit(
            json!({ "do": "add_member", "id": id(n), "kind": "column", "start": [0.0, 0.0, 0.0],
            "settings": { "style": style } }),
        )
    };
    s.apply(&[at(1, &plain.name)]).unwrap();
    let list =
        |s: &Session| curvalite_core::styles::StyleList::new(&s.model().column_styles).version;
    assert_eq!(s.model().members[&id(1)].version, 1);
    assert_eq!(list(&s), 1);
    let mut blocky = plain.clone();
    blocky.name = "Round".into();
    blocky.blocks = BlockSource {
        model: Some("Col".into()),
        plan: None,
    };
    s.apply(&[Edit::AddProfileStyle { style: blocky }, at(2, "Round")])
        .unwrap();
    assert_eq!(s.model().members[&id(2)].version, 2);
    assert_eq!(s.model().members[&id(1)].version, 1);
    assert_eq!(list(&s), 2);
}

#[test]
fn a_tag_and_a_table_know_furniture() {
    let mut s = with_table();
    s.apply(&[edit(
        json!({ "do": "add_tag", "id": id(50), "element": id(TABLE), "settings": {} }),
    )])
    .unwrap();
    assert!(s.model().tags.contains_key(&id(50)));
    assert!(curvalite_core::table::KINDS.contains(&"furniture"));
}

#[test]
fn the_base_point_of_a_block_follows_its_scale_on_all_three_axes() {
    let mut s = session();
    s.apply(&[
        edit(json!({ "do": "add_furniture_style", "style": {
            "of": "furniture", "name": "Chair", "size": [0.4, 0.5, 0.9], "origin": [0.0, 0.0, 0.2],
            "blocks": { "model": "Chair" } } })),
        edit(place(TABLE, "furniture", "Chair", [1.0, 1.0, 0.0])),
    ])
    .unwrap();
    s.apply(&[edit(json!({ "do": "change_furniture", "ids": [id(TABLE)],
        "settings": { "scale": [1.0, 1.0, 2.0] } }))])
        .unwrap();
    // The lowest point of the block is 0.2 below its base point, and the block is twice as high.
    assert!(near_all(object(&s, TABLE).base_point(), [1.0, 1.0, -0.4]));
}
