//! Where the parts and the hole of a window stand: its sill, its head and both its sides. A hung or sliding window
//! must stand on the floor of its opening (sill height 0), and its frame and hole must fill the width and height.

use std::path::Path;

use crate::opo::{DoorShape, Engine};
use crate::opo_window::WindowPlan;
use crate::preview::bounds;
use crate::window::starting_window_styles;
use opo_engine::Body;

const TOLERANCE: f64 = 1e-3;

/// A plan of the starting window style, with the sashes closed.
fn plan() -> WindowPlan {
    WindowPlan::free(&starting_window_styles()[0])
}

fn folder() -> std::path::PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
}

/// The box that holds every solid of the shape: [min, max] in x, y and z.
fn box_of(shape: &DoorShape) -> [[f64; 3]; 2] {
    let mut lo = [f64::MAX; 3];
    let mut hi = [f64::MIN; 3];
    for part in &shape.parts {
        if let Some(b) = bounds(&part.body) {
            for k in 0..3 {
                lo[k] = lo[k].min(b[0][k]);
                hi[k] = hi[k].max(b[1][k]);
            }
        }
    }
    [lo, hi]
}

fn opening_box(shape: &DoorShape) -> [[f64; 3]; 2] {
    let body: &Body = shape.opening.as_ref().expect("a window cuts an opening");
    bounds(body).expect("the opening has a box")
}

/// The outside sill notch: OPO's sill boards and the hole around them stand 3 cm below the sill and 3 cm past each side,
/// as the notch is made to take them (opo-format/opo-rs#473 for the strip on the inner face). The head has no notch.
const NOTCH: f64 = 0.03;

/// Check that a box stands at the sill and head, with its sides at the notch past the order's width.
fn assert_fills(name: &str, what: &str, b: [[f64; 3]; 2], width: f64, height: f64) {
    let close = |a: f64, c: f64| (a - c).abs() <= TOLERANCE;
    let half = width / 2.0 + NOTCH;
    assert!(
        close(b[0][2], -NOTCH),
        "{name} {what}: sill at z {} (should be {})",
        b[0][2],
        -NOTCH
    );
    assert!(
        close(b[1][2], height),
        "{name} {what}: head at z {} (should be {height})",
        b[1][2]
    );
    assert!(
        close(b[0][0], -half),
        "{name} {what}: left side at x {} (should be {})",
        b[0][0],
        -half
    );
    assert!(
        close(b[1][0], half),
        "{name} {what}: right side at x {} (should be {})",
        b[1][0],
        half
    );
}

#[test]
fn a_sliding_window_stands_on_its_sill_with_its_frame_and_hole_at_its_size() {
    let engine = Engine::open(&folder()).unwrap();
    let (w, h) = (1.2, 1.0);
    let shape = engine.make_sliding_window(w, h, &plan()).unwrap();
    assert_fills("sliding window", "parts", box_of(&shape), w, h);
    assert_fills("sliding window", "hole", opening_box(&shape), w, h);
}

#[test]
fn a_hung_window_stands_on_its_sill_with_its_frame_and_hole_at_its_size() {
    let engine = Engine::open(&folder()).unwrap();
    let (w, h) = (1.2, 1.0);
    let shape = engine.make_hung_window(w, h, &plan()).unwrap();
    assert_fills("hung window", "parts", box_of(&shape), w, h);
    assert_fills("hung window", "hole", opening_box(&shape), w, h);
}

#[test]
fn a_top_and_bottom_hung_window_stands_on_its_sill_with_its_frame_and_hole_at_its_size() {
    let engine = Engine::open(&folder()).unwrap();
    let (w, h) = (1.2, 1.0);
    let shape = engine.make_top_bottom_hung_window(w, h, &plan()).unwrap();
    assert_fills("top and bottom hung window", "parts", box_of(&shape), w, h);
    assert_fills(
        "top and bottom hung window",
        "hole",
        opening_box(&shape),
        w,
        h,
    );
}
