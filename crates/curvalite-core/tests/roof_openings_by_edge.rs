//! Windows and openings in the slopes of a roof with a slope for each edge, over an L: each lies on the slope whose outline holds it,
//! so one put near a hip stays on the slope it was clicked on.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const ROOF: u128 = 1;
const OPENING: u128 = 2;
/// Tangent of 30 degrees: the rise of every slope of the roof over its run.
const TAN: f64 = 0.577_350_269_189_625_7;

/// An L with arms 4 m wide, 10 by 10 m, with every edge at 30 degrees.
const ELL: [[f64; 2]; 6] = [
    [0.0, 0.0],
    [10.0, 0.0],
    [10.0, 4.0],
    [4.0, 4.0],
    [4.0, 10.0],
    [0.0, 10.0],
];

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-3
}

/// The L roof, with the styles of openings and windows going into roofs.
fn roof() -> Session {
    let mut s = session();
    let all = json!([
        [1, 30.0],
        [2, 30.0],
        [3, 30.0],
        [4, 30.0],
        [5, 30.0],
        [6, 30.0]
    ]);
    s.apply(&[edit(json!({ "do": "add_roof", "id": id(ROOF),
        "outline": { "kind": "area", "area": { "boundary": ELL, "holes": [] } },
        "settings": { "form": "by_edge", "edge_slopes": all } }))])
        .unwrap();
    let mut style = json!(s.model().opening_styles[0]);
    style["goes_into"]["roofs"] = json!(true);
    s.apply(&[edit(
        json!({ "do": "change_opening_style", "name": "Standard", "style": style }),
    )])
    .unwrap();
    let mut window = json!(
        s.model()
            .window_styles
            .iter()
            .find(|w| w.name == "One leaf")
            .unwrap()
    );
    window["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": false, "roofs": true });
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": "One leaf", "style": window }),
    )])
    .unwrap();
    s
}

/// A flat curve in the slope over the given rectangle of the plan, lying on the plane z = tan 30 * y, which is the slope that
/// rises from the edge along y = 0.
fn on_the_slope_from_y0(x0: f64, x1: f64, y0: f64, y1: f64) -> Vec<[f64; 3]> {
    vec![
        [x0, y0, y0 * TAN],
        [x1, y0, y0 * TAN],
        [x1, y1, y1 * TAN],
        [x0, y1, y1 * TAN],
    ]
}

fn from_curve(s: &mut Session, n: u128, corners: &[[f64; 3]]) -> curvalite_core::Result<()> {
    let settings = json!(DoorKind::Window.starting_settings());
    s.apply(&[edit(
        json!({ "do": "add_door_from_curve", "id": id(n), "kind": "window",
        "corners": corners, "settings": settings }),
    )])
    .map(|_| ())
}

#[test]
fn a_window_in_the_slope_of_an_arm_of_an_l_lies_in_the_roof_on_that_slope() {
    let mut s = roof();
    from_curve(&mut s, OPENING, &on_the_slope_from_y0(5.0, 7.0, 1.0, 2.0)).unwrap();
    let d = door(&s, OPENING);
    assert_eq!(d.roof.as_ref().map(|h| h.roof), Some(id(ROOF)));
    // The window is 2 m along the arm and 1 m up it in plan, so its height is 1 over the cosine of 30 degrees.
    let (width, height) = d.size();
    assert!(
        near(width, 2.0) && near(height, 1.0 / 30f64.to_radians().cos()),
        "{width} {height}"
    );
    // Its base is on the plane of the slope, at the height that the plane has there.
    assert!(near(d.point[2], TAN * 1.0), "z {}", d.point[2]);
}

#[test]
fn a_window_near_a_hip_stays_on_the_slope_it_was_clicked_on_and_not_the_next_one() {
    let mut s = roof();
    // The hip of the corner at the origin runs along x = y. This window lies just on the side of y < x, so on the slope along
    // y = 0; the slope along x = 0 would put it 0.6 m high instead of 0.2 m.
    from_curve(&mut s, OPENING, &on_the_slope_from_y0(0.6, 1.0, 0.2, 0.4)).unwrap();
    let d = door(&s, OPENING);
    assert_eq!(d.roof.as_ref().map(|h| h.roof), Some(id(ROOF)));
    assert!(near(d.point[2], TAN * 0.2), "z {}", d.point[2]);
}
