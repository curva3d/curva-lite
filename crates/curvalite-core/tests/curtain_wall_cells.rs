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
    let cells = shape(&s, 1).cells;
    assert_eq!(cell_at(&cells, 4.4, 1.5), Some([2, 0]));
    assert_eq!(cell_at(&cells, 0.2, 1.0), Some([0, 0]));
    assert_eq!(cell_at(&cells, 5.9, 2.9), Some([3, 0]));
}

fn reshape(cells: &[[u32; 2]], empty: bool, grid: Option<[u32; 2]>) -> curvalite_core::Edit {
    serde_json::from_value(json!({
        "do": "set_curtain_wall_cell_shapes", "id": common::id(1), "cells": cells, "empty": empty,
        "grid": grid
    }))
    .unwrap()
}

#[test]
fn a_cell_can_be_open_or_divided_and_one_panel_again() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    let plain = shape(&s, 1);
    s.apply(&[reshape(&[[1, 0]], true, None)]).unwrap();
    assert_eq!(panes(&shape(&s, 1).parts), ["glass"; 3]);
    s.apply(&[reshape(&[[1, 0]], false, Some([2, 3]))]).unwrap();
    let divided = shape(&s, 1);
    assert_eq!(panes(&divided.parts), ["glass"; 9]);
    assert!(divided.parts.len() > plain.parts.len());
    assert_eq!(divided.cells, plain.cells);
    // The material of a divided cell is that of all its panes, and the other cells keep theirs.
    s.apply(&[set(&[[1, 0]], Some("steel"))]).unwrap();
    let steel = panes(&shape(&s, 1).parts);
    assert_eq!(steel.iter().filter(|m| *m == "steel").count(), 6);
    s.apply(&[reshape(&[], false, None), set(&[], None)])
        .unwrap();
    assert_eq!(panes(&shape(&s, 1).parts), panes(&plain.parts));
    assert!(s.apply(&[reshape(&[[0, 0]], false, Some([1, 1]))]).is_err());
}

#[test]
fn supports_stand_behind_the_panels_and_do_not_move_the_wall() {
    let mut s = made(&[curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}))]);
    let plain = shape(&s, 1);
    let mut style = serde_json::to_value(&s.model().curtain_wall_styles[0]).unwrap();
    style["supports"] = json!({
        "spacing": 1.2, "ends": false, "offset": 0.2, "width": 0.05, "depth": 0.15, "turn": 0.0
    });
    let name = s.model().curtain_wall_styles[0].name.clone();
    let change = json!({ "do": "change_curtain_wall_style", "name": name, "style": style });
    s.apply(&[serde_json::from_value(change).unwrap()]).unwrap();
    let with = shape(&s, 1);
    // Six metres in bays of 1.2 m at most have four supports between the ends.
    assert_eq!(with.parts.len(), plain.parts.len() + 4);
    assert_eq!(with.frame, plain.frame);
}

#[test]
fn at_a_corner_each_wall_counts_its_own_cells() {
    let first = curtain(1, [0.0, 0.0], [6.0, 0.0], &json!({}));
    let second = curtain(2, [6.0, 0.0], [6.0, 4.5], &json!({}));
    let mut s = made(&[first, second]);
    let before = [panes(&shape(&s, 1).parts), panes(&shape(&s, 2).parts)];
    let count = shape(&s, 2).cells.len();
    let change = json!({
        "do": "set_curtain_wall_cell_shapes", "id": common::id(2), "cells": [[0, 0]], "empty": true
    });
    s.apply(&[serde_json::from_value(change).unwrap()]).unwrap();
    assert_eq!(panes(&shape(&s, 1).parts), before[0]);
    assert_eq!(panes(&shape(&s, 2).parts).len(), before[1].len() - 1);
    assert_eq!(shape(&s, 2).cells.len(), count);
    // The cell that was opened is the one at the start of the second wall.
    let open = &shape(&s, 2).parts;
    let low = open.iter().filter(|p| p.part.as_deref() == Some("Panels"));
    let starts = low.filter_map(|p| curvalite_core::preview::bounds(&p.body));
    assert!(starts.into_iter().all(|[low, _]| low[0] > 0.5));
}
