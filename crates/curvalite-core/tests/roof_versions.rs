//! What names a roof has the next version of its kind, so that 0.1.2 refuses it and drops nothing; the rest keeps its version.

mod common;

use common::{add_wall, id, session};
use curvalite_core::styles::StyleList;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn roof(s: &mut Session, n: u128) {
    let outline = json!({ "kind": "rectangle", "from": [0, 0], "to": [10, 6], "along": [1, 0] });
    s.apply(&[edit(
        json!({ "do": "add_roof", "id": id(n), "outline": outline }),
    )])
    .unwrap();
}

#[test]
fn a_guide_that_lets_go_of_roofs_has_the_next_version_and_one_that_holds_them_keeps_its_own() {
    let mut s = session();
    let plain = s.model().guide_styles[0].clone();
    let mut off = plain.clone();
    off.name = "Walls only".into();
    off.holds.roofs = false;
    assert_eq!(StyleList::new(&[off.clone()]).version, 3);
    s.apply(&[
        edit(json!({ "do": "add_guide", "id": id(1), "start": [0, 0], "end": [0, 5], "settings": {} })),
        edit(json!({ "do": "add_guide", "id": id(2), "start": [3, 0], "end": [3, 5], "settings": {} })),
        edit(json!({ "do": "add_guide_style", "style": off })),
        edit(json!({ "do": "change_guides", "ids": [id(2)], "settings": { "style": "Walls only" } })),
    ])
    .unwrap();
    assert_eq!(s.model().guides[&id(2)].version, 3);
    assert!(s.model().guides[&id(1)].version < 3);
}

#[test]
fn a_tag_of_a_roof_has_the_next_version_and_one_of_a_wall_keeps_its_own() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    roof(&mut s, 2);
    for (n, element) in [(3, 2), (4, 1)] {
        s.apply(&[edit(
            json!({ "do": "add_tag", "id": id(n), "element": id(element), "settings": {} }),
        )])
        .unwrap();
    }
    assert_eq!(s.model().tags[&id(3)].version, 3);
    assert!(s.model().tags[&id(4)].version < 3);
    // Another style does not take the version back.
    s.apply(&[edit(
        json!({ "do": "change_tags", "ids": [id(3)], "settings": { "text": "Roof" } }),
    )])
    .unwrap();
    assert_eq!(s.model().tags[&id(3)].version, 3);
}

#[test]
fn a_table_of_roofs_has_the_next_version_and_one_of_doors_keeps_its_own() {
    let mut s = session();
    roof(&mut s, 1);
    let mut style = curvalite_core::table::starting_table_styles()[0].clone();
    style.name = "Roofs".into();
    style.kinds = vec!["roof".into()];
    assert_eq!(StyleList::new(&[style.clone()]).version, 3);
    s.apply(&[
        Edit::AddTableStyle { style },
        edit(json!({ "do": "add_table", "id": id(5), "settings": { "style": "Roofs" } })),
        edit(json!({ "do": "add_table", "id": id(6), "settings": {} })),
    ])
    .unwrap();
    let version = |n: u128| {
        s.model()
            .tables
            .iter()
            .find(|t| t.id == id(n))
            .unwrap()
            .version
    };
    assert_eq!(version(5), 3);
    assert!(version(6) < 3);
}
