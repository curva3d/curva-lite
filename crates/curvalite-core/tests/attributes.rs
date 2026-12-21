//! How styles make their objects look: what is saved, what a change reaches and what it makes again.

mod common;

use common::{id, session};
use curvalite_core::preview::volume;
use curvalite_core::{Edit, Session};
use opo_engine::Body;
use serde_json::{Value, json};

const OUTSIDE: &str = "Outside wall 350 mm";
const SLAB: &str = "Floor 290 mm";

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn wall(number: u128, start: [f64; 2], end: [f64; 2], settings: Value) -> Edit {
    let mut all = settings;
    all["style"] = json!(OUTSIDE);
    edit(json!({ "do": "add_wall", "id": id(number), "start": start, "end": end, "settings": all }))
}

fn slab(number: u128) -> Edit {
    let boundary = [[0.0, 0.0], [5.0, 0.0], [5.0, 4.0], [0.0, 4.0]];
    edit(
        json!({ "do": "add_slab", "id": id(number), "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } }, "settings": {} }),
    )
}

/// Give a layer of the outside wall attributes, and its style others.
fn change_wall(s: &Session, layers: &[(usize, Value)], own: &Value) -> Edit {
    let mut style = json!(s.model().style(OUTSIDE).unwrap());
    for (layer, attributes) in layers {
        style["layers"][*layer]["attributes"] = attributes.clone();
    }
    style["attributes"] = json!({ "own": own });
    edit(json!({ "do": "change_style", "name": OUTSIDE, "style": style }))
}

fn volumes(parts: &[opo_engine::Part]) -> f64 {
    parts.iter().map(|p| volume(&p.body)).sum()
}

#[test]
fn a_style_without_attributes_is_saved_as_before() {
    let mut s = session();
    let made = s
        .apply(&[wall(1, [0.0, 0.0], [5.0, 0.0], json!({})), slab(2)])
        .unwrap();
    let text = json!(made).to_string();
    assert!(
        !text.contains("attributes") && !text.contains("looks"),
        "{text}"
    );
    assert!(made.walls[0].parts.is_empty() && made.slabs[0].parts.is_empty());
    assert_eq!(
        (made.walls[0].record.version, made.slabs[0].record.version),
        (6, 1)
    );
}

#[test]
fn a_layer_that_looks_different_makes_each_layer_a_solid() {
    let mut s = session();
    let before = s
        .apply(&[wall(1, [0.0, 0.0], [5.0, 0.0], json!({}))])
        .unwrap();
    let change = change_wall(
        &s,
        &[(
            3,
            json!({ "colour": { "own": "#c04020" }, "layer": { "own": "Walls::Render" } }),
        )],
        &json!({}),
    );
    let after = s.apply(&[change]).unwrap();
    let wall = &after.walls[0];
    assert!(wall.shape_changed);
    let names: Vec<_> = wall.parts.iter().map(|p| p.part.clone().unwrap()).collect();
    assert_eq!(names, ["Layer 1", "Layer 2", "Layer 3", "Layer 4"]);
    // The render is 20 mm, and the first layer of the style is on the right of the wall.
    assert!((volume(&wall.parts[3].body) - 5.0 * 2.7 * 0.02).abs() < 1e-6);
    let whole = volume(before.walls[0].solid.as_ref().unwrap());
    assert!((volumes(&wall.parts) - whole).abs() < 1e-6);
    let sides = |b: &Body| {
        let Body::Extrusion { outer, .. } = b else {
            panic!("{b:?}")
        };
        outer.0.iter().map(|c| c.points[0][1]).sum::<f64>() / outer.0.len() as f64
    };
    assert!(sides(&wall.parts[0].body) < sides(&wall.parts[3].body));
    assert_eq!(wall.looks.keys().collect::<Vec<_>>(), ["Layer 4"]);
    // An older Curva Lite would drop the attributes.
    assert_eq!(wall.record.version, 7);
    assert_eq!(after.styles.unwrap().version, 7);
}

#[test]
fn layers_that_look_alike_stay_one_solid() {
    let mut s = session();
    s.apply(&[wall(1, [0.0, 0.0], [5.0, 0.0], json!({}))])
        .unwrap();
    let change = change_wall(&s, &[], &json!({ "colour": { "own": "#336699" } }));
    let after = s.apply(&[change]).unwrap();
    assert!(after.walls[0].parts.is_empty());
    assert!(after.walls[0].shape_changed, "the block looks different");
    assert_eq!(
        json!(after.walls[0].looks),
        json!({ "": { "colour": { "own": "#336699" } } })
    );
    // Back to the start, it is the style that it was, also for an older Curva Lite.
    let back = change_wall(&s, &[], &json!({ "colour": "by_object" }));
    let after = s.apply(&[back]).unwrap();
    assert_eq!(after.walls[0].record.version, 6);
    assert_eq!(after.styles.unwrap().version, 6);
}

/// The solids of layers at a corner, with a lower wall beside it and an opening, fill the wall.
#[test]
fn layers_follow_corners_lower_walls_and_openings() {
    let mut s = session();
    s.apply(&[
        wall(1, [0.0, 0.0], [5.0, 0.0], json!({})),
        wall(2, [5.0, 0.0], [5.0, 4.0], json!({})),
        wall(3, [0.0, 0.0], [0.0, 4.0], json!({ "height": 1.0 })),
        edit(json!({ "do": "add_door", "id": id(4), "at": [2.0, 0.0, 0.0], "settings": {} })),
    ])
    .unwrap();
    let change = change_wall(&s, &[(2, json!({ "visible": "hidden" }))], &json!({}));
    let after = s.apply(&[change]).unwrap();
    assert_eq!(after.walls.len(), 3);
    for wall in &after.walls {
        assert_eq!(wall.parts.len(), 4);
        let cuts = |b: &Body| matches!(b, Body::Difference { .. });
        let has_door = wall.record.id == id(1);
        assert!(wall.parts.iter().all(|p| cuts(&p.body) == has_door));
        if !has_door {
            let whole = volume(wall.solid.as_ref().unwrap());
            let parts = volumes(&wall.parts);
            assert!((parts - whole).abs() < 1e-3, "{parts} {whole}");
        }
    }
}

#[test]
fn a_slab_has_a_solid_for_each_layer_too() {
    let mut s = session();
    let before = s.apply(&[slab(1)]).unwrap();
    let mut style = json!(s.model().slab_styles[0]);
    style["layers"][1]["attributes"] = json!({ "material": { "own": "Cork" } });
    let change = edit(json!({ "do": "change_slab_style", "name": SLAB, "style": style }));
    let after = s.apply(&[change]).unwrap();
    let slab = &after.slabs[0];
    let sizes: Vec<_> = slab.parts.iter().map(|p| volume(&p.body)).collect();
    for (size, thickness) in sizes.iter().zip([0.06, 0.03, 0.2]) {
        assert!((size - 20.0 * thickness).abs() < 1e-9, "{sizes:?}");
    }
    assert_eq!(slab.looks.keys().collect::<Vec<_>>(), ["Layer 2"]);
    assert_eq!(slab.record.version, 3);
    // Its amounts are those of the whole slab, as before.
    assert!((slab.volume - before.slabs[0].volume).abs() < 1e-12);
}

/// Colours do not change shapes, so a drag after it needs nothing new.
#[test]
fn a_look_makes_no_shape_again() {
    let mut s = session();
    s.apply(&[wall(1, [0.0, 0.0], [5.0, 0.0], json!({}))])
        .unwrap();
    s.apply(&[change_wall(
        &s,
        &[(0, json!({ "colour": "by_layer" }))],
        &json!({}),
    )])
    .unwrap();
    let other = change_wall(&s, &[(0, json!({ "colour": "by_material" }))], &json!({}));
    let preview = s.preview(std::slice::from_ref(&other)).unwrap();
    assert!(preview.objects.is_empty(), "no line of it changes");
    let trial = s.trial(std::slice::from_ref(&other)).unwrap();
    assert!(trial.walls[0].shape_changed);
    assert_eq!(
        json!(s.model().style(OUTSIDE).unwrap().layers[0].attributes),
        json!({ "colour": "by_layer" })
    );
}

#[test]
fn every_kind_of_style_has_attributes_and_saves_them() {
    let s = session();
    let colour = json!({ "own": { "colour": { "own": "#336699" } } });
    let all = [
        ("change_style", json!(s.model().styles[0])),
        ("change_slab_style", json!(s.model().slab_styles[0])),
        ("change_window_style", json!(s.model().window_styles[0])),
        ("change_stair_style", json!(s.model().stair_styles[0])),
        ("change_railing_style", json!(s.model().railing_styles[0])),
        (
            "change_curtain_wall_style",
            json!(s.model().curtain_wall_styles[0]),
        ),
        ("change_space_style", json!(s.model().space_styles[0])),
        ("change_tag_style", json!(s.model().tag_styles[0])),
        ("change_table_style", json!(s.model().table_styles[0])),
        ("change_guide_style", json!(s.model().guide_styles[0])),
        ("change_profile_style", json!(s.model().column_styles[0])),
        ("change_profile_style", json!(s.model().beam_styles[0])),
    ];
    for (action, style) in all {
        let mut s = session();
        let change = |attributes: &Value| {
            let mut next = style.clone();
            next["attributes"] = attributes.clone();
            let edit = json!({ "do": action, "name": style["name"], "style": next });
            serde_json::from_value::<Edit>(edit).unwrap()
        };
        let changes = json!(s.apply(&[change(&colour)]).unwrap());
        let lists = changes.as_object().unwrap().values();
        let mut lists = lists.filter(|v| v.get("styles").is_some());
        let list = lists.next().unwrap();
        assert_eq!(list["styles"][0]["attributes"], colour, "{action}");
        let needs_body = json!({ "own": { "material": { "own": "Brick" } } });
        let has_body = !["space", "tag", "table", "guide"]
            .iter()
            .any(|k| action.contains(k));
        assert_eq!(
            s.apply(&[change(&needs_body)]).is_ok(),
            has_body,
            "{action}"
        );
        let wrong = json!({ "own": { "colour": { "own": "red" } } });
        assert!(s.apply(&[change(&wrong)]).is_err(), "{action}");
    }
}

#[test]
fn isocurves_are_off_as_they_start_and_take_a_whole_density() {
    let mut s = session();
    s.apply(&[wall(1, [0.0, 0.0], [5.0, 0.0], json!({}))])
        .unwrap();
    fn with(s: &Session, attribute: Value) -> Edit {
        change_wall(s, &[], &json!({ "isocurves": attribute }))
    }
    for refused in [
        json!({ "own": 1001 }),
        json!({ "own": -1 }),
        json!({ "own": 2.5 }),
        json!({ "own": "many" }),
        json!("by_layer"),
        json!("hidden"),
    ] {
        let result = s.apply(&[with(&s, refused.clone())]);
        assert!(result.is_err(), "{refused}");
    }
    for density in [0, 1, 7, 1000] {
        let edit = with(&s, json!({ "own": density }));
        assert!(s.apply(&[edit]).is_ok(), "{density}");
    }
    let edit = with(&s, json!({ "own": 3 }));
    let made = s.apply(&[edit]).unwrap();
    assert!(json!(made).to_string().contains("isocurves"));
}
