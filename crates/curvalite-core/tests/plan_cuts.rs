//! Doors, windows and openings that a floor plan cuts at a height of their own.

mod common;

use common::{add_wall, id, session};
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const CUT: f64 = 1.4;
const TOP: Option<f64> = Some(3.0);

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// A wall of 300 mm with something in it at x = 2, from 1.8 to 2.4 m high.
fn high(kind: &str, settings: &Json) -> Session {
    let mut all = json!({ "elevation": 1.8, "height": 0.6, "width": 1.0 });
    if kind == "window" {
        all["style"] = json!("One leaf");
    }
    all.as_object_mut()
        .unwrap()
        .extend(settings.as_object().unwrap().clone());
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [5.0, 0.0]),
        edit(json!({ "do": "change_walls", "ids": [id(1)], "settings": { "style": "Outside wall 350 mm" } })),
        edit(json!({ "do": "add_door", "id": id(2), "kind": kind, "at": [2.0, 0.0, 0.0], "settings": all })),
    ])
    .unwrap();
    s
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

#[test]
fn a_high_window_is_cut_in_its_middle() {
    let by_level = high("window", &json!({}));
    assert!(by_level.own_cuts(CUT, Some(0.0), TOP).is_empty());
    let s = high("window", &json!({ "plan_cut": "middle" }));
    let own = s.own_cuts(CUT, Some(0.0), TOP);
    assert_eq!((own.len(), own[0].id, own[0].wall), (1, id(2), Some(id(1))));
    assert!(near(own[0].shift, CUT - 2.1) && near(own[0].low, 1.8));
    let xs = own[0].hole.iter().map(|p| p[0]);
    let (from, to) = (xs.clone().fold(9.0, f64::min), xs.fold(0.0, f64::max));
    assert!(near(from, 1.5) && near(to, 2.5), "{from} {to}");
    assert!(own[0].hole.iter().all(|p| near(p[2], CUT)));
    assert!(!own[0].lines.is_empty(), "its swing");
    // The lines between the layers stop at the hole.
    let whole = s.plan_lines(CUT, &[]).remove(0).lines;
    let open = s.plan_lines(CUT, &own).remove(0).lines;
    assert_eq!(open.len(), 2 * whole.len());
    let in_hole = open.iter().flatten().any(|p| p[0] > 1.51 && p[0] < 2.49);
    assert!(!in_hole, "{open:?}");
}

#[test]
fn a_typed_height_counts_where_it_goes_through() {
    let at = |height: f64| {
        let s = high(
            "opening",
            &json!({ "plan_cut": "height", "plan_cut_height": height }),
        );
        s.own_cuts(CUT, Some(0.0), TOP).len()
    };
    assert_eq!((at(2.0), at(1.0), at(2.4), at(2.9)), (1, 0, 0, 0));
}

#[test]
fn it_only_shows_on_its_own_level() {
    let s = high("window", &json!({ "plan_cut": "middle" }));
    assert!(s.own_cuts(4.4, Some(3.0), Some(6.0)).is_empty(), "above");
    assert!(s.own_cuts(-1.6, Some(-3.0), Some(0.0)).is_empty(), "below");
    assert_eq!(s.own_cuts(CUT, None, None).len(), 1, "without other levels");
}

#[test]
fn a_hidden_one_leaves_the_wall_whole() {
    let s = high(
        "window",
        &json!({ "plan_cut": "middle", "plan_visibility": "hidden" }),
    );
    assert!(s.own_cuts(CUT, Some(0.0), TOP).is_empty());
}

#[test]
fn a_column_interrupts_the_lines_of_a_wall_that_has_a_door_too() {
    // How many of the lines between the layers go on at x = 4, where the column stands.
    let lines_there = |s: &Session| {
        let wall = s.plan_lines(CUT, &[]).into_iter().find(|w| w.id == id(1));
        let goes_on =
            |l: &&Vec<[f64; 3]>| l.iter().any(|p| p[0] < 3.99) && l.iter().any(|p| p[0] > 4.01);
        wall.unwrap().lines.iter().filter(goes_on).count()
    };
    let mut s = high("opening", &json!({ "elevation": 0.0, "height": 2.0 }));
    let before = lines_there(&s);
    let column =
        json!({ "do": "add_member", "id": id(3), "kind": "column", "start": [4.0, 0.0, 0.0] });
    s.apply(&[edit(column)]).unwrap();
    assert!(lines_there(&s) < before, "{} of {before}", lines_there(&s));
}
