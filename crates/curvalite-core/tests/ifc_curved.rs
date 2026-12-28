//! The export to IFC of a curved wall: the wall is written with its arcs, not as a polyline.
//!
//! Hand figure: a half circle wall of radius 10 m, so its outline has arc segments in the file.

mod common;

use common::*;
use curvalite_core::ifc_export::IfcOptions;
use curvalite_core::{Edit, LevelList};
use serde_json::json;

fn write(
    s: &curvalite_core::Session,
    name: &str,
) -> (curvalite_core::ifc_export::IfcWritten, String) {
    let path = std::env::temp_dir().join(format!("curvalite-{name}-{}.ifc", std::process::id()));
    let done = s
        .export_ifc(&LevelList::starting(), &IfcOptions::default(), &path)
        .unwrap();
    let text = std::fs::read_to_string(&path).unwrap();
    let _ = std::fs::remove_file(&path);
    (done, text)
}

#[test]
fn a_curved_wall_is_in_the_file_with_its_arcs() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    let curve: Edit =
        serde_json::from_value(json!({ "do": "curve_wall", "id": id(1), "through": [0.0, 10.0] }))
            .unwrap();
    s.apply(&[curve]).unwrap();
    let (done, text) = write(&s, "curved");
    assert_eq!(done.walls, 1);
    assert!(done.left_out.is_empty(), "{:?}", done.left_out);
    assert_eq!(text.matches("=IFCWALL(").count(), 1);
    assert!(
        text.contains("IFCARCINDEX"),
        "the curved wall has no arc in the file"
    );
}

#[test]
fn a_window_that_does_not_fit_on_its_wall_does_not_stop_the_file() {
    let mut s = session();
    s.apply(&[styled(1, "Outside wall 350 mm", [-10.0, 0.0], [10.0, 0.0])])
        .unwrap();
    let curve: Edit =
        serde_json::from_value(json!({ "do": "curve_wall", "id": id(1), "through": [0.0, 10.0] }))
            .unwrap();
    let window = |n: u128, at: [f64; 2], name: &str| -> Edit {
        serde_json::from_value(json!({ "do": "add_door", "id": id(n), "kind": "window",
            "at": [at[0], at[1], 0.9], "settings": { "name": name } }))
        .unwrap()
    };
    // One in the middle of the arc, and one at the very end of it.
    s.apply(&[
        curve,
        window(2, [0.0, 10.0], "Middle"),
        window(3, [10.0, 0.0], "End"),
    ])
    .unwrap();
    let (done, text) = write(&s, "window-at-the-end");
    assert_eq!((done.walls, done.windows), (1, 1), "{:?}", done.left_out);
    assert_eq!(text.matches("=IFCWINDOW(").count(), 1);
    assert!(
        done.left_out
            .iter()
            .any(|t| t.contains("a window “End”: it does not fit on its wall")),
        "{:?}",
        done.left_out
    );
}
