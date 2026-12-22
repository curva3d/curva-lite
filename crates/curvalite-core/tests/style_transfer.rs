//! Carrying styles between files, as docs/behaviour/41-small-commands.md section 9 says.

mod common;

use common::*;
use curvalite_core::style_transfer::{self, Selection, StylesFile};
use curvalite_core::{Edit, Session};
use serde_json::{Value, json};

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn import(text: &str, only: Value) -> Edit {
    edit(json!({ "do": "import_styles", "text": text, "only": only }))
}

fn all() -> Selection {
    Selection::default()
}

/// A wall style of another name and layers, with a layer and a material that Rhino has.
fn made(name: &str, thickness: f64) -> Value {
    json!({ "do": "add_style", "style": { "name": name, "height": 2.7, "layers": [
        { "name": "Core", "thickness": thickness, "kind": "core",
          "attributes": { "layer": { "own": "Walls::Brick" }, "material": { "own": "Brick" } } } ] } })
}

fn file_of(s: &Session) -> StylesFile {
    let layers = [style_transfer::CarriedLayer {
        name: "Walls::Brick".into(),
        colour: Some("#aa5533".into()),
        visible: true,
        print_colour: None,
        print_width: Some(0.5),
    }];
    let materials = [style_transfer::CarriedMaterial {
        name: "Brick".into(),
        colour: Some("#aa5533".into()),
        transparency: 0.0,
    }];
    style_transfer::export(s.model(), &all(), &layers, &materials).unwrap()
}

fn names(s: &Session) -> Vec<String> {
    s.model().styles.iter().map(|s| s.name.clone()).collect()
}

#[test]
fn every_kind_of_style_is_written_and_read_again() {
    let s = session();
    let file = file_of(&s);
    assert_eq!(file.kinds.len(), 16, "{:?}", file.kinds.keys());
    let again = StylesFile::parse(&file.text()).unwrap();
    assert_eq!(again, file);
    // A new file takes in nothing that it has already.
    let mut other = session();
    other.apply(&[import(&file.text(), json!({}))]).unwrap();
    assert_eq!(other.model().styles, s.model().styles);
    assert_eq!(other.model().tag_styles, s.model().tag_styles);
}

#[test]
fn a_new_style_comes_with_its_layer_and_material() {
    let mut a = session();
    a.apply(&[edit(made("Brick 200", 0.2))]).unwrap();
    let file = file_of(&a);
    assert_eq!((file.layers.len(), file.materials.len()), (1, 1));
    let mut b = session();
    let plan = StylesFile::parse(&file.text())
        .unwrap()
        .plan(b.model(), &all())
        .unwrap();
    assert_eq!(plan.kinds["wall"].added, ["Brick 200"]);
    assert_eq!(plan.layers[0].name, "Walls::Brick");
    assert_eq!(plan.materials[0].name, "Brick");
    b.apply(&[import(&file.text(), json!({}))]).unwrap();
    assert_eq!(names(&b).last().unwrap(), "Brick 200");
}

#[test]
fn equal_styles_are_not_doubled_and_others_get_a_number() {
    let mut a = session();
    a.apply(&[edit(made("Brick", 0.2))]).unwrap();
    let text = file_of(&a).text();
    let mut b = session();
    b.apply(&[edit(made("Brick", 0.25))]).unwrap();
    let once = b.apply(&[import(&text, json!({}))]).unwrap();
    assert!(once.styles.is_some());
    assert_eq!(
        names(&b).iter().filter(|n| n.starts_with("Brick")).count(),
        2
    );
    assert!(names(&b).contains(&"Brick 2".to_string()));
    let before = b.model().styles.clone();
    b.apply(&[import(&text, json!({}))]).unwrap();
    assert_eq!(b.model().styles, before, "the second import adds nothing");
}

#[test]
fn only_the_chosen_kinds_and_styles_are_taken() {
    let mut a = session();
    a.apply(&[edit(made("Brick", 0.2)), edit(made("Stone", 0.4))])
        .unwrap();
    let text = file_of(&a).text();
    let mut b = session();
    b.apply(&[import(&text, json!({ "styles": { "wall": ["Stone"] } }))])
        .unwrap();
    assert!(names(&b).contains(&"Stone".to_string()));
    assert!(!names(&b).contains(&"Brick".to_string()));
    let mut c = session();
    c.apply(&[import(&text, json!({ "kinds": ["slab"] }))])
        .unwrap();
    assert!(!names(&c).contains(&"Brick".to_string()));
    let plan = StylesFile::parse(&text)
        .unwrap()
        .plan(
            c.model(),
            &Selection {
                kinds: vec!["slab".into()],
                ..Selection::default()
            },
        )
        .unwrap();
    assert_eq!(plan.kinds.keys().collect::<Vec<_>>(), ["slab"]);
}

#[test]
fn a_damaged_or_newer_file_is_refused_and_changes_nothing() {
    let s = session();
    let good = file_of(&s).text();
    let mut newer: Value = serde_json::from_str(&good).unwrap();
    newer["version"] = json!(99);
    let mut list_newer: Value = serde_json::from_str(&good).unwrap();
    list_newer["kinds"]["wall"]["version"] = json!(99);
    let mut thin: Value = serde_json::from_str(&good).unwrap();
    thin["kinds"]["wall"]["styles"][0]["layers"][0]["thickness"] = json!(-1);
    let mut other = session();
    other.apply(&[edit(made("Brick", 0.2))]).unwrap();
    let before = other.model().clone();
    for (text, word) in [
        ("{", "not a file"),
        ("{\"format\":\"x\"}", "not a file"),
        (&newer.to_string(), "newer"),
        (&list_newer.to_string(), "newer"),
        (&thin.to_string(), "damaged"),
    ] {
        let failed = other.apply(&[import(text, json!({}))]).unwrap_err();
        assert!(failed.0.contains(word), "{failed}");
        assert_eq!(*other.model(), before);
    }
}

#[test]
fn an_import_is_one_step_that_restores_back() {
    let mut a = session();
    a.apply(&[edit(made("Brick", 0.2))]).unwrap();
    let text = file_of(&a).text();
    let mut b = session();
    let before = b.model().clone();
    let changes = b.apply(&[import(&text, json!({}))]).unwrap();
    let saved = changes.styles.unwrap();
    assert_eq!(saved.styles.len(), 4);
    // Undo puts the old list back through Restore.
    let old = curvalite_core::saved::Saved {
        styles: Some(curvalite_core::styles::StyleList::new(&before.styles)),
        ..Default::default()
    };
    b.apply(&[Edit::Restore(Box::new(old))]).unwrap();
    assert_eq!(b.model().styles, before.styles);
}

#[test]
fn kinds_that_this_version_does_not_know_are_left_out_with_a_note() {
    let s = session();
    let mut value: Value = serde_json::from_str(&file_of(&s).text()).unwrap();
    value["kinds"]["hologram"] = json!({ "version": 1, "styles": [] });
    let plan = StylesFile::parse(&value.to_string())
        .unwrap()
        .plan(s.model(), &all())
        .unwrap();
    assert_eq!(plan.unknown, ["hologram"]);
    assert!(plan.notes[0].contains("hologram"));
}

#[test]
fn the_template_has_every_kind() {
    let file = style_transfer::starting();
    assert_eq!(file.kinds.len(), 16);
    StylesFile::parse(&file.text()).unwrap();
}

#[test]
fn scaling_makes_every_length_of_every_kind_larger_and_leaves_looks_alone() {
    let mut s = session();
    let before = s.model().clone();
    s.apply(&[edit(json!({ "do": "scale_styles", "factor": 1.2 }))])
        .unwrap();
    let after = s.model();
    assert!((after.styles[0].layers[0].thickness - 0.36).abs() < 1e-12);
    assert!((after.styles[0].height - 3.24).abs() < 1e-12);
    assert!((after.window_styles[0].width - 1.2 * before.window_styles[0].width).abs() < 1e-12);
    assert!((after.railing_styles[0].height - 1.2 * before.railing_styles[0].height).abs() < 1e-12);
    // The widths of printed lines are sizes on paper.
    let (drawn, was) = (
        &after.opening_elevation_styles[0],
        &before.opening_elevation_styles[0],
    );
    assert_eq!(drawn.cut_width, was.cut_width);
    // Doors and openings have limits (a handle is at most 1250 mm), so this scale is small.
    // Walls that were drawn keep their own style.
    s.apply(&[edit(json!({ "do": "scale_styles", "factor": 1.0 / 1.2 }))])
        .unwrap();
    assert_eq!(s.model().styles, before.styles);
    // A style that would be too large is refused, and nothing changes.
    let failed = s
        .apply(&[edit(json!({ "do": "scale_styles", "factor": 1e6 }))])
        .unwrap_err();
    assert!(failed.0.contains("cannot be scaled"), "{failed}");
    assert_eq!(s.model().styles, before.styles);
    assert!(
        s.apply(&[edit(json!({ "do": "scale_styles", "factor": 0.0 }))])
            .is_err()
    );
}

/// Reading a file of styles must accept every version that writing one gives.
#[test]
fn a_style_with_something_new_is_written_and_read_again() {
    let mut s = session();
    let mut door = json!(s.model().door_styles[0]);
    door["name"] = json!("Opens the other way");
    door["invert_opening"] = json!(true);
    s.apply(&[edit(json!({ "do": "add_door_style", "style": door }))])
        .unwrap();
    let file = file_of(&s);
    let again = StylesFile::parse(&file.text()).unwrap();
    assert_eq!(again, file);
    let mut other = session();
    other.apply(&[import(&file.text(), json!({}))]).unwrap();
    assert_eq!(other.model().door_styles, s.model().door_styles);
}
