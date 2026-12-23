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

/// A T with its stem 4 m wide: a hip roof over it has eight slopes.
const TEE: [[f64; 2]; 8] = [
    [0.0, 6.0],
    [4.0, 6.0],
    [4.0, 0.0],
    [6.0, 0.0],
    [6.0, 6.0],
    [10.0, 6.0],
    [10.0, 10.0],
    [0.0, 10.0],
];

#[test]
fn a_hip_roof_lies_over_an_l_with_arms_of_any_width_and_over_a_t() {
    // OPO's straight skeleton covers any outline with straight edges, so the arms need not be equal.
    let mut uneven = ELL;
    uneven[3][0] = 4.5;
    uneven[4][0] = 4.5;
    for (ring, edges) in [(&uneven[..], 6), (&TEE[..], 8)] {
        let c = shape(&roof(ring, &json!({})));
        assert!(c.solid.is_some());
        assert_eq!(c.slope_areas.len(), edges);
    }
    // The plan area of the uneven L is its outline: 10 x 10 less the notch of 5.5 x 6 m.
    let c = shape(&roof(&uneven, &json!({})));
    assert!((c.area - (100.0 - 5.5 * 6.0)).abs() < 1e-3, "{}", c.area);
}

#[test]
fn a_shed_roof_lies_over_an_l_and_a_gable_roof_still_needs_a_rectangle() {
    let s = roof(&ELL, &json!({ "form": "shed" }));
    assert!(shape(&s).solid.is_some());
    assert!(refused(&ELL, &json!({ "form": "gable" })).contains("rectangle"));
}

#[test]
fn a_slope_for_each_edge_at_one_angle_is_the_hip_roof_at_that_angle() {
    let hip = shape(&roof(&ELL, &json!({ "slope": 30.0 })));
    let each = json!({ "form": "by_edge", "slope": 30.0,
        "edge_slopes": [[1, 30.0], [2, 30.0], [3, 30.0], [4, 30.0], [5, 30.0], [6, 30.0]] });
    let by_edge = shape(&roof(&ELL, &each));
    assert_eq!(by_edge.slope_areas.len(), 6);
    assert!(
        (by_edge.volume - hip.volume).abs() < 1e-3,
        "{} {}",
        by_edge.volume,
        hip.volume
    );
    // A roof with a slope for each edge has no single ridge, so it has no rise to compare.
    let (mut a, mut b) = (by_edge.slope_areas.clone(), hip.slope_areas.clone());
    a.sort_by(f64::total_cmp);
    b.sort_by(f64::total_cmp);
    for (x, y) in a.iter().zip(&b) {
        assert!((x - y).abs() < 1e-3, "{x} {y}");
    }
}

#[test]
fn a_steeper_edge_changes_the_roof_and_an_edge_that_is_not_there_is_refused() {
    let hip = shape(&roof(&ELL, &json!({ "slope": 30.0 })));
    let one = json!({ "form": "by_edge", "slope": 30.0, "edge_slopes": [[1, 60.0]] });
    let changed = shape(&roof(&ELL, &one));
    assert!(changed.solid.is_some());
    assert!(
        (changed.volume - hip.volume).abs() > 1e-3,
        "{} {}",
        changed.volume,
        hip.volume
    );
    let missing = json!({ "form": "by_edge", "edge_slopes": [[7, 30.0]] });
    assert!(refused(&ELL, &missing).contains("edge"));
}

#[test]
fn an_l_and_a_t_roof_has_plan_lines_and_a_section_between_its_layers() {
    use curvalite_core::drawing::{DrawingView, Plane};
    for ring in [&ELL[..], &TEE[..]] {
        let s = roof(ring, &json!({}));
        let c = shape(&s);
        assert!(
            !c.layer_lines.is_empty(),
            "the plan shows the lines between the layers"
        );
        // A cut 3 m in along x, looking along it, across the whole outline.
        let view = DrawingView {
            origin: [3.0, 0.0, 0.0],
            x_axis: [0.0, 1.0, 0.0],
            y_axis: [0.0, 0.0, 1.0],
            cut: Plane {
                point: [3.0, 0.0, 0.0],
                keeps: [1.0, 0.0, 0.0],
            },
            depth: None,
            has_projection: false,
            width: 10.0,
            height: None,
            next_level: None,
            level: None,
            pieces: Vec::new(),
            outline: None,
            reflected: false,
            tolerance: None,
            angle_tolerance: None,
        };
        let lines = s.sloped_layer_lines(&view);
        assert!(
            lines.iter().any(|l| !l.lines.is_empty()),
            "the section shows the layers"
        );
    }
}

/// A 10 by 10 m square with a courtyard of 2 by 2 m in its middle, and the settings given.
fn courtyard(settings: &Json) -> Edit {
    edit(json!({
        "do": "add_roof", "id": id(1),
        "outline": { "kind": "area", "area": {
            "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]],
            "holes": [[[4.0, 4.0], [6.0, 4.0], [6.0, 6.0], [4.0, 6.0]]]
        } },
        "settings": settings
    }))
}

#[test]
fn a_courtyard_is_cut_out_of_the_plan_of_a_hip_or_a_by_edge_roof() {
    // Holes were refused until OPO's roof took them; now the courtyard leaves its 4 m2 out of the 100 m2 square.
    for settings in [json!({}), json!({ "form": "by_edge" })] {
        let mut s = session();
        s.apply(&[courtyard(&settings)]).unwrap();
        let area = shape(&s).area;
        assert!((area - 96.0).abs() < 1e-6, "{settings}: area {area}");
    }
}

#[test]
fn a_hole_with_fewer_than_three_corners_is_refused() {
    let bad = edit(json!({
        "do": "add_roof", "id": id(1),
        "outline": { "kind": "area", "area": {
            "boundary": [[0.0, 0.0], [10.0, 0.0], [10.0, 10.0], [0.0, 10.0]],
            "holes": [[[2.0, 2.0], [4.0, 2.0]]]
        } },
        "settings": {}
    }));
    let message = session().apply(&[bad]).unwrap_err().0;
    assert!(message.contains("three corners"), "{message}");
}

#[test]
fn a_corner_of_an_l_is_dragged_anywhere_that_keeps_its_outline_simple() {
    let mut s = roof(&ELL, &json!({}));
    let drag = |corner: usize, to: [f64; 2]| {
        edit(json!({ "do": "move_roof_corner", "id": id(1), "corner": corner, "to": to }))
    };
    // Past the edge it runs along, so that the outline crosses itself: refused.
    assert!(s.apply(&[drag(3, [-1.0, 4.0])]).is_err());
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

#[test]
fn the_outline_of_a_moved_and_turned_l_roof_is_in_the_model_and_its_edges_keep_their_numbers() {
    let mut s = roof(
        &ELL,
        &json!({ "form": "by_edge", "edge_slopes": [[2, 30.0]] }),
    );
    s.apply(&[edit(json!({
        "do": "transform", "ids": [id(1)], "by": { "kind": "move", "by": [5.0, 3.0, 0.0] }
    }))])
    .unwrap();
    s.apply(&[edit(json!({
        "do": "transform", "ids": [id(1)], "by": { "kind": "rotate", "centre": [0.0, 0.0], "angle": 90.0 }
    }))])
    .unwrap();
    // Moved by (5, 3) first, then each corner turned 90 degrees counter-clockwise about the origin.
    let expected = [
        [-3.0, 5.0],
        [-3.0, 15.0],
        [-7.0, 15.0],
        [-7.0, 9.0],
        [-13.0, 9.0],
        [-13.0, 5.0],
    ];
    let outline = s.roof_outline(id(1)).unwrap();
    assert_eq!(outline.len(), expected.len());
    for (got, want) in outline.iter().zip(expected) {
        assert!(
            (got[0] - want[0]).abs() < 1e-9 && (got[1] - want[1]).abs() < 1e-9,
            "{got:?} != {want:?}"
        );
    }
    // Edge 2 runs from corner 1 to corner 2: the 4 m arm that is now along the top.
    assert_eq!(s.model().roofs[&id(1)].settings.edge_slopes[0].edge, 2);
}

#[test]
fn a_by_edge_roof_reports_its_height_above_the_eaves() {
    // Every edge at 30 degrees over an L whose arms are 4 m wide: the deepest point is 2 m in, so it is 2 tan 30 high.
    let all = json!([
        [1, 30.0],
        [2, 30.0],
        [3, 30.0],
        [4, 30.0],
        [5, 30.0],
        [6, 30.0]
    ]);
    let s = roof(&ELL, &json!({ "form": "by_edge", "edge_slopes": all }));
    let rise = shape(&s).rise;
    let want = 2.0 * 30f64.to_radians().tan();
    assert!((rise - want).abs() < 1e-3, "rise {rise} != {want}");
}

/// The plan area of a ring, from its shoelace sum.
fn plan_area(ring: &[[f64; 2]]) -> f64 {
    let twice: f64 = (0..ring.len())
        .map(|i| {
            let (a, b) = (ring[i], ring[(i + 1) % ring.len()]);
            a[0] * b[1] - b[0] * a[1]
        })
        .sum();
    twice.abs() / 2.0
}

#[test]
fn the_slopes_of_a_by_edge_l_roof_are_one_for_each_edge_and_cover_the_l() {
    let s = roof(
        &ELL,
        &json!({ "form": "by_edge", "edge_slopes": [[2, 30.0]] }),
    );
    let faces = s.roof_faces(id(1)).unwrap();
    // The L is 10 by 10 less a 6 by 6 notch: 64 m2, and its six slopes together cover it.
    assert_eq!(faces.len(), 6);
    let area: f64 = faces.iter().map(|f| plan_area(&f.outline)).sum();
    assert!((area - 64.0).abs() < 1e-6, "area {area}");
    for f in &faces {
        let n = f.normal;
        assert!(
            (n[0] * n[0] + n[1] * n[1] + n[2] * n[2] - 1.0).abs() < 1e-9 && n[2] > 0.0,
            "{n:?}"
        );
    }
}

#[test]
fn a_hip_roof_gets_a_slope_for_one_edge_by_a_change() {
    // The Rhino command makes a roof by edges by a change, so the change must take the edge slopes that a roof did not have.
    let rectangle = [[0.0, 0.0], [6.0, 0.0], [6.0, 4.0], [0.0, 4.0]];
    let mut s = roof(&rectangle, &json!({}));
    s.apply(&[edit(json!({
        "do": "change_roofs", "ids": [id(1)],
        "settings": { "form": "by_edge", "edge_slopes": [[1, 10.0]] }
    }))])
    .unwrap();
    assert_eq!(s.model().roofs[&id(1)].settings.edge_slopes.len(), 1);
}
