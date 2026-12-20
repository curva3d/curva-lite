//! Curtain walls from surfaces: which surfaces make one, where it stands and how high it is.

use curvalite_core::curtain_wall_surface::{Corner, from_surface};

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-9
}

#[test]
fn an_upright_rectangle_gives_its_bottom_edge_and_height() {
    // Corners in any order.
    let surface: [Corner; 4] = [
        [6.0, 0.0, 2.0],
        [0.0, 0.0, 0.0],
        [6.0, 0.0, 0.0],
        [0.0, 0.0, 2.0],
    ];
    let wall = from_surface(&surface).unwrap();
    assert!(near(wall.start[0], 0.0) && near(wall.start[1], 0.0));
    assert!(near(wall.end[0], 6.0) && near(wall.end[1], 0.0));
    assert!(near(wall.height, 2.0));
}

#[test]
fn a_surface_2000_high_gives_2000_not_the_style_height() {
    let surface: [Corner; 4] = [
        [0.0, 0.0, 0.0],
        [3.0, 0.0, 0.0],
        [3.0, 0.0, 2.0],
        [0.0, 0.0, 2.0],
    ];
    assert!(near(from_surface(&surface).unwrap().height, 2.0));
}

#[test]
fn a_rectangle_turned_in_plan_keeps_its_length() {
    let surface: [Corner; 4] = [
        [0.0, 0.0, 0.0],
        [3.0, 4.0, 0.0],
        [3.0, 4.0, 3.0],
        [0.0, 0.0, 3.0],
    ];
    let wall = from_surface(&surface).unwrap();
    assert!(near(wall.end[0], 3.0) && near(wall.end[1], 4.0));
    assert!(near(wall.height, 3.0));
}

#[test]
fn a_level_surface_is_refused() {
    let surface: [Corner; 4] = [
        [0.0, 0.0, 3.0],
        [3.0, 0.0, 3.0],
        [3.0, 2.0, 3.0],
        [0.0, 2.0, 3.0],
    ];
    let message = from_surface(&surface).unwrap_err().to_string();
    assert!(message.contains("level"), "{message}");
}

#[test]
fn a_leaning_surface_is_skipped_with_a_message() {
    // The top moves 1 m sideways: it leans.
    let surface: [Corner; 4] = [
        [0.0, 0.0, 0.0],
        [3.0, 0.0, 0.0],
        [4.0, 0.0, 3.0],
        [1.0, 0.0, 3.0],
    ];
    let message = from_surface(&surface).unwrap_err().to_string();
    assert!(message.contains("skipped"), "{message}");
}

#[test]
fn a_surface_with_other_than_four_corners_is_skipped() {
    let triangle: [Corner; 3] = [[0.0, 0.0, 0.0], [3.0, 0.0, 0.0], [1.5, 0.0, 3.0]];
    let message = from_surface(&triangle).unwrap_err().to_string();
    assert!(message.contains("four corners"), "{message}");
}

#[test]
fn a_trapezoid_is_refused() {
    let surface: [Corner; 4] = [
        [0.0, 0.0, 0.0],
        [4.0, 0.0, 0.0],
        [3.0, 0.0, 3.0],
        [1.0, 0.0, 3.0],
    ];
    assert!(from_surface(&surface).is_err());
}
