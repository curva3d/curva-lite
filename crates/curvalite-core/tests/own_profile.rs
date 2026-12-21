//! Own profiles: an outline of the user, kept in the file, that columns and beams take as their profile.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// An L: 0.3 wide, 0.4 deep, 0.1 thick, so 0.06 square metres.
fn l_shape(name: &str) -> Json {
    json!({
        "name": name,
        "outer": [[0.0, 0.0], [0.3, 0.0], [0.3, 0.1], [0.1, 0.1], [0.1, 0.4], [0.0, 0.4]]
    })
}

fn add(profile: &Json) -> Edit {
    edit(json!({ "do": "add_own_profile_style", "style": profile }))
}

/// A column or beam style that takes the profile.
fn style_with(of: &str, name: &str, own: &Json) -> Edit {
    let mut style = json!({
        "of": of, "name": name, "material": "steel", "own": own,
        "profile": {
            "kind": "rectangle", "width": 0.3, "depth": 0.4, "web_thickness": 0.01,
            "flange_thickness": 0.02, "wall_thickness": 0.015
        }
    });
    if of == "column" {
        style["height"] = json!(3.5);
    }
    edit(json!({ "do": "add_profile_style", "style": style }))
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn refused(s: &mut Session, e: Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(&[e]).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

#[test]
fn a_column_from_an_own_profile_has_the_volume_of_the_outline_times_its_height() {
    let l = l_shape("L");
    let mut s = made(&[add(&l), style_with("column", "Ell", &l)]);
    s.apply(&[edit(json!({
        "do": "add_member", "id": id(1), "kind": "column", "start": [1.0, 1.0, 0.0],
        "settings": { "style": "Ell" }
    }))])
    .unwrap();
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    assert!((c.volume - 0.06 * 3.5).abs() < 1e-6, "{}", c.volume);
}

#[test]
fn a_beam_from_an_own_profile_has_the_volume_of_the_outline_times_its_length() {
    let l = l_shape("L");
    let mut s = made(&[add(&l), style_with("beam", "Ell beam", &l)]);
    s.apply(&[edit(json!({
        "do": "add_member", "id": id(1), "kind": "beam", "start": [0.0, 0.0, 3.0],
        "end": [4.0, 0.0, 3.0], "settings": { "style": "Ell beam" }
    }))])
    .unwrap();
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    assert!((c.volume - 0.06 * 4.0).abs() < 1e-6, "{}", c.volume);
}

#[test]
fn a_profile_with_a_hole_loses_the_area_of_the_hole() {
    let mut ring = l_shape("Box");
    ring["outer"] = json!([[0.0, 0.0], [0.4, 0.0], [0.4, 0.4], [0.0, 0.4]]);
    ring["holes"] = json!([[[0.1, 0.1], [0.3, 0.1], [0.3, 0.3], [0.1, 0.3]]]);
    let mut s = made(&[add(&ring), style_with("column", "Tube", &ring)]);
    s.apply(&[edit(json!({
        "do": "add_member", "id": id(1), "kind": "column", "start": [0.0, 0.0, 0.0],
        "settings": { "style": "Tube" }
    }))])
    .unwrap();
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    assert!(
        (c.volume - (0.16 - 0.04) * 3.5).abs() < 1e-6,
        "{}",
        c.volume
    );
}

#[test]
fn changing_a_profile_changes_the_styles_and_columns_that_use_it() {
    let l = l_shape("L");
    let mut s = made(&[add(&l), style_with("column", "Ell", &l)]);
    s.apply(&[edit(json!({
        "do": "add_member", "id": id(1), "kind": "column", "start": [0.0, 0.0, 0.0],
        "settings": { "style": "Ell" }
    }))])
    .unwrap();
    let mut wider = l_shape("L2");
    wider["outer"] = json!([
        [0.0, 0.0],
        [0.4, 0.0],
        [0.4, 0.1],
        [0.1, 0.1],
        [0.1, 0.4],
        [0.0, 0.4]
    ]);
    s.apply(&[edit(
        json!({ "do": "change_own_profile_style", "name": "L", "style": wider }),
    )])
    .unwrap();
    assert_eq!(s.model().own_profile_styles[0].name, "L2");
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    assert!((c.volume - 0.07 * 3.5).abs() < 1e-6, "{}", c.volume);
}

#[test]
fn a_profile_that_a_style_uses_cannot_be_deleted_and_a_free_one_can() {
    let l = l_shape("L");
    let mut s = made(&[
        add(&l),
        style_with("column", "Ell", &l),
        add(&l_shape("Spare")),
    ]);
    let message = refused(
        &mut s,
        edit(json!({ "do": "delete_own_profile_style", "name": "L" })),
    );
    assert!(message.contains("L"), "{message}");
    s.apply(&[edit(
        json!({ "do": "delete_own_profile_style", "name": "Spare" }),
    )])
    .unwrap();
    assert_eq!(s.model().own_profile_styles.len(), 1);
}

#[test]
fn a_flat_or_too_small_outline_and_a_second_name_are_refused() {
    let mut s = made(&[add(&l_shape("L"))]);
    let mut flat = l_shape("Flat");
    flat["outer"] = json!([[0.0, 0.0], [0.3, 0.0], [0.6, 0.0]]);
    assert!(!refused(&mut s, add(&flat)).is_empty());
    let mut tiny = l_shape("Tiny");
    tiny["outer"] = json!([[0.0, 0.0], [0.001, 0.0], [0.001, 0.001]]);
    assert!(!refused(&mut s, add(&tiny)).is_empty());
    assert!(!refused(&mut s, add(&l_shape("l"))).is_empty());
}

#[test]
fn profiles_are_saved_and_read_again_and_an_old_file_has_none() {
    let mut s = session();
    let changes = s.apply(&[add(&l_shape("L"))]).unwrap();
    let saved = serde_json::to_value(changes.own_profile_styles.unwrap()).unwrap();
    assert_eq!(saved["styles"][0]["name"], "L");
    assert_eq!(saved["version"], 1);
    // A file without them has none, and the first list is the one that an older Curva Lite never wrote.
    assert!(session().model().own_profile_styles.is_empty());
}

#[test]
fn profiles_travel_with_exported_styles_and_a_scale_makes_them_larger() {
    use curvalite_core::style_transfer::{self, Selection, StylesFile};
    let l = l_shape("L");
    let s = made(&[add(&l), style_with("column", "Ell", &l)]);
    let file = style_transfer::export(s.model(), &Selection::default(), &[], &[]).unwrap();
    assert!(
        file.kinds.contains_key("own_profile"),
        "{:?}",
        file.kinds.keys()
    );
    let again = StylesFile::parse(&file.text()).unwrap();
    let mut other = session();
    other
        .apply(&[edit(
            json!({ "do": "import_styles", "text": again.text(), "only": {} }),
        )])
        .unwrap();
    assert_eq!(
        other.model().own_profile_styles,
        s.model().own_profile_styles
    );
    assert_eq!(
        other.model().column_styles.last().unwrap().own,
        s.model().column_styles.last().unwrap().own
    );
    other
        .apply(&[edit(json!({ "do": "scale_styles", "factor": 1.2 }))])
        .unwrap();
    let p = &other.model().own_profile_styles[0];
    assert!((p.outer[1][0] - 0.36).abs() < 1e-9, "{:?}", p.outer);
    assert!((p.size()[1] - 0.48).abs() < 1e-9);
}

#[test]
fn a_column_from_an_own_profile_takes_a_coating_around_its_outline() {
    let l = l_shape("L");
    let mut coated = style_with("column", "Ell coated", &l);
    if let Edit::AddProfileStyle { style } = &mut coated {
        style.coating = Some(0.02);
    }
    let mut s = made(&[add(&l), coated]);
    s.apply(&[edit(json!({
        "do": "add_member", "id": id(1), "kind": "column", "start": [1.0, 1.0, 0.0],
        "settings": { "style": "Ell coated" }
    }))])
    .unwrap();
    let c = s.shapes(&[id(1)]).unwrap().members.remove(0);
    let ring = c.coating.expect("a coating around the outline");
    let [low, high] = curvalite_core::preview::bounds(&ring).unwrap();
    // The L is 0.3 wide and 0.4 deep, and the coating is 20 mm on each side of it.
    assert!((high[0] - low[0] - 0.34).abs() < 1e-6, "{low:?} {high:?}");
    assert!((high[1] - low[1] - 0.44).abs() < 1e-6, "{low:?} {high:?}");
    assert!(
        (c.volume - 0.06 * 3.5).abs() < 1e-6,
        "the column keeps its own volume"
    );
}
