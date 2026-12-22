//! Spaces: what is saved of them, their labels, and what edits do to them.

mod common;

use common::curtain::edit;
use common::space::{add, near, room, seen, space, texts, walls};
use common::*;
use curvalite_core::placeholder::Format;
use curvalite_core::room::AreaType;
use curvalite_core::{Edit, LevelList, Session, Space};
use serde_json::{Value as Json, json};

/// Two rooms next to each other, each 3 by 4 m between the lines of its walls.
fn house() -> Session {
    let mut s = session();
    let mut edits = walls(1, [0.0, 0.0], [6.0, 4.0]);
    edits.push(add_wall(5, [3.0, 0.0], [3.0, 4.0]));
    s.apply(&edits).unwrap();
    s
}

/// The same with a space in the left room.
fn hall() -> Session {
    let mut s = house();
    s.apply(&[add(9, &room([1.0, 1.0]), &json!({ "name": "Hall" }))])
        .unwrap();
    s
}

const ROOM: f64 = 2.7 * 3.7;

fn outline(corners: &[[f64; 2]]) -> Json {
    json!({ "kind": "outline", "area": { "boundary": corners, "holes": [] } })
}

fn change(settings: &Json) -> Edit {
    edit(json!({ "do": "change_spaces", "ids": [id(9)], "settings": settings }))
}

fn update() -> Edit {
    edit(json!({ "do": "update_spaces", "ids": [id(9)] }))
}

fn refused(s: &mut Session, edit: Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(&[edit]).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

#[test]
fn a_new_space_has_the_settings_it_was_given() {
    let s = hall();
    let made = space(&s, 9);
    assert_eq!(made.settings.name, "Hall");
    assert_eq!(made.settings.area_type, AreaType::Usable);
    assert!(near(made.settings.height, 3.0));
    assert!(near(made.size(), ROOM));
    let seen = seen(&s, 9);
    assert!(near(seen.area, ROOM) && near(seen.volume, ROOM * 3.0));
    assert!(near(seen.perimeter, 2.0 * (2.7 + 3.7)));
    assert_eq!(
        texts(&s, 9),
        [
            "Hall",
            "Area: 9.99 m²",
            "Perimeter: 12.8",
            "Height: 3",
            "Volume: 29.97 m³"
        ]
    );
    assert_eq!(seen.handles.point, Some([1.0, 1.0, 0.0]));
    assert_ne!(seen.handles.label, [1.0, 1.0, 0.0]);
    assert!(seen.handles.corners.is_empty());
}

#[test]
fn its_floor_and_height_come_from_where_it_is_drawn() {
    let mut s = house();
    let level = |n: u128, z: f64| json!({ "id": id(n), "name": format!("L{n}"), "elevation": z, "cut_plane_height": 1.2 });
    let list = |second: f64| {
        json!({ "version": 1, "buildings": [{ "id": id(99), "name": "B", "elevation": 0.0,
                "levels": [level(100, 0.0), level(101, second), level(102, 7.0)] }] })
    };
    s.apply(&[edit(json!({
        "do": "add_space", "id": id(9), "place": room([1.0, 1.0]), "z": 0.0,
        "around": { "levels": list(3.5) }, "settings": { "elevation": 0.1 },
    }))])
    .unwrap();
    assert!(near(space(&s, 9).settings.elevation, 0.1));
    assert!(near(space(&s, 9).settings.height, 3.4));

    s.apply(&[change(&json!({ "elevation": 0.0, "height": 3.5 }))])
        .unwrap();
    let follow = |from: f64, to: f64| {
        edit(json!({ "do": "follow_levels", "before": list(from), "after": list(to) }))
    };
    s.apply(&[follow(3.5, 4.0)]).unwrap();
    assert!(near(space(&s, 9).settings.height, 4.0));
    // With a height of its own it keeps that.
    s.apply(&[change(&json!({ "height": 2.5 })), follow(4.0, 3.5)])
        .unwrap();
    assert!(near(space(&s, 9).settings.height, 2.5));
}

#[test]
fn a_space_changes_only_when_it_is_updated() {
    let mut s = hall();
    let wider = edit(json!({
        "do": "transform", "ids": [id(5)], "by": { "kind": "move", "by": [0.5, 0.0, 0.0] },
    }));
    let changes = s.apply(&[wider]).unwrap();
    assert!(changes.spaces.is_empty());
    assert!(near(space(&s, 9).size(), ROOM));
    let changes = s.apply(&[update()]).unwrap();
    assert_eq!(changes.spaces.len(), 1);
    assert!(near(space(&s, 9).size(), 3.2 * 3.7));
    assert!(s.apply(&[update()]).unwrap().spaces.is_empty());

    // Without one of its walls it stays, with nothing in it.
    s.apply(&[Edit::Delete { ids: vec![id(1)] }, update()])
        .unwrap();
    let open = seen(&s, 9);
    assert_eq!([open.area, open.perimeter, open.volume], [0.0; 3]);
    assert!(open.drawn.rings.is_empty());
    assert_eq!(
        texts(&s, 9),
        [
            "Hall",
            "Area: 0 m²",
            "Perimeter: 0",
            "Height: 3",
            "Volume: 0 m³"
        ]
    );

    // It finds its room again.
    s.apply(&[add_wall(1, [0.0, 0.0], [6.0, 0.0]), update()])
        .unwrap();
    assert!(near(space(&s, 9).size(), 3.2 * 3.7));
    // Also one whose point is in a wall for a while.
    let into = edit(json!({
        "do": "transform", "ids": [id(5)], "by": { "kind": "move", "by": [-2.5, 0.0, 0.0] },
    }));
    s.apply(&[into, update()]).unwrap();
    assert_eq!(space(&s, 9).area, None);
}

#[test]
fn dragging_its_point_fills_another_room() {
    let mut s = hall();
    let label = space(&s, 9).label;
    let to = |x: f64, y: f64| edit(json!({ "do": "move_space_point", "id": id(9), "to": [x, y] }));
    s.apply(&[
        edit(json!({ "do": "move_wall_end", "id": id(3), "end": "start", "to": [7.0, 4.0] })),
        edit(json!({ "do": "move_wall_end", "id": id(2), "end": "end", "to": [7.0, 4.0] })),
        to(4.0, 2.0),
    ])
    .unwrap();
    let moved = space(&s, 9);
    assert!(moved.size() > ROOM + 1.0, "{}", moved.size());
    assert_eq!(moved.settings.name, "Hall");
    assert!(near(moved.label[0], label[0] + 3.0) && near(moved.label[1], label[1] + 1.0));
    assert!(refused(&mut s, to(3.0, 2.0)).contains("Click inside a room"));
    s.apply(&[to(20.0, 2.0)]).unwrap();
    assert_eq!(space(&s, 9).area, None);
}

#[test]
fn dragging_its_label_moves_only_that() {
    let mut s = hall();
    let before = space(&s, 9).clone();
    s.apply(&[edit(
        json!({ "do": "move_space_label", "id": id(9), "to": [2.0, 3.0] }),
    )])
    .unwrap();
    let after = space(&s, 9).clone();
    assert_eq!(after.label, [2.0, 3.0]);
    assert_eq!(
        Space {
            label: before.label,
            ..after
        },
        before
    );
}

#[test]
fn moving_it_to_another_room_fills_that() {
    let mut s = hall();
    let by = json!({ "kind": "move", "by": [3.0, 0.5, 0.0] });
    s.apply(&[
        edit(json!({ "do": "transform", "ids": [id(9)], "by": by })),
        update(),
    ])
    .unwrap();
    let moved = space(&s, 9);
    assert_eq!(moved.point, Some([4.0, 1.5]));
    assert!(near(moved.size(), ROOM));
    assert!(
        moved
            .area
            .as_ref()
            .unwrap()
            .boundary
            .iter()
            .all(|p| p[0] > 3.0)
    );
}

#[test]
fn a_house_that_turns_keeps_its_spaces() {
    let mut s = hall();
    let ids: Vec<_> = [1, 2, 3, 4, 5, 9].map(id).to_vec();
    let by = json!({ "kind": "rotate", "centre": [1.0, 2.0], "angle": 30.0 });
    s.apply(&[
        edit(json!({ "do": "transform", "ids": ids, "by": by })),
        update(),
    ])
    .unwrap();
    assert!(near(space(&s, 9).size(), ROOM), "{}", space(&s, 9).size());
    assert_eq!(space(&s, 9).area.as_ref().unwrap().boundary.len(), 4);
}

#[test]
fn a_space_from_an_outline_has_its_corners() {
    let mut s = session();
    let corners = [[0.0, 0.0], [4.0, 0.0], [4.0, 3.0], [0.0, 3.0]];
    s.apply(&[add(9, &outline(&corners), &json!({}))]).unwrap();
    assert!(near(space(&s, 9).size(), 12.0));
    let shown = seen(&s, 9);
    assert_eq!(shown.handles.point, None);
    assert_eq!(shown.handles.corners[0].len(), 4);
    assert!(near(shown.handles.label[0], 2.0) && near(shown.handles.label[1], 1.5));

    let corner = |ring: usize, corner: usize| {
        edit(
            json!({ "do": "move_space_corner", "id": id(9), "ring": ring, "corner": corner,
                     "to": [5.0, 4.0] }),
        )
    };
    s.apply(&[corner(0, 2)]).unwrap();
    assert!(near(space(&s, 9).size(), 15.5), "{}", space(&s, 9).size());
    assert!(refused(&mut s, corner(0, 7)).contains("no such corner"));
    assert!(refused(&mut s, corner(1, 0)).contains("no such corner"));
    let point = edit(json!({ "do": "move_space_point", "id": id(9), "to": [1.0, 1.0] }));
    refused(&mut s, point);
    // Updating has nothing to find.
    let before = space(&s, 9).clone();
    s.apply(&[update()]).unwrap();
    assert_eq!(*space(&s, 9), before);
    // An outline that crosses itself.
    let bow = [[0.0, 0.0], [4.0, 3.0], [4.0, 0.0], [0.0, 3.0]];
    refused(&mut s, add(10, &outline(&bow), &json!({})));
}

#[test]
fn another_outline_keeps_the_rest() {
    let mut s = hall();
    let set = |place: Json| edit(json!({ "do": "set_space_outline", "id": id(9), "place": place }));
    s.apply(&[change(&json!({ "tag": "0.1", "height": 2.6 }))])
        .unwrap();
    let square = [[10.0, 0.0], [12.0, 0.0], [12.0, 2.0], [10.0, 2.0]];
    s.apply(&[set(outline(&square))]).unwrap();
    let own = space(&s, 9).clone();
    assert!(near(own.size(), 4.0) && near(own.volume(), 4.0 * 2.6));
    assert_eq!(
        (own.settings.name.as_str(), own.settings.tag.as_str()),
        ("Hall", "0.1")
    );
    assert!(own.point.is_none() && own.label[0] > 10.0 && own.label[0] < 12.0);
    s.apply(&[set(room([4.0, 2.0]))]).unwrap();
    assert!(near(space(&s, 9).size(), ROOM));
    refused(&mut s, set(room([3.0, 2.0])));
}

#[test]
fn settings_that_cannot_be_are_refused() {
    let mut s = hall();
    for (settings, says) in [
        (json!({ "area_type": "built" }), "cannot be changed"),
        (json!({ "height": 0.0 }), "more than zero"),
        (json!({ "height": -1.0 }), "more than zero"),
        (json!({ "style": "Nothing" }), "Nothing"),
        (json!({ "colour": "red" }), "no setting"),
        (json!({ "elevation": 1e300 }), "too far"),
    ] {
        let message = refused(&mut s, change(&settings));
        assert!(message.contains(says), "{message}");
    }
    let far = edit(json!({ "do": "move_space_label", "id": id(9), "to": [1e300, 0.0] }));
    refused(&mut s, far);
    let nobody = edit(json!({ "do": "update_spaces", "ids": [id(77)] }));
    assert!(refused(&mut s, nobody).contains("not in the model"));
    let wall = edit(json!({ "do": "change_spaces", "ids": [id(1)], "settings": {} }));
    refused(&mut s, wall);
}

#[test]
fn a_space_can_go_up_to_the_next_level_again() {
    let mut s = hall();
    let height = |s: &Session| space(s, 9).settings.height;
    // Without levels it is as high as a new one.
    s.apply(&[
        change(&json!({ "height": 2.6 })),
        change(&json!({ "height": null })),
    ])
    .unwrap();
    assert!(near(height(&s), 3.0));

    let list = LevelList::starting();
    let building = list.buildings[0].id;
    let add = json!({ "do": "add_level", "id": id(50), "building": building });
    let raise = json!({ "do": "change_level", "id": id(50), "elevation": 2.8, "linked": true });
    let list = [add, raise].into_iter().fold(list, |list, change| {
        list.apply(&serde_json::from_value(change).unwrap())
            .unwrap()
    });
    let automatic = |settings: Json| {
        edit(
            json!({ "do": "change_spaces", "ids": [id(9)], "settings": settings,
            "around": { "levels": list } }),
        )
    };
    s.apply(&[automatic(json!({ "height": null }))]).unwrap();
    assert!(near(height(&s), 2.8));
    // From where its floor goes with the same change.
    s.apply(&[automatic(json!({ "height": null, "elevation": 0.3 }))])
        .unwrap();
    assert!(near(height(&s), 2.5));
}

#[test]
fn styles_change_how_spaces_look() {
    let mut s = hall();
    let mut own = json!(s.model().space_styles[0]);
    own["name"] = json!("Own");
    own["text"] = json!("%<tag>% %<area>%\\nh = %<height>%, %<nothing>%\\n%<style.name>%");
    own["text_height"] = json!(0.3);
    s.apply(&[
        edit(json!({ "do": "add_space_style", "style": own })),
        change(&json!({ "style": "Own" })),
    ])
    .unwrap();
    assert_eq!(texts(&s, 9), ["9.99", "h = 3, %<nothing>%", "Own"]);
    let drawn = seen(&s, 9).drawn;
    assert!(drawn.border && !drawn.hatch_below_label);
    assert!(drawn.texts.iter().all(|t| t.height == 0.3));
    let heights: Vec<f64> = drawn.texts.iter().map(|t| t.at[1]).collect();
    assert!(near(heights[0] - heights[1], heights[1] - heights[2]) && heights[0] > heights[1]);

    for (what, value) in [
        ("text_height", json!(0.0)),
        ("text_height", json!(1e300)),
        ("name", json!(" ")),
        (
            "hatch",
            json!({ "pattern": "Solid", "scale": 0.0, "rotation": 0.0, "colour": null }),
        ),
        (
            "hatch",
            json!({ "pattern": "Solid", "scale": 1.0, "rotation": 0.0, "colour": "red" }),
        ),
    ] {
        let mut wrong = own.clone();
        wrong[what] = value;
        let edit = json!({ "do": "change_space_style", "name": "Own", "style": wrong });
        refused(&mut s, common::curtain::edit(edit));
    }
    let delete = json!({ "do": "delete_space_style", "name": "Own" });
    refused(&mut s, edit(delete.clone()));
    s.apply(&[change(&json!({ "style": "Default" })), edit(delete)])
        .unwrap();
    assert_eq!(s.model().space_styles.len(), 1);
}

#[test]
fn numbers_in_labels_are_written_like_those_of_the_file() {
    let mut s = hall();
    let mut own = json!(s.model().space_styles[0]);
    own["text"] = json!("%<perimeter>% %<area>% %<volume>%");
    s.apply(&[edit(
        json!({ "do": "change_space_style", "name": "Default", "style": own }),
    )])
    .unwrap();
    assert_eq!(texts(&s, 9), ["12.8 9.99 29.97"]);
    let millimetres = Format {
        decimals: 0,
        unit: 1000.0,
    };
    let changes = s.set_format(millimetres).unwrap();
    assert_eq!(changes.spaces.len(), 1);
    assert_eq!(texts(&s, 9), ["12800 9.99 29.97"]);
    assert!(s.set_format(millimetres).unwrap().spaces.is_empty());
    for wrong in [
        Format {
            decimals: 99,
            unit: 1.0,
        },
        Format {
            decimals: 2,
            unit: 0.0,
        },
        Format {
            decimals: 2,
            unit: f64::NAN,
        },
    ] {
        assert!(s.set_format(wrong).is_err());
    }
}

#[test]
fn another_unit_makes_it_larger() {
    let mut s = hall();
    let ids: Vec<_> = [1, 2, 3, 4, 5, 9].map(id).to_vec();
    let factor = |f: f64| edit(json!({ "do": "change_unit", "ids": ids, "factor": f }));
    let before = space(&s, 9).clone();
    s.apply(&[factor(10.0)]).unwrap();
    assert!(near(space(&s, 9).size(), ROOM * 100.0));
    let drawn = seen(&s, 9).drawn;
    assert!(near(drawn.texts[0].height, before.style.text_height * 10.0));
    assert!(near(drawn.hatch.scale, before.style.hatch.scale * 10.0));
    s.apply(&[factor(0.1)]).unwrap();
    assert_eq!(space(&s, 9).scale, 1.0);
    assert!(near(space(&s, 9).size(), ROOM));
}

#[test]
fn a_copy_and_a_restored_space_are_the_same() {
    let mut s = hall();
    s.apply(&[edit(json!({
        "do": "copy", "ids": [[id(9), id(10)]],
        "by": { "kind": "move", "by": [3.0, 0.0, 0.0] },
    }))])
    .unwrap();
    assert!(near(space(&s, 10).size(), ROOM));
    assert_eq!(space(&s, 10).settings, space(&s, 9).settings);

    let saved = space(&s, 9).clone();
    let text = serde_json::to_string(&saved).unwrap();
    assert_eq!(serde_json::from_str::<Space>(&text).unwrap(), saved);
    s.apply(&[Edit::Delete { ids: vec![id(9)] }]).unwrap();
    assert!(!s.model().spaces.contains_key(&id(9)));
    s.apply(&[edit(json!({ "do": "restore", "spaces": [saved] }))])
        .unwrap();
    assert_eq!(*space(&s, 9), saved);
}

#[test]
fn damaged_spaces_are_refused_and_do_not_crash() {
    let s = hall();
    let saved = json!(space(&s, 9));
    for (path, value) in [
        ("/version", json!(99)),
        ("/scale", json!(0.0)),
        ("/label", json!([1e300, 0.0])),
        ("/point", json!([1e300, 0.0])),
        ("/settings/height", json!(-1.0)),
        ("/area/boundary", json!([])),
        (
            "/area/boundary",
            json!([[0.0, 0.0], [1e300, 0.0], [0.0, 1.0]]),
        ),
        ("/style/text_height", json!(-1.0)),
        ("/point", Json::Null),
    ] {
        let mut damaged = saved.clone();
        *damaged.pointer_mut(path).unwrap() = value;
        if path == "/point" {
            damaged["area"] = Json::Null;
        }
        let mut other = session();
        let restore = json!({ "do": "restore", "spaces": [damaged] });
        let Ok(edit) = serde_json::from_value::<Edit>(restore) else {
            continue;
        };
        let answer = other.apply(&[edit]);
        assert!(answer.is_err(), "{path}");
    }
}

#[test]
fn a_preview_shows_the_room_and_changes_nothing() {
    let s = house();
    let preview = s.preview(&[add(9, &room([1.0, 1.0]), &json!({}))]).unwrap();
    assert_eq!(preview.objects.len(), 1);
    assert_eq!(preview.objects[0].lines[0].len(), 5);
    let drawn = preview.objects[0].space.as_ref().unwrap();
    assert_eq!(drawn.rings, preview.objects[0].lines);
    assert!(!drawn.hatch.pattern.is_empty() && !drawn.texts.is_empty());
    assert!(s.model().spaces.is_empty());
}

#[test]
fn a_space_style_can_name_a_rhino_annotation_style_and_one_without_keeps_the_older_version() {
    let mut s = hall();
    assert!(seen(&s, 9).drawn.annotation_style.is_none());
    let mut own = json!(s.model().space_styles[0]);
    assert!(own.get("annotation_style").is_none());
    own["name"] = json!("Noted");
    own["annotation_style"] = json!("Notes 2.5");
    s.apply(&[
        edit(json!({ "do": "add_space_style", "style": own })),
        change(&json!({ "style": "Noted" })),
    ])
    .unwrap();
    assert_eq!(
        seen(&s, 9).drawn.annotation_style.as_deref(),
        Some("Notes 2.5")
    );
}

#[test]
fn the_area_and_the_volume_of_the_starting_label_carry_the_unit_of_the_file() {
    let mut s = hall();
    assert_eq!(texts(&s, 9)[1], "Area: 9.99 m²");
    s.set_format(Format {
        decimals: 2,
        unit: 1.0 / 0.0254,
    })
    .unwrap();
    let label = texts(&s, 9);
    assert!(
        label[1].ends_with(" ft²") && label[4].ends_with(" ft³"),
        "{label:?}"
    );
}
