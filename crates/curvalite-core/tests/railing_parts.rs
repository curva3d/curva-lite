//! Railing styles as a list of parts. A style saved before the list existed must read as the same railing, and a
//! style without a list must save with no list, so that 0.1.4 reads it as before.

use curvalite_core::railing::{PartKind, RailPart, RailingStyle, starting_railing_styles};
use serde_json::{Value as Json, json};

/// A style as 0.1.4 saved it: no `parts` key at all.
fn old_style(extra: Json) -> RailingStyle {
    let mut value = json!({
        "name": "Old",
        "height": 1.0,
        "top_rail": 0.05,
        "post_spacing": 1.2,
        "post_size": 0.05,
        "infill": "balusters",
        "clear_gap": 0.1,
        "infill_diameter": 0.016,
        "bottom_gap": 0.05,
    });
    if let (Json::Object(map), Json::Object(more)) = (&mut value, extra) {
        map.extend(more);
    }
    serde_json::from_value(value).expect("an old style reads")
}

/// A part with nothing of its own: its name, location, profile and attributes are those that a style starts with.
fn part(kind: PartKind, size: f64, spacing: f64) -> RailPart {
    serde_json::from_value(json!({
        "kind": serde_json::to_value(kind).unwrap(),
        "size": size,
        "spacing": spacing,
    }))
    .expect("a part reads")
}

#[test]
fn an_old_style_reads_as_one_rail_one_post_and_one_infill() {
    let style = old_style(json!({}));
    assert!(style.parts.is_empty());
    assert_eq!(
        style.part_list(),
        vec![
            part(PartKind::Rail, 0.05, 0.0),
            part(PartKind::Post, 0.05, 1.2),
            part(PartKind::Baluster, 0.016, 0.1),
        ]
    );
}

#[test]
fn an_old_style_without_a_top_rail_has_no_rail_in_its_list() {
    let style = old_style(json!({ "top_rail": null, "infill": "bars" }));
    let kinds: Vec<PartKind> = style.part_list().iter().map(|p| p.kind).collect();
    assert_eq!(kinds, vec![PartKind::Post, PartKind::Bar]);
}

#[test]
fn glass_is_a_panel_and_not_a_part() {
    let style = old_style(json!({ "infill": "glass" }));
    let kinds: Vec<PartKind> = style.part_list().iter().map(|p| p.kind).collect();
    assert_eq!(kinds, vec![PartKind::Rail, PartKind::Post]);
}

#[test]
fn a_style_without_a_list_saves_with_no_list_key() {
    for style in starting_railing_styles() {
        let saved = serde_json::to_value(style).unwrap();
        assert!(
            saved.get("parts").is_none(),
            "{} saved a parts key",
            style.name
        );
    }
}

#[test]
fn a_list_of_parts_is_kept_and_read_back() {
    let mut style = old_style(json!({}));
    style.parts = vec![
        part(PartKind::Rail, 0.04, 0.0),
        part(PartKind::Rail, 0.03, 0.0),
        part(PartKind::Post, 0.06, 1.0),
    ];
    let saved = serde_json::to_value(&style).unwrap();
    let back: RailingStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.part_list(), style.parts);
    assert_eq!(back.parts.len(), 3);
}

#[test]
fn a_part_keeps_its_own_name_location_and_profile() {
    let mut style = old_style(json!({}));
    let mut named = part(PartKind::Rail, 0.04, 0.0);
    named.name = "Handrail".into();
    named.location = 0.02;
    named.profile = Some("Round 40".into());
    style.parts = vec![named.clone()];
    let saved = serde_json::to_value(&style).unwrap();
    let back: RailingStyle = serde_json::from_value(saved).unwrap();
    assert_eq!(back.parts, vec![named]);
}

#[test]
fn a_part_with_nothing_of_its_own_saves_only_its_kind_size_and_spacing() {
    let mut style = old_style(json!({}));
    style.parts = vec![part(PartKind::Baluster, 0.016, 0.1)];
    let saved = serde_json::to_value(&style).unwrap();
    let keys: Vec<&str> = saved["parts"][0]
        .as_object()
        .unwrap()
        .keys()
        .map(String::as_str)
        .collect();
    assert!(
        keys.iter()
            .all(|k| matches!(*k, "kind" | "size" | "spacing"))
    );
}
