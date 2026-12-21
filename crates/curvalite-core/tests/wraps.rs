//! A layer that wraps turns round the free ends of its wall (docs/behaviour/03, "Ends and openings").

mod common;

use common::{id, session};
use curvalite_core::preview::volume;
use curvalite_core::{Edit, Session};
use opo_engine::Body;
use serde_json::{Value, json};

const OUTSIDE: &str = "Outside wall 350 mm";

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn wall() -> Edit {
    edit(
        json!({ "do": "add_wall", "id": id(1), "start": [0.0, 0.0], "end": [5.0, 0.0],
        "settings": { "style": OUTSIDE } }),
    )
}

/// The render (layer 4, 20 mm) looks different, so each layer is a solid; it wraps as told.
fn wrapping(s: &Session, wrap: Option<&str>) -> Edit {
    let mut style = json!(s.model().style(OUTSIDE).unwrap());
    style["layers"][3]["attributes"] =
        json!({ "colour": { "own": "#c04020" }, "layer": { "own": "Walls::Render" } });
    style["attributes"] = json!({ "own": {} });
    style["layers"][3]["wrap"] = json!(wrap.unwrap_or("none"));
    edit(json!({ "do": "change_style", "name": OUTSIDE, "style": style }))
}

fn volumes(s: &mut Session, wrap: Option<&str>) -> Vec<f64> {
    let change = wrapping(s, wrap);
    s.apply(&[change]).unwrap();
    common::shape(s, 1)
        .parts
        .iter()
        .map(|p| volume(&p.body))
        .collect()
}

#[test]
fn a_layer_that_wraps_at_ends_covers_the_ends_of_the_layers_inside_it() {
    let mut s = session();
    s.apply(&[wall()]).unwrap();
    let plain = volumes(&mut s, None);
    assert_eq!(plain.len(), 4);
    assert!((plain[3] - 5.0 * 2.7 * 0.02).abs() < 1e-6);
    let wrapped = volumes(&mut s, Some("ends"));
    // A strip of the render's thickness along each end, across the three layers inside it.
    let strips = 2.0 * 0.02 * (0.35 - 0.02) * 2.7;
    assert!(
        (wrapped[3] - plain[3] - strips).abs() < 1e-6,
        "{wrapped:?} {plain:?}"
    );
    let (a, b): (f64, f64) = (plain.iter().sum(), wrapped.iter().sum());
    assert!((a - b).abs() < 1e-6, "the wall is as big as before");
    let both = volumes(&mut s, Some("both"));
    assert!(
        (both[3] - wrapped[3]).abs() < 1e-9,
        "no openings: both is the same as ends"
    );
    let opening_only = volumes(&mut s, Some("openings"));
    assert!((opening_only[3] - plain[3]).abs() < 1e-9);
    volumes(&mut s, Some("ends"));
    let back = volumes(&mut s, None);
    assert!((back[3] - plain[3]).abs() < 1e-9);
}

#[test]
fn a_style_that_does_not_wrap_is_saved_as_before() {
    let s = session();
    let text = json!(s.model().style(OUTSIDE).unwrap()).to_string();
    assert!(!text.contains("wrap"), "{text}");
}

/// Whether a point is in a solid made of upright extrusions, unions and differences.
fn contains(b: &Body, p: [f64; 3]) -> bool {
    match b {
        Body::Extrusion {
            outer, direction, ..
        } => {
            // The outline lies square to one axis, and the solid runs along it.
            let axis = (0..3)
                .max_by(|&a, &b| direction[a].abs().total_cmp(&direction[b].abs()))
                .unwrap();
            let flat = [(axis + 1) % 3, (axis + 2) % 3];
            let ring: Vec<_> = outer
                .0
                .iter()
                .map(|c| (c.points[0][flat[0]], c.points[0][flat[1]]))
                .collect();
            let polygon = geo::Polygon::new(geo::LineString::from(ring), vec![]);
            let from = outer.0[0].points[0][axis];
            let (low, high) = (
                from.min(from + direction[axis]),
                from.max(from + direction[axis]),
            );
            geo::Contains::contains(&polygon, &geo::Point::new(p[flat[0]], p[flat[1]]))
                && low <= p[axis]
                && p[axis] <= high
        }
        Body::Union { of } => of.iter().any(|b| contains(b, p)),
        Body::Difference { from, minus } => {
            contains(from, p) && !minus.iter().any(|m| contains(m, p))
        }
        Body::Revolution { .. } => false,
    }
}

/// The y of the middle of a layer.
fn middle(b: &Body) -> f64 {
    let mut all = Vec::new();
    fn collect(b: &Body, all: &mut Vec<f64>) {
        match b {
            Body::Extrusion { outer, .. } => all.extend(outer.0.iter().map(|c| c.points[0][1])),
            Body::Union { of } => of.iter().for_each(|b| collect(b, all)),
            Body::Difference { from, .. } => collect(from, all),
            Body::Revolution { .. } => {}
        }
    }
    collect(b, &mut all);
    let (low, high) = all
        .iter()
        .fold((f64::MAX, f64::MIN), |(l, h), y| (l.min(*y), h.max(*y)));
    (low + high) / 2.0
}

#[test]
fn a_layer_that_wraps_at_openings_lines_the_hole() {
    let mut s = session();
    s.apply(&[wall(), common::add_door(2, [2.5, 0.0])]).unwrap();
    let change = wrapping(&s, Some("none"));
    s.apply(&[change]).unwrap();
    let plain = common::shape(&s, 1).parts;
    let change = wrapping(&s, Some("openings"));
    s.apply(&[change]).unwrap();
    let wrapped = common::shape(&s, 1).parts;
    let (inner, render) = (middle(&plain[1].body), middle(&plain[3].body));
    // The door is 0.7 m wide at 2.5 m and 2 m high, and the render wraps 20 mm.
    let beside = [2.86, inner, 1.0];
    let _ = render;
    assert!(
        contains(&plain[1].body, beside),
        "before: the inner layer reaches the hole"
    );
    assert!(
        !contains(&wrapped[1].body, beside),
        "the inner layer stops 20 mm before the hole"
    );
    assert!(
        contains(&wrapped[3].body, beside),
        "the render lines the hole"
    );
    let (further, above) = ([2.88, inner, 1.0], [2.5, inner, 2.01]);
    assert!(
        contains(&wrapped[1].body, further),
        "further away nothing changes"
    );
    assert!(
        !contains(&wrapped[1].body, above),
        "the head of the hole is lined as well"
    );
    assert!(contains(&wrapped[3].body, above));
    assert!(
        !contains(&wrapped[3].body, [2.5, inner, 1.0]),
        "the hole stays open"
    );
    // Rhino gives nothing back for a cut that touches nothing, so a layer that the hole does not reach is not cut.
    assert!(!matches!(wrapped[1].body, Body::Difference { .. }));
    assert_eq!(common::openings(&s, 1), 1);
}
