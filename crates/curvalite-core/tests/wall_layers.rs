//! The thickness of one layer of one wall: typed for this wall only.

mod common;

use common::*;
use curvalite_core::Edit;
use curvalite_core::edit_tools::ToolEdit;
use serde_json::json;

const OUTSIDE: &str = "Outside wall 350 mm";
const PARTITION: &str = "Partition 100 mm";

fn layer(
    s: &mut curvalite_core::Session,
    n: u128,
    layer: usize,
    t: Option<f64>,
) -> curvalite_core::Result<()> {
    s.apply(&[Edit::Tool(ToolEdit::SetWallLayer {
        ids: vec![id(n)],
        layer,
        thickness: t,
    })])
    .map(|_| ())
}

fn thickness(s: &curvalite_core::Session, n: u128) -> f64 {
    wall(s, n).style().unwrap().thickness()
}

#[test]
fn a_layer_gets_a_thickness_for_this_wall_only_and_gives_it_back() {
    let mut s = session();
    s.apply(&[
        styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]),
        styled(2, OUTSIDE, [0.0, 3.0], [4.0, 3.0]),
    ])
    .unwrap();
    assert!((thickness(&s, 1) - 0.35).abs() < 1e-9);
    layer(&mut s, 1, 1, Some(0.3)).unwrap();
    assert!((thickness(&s, 1) - 0.45).abs() < 1e-9);
    assert!(
        (thickness(&s, 2) - 0.35).abs() < 1e-9,
        "the other wall keeps the style"
    );
    let all = everything(&s);
    let shown = &all
        .walls
        .iter()
        .find(|w| w.record.id == id(1))
        .unwrap()
        .layers;
    assert_eq!(shown[1].name, "Blocks");
    assert!(shown[1].is_own && !shown[0].is_own);
    assert!((shown[1].thickness - 0.3).abs() < 1e-9);
    layer(&mut s, 1, 1, None).unwrap();
    assert!((thickness(&s, 1) - 0.35).abs() < 1e-9);
    assert!(wall(&s, 1).own_thickness.is_empty());
}

#[test]
fn a_thickness_that_is_too_thin_is_refused_and_nothing_changes() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    assert!(layer(&mut s, 1, 0, Some(1e-6)).is_err());
    assert!(layer(&mut s, 1, 9, Some(0.1)).is_err(), "no such layer");
    assert!(wall(&s, 1).own_thickness.is_empty());
}

#[test]
fn another_style_drops_what_no_longer_fits() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    layer(&mut s, 1, 1, Some(0.3)).unwrap();
    let change = Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: json!({ "style": PARTITION }).as_object().unwrap().clone(),
    };
    s.apply(&[change]).unwrap();
    assert!(wall(&s, 1).own_thickness.is_empty());
    assert!((thickness(&s, 1) - 0.1).abs() < 1e-9);
}

#[test]
fn an_own_thickness_is_saved_with_the_wall_and_an_older_reader_still_sees_it() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    layer(&mut s, 1, 1, Some(0.3)).unwrap();
    let record = serde_json::to_value(wall(&s, 1)).unwrap();
    // The copy of the style has the new thickness, which is all that an older version reads.
    assert_eq!(record["style"]["layers"][1]["thickness"], 0.3);
    let back: curvalite_core::Wall = serde_json::from_value(record).unwrap();
    assert_eq!(back, wall(&s, 1));
}
