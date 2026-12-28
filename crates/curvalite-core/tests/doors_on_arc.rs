//! A door or window in a curved wall: it snaps to the arc, is measured along it, and turns with it.
//!
//! Hand figures: the arc from (0, 0) through (2, 1) to (4, 0) has a chord of 4 m and a sagitta of 1 m,
//! so its radius is 2.5 m and it turns through 2 asin(0.8) = 1.85459 rad. Its length is 4.63648 m, and
//! its middle, (2, 1), is 2.31824 m along it, where the arc runs along x.

mod common;

use common::{add_wall, id, session};
use curvalite_core::DoorSettings;
use curvalite_core::Edit;
use curvalite_core::model::DoorKind;

const WALL: u128 = 1;
const OPENING: u128 = 2;
const ARC_LENGTH: f64 = 4.636_476;

fn add_opening(at: [f64; 2]) -> Edit {
    Edit::AddDoor {
        id: id(OPENING),
        kind: DoorKind::Opening,
        at: [at[0], at[1], 0.0],
        direction: None,
        opens_towards: None,
        snap: None,
        seen: None,
        hidden: Vec::new(),
        settings: DoorSettings {
            height: Some(2.1),
            ..DoorKind::Opening.starting_settings()
        },
    }
}

fn curved_wall() -> curvalite_core::Session {
    let mut s = session();
    s.apply(&[add_wall(WALL, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    s.apply(&[serde_json::from_value(serde_json::json!({
        "do": "curve_wall", "id": id(WALL), "through": [2.0, 1.0]
    }))
    .unwrap()])
        .unwrap();
    s
}

#[test]
fn a_door_at_the_top_of_the_arc_is_measured_along_it_and_faces_along_it() {
    let mut s = curved_wall();
    s.apply(&[add_opening([2.0, 1.0])]).unwrap();
    let door = s.shapes(&[id(OPENING)]).unwrap().doors[0].record.clone();
    let host = door.host.expect("the door is in the curved wall");
    assert_eq!(host.wall, id(WALL));
    assert!(
        (host.at - ARC_LENGTH / 2.0).abs() < 1e-4,
        "at {} along the arc, expected {}",
        host.at,
        ARC_LENGTH / 2.0
    );
    // Faces along the arc: at its top the arc runs along x, and the door points in the same way.
    assert!(
        (door.direction[0].abs() - 1.0).abs() < 1e-6,
        "direction {:?}",
        door.direction
    );
    assert!(
        door.direction[1].abs() < 1e-6,
        "direction {:?}",
        door.direction
    );
    // Its place is beside the centre line, within half the wall's thickness of (2, 1).
    assert!((door.point[0] - 2.0).abs() < 1e-6, "point {:?}", door.point);
    assert!((door.point[1] - 1.0).abs() < 0.15, "point {:?}", door.point);
}

#[test]
fn a_door_near_the_arc_snaps_to_it_and_one_far_from_it_is_not_in_the_wall() {
    let mut s = curved_wall();
    s.apply(&[add_opening([2.0, 1.05])]).unwrap();
    assert!(
        s.shapes(&[id(OPENING)]).unwrap().doors[0]
            .record
            .host
            .is_some(),
        "a door 5 cm off the arc should snap to it"
    );
    let mut far = curved_wall();
    far.apply(&[add_opening([2.0, 3.0])]).unwrap();
    assert!(
        far.shapes(&[id(OPENING)]).unwrap().doors[0]
            .record
            .host
            .is_none(),
        "a door 2 m off the arc should not be in it"
    );
}
