//! Windows and openings on a roof with a courtyard. The courtyard's edges stay plumb: the roof is cut through, so nothing lies in the
//! courtyard, and an opening that crosses its edge is cut only where the roof is.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const ROOF: u128 = 1;
const OPENING: u128 = 2;
/// Tangent of 30 degrees: the rise of every slope of the roof over its run.
const TAN: f64 = 0.577_350_269_189_625_7;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-3
}

/// A 10 m square hip roof at 30 degrees, with a 2 m courtyard in its middle, and the window styles that go into roofs.
fn roof() -> Session {
    roof_with(json!({ "form": "hip", "slope": 30.0 }))
}

/// The same square with its courtyard, roofed as the settings say, and the window styles that go into roofs.
fn roof_with(settings: Json) -> Session {
    let mut s = session();
    let square = [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]];
    let court = [[4.0, 4.0], [6.0, 4.0], [6.0, 6.0], [4.0, 6.0]];
    s.apply(&[edit(json!({ "do": "add_roof", "id": id(ROOF),
        "outline": { "kind": "area", "area": { "boundary": square, "holes": [court] } },
        "settings": settings }))])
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

/// A flat curve on the slope that rises from the edge along y = 0, over the given rectangle of the plan.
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

/// An opening, which may reach over an edge of the roof, unlike a window, which must lie on one side of it.
fn opening_from_curve(s: &mut Session, n: u128, corners: &[[f64; 3]]) {
    let settings = json!(DoorKind::Opening.starting_settings());
    s.apply(&[edit(
        json!({ "do": "add_door_from_curve", "id": id(n), "kind": "opening",
        "corners": corners, "settings": settings }),
    )])
    .unwrap();
}

fn roof_volume(s: &Session) -> f64 {
    s.shapes(&[id(ROOF)]).unwrap().roofs[0].volume
}

#[test]
fn a_window_on_the_slope_beside_a_courtyard_is_in_the_roof() {
    let mut s = roof();
    from_curve(&mut s, OPENING, &on_the_slope_from_y0(2.0, 3.0, 0.2, 0.8)).unwrap();
    let d = door(&s, OPENING);
    assert_eq!(d.roof.as_ref().map(|h| h.roof), Some(id(ROOF)));
    assert!(near(d.point[2], TAN * 0.2), "z {}", d.point[2]);
}

#[test]
fn a_window_whose_middle_is_in_the_courtyard_is_not_in_the_roof() {
    let mut s = roof();
    let before = roof_volume(&s);
    // A curve in the courtyard on the slope from y = 0, which runs on into the courtyard there: z = TAN * y.
    let corners = [
        [4.6, 4.1, 4.1 * TAN],
        [5.4, 4.1, 4.1 * TAN],
        [5.4, 4.3, 4.3 * TAN],
        [4.6, 4.3, 4.3 * TAN],
    ];
    // Either the curve is refused, as one that lies in no roof is, or it is placed out of the roof.
    if from_curve(&mut s, OPENING, &corners).is_ok() {
        assert!(door(&s, OPENING).roof.is_none());
    }
    assert!(
        near(roof_volume(&s), before),
        "{} vs {before}",
        roof_volume(&s)
    );
}

#[test]
fn an_opening_that_crosses_the_edge_of_a_courtyard_cuts_the_roof_only_where_the_roof_is() {
    // A shed roof rising along y, so that one plane z = TAN * y covers the whole roof and the courtyard alike. The opening runs from
    // y 3.6 to 4.2 across the courtyard's edge at y 4, and its centre stays on the roof. Of its 2.4 m2, 0.4 m2 lies in the courtyard,
    // so only 2.0 m2 is cut: the same as an opening of 2.0 m2 that lies wholly on the roof.
    let shed = json!({ "form": "shed", "slope": 30.0, "rise_direction": 90.0 });
    let mut crossing = roof_with(shed.clone());
    let before = roof_volume(&crossing);
    opening_from_curve(
        &mut crossing,
        OPENING,
        &on_the_slope_from_y0(3.0, 7.0, 3.6, 4.2),
    );
    let cut_by_crossing = before - roof_volume(&crossing);

    let mut whole = roof_with(shed);
    opening_from_curve(
        &mut whole,
        OPENING,
        &on_the_slope_from_y0(0.5, 5.5, 0.2, 0.6),
    );
    let cut_by_whole = before - roof_volume(&whole);

    assert_eq!(
        door(&crossing, OPENING).roof.as_ref().map(|h| h.roof),
        Some(id(ROOF))
    );
    assert!(cut_by_whole > 0.0, "the window cut nothing");
    assert!(
        near(cut_by_crossing, cut_by_whole),
        "{cut_by_crossing} vs {cut_by_whole}"
    );
}
