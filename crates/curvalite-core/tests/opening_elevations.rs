//! Opening elevations: which doors and windows share one, their references, what a drawing shows and when it is out of
//! date.

mod common;

use std::time::Instant;

use common::{add_door, add_wall, id, session};
use curvalite_core::drawing::DrawingPlan;
use curvalite_core::opening_elevation::{Elevation, LineKind, OpeningGroups};
use curvalite_core::plan::Point;
use curvalite_core::{Drawing, DrawingEdit, Edit, LevelList, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn set(n: u128, settings: Json) -> Edit {
    edit(json!({ "do": "change_doors", "ids": [id(n)], "settings": settings }))
}

fn add_window(n: u128, at: Point, style: &str) -> Edit {
    let settings = json!({ "style": style, "width": null, "height": null, "elevation": 0.9 });
    edit(
        json!({ "do": "add_door", "id": id(n), "kind": "window", "at": [at[0], at[1], 0.0], "settings": settings }),
    )
}

/// A long wall along x with what is given in it.
fn with(edits: Vec<Edit>) -> Session {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [60.0, 0.0])]).unwrap();
    s.apply(&edits).unwrap();
    s
}

fn groups(s: &Session, ids: &[u128]) -> OpeningGroups {
    let ids: Vec<_> = ids.iter().map(|n| id(*n)).collect();
    s.opening_groups(&ids)
}

fn references(g: &OpeningGroups) -> Vec<&str> {
    g.groups.iter().map(|g| g.reference.as_str()).collect()
}

fn make(s: &Session, openings: &[u128]) -> DrawingPlan {
    let new = json!({ "do": "new_opening_elevation", "openings": openings.iter().map(|n| id(*n)).collect::<Vec<_>>() });
    let new: DrawingEdit = serde_json::from_value(new).unwrap();
    s.drawing(&LevelList::starting(), None, Some(&new), None, true)
        .unwrap()
}

fn again(s: &Session, drawing: &Drawing) -> DrawingPlan {
    s.drawing(
        &LevelList::starting(),
        Some(drawing.clone()),
        None,
        None,
        false,
    )
    .unwrap()
}

fn lines(e: &Elevation, kind: LineKind) -> Vec<&Vec<Point>> {
    e.lines
        .iter()
        .filter(|l| l.kind == kind)
        .map(|l| &l.points)
        .collect()
}

#[test]
fn doors_that_are_the_same_share_a_drawing_and_get_a_reference() {
    let s = with(vec![
        add_door(2, [1.0, 0.0]),
        add_door(3, [3.0, 0.0]),
        add_door(4, [5.0, 0.0]),
        set(4, json!({ "width": 0.9 })),
        add_door(5, [7.0, 0.0]),
        set(5, json!({ "hinge": "end" })),
        add_door(6, [9.0, 0.0]),
        set(6, json!({ "elevation": 0.2 })),
        add_window(7, [11.0, 0.0], "One leaf"),
        add_window(8, [13.0, 0.0], "One leaf"),
    ]);
    // The wall is left out, and so is an id that is not in the model.
    let g = groups(&s, &[1, 2, 3, 4, 5, 6, 7, 8, 99]);
    assert_eq!(references(&g), ["D1", "D2", "D3", "D4", "W1"]);
    let shared: Vec<_> = g.groups.iter().map(|g| g.openings.len()).collect();
    assert_eq!(shared, [2, 1, 1, 1, 2]);
    let both = g.groups.iter().find(|g| g.openings.len() == 2).unwrap();
    assert_eq!(both.openings, [id(2), id(3)]);
    assert_eq!(both.untagged, both.openings);
    assert_eq!(g.without_tag.len(), 7);
}

#[test]
fn a_tag_that_is_there_stays_and_the_others_join_it() {
    let s = with(vec![
        add_door(2, [1.0, 0.0]),
        add_door(3, [3.0, 0.0]),
        add_door(4, [5.0, 0.0]),
        add_door(5, [7.0, 0.0]),
        set(5, json!({ "width": 0.9 })),
        set(2, json!({ "tag": " A10 " })),
        set(3, json!({ "tag": "A9" })),
        // D1 is taken by a door that is not chosen, so a new reference skips it.
        add_door(6, [9.0, 0.0]),
        set(6, json!({ "tag": "d1" })),
    ]);
    let g = groups(&s, &[2, 3, 4, 5]);
    // Doors that look alike but have other tags keep them, each in a drawing of its own. Natural order: A9 before A10.
    assert_eq!(references(&g), ["A9", "A10", "D2"]);
    assert_eq!(g.groups[0].openings, [id(3), id(4)]);
    assert_eq!(g.groups[0].untagged, [id(4)]);
    assert!(g.groups[1].untagged.is_empty());
}

#[test]
fn objects_that_a_tag_shows_already_get_none() {
    let mut s = with(vec![add_door(2, [1.0, 0.0]), add_door(3, [3.0, 0.0])]);
    s.apply(&[edit(
        json!({ "do": "add_tag", "id": id(50), "element": id(2), "settings": {} }),
    )])
    .unwrap();
    let opening =
        json!({ "do": "add_door", "id": id(4), "kind": "opening", "at": [5.0, 0.0, 0.0] });
    s.apply(&[edit(opening)]).unwrap();
    let g = groups(&s, &[2, 3, 4]);
    // An opening has nothing to show from the front.
    assert_eq!(g.groups.len(), 1);
    assert_eq!(g.without_tag, [id(3)]);
}

#[test]
fn drawings_side_by_side_do_not_touch() {
    let s = with(vec![
        add_door(2, [1.0, 0.0]),
        add_door(3, [3.0, 0.0]),
        set(3, json!({ "width": 1.2 })),
        add_window(4, [6.0, 0.0], "Two leaves"),
    ]);
    let g = groups(&s, &[2, 3, 4]);
    let at: Vec<f64> = g.groups.iter().map(|g| g.at).collect();
    // The first starts at the line's start: its size on the left reaches past the door.
    assert!(at[0] > 0.35 + 0.3, "{at:?}");
    assert!(at[1] - at[0] > 0.35 + 0.6 + 0.5 + 0.3, "{at:?}");
    assert!(at[2] - at[1] > 0.8 + 0.6 + 0.5 + 0.3, "{at:?}");
}

#[test]
fn a_door_is_drawn_with_its_sizes_its_swing_and_its_reference() {
    let s = with(vec![
        add_door(2, [1.0, 0.0]),
        set(2, json!({ "tag": "D7" })),
    ]);
    let plan = make(&s, &[2]);
    let e = plan.elevation.as_ref().unwrap();
    assert!(plan.view.is_none() && plan.lost.is_none());
    assert_eq!(
        lines(e, LineKind::Cut),
        [&vec![
            [-0.35, 0.0],
            [0.35, 0.0],
            [0.35, 2.0],
            [-0.35, 2.0],
            [-0.35, 0.0]
        ]]
    );
    let texts: Vec<&str> = e.texts.iter().map(|t| t.text.as_str()).collect();
    assert_eq!(texts, ["0.7", "2"]);
    // The width above, the height on the left.
    assert!(e.texts[0].at[1] > 2.0 && e.texts[1].at[0] < -0.35);
    assert_eq!(e.reference.drawn.texts[0].text, "D7");
    assert!(e.reference.frame.origin[1] < 0.0);
    // It opens to the left of the wall, and its hinges are at the start of the wall: on the right seen from that side.
    let swing = lines(e, LineKind::Symbol);
    assert_eq!(swing.len(), 1);
    assert!(swing[0][1][0] > 0.0);
    let mut other = with(vec![add_door(2, [1.0, 0.0])]);
    other.apply(&[set(2, json!({ "hinge": "end" }))]).unwrap();
    let mirrored = make(&other, &[2]).elevation.unwrap();
    assert!(lines(&mirrored, LineKind::Symbol)[0][1][0] < 0.0);
    // Ten lines of sizes: two each, two lines that lead to them each, and a stroke at each end.
    assert_eq!(lines(e, LineKind::Dimension).len(), 10);
}

#[test]
fn a_window_shows_each_leaf_and_how_it_opens() {
    let s = with(vec![
        add_window(2, [2.0, 0.0], "Two leaves"),
        add_window(3, [5.0, 0.0], "Fixed pane"),
    ]);
    let two = make(&s, &[2]).elevation.unwrap();
    // The frame, and for each leaf its opening and its edge.
    assert_eq!(lines(&two, LineKind::Beyond).len(), 4);
    let swing = lines(&two, LineKind::Symbol);
    assert_eq!(swing.len(), 2);
    // The leaves open at their outer sides.
    assert!(swing[0][1][0] < swing[0][0][0] && swing[1][1][0] > swing[1][0][0]);
    let fixed = make(&s, &[3]).elevation.unwrap();
    assert!(lines(&fixed, LineKind::Symbol).is_empty());
    assert_eq!(lines(&fixed, LineKind::Beyond).len(), 1);
    let texts: Vec<&str> = fixed.texts.iter().map(|t| t.text.as_str()).collect();
    assert_eq!(texts, ["1.2", "1.35"]);
}

#[test]
fn a_drawing_is_out_of_date_after_its_door_changed_and_lost_without_any() {
    let mut s = with(vec![add_door(2, [1.0, 0.0]), add_door(3, [3.0, 0.0])]);
    let made = make(&s, &[2, 3]);
    assert!(made.elevation.as_ref().unwrap().is_current);
    let drawing = made.drawing;
    assert!(again(&s, &drawing).elevation.unwrap().is_current);
    // Moving it changes nothing that the drawing shows.
    s.apply(&[edit(
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "description": "Front" } }),
    )])
    .unwrap();
    assert!(again(&s, &drawing).elevation.unwrap().is_current);
    s.apply(&[set(2, json!({ "height": 2.2 }))]).unwrap();
    assert!(!again(&s, &drawing).elevation.unwrap().is_current);
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(2)] }))])
        .unwrap();
    // The next one is drawn now, and it was what the drawing showed.
    assert!(again(&s, &drawing).elevation.unwrap().is_current);
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(3)] }))])
        .unwrap();
    let gone = again(&s, &drawing);
    assert!(gone.elevation.is_none());
    assert!(gone.lost.unwrap().contains("not in the model any more"));
}

#[test]
fn a_saved_opening_elevation_is_read_again() {
    let s = with(vec![add_door(2, [1.0, 0.0])]);
    let made = make(&s, &[2]);
    let text = serde_json::to_string(&made.drawing).unwrap();
    assert!(text.contains("\"kind\":\"opening_elevation\""));
    let read: Drawing = serde_json::from_str(&text).unwrap();
    assert_eq!(read, made.drawing);
    // Plan drawings are saved as before, without a list of openings.
    let plan: Drawing = serde_json::from_value(
        json!({ "version": 1, "kind": "plan", "area": [[0.0, 0.0], [1.0, 1.0]] }),
    )
    .unwrap();
    assert!(!serde_json::to_string(&plan).unwrap().contains("openings"));
}

/// 50 doors and 50 windows of 6 kinds: grouping them and making their drawings.
#[test]
fn many_doors_and_windows_are_grouped_quickly() {
    let mut edits = Vec::new();
    for n in 0..50u32 {
        let x = 0.5 + f64::from(n) * 1.2;
        let door = 100 + u128::from(n);
        edits.push(add_door(door, [x, 0.0]));
        let width = [0.7, 0.8, 0.9][n as usize % 3];
        edits.push(set(door, json!({ "width": width })));
    }
    let mut s = with(edits);
    s.apply(&[add_wall(2, [0.0, 5.0], [60.0, 5.0])]).unwrap();
    let styles = ["One leaf", "Two leaves", "Fixed pane"];
    let windows: Vec<Edit> = (0..50u32)
        .map(|n| {
            add_window(
                200 + u128::from(n),
                [0.8 + f64::from(n) * 1.2, 5.0],
                styles[n as usize % 3],
            )
        })
        .collect();
    s.apply(&windows).unwrap();
    let all: Vec<u128> = (100..150).chain(200..250).collect();
    let start = Instant::now();
    let g = groups(&s, &all);
    for group in &g.groups {
        let openings: Vec<u128> = group.openings.iter().map(|i| i.as_u128()).collect();
        assert!(make(&s, &openings).elevation.is_some());
    }
    let took = start.elapsed();
    assert_eq!(references(&g), ["D1", "D2", "D3", "W1", "W2", "W3"]);
    println!("50 doors and 50 windows of 6 kinds: {took:?}");
    assert!(took.as_millis() < 500, "{took:?}");
}

fn restyled(s: &Session, drawing: &Drawing, style: &str) -> DrawingPlan {
    let change: DrawingEdit =
        serde_json::from_value(json!({ "do": "change", "settings": { "style": style } })).unwrap();
    s.drawing(
        &LevelList::starting(),
        Some(drawing.clone()),
        Some(&change),
        None,
        false,
    )
    .unwrap()
}

#[test]
fn a_new_file_has_two_styles_of_opening_elevations() {
    let s = session();
    let names: Vec<_> = s
        .model()
        .opening_elevation_styles
        .iter()
        .map(|s| s.name.as_str())
        .collect();
    assert_eq!(names, ["Standard", "Large text"]);
}

#[test]
fn the_style_of_a_drawing_gives_its_letters_and_its_lines() {
    let mut s = with(vec![add_door(2, [1.0, 0.0])]);
    let plan = make(&s, &[2]);
    let own = json!({ "name": "Red", "text_height": 0.2, "symbol_colour": "#ff0000", "symbol_width": 0.35 });
    s.apply(&[edit(
        json!({ "do": "add_opening_elevation_style", "style": own }),
    )])
    .unwrap();
    let before = plan.elevation.clone().unwrap();
    assert!(before.lines.iter().all(|l| l.colour.is_none()));
    let drawing = plan.drawing.clone();
    let now = restyled(&s, &drawing, "Red");
    let e = now.elevation.unwrap();
    let signs: Vec<_> = e
        .lines
        .iter()
        .filter(|l| l.kind == LineKind::Symbol)
        .collect();
    assert!(!signs.is_empty());
    assert!(
        signs
            .iter()
            .all(|l| l.colour.as_deref() == Some("#ff0000") && l.width == Some(0.35))
    );
    // The letters of the sizes are larger, and the drawing is not what it was made from.
    assert!(e.texts[0].height > before.texts[0].height * 1.9);
    assert!(!e.is_current);
}

#[test]
fn a_style_that_is_gone_leaves_the_drawing_with_the_first_one() {
    let mut s = with(vec![add_door(2, [1.0, 0.0])]);
    let drawing = make(&s, &[2]).drawing;
    let e = restyled(&s, &drawing, "Not there").elevation.unwrap();
    assert!(e.lines.iter().all(|l| l.colour.is_none()));
    let bad = json!({ "name": "Bad", "cut_colour": "red" });
    let error = s
        .apply(&[edit(
            json!({ "do": "add_opening_elevation_style", "style": bad }),
        )])
        .map(|_| ())
        .expect_err("refused");
    assert!(error.0.contains("#1a2b3c"), "{}", error.0);
}

#[test]
fn the_styles_of_opening_elevations_are_changed_and_deleted_like_others() {
    let mut s = session();
    let large = json!({ "name": "Large text", "text_height": 0.2 });
    s.apply(&[edit(
        json!({ "do": "change_opening_elevation_style", "name": "Large text", "style": large }),
    )])
    .unwrap();
    assert_eq!(s.model().opening_elevation_styles[1].text_height, 0.2);
    s.apply(&[edit(
        json!({ "do": "delete_opening_elevation_style", "name": "Large text" }),
    )])
    .unwrap();
    assert_eq!(s.model().opening_elevation_styles.len(), 1);
    let first = edit(json!({ "do": "delete_opening_elevation_style", "name": "Standard" }));
    assert!(s.apply(&[first]).is_err());
}

#[test]
fn a_window_with_a_shape_has_that_outline_in_its_drawing() {
    let corners = [
        [1.0, 0.0, 1.0],
        [2.4, 0.0, 1.0],
        [2.4, 0.0, 2.0],
        [1.7, 0.0, 2.5],
        [1.0, 0.0, 2.0],
    ];
    let from_curve = edit(
        json!({ "do": "add_door_from_curve", "id": id(2), "kind": "window",
        "corners": corners, "settings": { "style": "One leaf", "width": null, "height": null } }),
    );
    let s = with(vec![from_curve]);
    let e = make(&s, &[2]).elevation.unwrap();
    let outside = lines(&e, LineKind::Cut);
    // Five corners, and the first again to close it.
    assert_eq!(outside[0].len(), 6);
}
