//! A door whose frame follows the wall has no plate on the faces of the wall: its parts are the frame, the stop, the leaves and
//! the handles, and none of them is a thin sheet as big as the door. The 10 mm sheets of the hand test (1010 by 2055) were
//! such plates.

mod common;

use common::{add_door, add_wall, id, session};
use curvalite_core::door_style::starting_door_styles;
use curvalite_core::preview::bounds;
use curvalite_core::{Edit, Session};
use serde_json::{Value, json};

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// The sizes of every part of a 1000 by 2050 door in a wall, with its frame following the wall.
fn sizes_with_frame_following_wall() -> Vec<(String, [f64; 3])> {
    let mut s: Session = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_door(2, [2.0, 0.0]),
        edit(json!({ "do": "change_doors", "ids": [id(2)], "settings": { "width": 1.0, "height": 2.05, "elevation": 0.0 } })),
    ])
    .unwrap();
    let name = s.model().doors[&id(2)].settings.style.clone();
    let mut style = serde_json::to_value(&starting_door_styles()[0]).unwrap();
    style["frame_follows"] = json!(true);
    s.apply(&[edit(
        json!({ "do": "change_door_style", "name": name, "style": style }),
    )])
    .unwrap();
    let shape = s.shapes(&[id(2)]).unwrap().doors.remove(0);
    shape
        .parts
        .iter()
        .filter_map(|p| {
            let b = bounds(&p.body)?;
            let size = [b[1][0] - b[0][0], b[1][1] - b[0][1], b[1][2] - b[0][2]];
            Some((p.part.clone().unwrap_or_default(), size))
        })
        .collect()
}

#[test]
fn no_part_is_a_thin_sheet_as_big_as_the_door() {
    for (part, [x, y, z]) in sizes_with_frame_following_wall() {
        let thin = y <= 0.012;
        let door_sized = x >= 0.95 && z >= 1.95;
        assert!(
            !(thin && door_sized),
            "part {part} is a plate {x:.3} by {y:.3} by {z:.3}: a thin sheet as big as the door"
        );
    }
}
