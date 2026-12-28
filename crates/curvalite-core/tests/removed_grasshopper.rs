//! A file that holds a style made with Grasshopper, as 0.1.5 wrote it, is refused with a message and nothing is changed.

mod common;

use common::{id, session};
use curvalite_core::Edit;
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A column style with a Grasshopper record, shaped as 0.1.5 writes it.
fn style_with_definition() -> Json {
    json!({
        "of": "column", "name": "Made", "material": "steel", "height": 3.0,
        "profile": {"kind": "rectangle", "width": 0.3, "depth": 0.3, "web_thickness": 0.008,
            "flange_thickness": 0.012, "wall_thickness": 0.008},
        "grasshopper": {
            "file_name": "box.gh", "file": "AAAA",
            "pieces": [{"name": "Box"}],
            "inputs": [{"name": "Width", "kind": "slider", "editable": "style", "default": 0.4, "min": 0.1, "max": 1.0}],
            "outputs": []
        }
    })
}

#[test]
fn a_style_made_with_grasshopper_is_refused_with_the_reason() {
    let mut s = session();
    let error = s
        .apply(&[edit(
            json!({"do": "add_profile_style", "style": style_with_definition()}),
        )])
        .expect_err("the style is refused");
    let text = error.to_string();
    assert!(text.contains("taken out of Curva Lite"), "{text}");
    assert!(text.contains("0.1.5"), "{text}");
}

/// A definition of any kind, as 0.1.5 wrote it.
fn definition() -> Json {
    json!({
        "file_name": "made.gh", "file": "AAAA",
        "pieces": [{"name": "Piece"}],
        "inputs": [{"name": "Size", "kind": "number", "default": 1.0}],
        "outputs": []
    })
}

/// Each kind of style that 0.1.5 could give a Grasshopper definition, made from the default style of that kind.
#[test]
fn every_kind_of_style_made_with_grasshopper_is_refused() {
    let base = session();
    let mut railing = json!(base.model().railing_styles[0]);
    railing["name"] = json!("Made");
    railing["grasshopper"] = definition();
    let mut curtain = json!(base.model().curtain_wall_styles[0]);
    curtain["name"] = json!("Made");
    curtain["grasshopper"] = definition();
    let mut window = json!(base.model().window_styles[0]);
    window["name"] = json!("Made");
    window["grasshopper"] = definition();
    let mut slab = json!(base.model().slab_styles[0]);
    slab["name"] = json!("Made");
    slab["grasshopper"] = definition();
    let furniture = json!({
        "of": "furniture", "name": "Made", "size": [1.0, 0.5, 0.75], "origin": [-0.5, -0.25, 0.0], "blocks": {},
        "grasshopper": definition()
    });
    let cases = [
        ("add_railing_style", railing),
        ("add_curtain_wall_style", curtain),
        ("add_window_style", window),
        ("add_slab_style", slab),
        ("add_furniture_style", furniture),
    ];
    for (name, style) in cases {
        let mut s = session();
        let error = s
            .apply(&[edit(json!({"do": name, "style": style}))])
            .expect_err(name);
        assert!(
            error.to_string().contains("taken out of Curva Lite"),
            "{name}: {error}"
        );
    }
}

/// The default style of a list, as JSON, with a definition in it.
fn with_definition(mut style: Json) -> Json {
    style["grasshopper"] = definition();
    style
}

#[test]
fn doors_stairs_and_walls_made_with_grasshopper_are_refused() {
    let base = session();
    let door = with_definition(json!(base.model().door_styles[0]));
    let stair = with_definition(json!(base.model().stair_styles[0]));
    let wall = with_definition(json!(base.model().styles[0]));
    for (name, style) in [
        ("add_door_style", door),
        ("add_stair_style", stair),
        ("add_style", wall),
    ] {
        let mut s = session();
        let error = s
            .apply(&[edit(json!({"do": name, "style": style}))])
            .expect_err(name);
        assert!(
            error.to_string().contains("taken out of Curva Lite"),
            "{name}: {error}"
        );
    }
}

#[test]
fn a_wall_that_holds_a_copy_of_a_grasshopper_style_is_refused_on_load() {
    let mut s = session();
    s.apply(&[edit(
        json!({"do": "add_wall", "id": id(1), "start": [0.0, 0.0], "end": [4.0, 0.0]}),
    )])
    .unwrap();
    let mut copy = json!(s.model().styles[0]);
    copy["grasshopper"] = definition();
    let mut walled = json!(common::wall(&s, 1));
    walled["style"] = copy;
    let wall: curvalite_core::Wall = serde_json::from_value(walled).unwrap();
    let error = s
        .load(vec![wall], Vec::new())
        .expect_err("the copy is refused");
    assert!(
        error.to_string().contains("taken out of Curva Lite"),
        "{error}"
    );
}

#[test]
fn a_beam_style_made_with_grasshopper_is_refused() {
    let mut s = session();
    let mut beam = style_with_definition();
    beam["of"] = json!("beam");
    beam["name"] = json!("Beamed");
    let error = s
        .apply(&[edit(json!({"do": "add_profile_style", "style": beam}))])
        .expect_err("the beam style is refused");
    assert!(
        error.to_string().contains("taken out of Curva Lite"),
        "{error}"
    );
}

#[test]
fn a_style_without_grasshopper_is_still_accepted() {
    let mut s = session();
    let mut plain = style_with_definition();
    plain.as_object_mut().unwrap().remove("grasshopper");
    s.apply(&[edit(json!({"do": "add_profile_style", "style": plain}))])
        .expect("a plain style is kept");
}
