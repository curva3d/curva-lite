//! Cells of a curtain wall counted by a number or a size, beside the module that the style starts with.

mod common;

use common::curtain::{add_style, curtain, made, own};
use common::session;
use serde_json::{Value as Json, json};

/// The panels of the one row of a 3 m wall: one for each cell along it.
fn cells(values: &Json, length: f64) -> usize {
    let wall = own(length, 3.0, values).unwrap();
    wall.parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Panels"))
        .count()
}

fn grid(across: Json) -> Json {
    json!({ "grid": { "across": across } })
}

#[test]
fn a_fixed_number_of_cells_divides_the_run_into_equal_cells() {
    assert_eq!(cells(&grid(json!({ "by": "count", "number": 3 })), 6.0), 3);
    assert_eq!(cells(&grid(json!({ "by": "count", "number": 1 })), 6.0), 1);
}

#[test]
fn a_size_leaves_a_narrower_cell_at_the_end_it_does_not_start_from() {
    // Cells of 2 m on a run of 5 m: two full cells and one of 1 m at the end.
    let from_start = grid(json!({ "by": "size", "size": 2.0, "from": "start" }));
    assert_eq!(cells(&from_start, 5.0), 3);
    // From the middle a 2 m cell sits in the middle, and what is left on each side (1.5 m) is one cell.
    let from_middle = grid(json!({ "by": "size", "size": 2.0, "from": "centre" }));
    assert_eq!(cells(&from_middle, 5.0), 3);
}

#[test]
fn a_style_without_a_grid_still_counts_by_the_module() {
    // The module of the first style is 1.5 m, so 6 m has four cells, as before this option.
    assert_eq!(cells(&json!({}), 6.0), 4);
}

#[test]
fn a_number_of_cells_out_of_range_is_refused_with_a_message() {
    let refused = own(6.0, 3.0, &grid(json!({ "by": "count", "number": 0 }))).unwrap_err();
    assert!(refused.contains("cells"), "{refused}");
}

#[test]
fn a_grid_is_saved_with_its_style_and_a_style_without_one_is_not() {
    let plain = serde_json::to_value(style_of("Plain", &json!({}))).unwrap();
    assert!(plain.get("grid").is_none());
    let counted = serde_json::to_value(style_of(
        "Counted",
        &grid(json!({ "by": "count", "number": 3 })),
    ))
    .unwrap();
    assert_eq!(counted["grid"]["across"]["by"], json!("count"));
}

/// The style of that name, as the file keeps it.
fn style_of(name: &str, values: &Json) -> curvalite_core::curtain_wall::CurtainWallStyle {
    let mut s = session();
    s.apply(&[add_style(name, values)]).unwrap();
    s.model()
        .curtain_wall_styles
        .iter()
        .find(|st| st.name == name)
        .unwrap()
        .clone()
}

#[test]
fn a_fixed_number_of_rows_stacks_the_cells_over_the_height() {
    // Two rows over 3 m, three columns: six panes.
    let values = json!({ "grid": { "across": { "by": "count", "number": 3 }, "up": { "by": "count", "number": 2 } } });
    assert_eq!(cells(&values, 6.0), 6);
}

#[test]
fn a_wall_with_a_counted_grid_needs_the_newer_version_and_a_plain_one_does_not() {
    use common::curtain::record;
    let counted = grid(json!({ "by": "count", "number": 3 }));
    let mut s = made(&[add_style("Counted", &counted)]);
    s.apply(&[curtain(
        1,
        [0.0, 0.0],
        [6.0, 0.0],
        &json!({ "style": "Counted", "height": 3.0 }),
    )])
    .unwrap();
    assert_eq!(
        record(&s, 1).version,
        curvalite_core::versions::CURTAIN_WALL_GRID
    );
    s.apply(&[curtain(
        2,
        [0.0, 4.0],
        [6.0, 4.0],
        &json!({ "height": 3.0 }),
    )])
    .unwrap();
    assert_eq!(record(&s, 2).version, 1);
}
