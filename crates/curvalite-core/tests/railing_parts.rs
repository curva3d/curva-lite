//! Railing styles as a list of parts. A style saved before the list existed must read as the same railing, and a
//! style without a list must save with no list, so that 0.1.4 reads it as before.

mod common;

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
fn glass_is_a_list_part_of_its_own_kind() {
    let style = old_style(json!({ "infill": "glass" }));
    let kinds: Vec<PartKind> = style.part_list().iter().map(|p| p.kind).collect();
    assert_eq!(kinds, vec![PartKind::Rail, PartKind::Post, PartKind::Glass]);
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

#[test]
fn adding_a_part_keeps_the_parts_of_the_style_before_it() {
    let mut style = old_style(json!({ "infill": "bars" }));
    let before = style.part_list();
    let number = style.add_part(PartKind::Baluster);
    assert_eq!(number, before.len());
    assert_eq!(style.part_list()[..before.len()], before[..]);
    assert_eq!(style.part_list()[number].kind, PartKind::Baluster);
    assert_eq!(style.part_list()[number].size, style.infill_diameter);
}

#[test]
fn removing_a_part_takes_out_only_that_one() {
    let mut style = old_style(json!({}));
    let before = style.part_list();
    let taken = style.remove_part(1).expect("a post can go");
    assert_eq!(taken.kind, PartKind::Post);
    assert_eq!(
        style.part_list(),
        vec![before[0].clone(), before[2].clone()]
    );
}

#[test]
fn a_railing_with_rails_and_posts_only_is_a_list_without_balusters() {
    let mut style = old_style(json!({}));
    let baluster = style
        .part_list()
        .iter()
        .position(|p| p.kind == PartKind::Baluster)
        .expect("it has balusters");
    style.remove_part(baluster).expect("balusters can go");
    let kinds: Vec<PartKind> = style.part_list().iter().map(|p| p.kind).collect();
    assert_eq!(kinds, vec![PartKind::Rail, PartKind::Post]);
}

#[test]
fn the_last_part_of_a_style_cannot_be_removed() {
    let mut style = old_style(json!({ "top_rail": null, "infill": "bars" }));
    let before = style.part_list();
    assert_eq!(before.len(), 2);
    style.remove_part(0).expect("the first of two can go");
    assert!(style.remove_part(0).is_err());
    assert_eq!(style.part_list().len(), 1);
}

#[test]
fn moving_a_part_swaps_it_with_its_neighbour_and_the_ends_refuse() {
    let mut style = old_style(json!({}));
    let before = style.part_list();
    assert_eq!(style.move_part(1, true).expect("a post moves up"), 0);
    assert_eq!(style.part_list()[0], before[1]);
    assert_eq!(style.part_list()[1], before[0]);
    assert!(style.move_part(0, true).is_err());
    let last = style.part_list().len() - 1;
    assert!(style.move_part(last, false).is_err());
    assert!(style.move_part(9, true).is_err());
}

#[test]
fn an_edited_list_is_saved_and_read_back_with_its_order() {
    let mut style = old_style(json!({}));
    style.add_part(PartKind::Bar);
    style.move_part(3, true).expect("moves");
    let saved = serde_json::to_value(&style).expect("it saves");
    let read: RailingStyle = serde_json::from_value(saved).expect("it reads back");
    assert_eq!(read.part_list(), style.part_list());
    assert!(!read.parts.is_empty());
}

/// The save numbers of railing lists: a list that 0.1.5 reads is saved as 0.1.5 saves it, and a list whose parts have a
/// gap under the infill that 0.1.5 does not read is saved as the next number, which 0.1.5 refuses.
#[test]
fn a_list_is_saved_as_0_1_5_saves_it_unless_a_gap_is_not_the_start_one_or_a_part_is_a_panel() {
    use curvalite_core::styles::StyleList;
    use curvalite_core::versions::{RAILING_PART_GAP, RAILING_PARTS, reads};
    assert_eq!((RAILING_PARTS, RAILING_PART_GAP), (5, 6));
    assert_eq!(
        reads::RAILING,
        RAILING_PART_GAP,
        "this build reads the gap format"
    );
    let mut plain = old_style(json!({}));
    plain.parts = vec![
        part(PartKind::Rail, 0.05, 0.0),
        part(PartKind::Post, 0.05, 1.2),
        part(PartKind::Baluster, 0.016, 0.1),
    ];
    assert_eq!(StyleList::new(&[plain.clone()]).version, RAILING_PARTS);
    let mut gapped = plain;
    gapped.parts[2].bottom_gap = 0.1;
    assert_eq!(StyleList::new(&[gapped]).version, RAILING_PART_GAP);
    let mut glassed = old_style(json!({}));
    glassed.parts = vec![
        part(PartKind::Rail, 0.05, 0.0),
        part(PartKind::Post, 0.05, 1.2),
        part(PartKind::Glass, 0.012, 0.0),
    ];
    assert_eq!(
        StyleList::new(&[glassed]).version,
        RAILING_PART_GAP,
        "0.1.5 does not know glass as a list part"
    );
}

/// A list part with a turn or a place of its own cannot be drawn yet. A file that holds one still opens: the other
/// objects are made, and the railing and its style are kept as they are.
#[test]
fn a_file_with_a_list_part_that_cannot_be_drawn_opens_and_keeps_it() {
    use common::curtain::edit;
    use common::{add_wall, id, session};
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        edit(json!({ "do": "add_railing", "id": id(2), "points": [[0.0, 2.0, 0.0], [3.0, 2.0, 0.0]], "settings": {} })),
    ])
    .unwrap();
    let wall = json!(s.model().walls[&id(1)]);
    let mut railing = json!(s.model().railings[&id(2)]);
    railing["style"]["parts"] = json!([
        { "kind": "rail", "size": 0.05, "spacing": 0.0, "turn": 30.0 },
        { "kind": "post", "size": 0.05, "spacing": 1.0, "location": 0.05 },
    ]);
    railing["version"] = json!(curvalite_core::versions::RAILING_PARTS);
    let styles =
        json!({ "version": curvalite_core::versions::RAILING_PARTS, "styles": [railing["style"]] });
    let file = edit(
        json!({ "do": "restore", "walls": [wall], "railings": [railing], "railing_styles": styles }),
    );
    let mut opened = session();
    let changes = opened.load_all(&file).expect("the file opens");
    assert!(changes.walls[0].solid.is_some(), "the wall is made");
    let kept = json!(opened.model().railings[&id(2)]);
    assert_eq!(kept["style"]["parts"][0]["turn"], json!(30.0));
    assert_eq!(kept["style"]["parts"][1]["location"], json!(0.05));
    assert!(kept["version"].as_u64() >= railing["version"].as_u64());
    let list = json!(changes.railing_styles);
    let name = &railing["style"]["name"];
    let style = list["styles"]
        .as_array()
        .unwrap()
        .iter()
        .find(|s| &s["name"] == name)
        .expect("the style stays");
    assert_eq!(style["parts"][0]["turn"], json!(30.0));
}
