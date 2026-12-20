//! Named sizes in the styles of columns and beams.

mod common;

use common::{id, session};
use curvalite_core::{Edit, Member, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn size(name: &str, width: f64, depth: f64) -> Json {
    json!({ "name": name, "width": width, "depth": depth, "web_thickness": 0.01,
        "flange_thickness": 0.02, "wall_thickness": 0.015 })
}

fn style(name: &str, sizes: &[Json]) -> Json {
    json!({ "of": "beam", "name": name, "material": "steel", "sizes": sizes, "profile": {
        "kind": "i_section", "width": 0.2, "depth": 0.4, "web_thickness": 0.01,
        "flange_thickness": 0.02, "wall_thickness": 0.015 } })
}

fn change_style(sizes: &[Json]) -> Edit {
    edit(json!({ "do": "change_profile_style", "name": "Steel", "style": style("Steel", sizes) }))
}

fn set(n: u128, settings: &Json) -> Edit {
    edit(json!({ "do": "change_members", "ids": [id(n)], "settings": settings }))
}

fn add(n: u128, settings: &Json) -> Edit {
    edit(
        json!({ "do": "add_member", "id": id(n), "kind": "beam", "start": [0.0, 0.0, 3.0],
        "end": [4.0, 0.0, 3.0], "settings": settings }),
    )
}

fn member(s: &Session, n: u128) -> &Member {
    &s.model().members[&id(n)]
}

fn named(s: &Session, n: u128) -> Option<&str> {
    member(s, n).settings.profile.as_deref()
}

/// How wide and deep the solid really is.
fn real(s: &Session, n: u128) -> [f64; 2] {
    let made = s.shapes(&[id(n)]).unwrap().members.remove(0);
    let [low, high] = curvalite_core::preview::bounds(made.solid.as_ref().unwrap()).unwrap();
    [1, 2].map(|i| ((high[i] - low[i]) * 1e6).round() / 1e6)
}

/// A style with a small and a large size, and a beam of each.
fn two() -> Session {
    let mut s = session();
    let sizes = [size("Small", 0.1, 0.2), size("Large", 0.2, 0.5)];
    s.apply(&[
        edit(json!({ "do": "add_profile_style", "style": style("Steel", &sizes) })),
        add(1, &json!({ "style": "Steel" })),
        add(2, &json!({ "style": "Steel", "profile": "Large" })),
    ])
    .unwrap();
    s
}

#[test]
fn a_new_one_has_the_first_size_and_can_have_another() {
    let mut s = two();
    assert_eq!((named(&s, 1), real(&s, 1)), (Some("Small"), [0.1, 0.2]));
    assert_eq!((named(&s, 2), real(&s, 2)), (Some("Large"), [0.2, 0.5]));
    s.apply(&[set(1, &json!({ "profile": "Large" }))]).unwrap();
    assert_eq!(real(&s, 1), [0.2, 0.5]);
    s.apply(&[add(
        3,
        &json!({ "style": "Steel", "profile": null, "width": null }),
    )])
    .unwrap();
    assert_eq!(named(&s, 3), Some("Small"), "placing sends all settings");
    let wrong = s
        .apply(&[set(1, &json!({ "profile": "Huge" }))])
        .unwrap_err();
    assert!(wrong.0.contains("no size named"), "{wrong}");
    // Another style has its own first size.
    s.apply(&[set(1, &json!({ "style": "IPE 270" }))]).unwrap();
    assert_eq!(
        (named(&s, 1), real(&s, 1)),
        (Some("Default"), [0.135, 0.27])
    );
}

#[test]
fn other_keeps_the_numbers_and_takes_its_own() {
    let mut s = two();
    s.apply(&[set(2, &json!({ "profile": null }))]).unwrap();
    assert_eq!((named(&s, 2), real(&s, 2)), (None, [0.2, 0.5]));
    s.apply(&[set(2, &json!({ "depth": 0.6, "web_thickness": 0.03 }))])
        .unwrap();
    assert_eq!((named(&s, 2), real(&s, 2)), (None, [0.2, 0.6]));
    // A typed width does the same.
    s.apply(&[set(1, &json!({ "width": 0.15 }))]).unwrap();
    assert_eq!((named(&s, 1), real(&s, 1)), (None, [0.15, 0.2]));
    s.apply(&[set(2, &json!({ "profile": "Small" }))]).unwrap();
    assert_eq!((named(&s, 2), real(&s, 2)), (Some("Small"), [0.1, 0.2]));
    assert_eq!(member(&s, 2).settings.web_thickness, None);
}

#[test]
fn a_size_changes_those_that_have_it() {
    let mut s = two();
    s.apply(&[change_style(&[
        size("Small", 0.1, 0.2),
        size("Large", 0.25, 0.6),
    ])])
    .unwrap();
    assert_eq!((real(&s, 1), real(&s, 2)), ([0.1, 0.2], [0.25, 0.6]));
    // Another name is not another size.
    s.apply(&[change_style(&[
        size("Small", 0.1, 0.2),
        size("Big", 0.25, 0.6),
    ])])
    .unwrap();
    assert_eq!(named(&s, 2), Some("Big"));
    // One that is gone leaves its numbers.
    s.apply(&[change_style(&[size("Small", 0.3, 0.3)])])
        .unwrap();
    assert_eq!((named(&s, 2), real(&s, 2)), (None, [0.25, 0.6]));
    assert_eq!((named(&s, 1), real(&s, 1)), (Some("Small"), [0.3, 0.3]));
}

#[test]
fn a_list_that_means_nothing_is_refused() {
    let mut s = two();
    let same = [size("A", 0.1, 0.2), size("a ", 0.2, 0.3)];
    let error = s.apply(&[change_style(&same)]).unwrap_err();
    assert!(error.0.contains("two sizes named"), "{error}");
    assert!(s.apply(&[change_style(&[size(" ", 0.1, 0.2)])]).is_err());
    // OPO is asked about every size, not only the first.
    let thin = [size("A", 0.1, 0.2), size("B", 0.1, 0.03)];
    let error = s.apply(&[change_style(&thin)]).unwrap_err();
    assert!(error.0.contains("do not fit"), "{error}");
}

/// Files from before sizes had names open as they were, and an older Curva Lite can still read what has none.
#[test]
fn records_without_names_keep_their_size() {
    let mut s = session();
    s.apply(&[add(1, &json!({})), add(2, &json!({ "width": 0.4 }))])
        .unwrap();
    for (n, name, width) in [(1, Some("Default"), None), (2, None, Some(0.4))] {
        let mut record = json!(member(&s, n));
        assert_eq!(record["version"], 1);
        for key in [
            "profile",
            "web_thickness",
            "flange_thickness",
            "wall_thickness",
        ] {
            record["settings"]
                .as_object_mut()
                .unwrap()
                .remove(key)
                .unwrap();
        }
        let read: Member = serde_json::from_value(record).unwrap();
        assert_eq!(&read, member(&s, n));
        assert_eq!(
            (read.settings.profile.as_deref(), read.settings.width),
            (name, width)
        );
    }
    let s = two();
    assert!(member(&s, 1).version > 1, "an older one would lose a size");
}

/// Each size keeps the name of the steel section that it was taken from. The style has that of its first size, as with the profile.
#[test]
fn every_size_can_be_that_of_a_steel_section() {
    let mut s = two();
    let mut sizes = [size("A", 0.15, 0.3), size("B", 0.2, 0.2)];
    sizes[0]["section"] = json!("IPE 300");
    sizes[1]["section"] = json!("HEB 200");
    s.apply(&[change_style(&sizes)]).unwrap();
    let mut styles = s.model().beam_styles.iter();
    let found = styles.find(|p| !p.sizes.is_empty()).unwrap();
    assert_eq!(found.section.as_deref(), Some("IPE 300"));
    let names: Vec<_> = found.sizes.iter().map(|s| s.section.as_deref()).collect();
    assert_eq!(names, [Some("IPE 300"), Some("HEB 200")]);
}
