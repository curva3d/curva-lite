//! A door that stands open in the model: its leaf and handle turn about the hinges by the aperture.

mod common;

use common::*;
use curvalite_core::model::{End, Side};
use serde_json::json;

fn leaf(aperture: f64, opens_to: Side, hinge: End) -> [[f64; 3]; 2] {
    let mut s = session();
    let settings = json!({ "aperture": aperture, "opens_to": opens_to, "hinge": hinge });
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_door(2, [2.0, 0.0]),
        serde_json::from_value(
            json!({ "do": "change_doors", "ids": [id(2)], "settings": settings }),
        )
        .unwrap(),
    ])
    .unwrap();
    let boxes: Vec<_> = everything(&s).doors[0]
        .parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Leaf"))
        .filter_map(|p| curvalite_core::preview::bounds(&p.body))
        .collect();
    boxes
        .into_iter()
        .reduce(|a, b| {
            [
                std::array::from_fn(|i| a[0][i].min(b[0][i])),
                std::array::from_fn(|i| a[1][i].max(b[1][i])),
            ]
        })
        .unwrap()
}

#[test]
fn a_door_is_open_by_its_aperture_to_the_side_that_it_opens_to_whichever_way_it_is_hung() {
    for (side, hinge) in [
        (Side::Left, End::Start),
        (Side::Left, End::End),
        (Side::Right, End::Start),
        (Side::Right, End::End),
    ] {
        let closed = leaf(0.0, side, hinge);
        // The most that it can open is 50% of a half turn, a quarter, and the aperture is a share of that.
        let open = leaf(100.0, side, hinge);
        let (shut, wide) = (closed[1][1] - closed[0][1], open[1][1] - open[0][1]);
        assert!(shut < 0.2, "{side:?} {hinge:?} closed: {shut}");
        assert!(wide > 0.6, "{side:?} {hinge:?} open: {wide}");
        // It swings to the side that it lies on when it is closed.
        let toward = |b: [[f64; 3]; 2]| b[0][1] + b[1][1];
        let outwards = if toward(closed) > 0.0 {
            toward(open) > toward(closed)
        } else {
            toward(open) < toward(closed)
        };
        assert!(outwards, "{side:?} {hinge:?}");
        let half = leaf(50.0, side, hinge);
        let middle = half[1][1] - half[0][1];
        assert!(middle > shut && middle < wide, "{middle}");
    }
}
