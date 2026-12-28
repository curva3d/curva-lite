//! A record that has what Curva Lite 0.1.0 does not know has a version that 0.1.0 refuses, so that it does not
//! show it wrong and drop it at its next edit. A record without any of it keeps its version.

mod common;

use common::curtain::{curtain, edit, made, record};
use common::{id, session};
use curvalite_core::{DrawingEdit, LevelList, SectionSettings};
use serde_json::json;

#[test]
fn a_curved_guide_needs_the_newer_version_and_a_straight_one_does_not() {
    let mut s = session();
    let straight = edit(
        json!({ "do": "add_guide", "id": id(1), "start": [0, 0], "end": [4, 0], "settings": {} }),
    );
    let curved = edit(
        json!({ "do": "add_guide", "id": id(2), "start": [0, 0], "end": [4, 4],
        "path": [[0, 0], [3, 1], [4, 4]], "settings": {} }),
    );
    s.apply(&[straight, curved]).unwrap();
    assert_eq!(s.model().guides[&id(1)].version, 1);
    assert_eq!(s.model().guides[&id(2)].version, 2);
}

#[test]
fn a_curtain_wall_with_a_panel_of_its_own_material_needs_the_newer_version() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    assert_eq!(record(&s, 1).version, 1);
    s.apply(&[edit(
        json!({ "do": "set_curtain_wall_cells", "id": id(1), "cells": [[1, 0]],
        "material": "reinforced_concrete" }),
    )])
    .unwrap();
    assert_eq!(record(&s, 1).version, 2);
}

#[test]
fn a_stair_with_another_first_step_or_comfort_limits_needs_the_newer_version() {
    let add = |n: u128| {
        edit(
            json!({ "do": "add_stair", "id": id(n), "start": [0.0, 0.0, 0.0], "turns": [],
            "towards": [5.0, 0.0], "settings": { "steps": 12 } }),
        )
    };
    let mut s = session();
    s.apply(&[add(1)]).unwrap();
    let plain = s.model().stairs[&id(1)].version;
    s.apply(&[edit(
        json!({ "do": "change_stairs", "ids": [id(1)], "settings": { "first_step": 0 } }),
    )])
    .unwrap();
    assert!(s.model().stairs[&id(1)].version > plain, "first step");
    s.apply(&[edit(
        json!({ "do": "change_stairs", "ids": [id(1)], "settings": { "first_step": 1 } }),
    )])
    .unwrap();
    let name = s.model().stair_styles[0].name.clone();
    let mut style = json!(s.model().stair_styles[0]);
    style["comfort_highest"] = json!(0.9);
    s.apply(&[edit(
        json!({ "do": "change_stair_style", "name": name, "style": style }),
    )])
    .unwrap();
    assert!(s.model().stairs[&id(1)].version > plain, "comfort limits");
}

#[test]
fn a_drawing_with_a_scale_no_projection_or_an_update_of_its_own_needs_the_newer_version() {
    for (what, value) in [
        ("scale", json!(2.0)),
        ("show_projection", json!(false)),
        ("auto_update", json!(true)),
    ] {
        let mut s = session();
        s.apply(&[curvalite_core::Edit::AddSection {
            id: id(1),
            start: [0.0, 0.0],
            end: [4.0, 0.0],
            towards: Some([1.0, 3.0]),
            settings: SectionSettings {
                reference: "A".into(),
                ..SectionSettings::default()
            },
            jogs: vec![],
            style: None,
        }])
        .unwrap();
        let new: DrawingEdit =
            serde_json::from_value(json!({"do": "new_section", "section": id(1)})).unwrap();
        let first = s
            .drawing(&LevelList::starting(), None, Some(&new), None, false)
            .unwrap();
        assert_eq!(first.drawing.version, 1, "{what}");
        let change: DrawingEdit =
            serde_json::from_value(json!({"do": "change", "settings": { what: value }})).unwrap();
        let next = s
            .drawing(
                &LevelList::starting(),
                Some(first.drawing),
                Some(&change),
                None,
                false,
            )
            .unwrap();
        assert_eq!(next.drawing.version, 2, "{what}");
    }
}

#[test]
fn a_balanced_stair_style_needs_the_next_version_and_a_plain_one_keeps_its_own() {
    use curvalite_core::styles::StyleList;
    let s = session();
    let plain = s.model().stair_styles[0].clone();
    let mut balanced = plain.clone();
    balanced.balanced = true;
    let before = StyleList::new(std::slice::from_ref(&plain)).version;
    let after = StyleList::new(&[balanced]).version;
    assert!(
        after > before,
        "a balanced style raises the version of its list"
    );
}

/// What the published 0.1.2 does not know makes the next version of the module, and nothing else changes it.
mod after_0_1_2 {
    use super::*;
    use curvalite_core::styles::StyleList;

    #[test]
    fn a_space_style_with_an_annotation_style_has_the_next_version() {
        let s = session();
        let mut style = s.model().space_styles[0].clone();
        let before = StyleList::new(std::slice::from_ref(&style)).version;
        style.annotation_style = Some("Notes".into());
        assert_eq!(StyleList::new(&[style]).version, 3);
        assert!(before < 3);
    }

    #[test]
    fn a_tag_style_with_an_annotation_style_has_the_next_version() {
        let s = session();
        let mut style = s.model().tag_styles[0].clone();
        let before = StyleList::new(std::slice::from_ref(&style)).version;
        style.annotation_style = Some("Notes".into());
        assert_eq!(StyleList::new(&[style]).version, 3);
        assert!(before < 3);
    }

    #[test]
    fn a_table_style_with_an_annotation_style_has_the_next_version() {
        let mut style = curvalite_core::table::starting_table_styles()[1].clone();
        let before = StyleList::new(std::slice::from_ref(&style)).version;
        style.annotation_style = Some("Notes".into());
        assert_eq!(StyleList::new(&[style]).version, 3);
        assert!(before < 3);
    }

    /// 0.1.3 drops a table style that shows a value it does not know (tried against d71c4bf).
    #[test]
    fn a_table_style_with_a_value_that_0_1_3_lacks_has_the_next_version() {
        let plain = curvalite_core::table::starting_table_styles()[1].clone();
        assert!(StyleList::new(std::slice::from_ref(&plain)).version < 3);
        for value in ["opens_to", "layer", "block.name"] {
            let mut shown = plain.clone();
            shown.columns[0].value = value.into();
            assert_eq!(StyleList::new(&[shown]).version, 4, "{value}");
            let mut by_kind = plain.clone();
            by_kind.columns[0]
                .by_kind
                .insert("door".into(), value.into());
            assert_eq!(StyleList::new(&[by_kind]).version, 4, "{value} by kind");
        }
    }

    #[test]
    fn a_guide_style_with_an_annotation_style_or_a_hold_turned_off_has_the_next_version() {
        let s = session();
        let plain = s.model().guide_styles[0].clone();
        let before = StyleList::new(std::slice::from_ref(&plain)).version;
        assert!(before < 3);
        let mut own = plain.clone();
        own.annotation_style = Some("Notes".into());
        assert_eq!(StyleList::new(&[own]).version, 3);
        for hold in 0..4 {
            let mut off = plain.clone();
            match hold {
                0 => off.holds.furniture = false,
                1 => off.holds.elements = false,
                2 => off.holds.annotations = false,
                _ => off.holds.spaces = false,
            }
            let next = if hold == 3 { 4 } else { 3 };
            assert_eq!(StyleList::new(&[off]).version, next, "hold {hold}");
        }
    }
}
