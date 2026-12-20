//! How objects show in a floor plan with its cut on: hidden, as far as cut or lower, or also above the cut.

mod common;

use common::{add_wall, id, session};
use curvalite_core::drawing::{DrawingEdit, Source};
use curvalite_core::levels::LevelList;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn slab(n: u128, z: f64, settings: &Json) -> Edit {
    let mut all = json!({ "elevation": z });
    all.as_object_mut()
        .unwrap()
        .extend(settings.as_object().unwrap().clone());
    edit(json!({ "do": "add_slab", "id": id(n), "settings": all,
        "outline": { "kind": "area", "area": { "boundary": [[0.0, 0.0], [4.0, 0.0], [4.0, 3.0], [0.0, 3.0]], "holes": [] } } }))
}

fn set(what: &str, n: u128, to: &str) -> Edit {
    edit(json!({ "do": what, "ids": [id(n)], "settings": { "plan_visibility": to } }))
}

fn above(s: &Session, z: f64, top: Option<f64>) -> Vec<u128> {
    s.overhead(z, top).iter().map(|o| o.id.as_u128()).collect()
}

#[test]
fn a_slab_above_the_cut_shows_its_outline_once() {
    let mut s = session();
    s.apply(&[slab(1, 2.8, &json!({}))]).unwrap();
    let all = s.overhead(1.2, Some(3.0));
    assert_eq!(all.len(), 1);
    let length: f64 = all[0]
        .lines
        .iter()
        .flat_map(|l| l.windows(2))
        .map(|e| (e[1][0] - e[0][0]).hypot(e[1][1] - e[0][1]))
        .sum();
    assert!(
        (length - 14.0).abs() < 1e-6,
        "its edge and nothing twice: {length}"
    );
    assert!(above(&s, 2.7, Some(3.0)).is_empty(), "it is cut there");
    assert!(
        above(&s, 1.2, Some(2.0)).is_empty(),
        "it belongs to the next level"
    );
    for to in ["projection", "hidden"] {
        s.apply(&[set("change_slabs", 1, to)]).unwrap();
        assert!(above(&s, 1.2, None).is_empty(), "{to}");
    }
}

#[test]
fn beams_slabs_and_stairs_start_with_what_is_above() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        edit(json!({ "do": "change_walls", "ids": [id(1)], "settings": { "elevation": 2.0 } })),
        edit(json!({ "do": "add_member", "id": id(2), "kind": "column", "start": [8.0, 0.0, 2.0], "settings": {} })),
        edit(json!({ "do": "add_member", "id": id(3), "kind": "beam", "start": [0.0, 5.0, 2.8], "end": [4.0, 5.0, 2.8], "settings": {} })),
        slab(4, 2.8, &json!({})),
    ])
    .unwrap();
    assert_eq!(above(&s, 1.2, None), [3, 4]);
    s.apply(&[
        set("change_walls", 1, "overhead"),
        set("change_members", 2, "overhead"),
        set("change_members", 3, "projection"),
    ])
    .unwrap();
    assert_eq!(above(&s, 1.2, None), [1, 4, 2]);
}

#[test]
fn a_high_window_shows_above_the_cut_when_it_should() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        edit(
            json!({ "do": "add_door", "id": id(2), "kind": "window", "at": [2.0, 0.0, 0.0],
            "settings": { "style": "One leaf", "elevation": 1.8, "height": 0.6 } }),
        ),
    ])
    .unwrap();
    assert!(above(&s, 1.2, None).is_empty());
    s.apply(&[set("change_doors", 2, "overhead")]).unwrap();
    assert_eq!(above(&s, 1.2, None), [2]);
}

/// Records of files from before the setting do not have it, and their plans stay as they were.
#[test]
fn objects_of_older_files_show_as_they_did() {
    let mut s = session();
    s.apply(&[
        slab(1, 2.8, &json!({})),
        edit(json!({ "do": "add_member", "id": id(2), "kind": "column", "start": [8.0, 0.0, 2.0], "settings": {} })),
        edit(json!({ "do": "add_member", "id": id(3), "kind": "beam", "start": [0.0, 5.0, 2.8], "end": [4.0, 5.0, 2.8], "settings": {} })),
    ])
    .unwrap();
    let (mut slab, mut column, mut beam) = (
        json!(s.model().slabs[&id(1)]),
        json!(s.model().members[&id(2)]),
        json!(s.model().members[&id(3)]),
    );
    for record in [&mut slab, &mut column, &mut beam] {
        assert!(
            record["settings"]
                .as_object_mut()
                .unwrap()
                .remove("plan_visibility")
                .is_some()
        );
    }
    let mut other = session();
    other
        .apply(&[edit(
            json!({ "do": "restore", "slabs": [slab], "members": [column, beam] }),
        )])
        .unwrap();
    assert_eq!(above(&other, 1.2, None), [3]);
}

#[test]
fn a_plan_drawing_leaves_out_what_is_hidden_and_a_section_does_not() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        add_wall(2, [0.0, 3.0], [5.0, 3.0]),
        edit(json!({ "do": "add_section", "id": id(9), "start": [2.0, -1.0], "end": [2.0, 4.0], "towards": [4.0, 0.0], "settings": {} })),
    ])
    .unwrap();
    let levels = LevelList::starting();
    let level = levels.buildings[0].levels[0].id;
    let all: Vec<Source> = [(1, 0.0), (2, 3.0)]
        .map(|(n, y)| Source {
            id: id(n),
            low: [0.0, y - 0.1, 0.0],
            high: [5.0, y + 0.1, 3.0],
            shape: String::new(),
        })
        .into();
    let new_plan = DrawingEdit::NewPlan {
        level,
        corners: [[-1.0, -1.0], [6.0, 5.0]],
        outline: None,
        settings: Default::default(),
    };
    let shown = |s: &Session, new: &DrawingEdit| {
        let made = s
            .drawing(&levels, None, Some(new), Some(&all), true)
            .unwrap();
        (made.content.unwrap().shown, made.drawing)
    };
    let (before, drawing) = shown(&s, &new_plan);
    assert_eq!(before, [id(1), id(2)]);
    s.apply(&[set("change_walls", 2, "hidden")]).unwrap();
    let after = s
        .drawing(&levels, Some(drawing), None, Some(&all), false)
        .unwrap()
        .content
        .unwrap();
    assert_eq!((after.shown, after.is_current), (vec![id(1)], false));
    let section = DrawingEdit::NewSection {
        section: id(9),
        settings: Default::default(),
    };
    assert_eq!(shown(&s, &section).0, [id(1), id(2)]);
}
