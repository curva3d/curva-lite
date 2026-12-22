//! The function of a layer: none, structure, insulation, finish, decoration. For information only (docs/behaviour/38).

mod common;

use common::{id, session, styled};
use curvalite_core::styles::LayerFunction;
use curvalite_core::{Edit, Session};
use serde_json::json;

const OUTSIDE: &str = "Outside wall 350 mm";

fn wall_with_function(s: &mut Session, layer: usize, function: &str) {
    let mut style = serde_json::to_value(
        s.model()
            .styles
            .iter()
            .find(|st| st.name == OUTSIDE)
            .unwrap(),
    )
    .unwrap();
    style["name"] = json!("Functional");
    style["layers"][layer]["function"] = json!(function);
    s.apply(&[
        serde_json::from_value(json!({ "do": "add_style", "style": style })).unwrap(),
        styled(1, "Functional", [0.0, 0.0], [4.0, 0.0]),
    ])
    .unwrap();
}

#[test]
fn a_layer_starts_at_none_and_a_style_without_functions_is_saved_as_before() {
    let s = session();
    assert!(
        s.model()
            .styles
            .iter()
            .all(|st| st.layers.iter().all(|l| l.function == LayerFunction::None))
    );
    let text = serde_json::to_string(&s.model().styles).unwrap();
    assert!(!text.contains("function"), "nothing new in the record");
}

#[test]
fn a_function_changes_neither_the_shape_nor_the_cut_of_a_wall() {
    let mut plain = session();
    plain
        .apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    let mut with = session();
    wall_with_function(&mut with, 1, "insulation");
    // The same layers, so the same solid as the wall of the style that it copies.
    let a = common::shape(&plain, 1);
    let b = common::shape(&with, 1);
    assert_eq!(a.thickness, b.thickness);
    assert_eq!(a.parts.len(), b.parts.len());
}

#[test]
fn a_wall_with_a_function_needs_the_newer_version_and_one_without_keeps_its_own() {
    let mut plain = session();
    plain
        .apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    let before = plain.model().walls[&id(1)].version;
    let mut with = session();
    wall_with_function(&mut with, 1, "structure");
    assert!(before < 9);
    assert_eq!(with.model().walls[&id(1)].version, 9);
    assert_eq!(
        curvalite_core::styles::StyleList::new(&with.model().styles).version,
        8,
        "the list of styles is refused by 0.1.3"
    );
    assert_eq!(
        curvalite_core::styles::StyleList::new(&plain.model().styles).version,
        curvalite_core::styles::StyleList::new(&session().model().styles).version
    );
}

#[test]
fn a_slab_style_with_a_function_gives_the_slab_and_the_list_the_newer_version() {
    let mut s = session();
    let mut style = serde_json::to_value(&s.model().slab_styles[0]).unwrap();
    style["name"] = json!("Functional");
    style["layers"][0]["function"] = json!("finish");
    let slab: Edit = serde_json::from_value(json!({
        "do": "add_slab", "id": id(2),
        "outline": { "kind": "area", "area": { "boundary": [[0,0],[4,0],[4,3],[0,3]], "holes": [] } },
        "settings": { "style": "Functional" }
    }))
    .unwrap();
    s.apply(&[
        serde_json::from_value(json!({ "do": "add_slab_style", "style": style })).unwrap(),
        slab,
    ])
    .unwrap();
    assert_eq!(s.model().slabs[&id(2)].version, 5);
    assert_eq!(
        curvalite_core::styles::StyleList::new(&s.model().slab_styles).version,
        3
    );
}

#[test]
fn a_function_survives_saving_and_opening() {
    let mut s = session();
    wall_with_function(&mut s, 1, "decoration");
    let text = serde_json::to_string(&s.model().styles).unwrap();
    let back: Vec<curvalite_core::styles::WallStyle> = serde_json::from_str(&text).unwrap();
    assert_eq!(
        back[back.len() - 1].layers[1].function,
        LayerFunction::Decoration
    );
}

#[test]
fn a_roof_style_with_a_function_gives_the_roof_and_the_list_the_newer_version() {
    let mut s = session();
    let mut style = serde_json::to_value(&s.model().roof_styles[0]).unwrap();
    style["name"] = json!("Functional");
    style["layers"][0]["function"] = json!("finish");
    let roof: Edit = serde_json::from_value(json!({
        "do": "add_roof", "id": id(3),
        "outline": { "kind": "rectangle", "from": [0, 0], "to": [6, 4], "along": [1, 0] },
        "settings": { "style": "Functional" }
    }))
    .unwrap();
    s.apply(&[
        serde_json::from_value(json!({ "do": "add_roof_style", "style": style })).unwrap(),
        roof,
    ])
    .unwrap();
    assert_eq!(s.model().roofs[&id(3)].version, 2);
    assert_eq!(
        curvalite_core::styles::StyleList::new(&s.model().roof_styles).version,
        3
    );
}
