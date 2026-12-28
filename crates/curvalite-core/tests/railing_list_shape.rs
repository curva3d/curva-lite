//! A railing style with its own list of parts is made from that list alone. The fixed values that the list replaces
//! must not change its railing, and a style from before the list must look the same once it has its own list.

mod common;

use common::{id, session};
use curvalite_core::preview::bounds;
use curvalite_core::railing_view::ChangedRailing;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

type Space = [f64; 3];

/// Three metres along x and two along y.
const CORNER: [Space; 3] = [[0.0; 3], [3.0, 0.0, 0.0], [3.0, 2.0, 0.0]];

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// The first style of the program with these values changed. A list of parts is set by the `parts` key.
fn style(name: &str, values: &Json) -> Json {
    let mut style = json!(session().model().railing_styles[0]);
    style["name"] = json!(name);
    for (key, value) in values.as_object().unwrap() {
        style[key] = value.clone();
    }
    style
}

fn add_style(name: &str, values: &Json) -> Edit {
    edit(json!({ "do": "add_railing_style", "style": style(name, values) }))
}

fn railing(n: u128, points: &[Space], settings: &Json) -> Edit {
    edit(json!({ "do": "add_railing", "id": id(n), "points": points, "settings": settings }))
}

/// A railing of a style with these values, on the corner, with these settings besides its style.
fn styled(values: &Json, settings: &Json) -> ChangedRailing {
    let mut s: Session = session();
    s.apply(&[
        add_style("Own", values),
        railing(1, &CORNER, &{
            let mut all = settings.clone();
            all["style"] = json!("Own");
            all
        }),
    ])
    .unwrap();
    s.shapes(&[id(1)]).unwrap().railings.remove(0)
}

/// The solids of a railing as text, with their part names and their boxes rounded to a micron, sorted so that the
/// order in which they were made does not matter.
fn picture(of: &ChangedRailing) -> Vec<String> {
    let round = |v: f64| (v * 1e6).round() / 1e6 + 0.0;
    let mut out: Vec<String> = of
        .parts
        .iter()
        .map(|p| {
            let boxed = bounds(&p.body).map(|b| b.map(|c| c.map(round)));
            format!("{:?} {:?}", p.part, boxed)
        })
        .collect();
    out.sort();
    out
}

/// The list that a style without one is made of: the same parts that `part_list` gives, as the window saves them.
fn list_of(style: &Json) -> Json {
    let mut list = Vec::new();
    if let Some(rail) = style["top_rail"].as_f64() {
        list.push(json!({ "kind": "rail", "size": rail, "spacing": 0.0 }));
    }
    list.push(
        json!({ "kind": "post", "size": style["post_size"], "spacing": style["post_spacing"] }),
    );
    match style["infill"].as_str() {
        Some("balusters") => list.push(json!({ "kind": "baluster", "size": style["infill_diameter"], "spacing": style["clear_gap"] })),
        Some("bars") => list.push(json!({ "kind": "bar", "size": style["infill_diameter"], "spacing": style["clear_gap"], "bottom_gap": style["bottom_gap"] })),
        Some("glass") => list.push(json!({ "kind": "glass", "size": style["panel_thickness"], "spacing": 0.0, "bottom_gap": style["bottom_gap"] })),
        Some("mesh") => list.push(json!({ "kind": "mesh", "size": style["panel_thickness"], "spacing": 0.0, "bottom_gap": style["bottom_gap"] })),
        _ => {}
    }
    json!(list)
}

#[test]
fn the_fixed_values_of_a_style_with_a_list_do_not_change_its_railing() {
    let own = json!([
        { "kind": "rail", "size": 0.05, "spacing": 0.0 },
        { "kind": "post", "size": 0.05, "spacing": 1.2 },
        { "kind": "baluster", "size": 0.016, "spacing": 0.1 },
    ]);
    let plain = picture(&styled(&json!({ "parts": own }), &json!({})));
    assert!(!plain.is_empty(), "the railing has solids");
    let leftovers = json!({
        "parts": own,
        "bottom_gap": 0.1,
        "post_spacing": 0.7,
        "post_size": 0.12,
        "top_rail": 0.08,
        "infill": "bars",
        "infill_diameter": 0.03,
        "clear_gap": 0.2,
    });
    assert_eq!(picture(&styled(&leftovers, &json!({}))), plain);
}

#[test]
fn the_fixed_values_of_a_style_with_a_list_do_not_move_its_railing_beside_its_path() {
    let own = json!([
        { "kind": "rail", "size": 0.05, "spacing": 0.0 },
        { "kind": "post", "size": 0.05, "spacing": 1.2 },
        { "kind": "baluster", "size": 0.016, "spacing": 0.1 },
    ]);
    let settings = json!({ "alignment": "left" });
    let plain = picture(&styled(&json!({ "parts": own }), &settings));
    let leftovers = json!({ "parts": own, "top_rail": 0.2, "post_size": 0.12 });
    assert_eq!(picture(&styled(&leftovers, &settings)), plain);
}

#[test]
fn a_style_from_before_the_list_looks_the_same_once_it_has_its_own_list() {
    let before = styled(&json!({}), &json!({}));
    let base = style("Own", &json!({}));
    let first_edit = styled(&json!({ "parts": list_of(&base) }), &json!({}));
    assert_eq!(picture(&first_edit), picture(&before));
}

/// The top of the posts, as the top of the first post's solid.
fn post_top(of: &ChangedRailing) -> f64 {
    of.parts
        .iter()
        .filter(|p| p.part.is_none())
        .filter_map(|p| bounds(&p.body))
        .map(|b| b[1][2])
        .fold(f64::MIN, f64::max)
}

#[test]
fn a_leftover_top_rail_lowers_the_posts_and_a_leftover_bottom_gap_does_not() {
    let own = json!([
        { "kind": "rail", "size": 0.05, "spacing": 0.0 },
        { "kind": "post", "size": 0.05, "spacing": 1.2 },
        { "kind": "baluster", "size": 0.016, "spacing": 0.1 },
    ]);
    let plain = post_top(&styled(&json!({ "parts": own }), &json!({})));
    let bottom = post_top(&styled(
        &json!({ "parts": own, "bottom_gap": 0.1 }),
        &json!({}),
    ));
    let rail = post_top(&styled(
        &json!({ "parts": own, "top_rail": 0.08 }),
        &json!({}),
    ));
    println!("post tops: plain {plain}, bottom gap {bottom}, top rail {rail}");
    assert!(
        (bottom - plain).abs() < 1e-6,
        "the bottom gap moved the posts: {bottom} against {plain}"
    );
    assert!(
        (rail - plain).abs() < 1e-6,
        "a leftover top rail moved the posts: {rail} against {plain}"
    );
}

/// Each shipped style, on a straight run, a corner, a slope and a stepped path: its list makes the railing the fixed values make.
#[test]
fn every_shipped_style_is_the_same_as_its_list_on_every_kind_of_path() {
    let paths: [Vec<[f64; 3]>; 4] = [
        vec![[0.0, 0.0, 0.0], [3.0, 0.0, 0.0]],
        vec![[0.0, 0.0, 0.0], [3.0, 0.0, 0.0], [3.0, 2.0, 0.0]],
        vec![[0.0, 0.0, 0.0], [3.0, 0.0, 1.0]],
        vec![
            [0.0, 0.0, 0.0],
            [1.0, 0.0, 0.0],
            [1.0, 1.0, 0.3],
            [2.0, 1.0, 0.3],
            [2.0, 2.0, 0.0],
        ],
    ];
    let count = session().model().railing_styles.len();
    for index in 0..count {
        let base = json!(session().model().railing_styles[index]);
        let name = base["name"].as_str().unwrap().to_owned();
        for points in &paths {
            let mut fixed_values = json!({});
            fixed_values["name"] = json!(name);
            let fixed = picture(&styled_from(index, &json!({}), points));
            let list_values = json!({ "parts": list_of(&base) });
            let listed = picture(&styled_from(index, &list_values, points));
            assert_eq!(listed, fixed, "{name} on {points:?}");
        }
    }
}

fn styled_from(index: usize, values: &Json, points: &[[f64; 3]]) -> ChangedRailing {
    let mut s: Session = session();
    let mut style = json!(s.model().railing_styles[index]);
    style["name"] = json!("Own");
    for (key, value) in values.as_object().unwrap() {
        style[key] = value.clone();
    }
    s.apply(&[
        edit(json!({ "do": "add_railing_style", "style": style })),
        railing(1, points, &json!({ "style": "Own" })),
    ])
    .unwrap();
    s.shapes(&[id(1)]).unwrap().railings.remove(0)
}
