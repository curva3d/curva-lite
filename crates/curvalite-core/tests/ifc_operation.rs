//! The IFC file names the operation of each door as the model draws it: a sliding, folding or pocket door is not
//! written as a hinged one.

mod common;

use common::*;
use curvalite_core::ifc_export::IfcOptions;
use curvalite_core::{Edit, LevelList, Session};
use serde_json::json;

fn edit(v: serde_json::Value) -> Edit {
    serde_json::from_value(v).unwrap()
}

fn edit_style(style: serde_json::Value) -> Edit {
    edit(json!({ "do": "add_door_style", "style": style }))
}

fn change_style(n: u128, name: &str) -> Edit {
    edit(json!({ "do": "change_doors", "ids": [id(n)], "settings": { "style": name } }))
}

/// A wall with a door in it, made from a door style with the given opening.
fn door_of(opening: &str) -> Session {
    let mut s = session();
    let width = if opening == "folding" { 1.6 } else { 0.9 };
    let mut style = json!(s.model().door_styles[0]);
    style["name"] = json!("Made");
    style["opening"] = json!(opening);
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        edit_style(style),
        add_door(2, [2.0, 0.0]),
        change_style(2, "Made"),
        edit(json!({ "do": "change_doors", "ids": [id(2)], "settings": { "width": width, "height": 2.1 } })),
    ])
    .unwrap();
    s
}

/// The text of the IFC file of a session.
fn ifc_text(s: &Session, name: &str) -> String {
    let path = std::env::temp_dir().join(format!("curvalite-op-{name}-{}.ifc", std::process::id()));
    s.export_ifc(&LevelList::starting(), &IfcOptions::default(), &path)
        .unwrap();
    let text = std::fs::read_to_string(&path).unwrap();
    let _ = std::fs::remove_file(&path);
    text
}

#[test]
fn a_sliding_door_is_written_as_sliding_and_not_as_a_swing() {
    let text = ifc_text(&door_of("sliding"), "sliding");
    assert!(
        text.contains("SLIDING_TO_"),
        "no sliding operation in the file"
    );
    assert!(
        !text.contains("SINGLE_SWING"),
        "a swing operation is still written"
    );
}

#[test]
fn a_folding_door_is_written_as_folding() {
    let text = ifc_text(&door_of("folding"), "folding");
    assert!(
        text.contains("FOLDING_TO_"),
        "no folding operation in the file"
    );
    assert!(
        !text.contains("SINGLE_SWING"),
        "a swing operation is still written"
    );
}

#[test]
fn a_swing_door_is_still_written_as_a_swing() {
    let text = ifc_text(&door_of("swing"), "swing");
    assert!(
        text.contains("SINGLE_SWING_"),
        "no swing operation in the file"
    );
}

#[test]
fn a_pocket_door_is_written_as_sliding_into_the_wall() {
    let text = ifc_text(&door_of("pocket"), "pocket");
    assert!(
        text.contains("SLIDING_TO_"),
        "no sliding operation in the file"
    );
    assert!(
        !text.contains("SINGLE_SWING"),
        "a swing operation is still written"
    );
}

/// A wall with a window in it, of a window style with the given opening.
fn window_of(opening: &str) -> Session {
    let mut s = session();
    let mut style = json!(
        s.model()
            .window_styles
            .iter()
            .find(|w| w.name == "One leaf")
            .unwrap()
    );
    style["opening"] = json!(opening);
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        edit(json!({ "do": "change_window_style", "name": "One leaf", "style": style })),
        edit(json!({ "do": "add_door", "id": id(4), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "elevation": 0.9, "style": "One leaf", "width": null, "height": null, "opens_to": "right" } })),
    ])
    .unwrap();
    s
}

#[test]
fn a_sliding_window_is_written_as_the_sliding_window_type() {
    let text = ifc_text(&window_of("sliding"), "win-sliding");
    assert!(
        text.contains("'Sliding window'"),
        "not the sliding window type"
    );
}

#[test]
fn a_hung_window_is_written_as_the_hung_window_type() {
    let text = ifc_text(&window_of("hung"), "win-hung");
    assert!(text.contains("'Hung window"), "not the hung window type");
}
#[test]
fn a_top_bottom_hung_window_is_written_as_the_top_bottom_window_type() {
    let text = ifc_text(&window_of("top_bottom_hung"), "win-tb");
    assert!(
        text.contains("'Top / bottom hung window'"),
        "not the top and bottom window type"
    );
}
