//! A door style says how its leaves move. Swing is what older files mean, so it is left out of a file and an
//! older file reads as swing. A sliding style is newer, so it needs a newer record.

use curvalite_core::door_style::{DoorStyle, OpeningKind, starting_door_styles};
use curvalite_core::styles::Style;
use serde_json::json;

#[test]
fn a_swing_style_is_saved_without_a_kind_and_an_older_file_reads_as_swing() {
    let swing = starting_door_styles()[0].clone();
    let saved = serde_json::to_value(&swing).unwrap();
    assert!(
        saved.get("opening").is_none(),
        "a swing style is saved as before"
    );
    assert!(
        !swing.needs_next(),
        "a swing style stays at the version of 0.1.3"
    );
    let back: DoorStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.opening, OpeningKind::Swing);
}

#[test]
fn a_sliding_style_saves_its_kind_and_needs_the_newer_record() {
    let mut style = starting_door_styles()[0].clone();
    style.opening = OpeningKind::Sliding;
    let saved = serde_json::to_value(&style).unwrap();
    assert_eq!(saved["opening"], json!("sliding"));
    assert!(style.needs_015());
    let back: DoorStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.opening, OpeningKind::Sliding);
}

#[test]
fn a_hung_window_style_saves_its_kind_and_needs_the_newer_record() {
    use curvalite_core::window::{WindowStyle, starting_window_styles};
    let mut hung: WindowStyle = starting_window_styles()[0].clone();
    hung.opening = OpeningKind::Hung;
    let saved = serde_json::to_value(&hung).unwrap();
    assert_eq!(saved["opening"], json!("hung"));
    assert!(hung.needs_015());
    let back: WindowStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.opening, OpeningKind::Hung);
}

#[test]
fn a_top_and_bottom_hung_window_style_saves_its_kind_and_needs_the_newer_record() {
    use curvalite_core::window::{WindowStyle, starting_window_styles};
    let mut style: WindowStyle = starting_window_styles()[0].clone();
    style.opening = OpeningKind::TopBottomHung;
    let saved = serde_json::to_value(&style).unwrap();
    assert_eq!(saved["opening"], json!("top_bottom_hung"));
    assert!(style.needs_015());
    let back: WindowStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.opening, OpeningKind::TopBottomHung);
}

#[test]
fn a_double_swing_and_a_pocket_door_style_save_their_kinds_and_need_the_newer_record() {
    for (kind, name) in [
        (OpeningKind::DoubleSwing, "double_swing"),
        (OpeningKind::Pocket, "pocket"),
    ] {
        let mut style = starting_door_styles()[0].clone();
        style.opening = kind;
        let saved = serde_json::to_value(&style).unwrap();
        assert_eq!(saved["opening"], json!(name));
        assert!(style.needs_015(), "{name} needs the newest record");
        let back: DoorStyle = serde_json::from_value(saved).unwrap();
        assert_eq!(back.opening, kind);
    }
}

#[test]
fn a_folding_door_style_saves_its_kind_and_needs_the_newer_record() {
    let mut style = starting_door_styles()[0].clone();
    style.opening = OpeningKind::Folding;
    let saved = serde_json::to_value(&style).unwrap();
    assert_eq!(saved["opening"], json!("folding"));
    assert!(style.needs_015());
    let back: DoorStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.opening, OpeningKind::Folding);
}

#[test]
fn a_list_with_a_kind_0_1_4_does_not_know_is_saved_at_the_number_that_0_1_4_refuses() {
    use curvalite_core::styles::StyleList;
    // 0.1.4 reads lists up to 4 and would open a sliding door as a hinged one. This list must be 5, which it refuses.
    assert_eq!(<DoorStyle as Style>::V015, 5);
    let mut style = starting_door_styles()[0].clone();
    style.opening = OpeningKind::Sliding;
    assert_eq!(StyleList::new(&[style]).version, 5);
    let swing = starting_door_styles()[0].clone();
    assert_ne!(
        StyleList::new(&[swing]).version,
        5,
        "a swing style is not saved at the newest number"
    );
}

#[test]
fn a_sliding_window_style_saves_its_kind_and_needs_the_newer_record() {
    use curvalite_core::window::{WindowStyle, starting_window_styles};
    let swing: WindowStyle = starting_window_styles()[0].clone();
    let saved = serde_json::to_value(&swing).unwrap();
    assert!(
        saved.get("opening").is_none(),
        "a swing window style is saved as before"
    );
    assert!(
        !swing.needs_next(),
        "a swing window style stays at the version of 0.1.3"
    );
    let mut sliding = swing;
    sliding.opening = OpeningKind::Sliding;
    let saved = serde_json::to_value(&sliding).unwrap();
    assert_eq!(saved["opening"], json!("sliding"));
    assert!(sliding.needs_015());
    let back: WindowStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.opening, OpeningKind::Sliding);
}
