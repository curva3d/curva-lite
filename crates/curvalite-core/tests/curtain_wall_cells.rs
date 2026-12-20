//! Another material for the panel of one cell of one curtain wall.

mod common;

use common::curtain::{curtain, edit, made, record, shape};
use common::id;
use curvalite_core::curtain_wall_cells::cell_at;
use opo_engine::Part;
use serde_json::json;

fn set(cells: &[[u32; 2]], material: Option<&str>) -> curvalite_core::Edit {
    edit(
        json!({ "do": "set_curtain_wall_cells", "id": id(1), "cells": cells, "material": material }),
    )
}

/// The materials of the glass panels, from the start of the curtain wall.
fn panes(parts: &[Part]) -> Vec<String> {
    let mut all: Vec<(f64, String)> = parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Panels"))
        .map(|p| {
            let [low, high] = curvalite_core::preview::bounds(&p.body).unwrap();
            ((low[0] + high[0]) / 2.0, p.material.clone().unwrap())
        })
        .collect();
    all.sort_by(|a, b| a.0.total_cmp(&b.0));
    all.into_iter()
        .filter(|p| p.1 != "mineral_wool")
        .map(|p| p.1)
        .collect()
}

#[test]
fn one_cell_gets_another_material_and_only_that_one() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    assert_eq!(panes(&shape(&s, 1).parts), ["glass"; 4]);
    let changed = s
        .apply(&[set(&[[1, 0]], Some("reinforced_concrete"))])
        .unwrap();
    let wall = &changed.curtain_walls[0];
    assert!(wall.shape_changed);
    assert_eq!(
        panes(&wall.parts),
        ["glass", "reinforced_concrete", "glass", "glass"]
    );
    assert_eq!(record(&s, 1).cell_materials.len(), 1);
}

#[test]
fn the_choice_is_saved_with_the_record_and_older_files_are_unchanged() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    let before = serde_json::to_value(record(&s, 1)).unwrap();
    assert!(before.get("cell_materials").is_none());
    s.apply(&[set(&[[0, 0], [3, 0]], Some("steel"))]).unwrap();
    let saved = serde_json::to_value(record(&s, 1)).unwrap();
    let back: curvalite_core::CurtainWall = serde_json::from_value(saved).unwrap();
    assert_eq!(&back, record(&s, 1));
    let old: curvalite_core::CurtainWall = serde_json::from_value(before).unwrap();
    assert!(old.cell_materials.is_empty());
}

#[test]
fn a_lost_cell_keeps_its_choice_and_it_comes_back() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    s.apply(&[set(&[[3, 0]], Some("steel"))]).unwrap();
    s.apply(&[edit(
        json!({ "do": "move_curtain_wall_end", "id": id(1), "end": "end", "to": [3.0, 0.0] }),
    )])
    .unwrap();
    assert_eq!(panes(&shape(&s, 1).parts), ["glass", "glass"]);
    assert_eq!(record(&s, 1).cell_materials.len(), 1);
    s.apply(&[edit(
        json!({ "do": "move_curtain_wall_end", "id": id(1), "end": "end", "to": [6.0, 0.0] }),
    )])
    .unwrap();
    assert_eq!(
        panes(&shape(&s, 1).parts),
        ["glass", "glass", "glass", "steel"]
    );
}

#[test]
fn as_style_and_reset_take_the_choice_away() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    s.apply(&[set(&[[0, 0], [1, 0]], Some("steel"))]).unwrap();
    s.apply(&[set(&[[0, 0]], None)]).unwrap();
    assert_eq!(
        panes(&shape(&s, 1).parts),
        ["glass", "steel", "glass", "glass"]
    );
    s.apply(&[set(&[], None)]).unwrap();
    assert_eq!(panes(&shape(&s, 1).parts), ["glass"; 4]);
}

#[test]
fn a_place_in_the_wall_gives_its_cell() {
    let s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    let parts = shape(&s, 1).parts;
    assert_eq!(cell_at(&parts, &[], 4.4, 1.5), Some([2, 0]));
    assert_eq!(cell_at(&parts, &[], 0.2, 1.0), Some([0, 0]));
    assert_eq!(cell_at(&parts, &[], 5.9, 2.9), Some([3, 0]));
}
