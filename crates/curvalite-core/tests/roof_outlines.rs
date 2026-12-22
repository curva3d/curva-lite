//! Roofs from closed curves: rectangles either way round, the hip roof over an L, and what is refused.

mod common;

use common::{id, session};
use curvalite_core::roof_view::ChangedRoof;
use curvalite_core::versions::ROOF;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

/// An L with two arms 4 m wide, 10 by 10 m.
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

fn add(ring: &[[f64; 2]], settings: &Json) -> Edit {
    edit(json!({
        "do": "add_roof", "id": id(1),
        "outline": { "kind": "area", "area": { "boundary": ring, "holes": [] } },
        "settings": settings
    }))
}

fn roof(ring: &[[f64; 2]], settings: &Json) -> Session {
    let mut s = session();
    s.apply(&[add(ring, settings)]).unwrap();
    s
}

fn shape(s: &Session) -> ChangedRoof {
    s.shapes(&[id(1)]).unwrap().roofs.remove(0)
}

fn refused(ring: &[[f64; 2]], settings: &Json) -> String {
    session().apply(&[add(ring, settings)]).unwrap_err().0
}

#[test]
fn a_hip_roof_lies_over_an_l_turned_any_way_and_drawn_either_way_round() {
    let slope = 32.66_f64.to_radians().cos();
    for (sx, sy) in [(1.0, 1.0), (-1.0, 1.0), (1.0, -1.0), (-1.0, -1.0)] {
        let mut ring = ELL.map(|p| [p[0] * sx, p[1] * sy]);
        for _ in 0..2 {
            let c = shape(&roof(&ring, &json!({})));
            assert!(c.solid.is_some());
            assert!((c.area - 64.0).abs() < 1e-3, "{}", c.area);
            // The six slopes cover the plan exactly once.
            let slopes: f64 = c.slope_areas.iter().sum();
            assert_eq!(c.slope_areas.len(), 6);
            assert!((slopes * slope - 64.0).abs() < 0.01, "{sx} {sy} {slopes}");
            ring.reverse();
        }
    }
}

#[test]
fn a_shed_roof_from_a_curve_is_low_along_its_first_edge() {
    for y in [6.0, -6.0] {
        let ring = [[0.0, 0.0], [10.0, 0.0], [10.0, y], [0.0, y]];
        let s = roof(&ring, &json!({ "form": "shed" }));
        let rise = s.model().roofs[&id(1)].settings.rise_direction;
        assert_eq!(rise, if y > 0.0 { 90.0 } else { 270.0 });
        assert!(shape(&s).solid.is_some());
    }
}

#[test]
fn other_outlines_and_forms_over_an_l_are_refused() {
    let skew = [[0.0, 0.0], [10.0, 0.0], [8.0, 6.0], [0.0, 6.0]];
    let mut uneven = ELL;
    uneven[3][0] = 4.5;
    uneven[4][0] = 4.5;
    // Arms of half the box: OPO would lay the roof over the wrong corner.
    let wide = ELL.map(|p| [p[0], if p[1] > 8.0 { 8.0 } else { p[1] }]);
    for message in [
        refused(&skew, &json!({})),
        refused(&uneven, &json!({})),
        refused(&wide, &json!({})),
        refused(&ELL, &json!({ "form": "gable" })),
    ] {
        assert!(message.starts_with("OPO makes roofs"), "{message}");
    }
    let mut s = roof(&ELL, &json!({}));
    let change =
        edit(json!({ "do": "change_roofs", "ids": [id(1)], "settings": { "form": "shed" } }));
    assert!(s.apply(&[change]).is_err());
}

#[test]
fn a_corner_of_an_l_is_dragged_as_long_as_its_arms_stay_equal() {
    let mut s = roof(&ELL, &json!({}));
    let drag = |corner: usize, to: [f64; 2]| {
        edit(json!({ "do": "move_roof_corner", "id": id(1), "corner": corner, "to": to }))
    };
    assert!(s.apply(&[drag(3, [4.5, 4.0])]).is_err());
    s.apply(&[drag(3, [4.5, 4.5])]).unwrap();
    let ring = &s.model().roofs[&id(1)].area.boundary;
    assert_eq!(ring[2], [10.0, 4.5]);
    assert_eq!(ring[4], [4.5, 10.0]);
    assert!(shape(&s).solid.is_some());
}

#[test]
fn a_roof_over_an_l_is_above_what_0_1_3_reads_and_a_rectangle_is_not() {
    let s = roof(&ELL, &json!({}));
    assert!(s.model().roofs[&id(1)].version > ROOF);
    s.model().roofs[&id(1)].check().unwrap();
    let s = roof(
        &[[0.0, 0.0], [10.0, 0.0], [10.0, 6.0], [0.0, 6.0]],
        &json!({}),
    );
    assert!(s.model().roofs[&id(1)].version <= ROOF);
}
