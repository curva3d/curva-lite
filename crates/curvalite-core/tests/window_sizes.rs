//! A window style has named sizes besides its own, and a window takes one by its Profile.

mod common;

use common::*;
use curvalite_core::model::VERSION;
use curvalite_core::{Edit, Session};
use serde_json::{Value as Json, json};

const ONE: &str = "One leaf";

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn with_sizes(s: &mut Session) {
    let found = s.model().window_styles.iter().find(|w| w.name == ONE);
    let mut style = json!(found.unwrap());
    style["sizes"] = json!([
        { "name": "Wide", "width": 2.0, "height": 1.2 },
        { "name": "Tall", "width": 0.6, "height": 1.8 },
    ]);
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": ONE, "style": style }),
    )])
    .unwrap();
}

fn window(s: &mut Session, settings: Json) {
    let mut all = json!({ "style": ONE, "width": null, "height": null, "elevation": 0.9 });
    all.as_object_mut()
        .unwrap()
        .extend(settings.as_object().unwrap().clone());
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        edit(json!({ "do": "add_door", "id": id(2), "kind": "window", "at": [3.0, 0.0, 0.0], "settings": all })),
    ])
    .unwrap();
}

fn size(s: &Session) -> (f64, f64) {
    let d = door(s, 2);
    d.size()
}

#[test]
fn a_window_takes_the_size_of_the_profile_that_it_is_given() {
    let mut s = session();
    with_sizes(&mut s);
    window(&mut s, json!({ "profile": "Wide" }));
    assert_eq!(size(&s), (2.0, 1.2));
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "profile": "Tall" } }),
    )])
    .unwrap();
    assert_eq!(size(&s), (0.6, 1.8));
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "profile": "Default" } }),
    )])
    .unwrap();
    let own = s.model().window_styles[0].clone();
    assert_eq!(
        size(&s),
        (own.width, own.height),
        "the size of the style itself"
    );
}

#[test]
fn a_typed_width_makes_the_profile_other_and_a_changed_size_of_the_style_is_followed() {
    let mut s = session();
    with_sizes(&mut s);
    window(&mut s, json!({ "profile": "Wide" }));
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "width": 1.0 } }),
    )])
    .unwrap();
    assert!(door(&s, 2).settings.profile.is_none());
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "profile": "Wide" } }),
    )])
    .unwrap();
    let found = s.model().window_styles.iter().find(|w| w.name == ONE);
    let mut style = json!(found.unwrap());
    style["sizes"][0]["width"] = json!(2.5);
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": ONE, "style": style }),
    )])
    .unwrap();
    assert_eq!(size(&s), (2.5, 1.2));
}

#[test]
fn a_size_that_goes_from_the_style_leaves_the_window_with_its_numbers() {
    let mut s = session();
    with_sizes(&mut s);
    window(&mut s, json!({ "profile": "Wide" }));
    let found = s.model().window_styles.iter().find(|w| w.name == ONE);
    let mut style = json!(found.unwrap());
    style["sizes"] = json!([]);
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": ONE, "style": style }),
    )])
    .unwrap();
    assert!(door(&s, 2).settings.profile.is_none());
    assert_eq!(size(&s), (2.0, 1.2));
}

#[test]
fn two_sizes_of_one_name_are_refused() {
    let mut s = session();
    let found = s.model().window_styles.iter().find(|w| w.name == ONE);
    let mut style = json!(found.unwrap());
    style["sizes"] = json!([{ "name": "Default", "width": 1.0, "height": 1.0 }]);
    let result = s.apply(&[edit(
        json!({ "do": "change_window_style", "name": ONE, "style": style }),
    )]);
    assert!(result.is_err());
}

#[test]
fn only_what_uses_the_new_things_has_a_newer_version_and_a_record() {
    let mut s = session();
    window(&mut s, json!({}));
    let text = serde_json::to_string(&door(&s, 2)).unwrap();
    assert!(
        !text.contains("profile") && !text.contains("sizes"),
        "{text}"
    );
    let plain = door(&s, 2).version;
    with_sizes(&mut s);
    // The published 0.1.2 would drop the sizes without a word, so it has to refuse them.
    assert!(plain < VERSION);
    assert_eq!(door(&s, 2).version, VERSION);
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "profile": "Wide" } }),
    )])
    .unwrap();
    assert_eq!(door(&s, 2).version, VERSION);
    assert!(
        serde_json::to_string(&door(&s, 2))
            .unwrap()
            .contains("Wide")
    );
}
