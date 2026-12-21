//! What is different in one slab: the thickness of its layers, and whether it carries the building.

mod common;

use common::{id, session};
use curvalite_core::slab_view::ChangedSlab;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// Two slabs of the first style: 60, 30 and 200 mm.
fn two() -> Session {
    let mut s = session();
    for n in [1, 2] {
        let outline = json!({ "kind": "rectangle", "from": [f64::from(n as i32) * 10.0, 0.0], "to": [f64::from(n as i32) * 10.0 + 4.0, 3.0], "along": [1, 0] });
        s.apply(&[edit(
            json!({ "do": "add_slab", "id": id(n), "outline": outline }),
        )])
        .unwrap();
    }
    s
}

fn own(ids: &[u128], layer: usize, thickness: Option<f64>) -> Edit {
    let ids: Vec<_> = ids.iter().map(|n| id(*n)).collect();
    edit(json!({ "do": "set_slab_layer", "ids": ids, "layer": layer, "thickness": thickness }))
}

fn shape(s: &Session, n: u128) -> ChangedSlab {
    s.shapes(&[id(n)]).unwrap().slabs.remove(0)
}

fn thickness(s: &Session, n: u128) -> Vec<f64> {
    shape(s, n).layers.iter().map(|l| l.thickness).collect()
}

fn change_style(s: &mut Session, name: &str, layers: &[(&str, f64)]) {
    let layers: Vec<Json> = layers
        .iter()
        .map(|(name, t)| json!({ "name": name, "thickness": t, "kind": "core" }))
        .collect();
    let style = json!({ "name": name, "layers": layers });
    s.apply(&[edit(
        json!({ "do": "change_slab_style", "name": name, "style": style }),
    )])
    .unwrap();
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-9
}

const STYLE: &str = "Floor 290 mm";

#[test]
fn one_slab_can_have_another_thickness_of_a_layer() {
    let mut s = two();
    let c = s.apply(&[own(&[1], 1, Some(0.1))]).unwrap();
    assert_eq!((c.slabs.len(), c.slab_styles), (1, None));
    let changed = shape(&s, 1);
    assert!(near(changed.thickness, 0.36) && near(changed.volume, 12.0 * 0.36));
    let own_ones: Vec<bool> = changed.layers.iter().map(|l| l.is_own).collect();
    assert_eq!(own_ones, [false, true, false]);
    assert_eq!(thickness(&s, 2), [0.06, 0.03, 0.2]);
    // Its top stays where it is, and the plane under the second layer goes down.
    let low = changed.layer_lines.iter().map(|l| l[0][2]);
    assert!(near(low.fold(0.0, f64::min), -0.16));
    let record = json!(changed.record);
    assert_eq!(record["version"], 2, "an older version would lose it");
    let mut other = session();
    other
        .apply(&[edit(json!({ "do": "restore", "slabs": [record] }))])
        .unwrap();
    assert_eq!(thickness(&other, 1), [0.06, 0.1, 0.2]);
    // Nothing is the thickness of the style again, and the same slab as before.
    s.apply(&[own(&[1], 1, None)]).unwrap();
    let (first, second) = (shape(&s, 1).record, shape(&s, 2).record);
    assert_eq!(
        (first.version, first.own_thickness),
        (second.version, second.own_thickness)
    );
    assert_eq!(thickness(&s, 1), [0.06, 0.03, 0.2]);
}

#[test]
fn several_slabs_change_one_layer_and_keep_their_others() {
    let mut s = two();
    s.apply(&[own(&[1], 0, Some(0.05))]).unwrap();
    s.apply(&[own(&[1, 2], 2, Some(0.25))]).unwrap();
    assert_eq!(thickness(&s, 1), [0.05, 0.03, 0.25]);
    assert_eq!(thickness(&s, 2), [0.06, 0.03, 0.25]);
}

#[test]
fn the_limits_are_those_of_the_style() {
    let mut s = two();
    for wrong in [0.0, 0.0005, 3.5, -1.0] {
        let before = s.model().clone();
        let message = s.apply(&[own(&[1], 0, Some(wrong))]).unwrap_err().0;
        assert_eq!(message, "A layer must be between 1 mm and 3 m thick.");
        assert_eq!(*s.model(), before);
    }
    let message = s.apply(&[own(&[1], 3, Some(0.1))]).unwrap_err().0;
    assert_eq!(message, "The slab has no such layer.");
}

#[test]
fn an_own_thickness_stays_while_its_layer_is_there() {
    let mut s = two();
    s.apply(&[own(&[1], 0, Some(0.05)), own(&[1], 2, Some(0.25))])
        .unwrap();
    // Another thickness in the style, and one more layer above.
    let layers = [
        ("Tiles", 0.01),
        ("Screed", 0.07),
        ("Insulation", 0.04),
        ("Concrete", 0.22),
    ];
    change_style(&mut s, STYLE, &layers);
    assert_eq!(thickness(&s, 1), [0.01, 0.05, 0.04, 0.25]);
    assert_eq!(thickness(&s, 2), [0.01, 0.07, 0.04, 0.22]);
    // A layer that only gets another name is the same one.
    let renamed = [
        ("Tiles", 0.01),
        ("Topping", 0.07),
        ("Insulation", 0.04),
        ("Concrete", 0.22),
    ];
    change_style(&mut s, STYLE, &renamed);
    assert_eq!(thickness(&s, 1), [0.01, 0.05, 0.04, 0.25]);
    // One that is gone takes its thickness with it, also when it comes back.
    change_style(&mut s, STYLE, &renamed[..3]);
    change_style(&mut s, STYLE, &renamed);
    assert_eq!(thickness(&s, 1), [0.01, 0.05, 0.04, 0.22]);
}

#[test]
fn another_style_keeps_only_what_it_has_a_layer_for() {
    let mut s = two();
    s.apply(&[own(&[1], 0, Some(0.05)), own(&[1], 2, Some(0.25))])
        .unwrap();
    s.apply(&[edit(json!({ "do": "change_slabs", "ids": [id(1)],
        "settings": { "style": "Concrete 200 mm" } }))])
        .unwrap();
    assert_eq!(thickness(&s, 1), [0.25]);
    s.apply(&[edit(json!({ "do": "change_slabs", "ids": [id(1)],
        "settings": { "style": STYLE } }))])
        .unwrap();
    assert_eq!(thickness(&s, 1), [0.06, 0.03, 0.25]);
}

#[test]
fn layers_with_one_name_are_told_apart() {
    let mut s = two();
    let twice = [("Board", 0.01), ("Core", 0.2), ("Board", 0.02)];
    change_style(&mut s, STYLE, &twice);
    s.apply(&[own(&[1], 2, Some(0.03))]).unwrap();
    change_style(
        &mut s,
        STYLE,
        &[("Board", 0.015), ("Core", 0.2), ("Board", 0.025)],
    );
    assert_eq!(thickness(&s, 1), [0.015, 0.2, 0.03]);
}

#[test]
fn an_own_thickness_is_in_the_unit_of_the_file() {
    let mut s = two();
    s.apply(&[own(&[1], 1, Some(0.1))]).unwrap();
    let ids = vec![id(1)];
    let factor = 1000.0;
    s.apply(&[Edit::ChangeUnit { ids, factor }]).unwrap();
    assert!(near(shape(&s, 1).thickness, 360.0));
    s.apply(&[own(&[1], 0, Some(50.0))]).unwrap();
    assert!(near(shape(&s, 1).thickness, 350.0));
}

#[test]
fn a_damaged_list_of_thicknesses_is_put_right_or_says_why() {
    let mut s = two();
    let mut record = json!(shape(&s, 1).record);
    record["version"] = json!(2);
    let with = |own: Json| {
        record["own_thickness"] = own;
        edit(json!({ "do": "restore", "slabs": [record.clone()] }))
    };
    let edits = [
        json!([0.1]),
        json!([0.1, null, null, 0.4]),
        json!([0.1, null, 9]),
    ]
    .map(with);
    for e in &edits[..2] {
        s.apply(std::slice::from_ref(e)).unwrap();
        assert_eq!(thickness(&s, 1), [0.1, 0.03, 0.2]);
    }
    let message = s.apply(&edits[2..]).unwrap_err().0;
    assert_eq!(message, "A layer must be between 1 mm and 3 m thick.");
}

#[test]
fn a_slab_carries_the_building_unless_the_user_says_no() {
    let mut s = two();
    let mut old = json!(shape(&s, 1).record);
    let settings = old["settings"].as_object_mut().unwrap();
    assert_eq!(settings.remove("load_bearing"), Some(json!(true)));
    s.apply(&[edit(json!({ "do": "restore", "slabs": [old] }))])
        .unwrap();
    assert!(shape(&s, 1).record.settings.load_bearing, "an older file");
    let off = json!({ "load_bearing": false });
    s.apply(&[edit(
        json!({ "do": "change_slabs", "ids": [id(1)], "settings": off }),
    )])
    .unwrap();
    let record = shape(&s, 1).record;
    assert!(!record.settings.load_bearing && record.version == 2);
}
