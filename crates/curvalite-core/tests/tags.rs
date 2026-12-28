//! Tags: where they go, how they follow their objects, and what they show.

mod common;

use common::curtain::edit;
use common::space::{near, room, walls};
use common::*;
use curvalite_core::placeholder::Format;
use curvalite_core::saved::Saved;
use curvalite_core::tag_view::ChangedTag;
use curvalite_core::{Edit, LevelList, Session, Tag};
use serde_json::{Value as Json, json};

const TAG: u128 = 50;

/// A wall along x with a door in its middle that has the mark D3.
fn door_in_wall() -> Session {
    let mut s = session();
    let mark = json!({ "do": "change_doors", "ids": [id(2)], "settings": { "tag": "D3" } });
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        add_door(2, [3.0, 0.0]),
        edit(mark),
    ])
    .unwrap();
    s
}

/// The same with a tag on the door.
fn tagged() -> Session {
    let mut s = door_in_wall();
    s.apply(&[add(TAG, 2, &json!({}))]).unwrap();
    s
}

fn add(n: u128, element: u128, settings: &Json) -> Edit {
    edit(json!({ "do": "add_tag", "id": id(n), "element": id(element), "settings": settings }))
}

fn change(settings: &Json) -> Edit {
    edit(json!({ "do": "change_tags", "ids": [id(TAG)], "settings": settings }))
}

fn transform(ids: &[u128], by: &Json) -> Edit {
    let ids: Vec<_> = ids.iter().map(|n| id(*n)).collect();
    edit(json!({ "do": "transform", "ids": ids, "by": by }))
}

fn shift(by: [f64; 3]) -> Json {
    json!({ "kind": "move", "by": by })
}

fn tag(s: &Session, n: u128) -> &Tag {
    &s.model().tags[&id(n)]
}

fn at(s: &Session, n: u128) -> [f64; 3] {
    tag(s, n).point
}

fn seen(s: &Session, n: u128) -> ChangedTag {
    s.shapes(&[id(n)]).unwrap().tags.remove(0)
}

/// What a tag says, line by line.
fn says(s: &Session, n: u128) -> Vec<String> {
    let texts = seen(s, n).drawn.texts;
    texts.into_iter().map(|t| t.text).collect()
}

/// What this text shows for an object.
fn shows(s: &mut Session, element: u128, text: &str) -> String {
    s.apply(&[add(77, element, &json!({ "text": text }))])
        .unwrap();
    let said = says(s, 77).join("|");
    s.apply(&[Edit::Delete { ids: vec![id(77)] }]).unwrap();
    said
}

fn assert_at(found: [f64; 3], expected: [f64; 3]) {
    let same = found
        .iter()
        .zip(expected)
        .all(|(a, b)| (a - b).abs() < 1e-9);
    assert!(same, "{found:?} is not {expected:?}");
}

fn plus(a: [f64; 3], b: [f64; 3]) -> [f64; 3] {
    [a[0] + b[0], a[1] + b[1], a[2] + b[2]]
}

/// Everything, as a file has it.
fn saved(s: &Session) -> Saved {
    let m = s.model();
    let file = json!({
        "walls": m.walls.values().collect::<Vec<_>>(),
        "doors": m.doors.values().collect::<Vec<_>>(),
        "tags": m.tags.values().collect::<Vec<_>>(),
    });
    serde_json::from_str(&file.to_string()).unwrap()
}

fn opened(file: Saved) -> Session {
    let mut s = session();
    s.load_all(&Edit::Restore(Box::new(file))).unwrap();
    s
}

fn refused(s: &mut Session, edit: Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(&[edit]).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

#[test]
fn a_new_tag_lies_beside_its_object() {
    let s = tagged();
    let [x, y, z] = at(&s, TAG);
    assert!(near(x, 3.0) && near(z, 0.0));
    // The door opens to the left of the wall, so the tag is on the other side, clear of the wall.
    assert!(y < -0.15 - 0.15 && y > -1.0, "{y}");
    assert_eq!(says(&s, TAG), ["D3"]);
    assert_eq!(tag(&s, TAG).settings.text, None);
}

#[test]
fn more_tags_of_one_object_do_not_lie_on_each_other() {
    let mut s = tagged();
    s.apply(&[add(51, 2, &json!({})), add(52, 2, &json!({}))])
        .unwrap();
    let ys = [TAG, 51, 52].map(|n| at(&s, n)[1]);
    assert!(
        ys[1] < ys[0] - 0.15 && ys[2] < ys[1] - 0.15 || ys[1] > ys[0],
        "{ys:?}"
    );
    assert!((ys[0] - ys[2]).abs() > 0.15 && (ys[1] - ys[2]).abs() > 0.15);
}

/// A wall that runs up has its tags beside each other, where the width of their texts counts.
#[test]
fn a_tag_with_a_long_text_is_clear_of_its_object_and_its_other_tags() {
    let mut s = door_in_wall();
    let wall = json!({ "do": "add_wall", "id": id(3), "start": [20.0, 0.0], "end": [20.0, 6.0],
        "settings": { "name": "The wall between the hall and the garden" } });
    let long = json!({ "text": "%<name>%" });
    s.apply(&[
        edit(wall),
        add(51, 3, &json!({ "text": "A" })),
        add(52, 3, &long),
        add(53, 3, &long),
    ])
    .unwrap();
    // The wall's tags stand on its left, so they stack towards x smaller.
    let mut free = 19.85;
    for n in [51, 52, 53] {
        // A letter is at least half as wide as it is high.
        let half = says(&s, n)[0].len() as f64 * 0.15 * 0.5 / 2.0;
        let x = at(&s, n)[0];
        assert!(
            x + half < free,
            "{n} at {x}, half as wide as {half}, before {free}"
        );
        free = x - half;
    }
}

/// About the box of a tag with its frame, smaller than it really is: its middle, and half its size along x and y. The
/// frame is at least half a letter away from the text.
fn letters(s: &Session, n: u128) -> ([f64; 2], [f64; 2]) {
    let seen = seen(s, n);
    let height = seen.drawn.height;
    let widest = seen
        .drawn
        .texts
        .iter()
        .map(|t| t.text.chars().count())
        .max()
        .unwrap_or(0);
    let along = (widest as f64 * 0.5 + 1.0) * height / 2.0;
    let across = (seen.drawn.texts.len() as f64 + 1.0) * height / 2.0;
    let [x, y] = seen.frame.x_axis;
    let half = [
        (x * along).abs() + (y * across).abs(),
        (y * along).abs() + (x * across).abs(),
    ];
    ([seen.frame.origin[0], seen.frame.origin[1]], half)
}

fn overlap(s: &Session, a: u128, b: u128) -> bool {
    let ((at, half), (other, its)) = (letters(s, a), letters(s, b));
    (0..2).all(|i| (at[i] - other[i]).abs() < half[i] + its[i])
}

/// A tag keeps clear of every tag nearby, and slides along its object when the place beside it is taken.
#[test]
fn a_new_tag_keeps_clear_of_the_tags_of_other_objects() {
    let mut s = session();
    let mark = json!({ "do": "change_doors", "ids": [id(4)], "settings": { "tag": "D2" } });
    let along = json!({ "orientation": "aligned", "text": "%<style.name>%, %<length>% m" });
    s.apply(&[
        add_wall(3, [5.0, 0.0], [5.0, 6.0]),
        add_door(4, [5.0, 3.0]),
        edit(mark),
    ])
    .unwrap();
    s.apply(&[add(51, 4, &json!({})), add(52, 3, &along)])
        .unwrap();
    assert!(
        !overlap(&s, 51, 52),
        "{:?} and {:?}",
        letters(&s, 51),
        letters(&s, 52)
    );
    let [x, y, _] = at(&s, 52);
    assert!(
        x > 4.0 && x < 4.85,
        "still beside the wall, on its left: {x}"
    );
    assert!((0.0..=6.0).contains(&y), "along the wall: {y}");
    // Where there is room, it stays in the middle.
    s.apply(&[add(53, 3, &along)]).unwrap();
    let mut free = session();
    free.apply(&[add_wall(3, [5.0, 0.0], [5.0, 6.0]), add(53, 3, &along)])
        .unwrap();
    assert!((at(&free, 53)[1] - 3.0).abs() < 1e-9);
}

#[test]
fn a_tag_can_get_its_place_and_lies_on_the_floor() {
    let mut s = door_in_wall();
    let levels = LevelList::starting();
    let raised = json!({ "do": "change_walls", "ids": [id(1)], "settings": { "elevation": 0.4 } });
    let add = json!({ "do": "add_tag", "id": id(TAG), "element": id(1), "at": [9.0, 8.0], "levels": levels });
    s.apply(&[edit(raised), edit(add)]).unwrap();
    assert_at(at(&s, TAG), [9.0, 8.0, 0.0]);
}

#[test]
fn a_tag_follows_its_object() {
    for (ids, by) in [(vec![1], [1.0, 2.0, 0.5]), (vec![1, 2], [1.0, 2.0, 0.5])] {
        let mut s = tagged();
        let old = at(&s, TAG);
        s.apply(&[transform(&ids, &shift(by))]).unwrap();
        assert_at(at(&s, TAG), plus(old, by));
    }
    // Only the door: it slides along its wall.
    let mut s = tagged();
    let old = at(&s, TAG);
    let c = s
        .apply(&[transform(&[2], &shift([1.0, 0.0, 0.0]))])
        .unwrap();
    assert_at(at(&s, TAG), plus(old, [1.0, 0.0, 0.0]));
    assert_eq!(c.tags.len(), 1);
    assert!(!c.tags[0].shape_changed, "only its place is another");
}

#[test]
fn a_tag_that_is_moved_together_with_its_object_moves_once() {
    for ids in [vec![1, 2, TAG], vec![TAG, 1], vec![2, TAG]] {
        let mut s = tagged();
        let old = at(&s, TAG);
        s.apply(&[transform(&ids, &shift([1.0, 0.0, 0.0]))])
            .unwrap();
        assert_at(at(&s, TAG), plus(old, [1.0, 0.0, 0.0]));
    }
}

#[test]
fn a_tag_keeps_the_place_that_the_user_gives_it() {
    let mut s = tagged();
    s.apply(&[transform(&[TAG], &shift([0.5, -1.0, 0.0]))])
        .unwrap();
    let own = at(&s, TAG);
    s.apply(&[transform(&[1], &shift([2.0, 0.0, 0.0]))])
        .unwrap();
    assert_at(at(&s, TAG), plus(own, [2.0, 0.0, 0.0]));
    s.apply(&[change(&json!({ "position": [7.0, 8.0, 0.0] }))])
        .unwrap();
    assert_at(at(&s, TAG), [7.0, 8.0, 0.0]);
}

#[test]
fn a_tag_turns_and_mirrors_with_its_object() {
    let quarter = json!({ "kind": "rotate", "centre": [0.0, 0.0], "angle": 90.0 });
    let mut s = tagged();
    let [x, y, _] = at(&s, TAG);
    s.apply(&[transform(&[1], &quarter)]).unwrap();
    assert_at(at(&s, TAG), [-y, x, 0.0]);

    let mirror = json!({ "kind": "mirror", "point": [0.0, 1.0], "direction": [1.0, 0.0] });
    let mut s = tagged();
    s.apply(&[transform(&[1], &mirror)]).unwrap();
    assert_at(at(&s, TAG), [x, 2.0 - y, 0.0]);
}

#[test]
fn a_tag_follows_when_its_object_gets_another_shape() {
    let mut s = tagged();
    let old = at(&s, TAG);
    // The wall turns around its start, and the door with it.
    let end = json!({ "do": "move_wall_end", "id": id(1), "end": "end", "to": [0.0, 6.0] });
    s.apply(&[edit(end)]).unwrap();
    assert_at(at(&s, TAG), [-old[1], old[0], 0.0]);
    // Higher: the tag keeps its distance.
    let up = json!({ "do": "change_walls", "ids": [id(1)], "settings": { "elevation": 3.0 } });
    s.apply(&[edit(up)]).unwrap();
    assert_at(at(&s, TAG), [-old[1], old[0], 3.0]);
}

#[test]
fn a_scaled_object_does_not_scale_the_distance_of_its_tag() {
    let mut s = tagged();
    let (old, door_at) = (at(&s, TAG), door(&s, 2).point[0]);
    let by = json!({ "kind": "scale", "centre": [0.0, 0.0, 0.0], "direction": [1.0, 0.0, 0.0], "factor": 2.0 });
    s.apply(&[transform(&[1], &by)]).unwrap();
    let by = door(&s, 2).point[0] - door_at;
    assert!(by > 1.0);
    assert_at(at(&s, TAG), plus(old, [by, 0.0, 0.0]));
}

#[test]
fn a_fixed_tag_stays() {
    let mut s = tagged();
    s.apply(&[change(&json!({ "fixed_position": true }))])
        .unwrap();
    let old = at(&s, TAG);
    s.apply(&[transform(&[1], &shift([1.0, 2.0, 3.0]))])
        .unwrap();
    assert_at(at(&s, TAG), old);
    // The user can still move it.
    s.apply(&[transform(&[TAG], &shift([1.0, 0.0, 0.0]))])
        .unwrap();
    assert_at(at(&s, TAG), plus(old, [1.0, 0.0, 0.0]));
}

#[test]
fn a_tag_goes_with_its_object_and_comes_back() {
    for deleted in [1, 2] {
        let mut s = tagged();
        let before = saved(&s);
        let c = s
            .apply(&[Edit::Delete {
                ids: vec![id(deleted)],
            }])
            .unwrap();
        assert!(c.removed.contains(&id(TAG)));
        assert!(s.model().tags.is_empty());
        // Undo.
        s.apply(&[Edit::Restore(Box::new(before.clone()))]).unwrap();
        assert_eq!(saved(&s), before);
    }
    // Its tag alone.
    let mut s = tagged();
    s.apply(&[Edit::Delete { ids: vec![id(TAG)] }]).unwrap();
    assert_eq!((s.model().tags.len(), s.model().doors.len()), (0, 1));
    // The same after saving and opening.
    let mut s = opened(saved(&tagged()));
    s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    assert!(s.model().tags.is_empty());
}

fn copy(pairs: &[(u128, u128)], by: [f64; 3]) -> Edit {
    let ids: Vec<_> = pairs.iter().map(|(a, b)| (id(*a), id(*b))).collect();
    edit(json!({ "do": "copy", "ids": ids, "by": shift(by) }))
}

#[test]
fn a_copied_tag_belongs_to_the_copy_of_its_object() {
    for mut s in [tagged(), opened(saved(&tagged()))] {
        let old = at(&s, TAG);
        s.apply(&[copy(&[(TAG, 60), (1, 11), (2, 12)], [0.0, 9.0, 0.0])])
            .unwrap();
        assert_eq!(tag(&s, 60).element, id(12));
        assert_at(at(&s, 60), plus(old, [0.0, 9.0, 0.0]));
        assert_eq!(tag(&s, TAG).element, id(2));
        assert_at(at(&s, TAG), old);
        // Each shows its own object, and only follows that one.
        let mark = json!({ "do": "change_doors", "ids": [id(12)], "settings": { "tag": "D4" } });
        s.apply(&[edit(mark), transform(&[11], &shift([1.0, 0.0, 0.0]))])
            .unwrap();
        assert_eq!(
            (says(&s, TAG), says(&s, 60)),
            (vec!["D3".into()], vec!["D4".into()])
        );
        assert_at(at(&s, TAG), old);
        assert_at(at(&s, 60), plus(old, [1.0, 9.0, 0.0]));
    }
}

#[test]
fn a_tag_copied_alone_stays_with_its_object() {
    let mut s = tagged();
    let old = at(&s, TAG);
    s.apply(&[copy(&[(TAG, 60)], [0.0, 1.0, 0.0])]).unwrap();
    assert_eq!(tag(&s, 60).element, id(2));
    assert_at(at(&s, 60), plus(old, [0.0, 1.0, 0.0]));
    // An object copied without its tag has none.
    s.apply(&[copy(&[(1, 11), (2, 12)], [0.0, 9.0, 0.0])])
        .unwrap();
    assert_eq!(s.model().tags.len(), 2);
}

#[test]
fn a_door_that_jumps_to_another_wall_takes_its_tag() {
    let mut s = tagged();
    s.apply(&[add_wall(3, [9.0, 6.0], [9.0, 0.0])]).unwrap();
    let away = at(&s, TAG)[1].abs();
    s.apply(&[transform(&[2], &shift([6.0, 3.0, 0.0]))])
        .unwrap();
    assert_eq!(door(&s, 2).host.unwrap().wall, id(3));
    let [x, y, _] = at(&s, TAG);
    assert!(near((x - 9.0).abs(), away) && near(y, 3.0), "{x} {y}");
}

#[test]
fn a_tag_shows_what_its_object_has() {
    let mut s = door_in_wall();
    let door = &s.model().doors[&id(2)];
    let (width, height) = door.size();
    let style = door.settings.style.clone();
    let expected = format!("D3|{width} x {height}|{style}");
    let text = "%<tag>%\\n%<element.width>% x %<height>%\\n%<element.style.name>%";
    assert_eq!(shows(&mut s, 2, text), expected);
    let wall = "%<length>%|%<height>%|%<element.layerThicknesses[0]>%|%<layerTopOffsets[0]>%|%<layerBottomOffsets[0]>%";
    assert_eq!(shows(&mut s, 1, wall), "6|2.7|0.3|0|0");
    assert_eq!(shows(&mut s, 1, "[%<layerThicknesses[9]>%]"), "[]");
}

#[test]
fn a_value_that_an_object_does_not_have_shows_nothing() {
    let mut s = door_in_wall();
    for (element, value) in [
        (1, "profile.width"),
        (1, "width"),
        (1, "area"),
        (1, "tag"),
        (1, "description"),
        (2, "length"),
        (2, "volume"),
        (2, "layerThicknesses[0]"),
        (2, "element.profile.height"),
    ] {
        assert_eq!(
            shows(&mut s, element, &format!("[%<{value}>%]")),
            "[]",
            "{value}"
        );
    }
    assert!(shows(&mut s, 1, "%<width>%").is_empty());
}

/// A code that is not a value is refused with a message that names it, instead of being shown as typed.
#[test]
fn a_code_that_is_not_a_value_is_refused_with_a_message() {
    let mut s = door_in_wall();
    let err = s
        .apply(&[add(78, 1, &json!({ "text": "W %<colour>%" }))])
        .unwrap_err();
    assert!(err.to_string().contains("%<colour>%"), "{err}");
    assert!(err.to_string().contains("width"), "{err}");
    // The names that do exist still work, with the layer numbers.
    s.apply(&[add(
        79,
        2,
        &json!({ "text": "%<element.layerThicknesses[0]>% %<layerBottomOffsets[12]>%" }),
    )])
    .unwrap();
}

#[test]
fn every_kind_of_object_can_have_a_tag() {
    let mut s = session();
    let square = json!([[0.0, 0.0], [2.0, 0.0], [2.0, 3.0], [0.0, 3.0]]);
    let mut edits = walls(1, [0.0, 10.0], [6.0, 14.0]);
    edits.extend([
        edit(json!({ "do": "add_slab", "id": id(10), "settings": {},
            "outline": { "kind": "area", "area": { "boundary": square, "holes": [] } } })),
        edit(
            json!({ "do": "add_member", "id": id(11), "kind": "column", "start": [0.0, 0.0, 0.0],
            "settings": { "height": 3.0 } }),
        ),
        edit(
            json!({ "do": "add_member", "id": id(12), "kind": "beam", "start": [0.0, 0.0, 0.0],
            "end": [4.0, 0.0, 0.0], "settings": {} }),
        ),
        edit(
            json!({ "do": "add_stair", "id": id(13), "start": [0.0, 0.0, 0.0],
            "towards": [5.0, 0.0], "settings": { "height": 2.8 } }),
        ),
        edit(json!({ "do": "add_railing", "id": id(14), "settings": {},
            "points": [[0.0, 0.0, 0.0], [4.0, 0.0, 0.0]] })),
        common::curtain::curtain(15, [0.0, 0.0], [5.0, 0.0], &json!({ "height": 3.0 })),
        common::space::add(16, &room([1.0, 11.0]), &json!({ "name": "Hall" })),
        edit(
            json!({ "do": "add_section", "id": id(17), "start": [0.0, 0.0], "end": [7.0, 0.0],
            "towards": [3.0, 2.0] }),
        ),
    ]);
    s.apply(&edits).unwrap();
    let mut seen = |n, text: &str| shows(&mut s, n, text);
    let volume = seen(10, "%<volume>%");
    assert!(seen(10, "%<area>%").starts_with('6') && !volume.is_empty() && volume != "0");
    let profile = seen(11, "%<profile.width>%x%<profile.height>%");
    assert!(profile.len() > 3, "{profile}");
    assert_eq!(seen(11, "%<height>%"), "3");
    assert_eq!(seen(12, "%<length>% %<height>%"), "4");
    assert_eq!(seen(13, "%<height>%"), "2.8");
    assert_eq!(seen(14, "%<length>%"), "4");
    assert_eq!(seen(15, "%<length>%x%<height>%=%<area>%"), "5x3=15");
    assert_eq!(seen(16, "%<name>%"), "Hall");
    assert_eq!(seen(17, "%<length>%"), "7");
    for n in [11, 12, 13, 14, 15, 16] {
        assert!(!seen(n, "%<volume>%").is_empty(), "{n}");
    }
}

#[test]
fn a_tag_changes_when_its_object_does() {
    let mut s = tagged();
    let mark = json!({ "do": "change_doors", "ids": [id(2)], "settings": { "tag": "D9" } });
    let preview = s.preview(&[edit(mark.clone())]).unwrap();
    let tag = preview.objects.iter().find(|o| o.id == id(TAG)).unwrap();
    assert_eq!(tag.labels[0].drawn.texts[0].text, "D9");
    let c = s.apply(&[edit(mark)]).unwrap();
    assert_eq!(c.tags.len(), 1);
    assert!(c.tags[0].shape_changed && c.tags[0].drawn.texts[0].text == "D9");
    // What the tag does not show leaves it alone.
    let name = json!({ "do": "change_doors", "ids": [id(2)], "settings": { "name": "Front" } });
    assert!(s.apply(&[edit(name)]).unwrap().tags.is_empty());
    // Another way to write numbers.
    s.apply(&[change(&json!({ "text": "%<width>%" }))]).unwrap();
    let c = s
        .set_format(Format {
            decimals: 0,
            ..Format::default()
        })
        .unwrap();
    assert_eq!(c.tags.len(), 1);
}

#[test]
fn a_tag_has_the_text_of_its_style_or_its_own() {
    let mut s = tagged();
    let style =
        json!({ "name": "Wide", "text": "W %<width>%", "text_height": 0.3, "frame": "hexagon" });
    s.apply(&[edit(json!({ "do": "add_tag_style", "style": style }))])
        .unwrap();
    s.apply(&[change(&json!({ "style": "Wide" }))]).unwrap();
    let drawn = seen(&s, TAG).drawn;
    assert!(drawn.texts[0].text.starts_with("W ") && near(drawn.height, 0.3));
    assert_eq!(json!(drawn.frame), "hexagon");

    s.apply(&[change(&json!({ "text": "Mine" }))]).unwrap();
    assert_eq!(says(&s, TAG), ["Mine"]);
    // The text of the style again, or none, is not one of its own.
    for text in [json!("W %<width>%"), json!(""), Json::Null] {
        s.apply(&[
            change(&json!({ "text": "Mine" })),
            change(&json!({ "text": text })),
        ])
        .unwrap();
        assert_eq!(tag(&s, TAG).settings.text, None);
    }
    let renamed = json!({ "name": "Narrow", "text": "N", "text_height": 0.2, "frame": "none" });
    s.apply(&[edit(
        json!({ "do": "change_tag_style", "name": "Wide", "style": renamed }),
    )])
    .unwrap();
    assert_eq!(tag(&s, TAG).settings.style, "Narrow");
    assert_eq!(says(&s, TAG), ["N"]);
    let delete = json!({ "do": "delete_tag_style", "name": "Narrow" });
    refused(&mut s, edit(delete));
}

#[test]
fn a_tag_can_run_along_its_object() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [-3.0, -4.0]),
        add(TAG, 1, &json!({ "orientation": "aligned" })),
    ])
    .unwrap();
    // It reads from the left, although the wall runs the other way.
    let axis = seen(&s, TAG).frame.x_axis;
    assert!(near(axis[0], 0.6) && near(axis[1], 0.8), "{axis:?}");
    for (orientation, x, y) in [("horizontal", 1.0, 0.0), ("vertical", 0.0, 1.0)] {
        s.apply(&[change(&json!({ "orientation": orientation }))])
            .unwrap();
        let axis = seen(&s, TAG).frame.x_axis;
        assert!(near(axis[0], x) && near(axis[1], y));
    }
}

#[test]
fn a_tag_survives_saving_and_opening() {
    let s = tagged();
    let mut again = opened(saved(&s));
    assert_eq!(tag(&again, TAG), tag(&s, TAG));
    assert_eq!(says(&again, TAG), ["D3"]);
    let old = at(&s, TAG);
    again
        .apply(&[transform(&[1], &shift([1.0, 0.0, 0.0]))])
        .unwrap();
    assert_at(at(&again, TAG), plus(old, [1.0, 0.0, 0.0]));
}

#[test]
fn another_unit_keeps_the_tag_where_and_as_large_as_it_is() {
    let mut s = tagged();
    let (old, height) = (at(&s, TAG), seen(&s, TAG).drawn.height);
    let unit = json!({ "do": "change_unit", "ids": [id(1), id(2), id(TAG)], "factor": 1000.0 });
    s.apply(&[edit(unit)]).unwrap();
    assert_at(at(&s, TAG), old.map(|v| v * 1000.0));
    assert!(near(seen(&s, TAG).drawn.height, height * 1000.0));
}

#[test]
fn a_tag_without_its_object_is_kept() {
    let mut file = saved(&tagged());
    file.doors.clear();
    let mut s = opened(file);
    assert!(says(&s, TAG).join("").is_empty());
    let old = at(&s, TAG);
    s.apply(&[transform(&[1], &shift([1.0, 0.0, 0.0]))])
        .unwrap();
    assert_at(at(&s, TAG), old);
    s.apply(&[change(&json!({ "text": "Still here" }))])
        .unwrap();
    assert_eq!(says(&s, TAG), ["Still here"]);
}

#[test]
fn what_cannot_be_is_refused() {
    let mut s = tagged();
    let style = |height: f64| {
        let style = json!({ "name": "A", "text": "", "text_height": height, "frame": "none" });
        edit(json!({ "do": "add_tag_style", "style": style }))
    };
    for (edit, says) in [
        (add(60, 99, &json!({})), "not in the model"),
        (add(60, TAG, &json!({})), "cannot have a tag"),
        (add(60, 2, &json!({ "style": "Nothing" })), "Nothing"),
        (
            change(&json!({ "position": [1.0, 2.0] })),
            "an X, a Y and a Z",
        ),
        (change(&json!({ "position": [1e300, 0.0, 0.0] })), "too far"),
        (change(&json!({ "colour": "red" })), "no setting"),
        (style(0.0), "text height"),
    ] {
        let message = refused(&mut s, edit);
        assert!(message.contains(says), "{message}");
    }
}

#[test]
fn damaged_tags_are_refused_and_do_not_crash() {
    let good = saved(&tagged());
    for spoil in [
        (|t: &mut Tag| t.version = 99) as fn(&mut Tag),
        |t| t.point[0] = 1e300,
        |t| t.scale = 0.0,
        |t| t.style.text_height = -1.0,
    ] {
        let mut file = good.clone();
        spoil(&mut file.tags[0]);
        let restore = Edit::Restore(Box::new(file));
        assert!(session().load_all(&restore).is_err());
    }
    // One that says it belongs to itself has nothing to follow or to show.
    let mut file = good;
    file.tags[0].element = id(TAG);
    let mut s = opened(file);
    s.apply(&[transform(&[TAG, 1], &shift([1.0, 0.0, 0.0]))])
        .unwrap();
    assert!(says(&s, TAG).join("").is_empty());
}

/// A tag can be framed by a block of the file. Its name goes with the drawing, and a block frame needs a name.
#[test]
fn a_tag_can_be_framed_by_a_block_of_the_file() {
    let mut s = tagged();
    let framed = json!({ "name": "Boxed", "text": "%<tag>%", "text_height": 0.2, "frame": "block", "block": "Frame A" });
    s.apply(&[edit(json!({ "do": "add_tag_style", "style": framed }))])
        .unwrap();
    s.apply(&[change(&json!({ "style": "Boxed" }))]).unwrap();
    let drawn = seen(&s, TAG).drawn;
    assert_eq!(json!(drawn.frame), "block");
    assert_eq!(drawn.block.as_deref(), Some("Frame A"));

    let no_name =
        json!({ "name": "Nameless", "text": "%<tag>%", "text_height": 0.2, "frame": "block" });
    let err = s
        .apply(&[edit(json!({ "do": "add_tag_style", "style": no_name }))])
        .unwrap_err();
    assert!(err.to_string().contains("block"), "{err}");
}

/// A tag style can name a font and line up its lines at the left or the right. Without them it is as before.
#[test]
fn a_tag_style_has_a_font_and_an_alignment() {
    let mut s = tagged();
    let before = seen(&s, TAG).drawn;
    assert_eq!(
        (before.font.clone(), json!(before.alignment)),
        (None, json!("centre"))
    );
    let styled = json!({
        "name": "Left", "text": "%<tag>%", "text_height": 0.2, "frame": "none", "font": "Courier New", "alignment": "left"
    });
    s.apply(&[edit(json!({ "do": "add_tag_style", "style": styled }))])
        .unwrap();
    s.apply(&[change(&json!({ "style": "Left" }))]).unwrap();
    let drawn = seen(&s, TAG).drawn;
    assert_eq!(drawn.font.as_deref(), Some("Courier New"));
    assert_eq!(json!(drawn.alignment), "left");
    // What is not chosen is not saved, so that older files and older versions read the style as they did.
    let plain = json!({ "name": "Plain", "text": "%<tag>%", "text_height": 0.2, "frame": "none" });
    let style: curvalite_core::tag::TagStyle = serde_json::from_value(plain).unwrap();
    let saved = json!(style);
    assert!(
        saved.get("font").is_none() && saved.get("alignment").is_none(),
        "{saved}"
    );
    let bad = json!({ "name": "Bad", "text": "x", "text_height": 0.2, "frame": "none", "alignment": "up" });
    assert!(serde_json::from_value::<curvalite_core::tag::TagStyle>(bad).is_err());
}

/// A tag style can name a Rhino annotation style, which the drawing layer reads for the font and the height of the letters.
#[test]
fn a_tag_style_can_name_a_rhino_annotation_style() {
    let mut s = tagged();
    assert_eq!(seen(&s, TAG).drawn.annotation_style, None);
    let styled = json!({
        "name": "Noted", "text": "%<tag>%", "text_height": 0.2, "frame": "none", "annotation_style": "Notes 2.5"
    });
    s.apply(&[edit(json!({ "do": "add_tag_style", "style": styled }))])
        .unwrap();
    s.apply(&[change(&json!({ "style": "Noted" }))]).unwrap();
    assert_eq!(
        seen(&s, TAG).drawn.annotation_style.as_deref(),
        Some("Notes 2.5")
    );
    let plain = json!({ "name": "Plain", "text": "%<tag>%", "text_height": 0.2, "frame": "none" });
    let style: curvalite_core::tag::TagStyle = serde_json::from_value(plain).unwrap();
    assert!(json!(style).get("annotation_style").is_none());
}

#[test]
fn a_tag_of_a_wall_stands_in_its_middle_500_out_from_its_left_face() {
    // The trial of 23 December 2026: a wall from 0,0 to 6000,0 has its tag on the +y side, and the same wall drawn back has it on -y.
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [6.0, 0.0]), add(TAG, 1, &json!({}))])
        .unwrap();
    let half = s.model().walls[&id(1)].thickness().unwrap() / 2.0;
    assert_at(at(&s, TAG), [3.0, half + 0.5, 0.0]);
    let mut back = session();
    back.apply(&[add_wall(1, [6.0, 4.0], [0.0, 4.0]), add(TAG, 1, &json!({}))])
        .unwrap();
    let half = back.model().walls[&id(1)].thickness().unwrap() / 2.0;
    assert_at(at(&back, TAG), [3.0, 4.0 - half - 0.5, 0.0]);
}

#[test]
fn a_tag_of_a_door_stands_in_its_middle_500_out_from_its_wall_away_from_its_swing() {
    // The trial: a door in a wall has its tag in the middle of the door, 500 out from the face, on the side away from where it opens.
    let s = tagged();
    let half = s.model().walls[&id(1)].thickness().unwrap() / 2.0;
    assert_at(at(&s, TAG), [3.0, -(half + 0.5), 0.0]);
}

#[test]
fn a_tag_of_a_window_stands_in_its_middle_500_out_from_its_wall_on_the_side_away_from_its_opening()
{
    // The window opens to the left, so its tag is on the right, 500 out from the face of its wall.
    let mut s = session();
    let window = json!({ "do": "add_door", "id": id(2), "kind": "window", "at": [3.0, 0.0, 0.0], "settings": { "style": "One leaf", "elevation": 0.9, "aperture": 25.0 } });
    s.apply(&[
        add_wall(1, [0.0, 0.0], [6.0, 0.0]),
        edit(window),
        add(TAG, 2, &json!({})),
    ])
    .unwrap();
    let half = s.model().walls[&id(1)].thickness().unwrap() / 2.0;
    let [x, y, _] = at(&s, TAG);
    assert!((x - 3.0).abs() < 1e-9, "{x}");
    assert!((y + (half + 0.5)).abs() < 1e-9, "{y}");
}

#[test]
fn a_tag_of_a_beam_stands_in_its_middle_500_out_from_its_axis_on_its_left() {
    // The trial of 23 December 2026: a beam from 20000,3000 to 25000,3000 has its tag at 22500, 3500, on the left.
    let mut s = session();
    let beam = json!({ "do": "add_member", "id": id(12), "kind": "beam", "start": [2.0, 0.0, 3.0], "end": [6.0, 0.0, 3.0] });
    s.apply(&[edit(beam), add(TAG, 12, &json!({}))]).unwrap();
    assert_at(at(&s, TAG), [4.0, 0.5, 3.0]);
}

#[test]
fn a_tag_of_a_column_stands_outside_its_face_on_its_own_right() {
    // The trial: a column at 20000,0 has its tag at 20000, -750, so half the column plus 500 mm on the right of its direction.
    let mut s = session();
    let column =
        json!({ "do": "add_member", "id": id(12), "kind": "column", "start": [5.0, 0.0, 0.0] });
    s.apply(&[edit(column), add(TAG, 12, &json!({}))]).unwrap();
    let [x, y, z] = at(&s, TAG);
    assert!((x - 5.0).abs() < 1e-9 && z.abs() < 1e-9, "{x}, {z}");
    assert!(
        y < -0.5 && y > -1.0,
        "500 mm out from the column's face on its right: {y}"
    );
}

#[test]
fn a_tag_of_a_slab_stands_500_beyond_its_low_edge_in_the_middle_of_its_box() {
    // The trial: a slab from 30000,0 to 34000,3000 has its tag at 32000, -500.
    let mut s = session();
    let boundary = [[30.0, 0.0], [34.0, 0.0], [34.0, 3.0], [30.0, 3.0]];
    let slab = json!({ "do": "add_slab", "id": id(12), "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } }, "settings": {} });
    s.apply(&[edit(slab), add(TAG, 12, &json!({}))]).unwrap();
    assert_at(at(&s, TAG), [32.0, -0.5, 0.0]);
}

#[test]
fn a_tag_of_a_roof_stands_500_beyond_its_low_edge_at_its_top() {
    // As the slab: a roof from 30000,0 to 34000,3000 at elevation 3000 has its tag at 32000, -500, at the top of the roof.
    let mut s = session();
    let boundary = [[30.0, 0.0], [34.0, 0.0], [34.0, 3.0], [30.0, 3.0]];
    let roof = json!({ "do": "add_roof", "id": id(12), "settings": { "elevation": 3.0 }, "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } } });
    s.apply(&[edit(roof), add(TAG, 12, &json!({}))]).unwrap();
    assert_at(at(&s, TAG), [32.0, -0.5, 3.0]);
}

#[test]
fn a_tag_of_a_space_stands_in_the_middle_of_it_clear_of_its_label() {
    // The trial: a space's tag is in the middle of the space, not at the origin as VisualARQ puts it. Its label is set just under the anchor, so the tag goes under the label.
    let mut s = session();
    s.apply(&walls(1, [0.0, 0.0], [4.0, 4.0])).unwrap();
    let space = json!({ "do": "add_space", "id": id(12), "place": room([2.0, 2.0]), "z": 0.0, "settings": {} });
    s.apply(&[edit(space), add(TAG, 12, &json!({}))]).unwrap();
    let label = s.model().spaces[&id(12)].label;
    let [x, y, _] = at(&s, TAG);
    assert!((x - 2.0).abs() < 1e-9, "{x}");
    assert!(y < label[1], "under the label at {}: {y}", label[1]);
}

#[test]
fn a_tag_of_a_stair_stands_500_before_its_start_on_its_axis() {
    // The trial: a stair from 50000,0 to 54000,0 has its tag at 49500, 0.
    let mut s = session();
    let stair = json!({ "do": "add_stair", "id": id(12), "start": [5.0, 0.0, 0.0], "towards": [9.0, 0.0], "settings": {} });
    s.apply(&[edit(stair), add(TAG, 12, &json!({}))]).unwrap();
    assert_at(at(&s, TAG), [4.5, 0.0, 0.0]);
}

#[test]
fn a_tag_of_a_railing_stands_at_its_first_point() {
    // The trial: a railing from 50000,10000 has its tag at exactly that point.
    let mut s = session();
    let railing = json!({ "do": "add_railing", "id": id(12), "settings": {}, "points": [[1.0, 1.0, 0.0], [5.0, 1.0, 0.0], [5.0, 3.0, 0.0]] });
    s.apply(&[edit(railing), add(TAG, 12, &json!({}))]).unwrap();
    assert_at(at(&s, TAG), [1.0, 1.0, 0.0]);
}
