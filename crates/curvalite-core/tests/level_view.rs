//! Hiding levels: every rule of docs/behaviour/06-objects-and-levels.md that the core decides.

mod common;

use common::id;
use curvalite_core::level_view::{LevelView, ViewEdit};
use curvalite_core::{LevelEdit, LevelList};
use serde_json::{Value, json};

const FLOOR_1: u128 = 2;
const FLOOR_2: u128 = 102;
const FLOOR_3: u128 = 103;

fn change(list: &LevelList, edit: Value) -> LevelList {
    let edit: LevelEdit = serde_json::from_value(edit).unwrap();
    list.apply(&edit).unwrap()
}

/// Without offsets: these tests are about where one level ends and the next begins.
fn plain(list: LevelList, ids: &[u128]) -> LevelList {
    ids.iter().fold(list, |list, n| {
        let none =
            json!({"do": "change_level", "id": id(*n), "top_offset": 0.0, "bottom_offset": 0.0});
        change(&list, none)
    })
}

/// Floors at 0, 3 and 6 m.
fn levels() -> LevelList {
    let list = [FLOOR_2, FLOOR_3]
        .iter()
        .fold(LevelList::starting(), |list, n| {
            let add = json!({"do": "add_level", "id": id(*n), "building": id(1)});
            change(&list, add)
        });
    plain(list, &[FLOOR_1, FLOOR_2, FLOOR_3])
}

/// The same with a second building, whose floors are at 1 and 4 m.
fn two_buildings() -> LevelList {
    let list = change(
        &levels(),
        json!({"do": "add_building", "id": id(200), "level": id(201)}),
    );
    let list = change(
        &list,
        json!({"do": "add_level", "id": id(202), "building": id(200)}),
    );
    let list = change(
        &list,
        json!({"do": "change_building", "id": id(200), "elevation": 1}),
    );
    plain(list, &[201, 202])
}

fn hidden(levels: &[u128]) -> LevelView {
    LevelView {
        hidden: levels.iter().map(|n| id(*n)).collect(),
        ..LevelView::default()
    }
}

/// What a view shows, with -99 and 99 for no limit.
fn seen(view: &LevelView, list: &LevelList) -> Vec<(f64, f64)> {
    let bands = view.bands(list).into_iter();
    bands
        .map(|b| (b.low.unwrap_or(-99.0), b.high.unwrap_or(99.0)))
        .collect()
}

#[test]
fn a_hidden_level_hides_up_to_the_next_one() {
    let list = levels();
    let shown = |levels: &[u128]| seen(&hidden(levels), &list);
    assert_eq!(shown(&[]), [(-99.0, 99.0)]);
    assert_eq!(shown(&[FLOOR_2]), [(-99.0, 3.0), (6.0, 99.0)]);
    assert_eq!(shown(&[FLOOR_1]), [(3.0, 99.0)], "no lower limit");
    assert_eq!(shown(&[FLOOR_3]), [(-99.0, 6.0)], "no upper limit");
    assert_eq!(shown(&[FLOOR_3, FLOOR_1]), [(3.0, 6.0)]);
    assert_eq!(shown(&[FLOOR_1, FLOOR_2]), [(6.0, 99.0)]);
    assert!(shown(&[FLOOR_1, FLOOR_2, FLOOR_3]).is_empty());
    assert_eq!(shown(&[999]), [(-99.0, 99.0)], "a level that is gone");
}

#[test]
fn the_heights_follow_the_list() {
    let view = hidden(&[FLOOR_2]);
    let height = json!({"do": "change_level", "id": id(FLOOR_1), "height": 3.5});
    let higher = change(&levels(), height);
    assert_eq!(seen(&view, &higher), [(-99.0, 3.5), (6.5, 99.0)]);
    let without = change(&levels(), json!({"do": "delete_level", "id": id(FLOOR_3)}));
    assert_eq!(seen(&view, &without), [(-99.0, 3.0)]);
    let metre = levels().in_unit(1000.0, 1000.0).in_unit(0.0, 1.0);
    assert_eq!(seen(&view, &metre), [(-99.0, 3000.0), (6000.0, 99.0)]);
}

#[test]
fn a_cut_hides_what_is_above_it_too() {
    let list = levels();
    let cut = |levels: &[u128], level| {
        let cut = Some(id(level));
        seen(
            &LevelView {
                cut,
                ..hidden(levels)
            },
            &list,
        )
    };
    assert_eq!(cut(&[], FLOOR_2), [(-99.0, 4.4)]);
    assert_eq!(cut(&[FLOOR_1], FLOOR_2), [(3.0, 4.4)]);
    assert_eq!(cut(&[FLOOR_2], FLOOR_3), [(-99.0, 3.0), (6.0, 7.4)]);
    assert_eq!(cut(&[FLOOR_2], FLOOR_2), [(-99.0, 3.0)]);
    assert!(cut(&[FLOOR_1], FLOOR_1).is_empty());
    assert_eq!(cut(&[], 999), [(-99.0, 99.0)]);
}

#[test]
fn a_building_that_is_hidden_as_a_whole_leaves_the_others_visible() {
    let list = two_buildings();
    let shown = |levels: &[u128]| seen(&hidden(levels), &list);
    assert_eq!(shown(&[201]), [(4.0, 99.0)]);
    assert_eq!(shown(&[201, 202]), [(-99.0, 99.0)]);
    assert_eq!(shown(&[201, FLOOR_3]), [(4.0, 6.0)]);
    assert!(shown(&[FLOOR_1, FLOOR_2, FLOOR_3, 201, 202]).is_empty());
}

fn at(current: u128, levels: &[u128]) -> LevelView {
    LevelView {
        current: Some(id(current)),
        ..hidden(levels)
    }
}

fn edit(view: &LevelView, what: &str, level: u128) -> LevelView {
    let edit: ViewEdit = serde_json::from_value(json!({"do": what, "id": id(level)})).unwrap();
    view.apply(&two_buildings(), &edit).unwrap()
}

#[test]
fn hiding_the_current_level_makes_the_one_below_current() {
    assert_eq!(
        edit(&at(FLOOR_3, &[]), "hide", FLOOR_3),
        at(FLOOR_2, &[FLOOR_3])
    );
    assert_eq!(
        edit(&at(FLOOR_3, &[FLOOR_2]), "hide", FLOOR_3),
        at(FLOOR_1, &[FLOOR_2, FLOOR_3]),
        "a hidden level cannot be current"
    );
    assert_eq!(edit(&at(FLOOR_1, &[]), "hide", FLOOR_1), hidden(&[FLOOR_1]));
    assert_eq!(
        edit(&at(FLOOR_3, &[]), "hide", FLOOR_1),
        at(FLOOR_3, &[FLOOR_1])
    );
    let once = edit(&at(FLOOR_3, &[]), "hide", FLOOR_1);
    assert_eq!(edit(&once, "hide", FLOOR_1), once);
    assert_eq!(edit(&once, "show", FLOOR_1), at(FLOOR_3, &[]));
}

#[test]
fn making_a_level_current_shows_it_and_those_above_it() {
    let view = hidden(&[FLOOR_1, FLOOR_2, FLOOR_3, 202]);
    assert_eq!(
        edit(&view, "make_current", FLOOR_2),
        at(FLOOR_2, &[FLOOR_1, 202])
    );
}

#[test]
fn isolate_shows_one_level_and_show_all_everything() {
    let list = two_buildings();
    let alone = edit(&at(FLOOR_3, &[FLOOR_2]), "isolate", FLOOR_2);
    assert_eq!(alone.current, Some(id(FLOOR_2)));
    assert_eq!(alone.hidden.len(), 4);
    assert_eq!(seen(&alone, &list), [(3.0, 6.0)]);
    for (cut, stays) in [(FLOOR_2, true), (FLOOR_1, false)] {
        let view = LevelView {
            cut: Some(id(cut)),
            ..LevelView::default()
        };
        assert_eq!(edit(&view, "isolate", FLOOR_2).cut.is_some(), stays);
    }
    let cut = LevelView {
        cut: Some(id(FLOOR_2)),
        ..alone
    };
    let all = cut.apply(&list, &ViewEdit::ShowAll).unwrap();
    assert_eq!(all, at(FLOOR_2, &[]));
}

#[test]
fn a_level_that_is_not_there_is_refused() {
    for what in ["hide", "show", "make_current", "isolate"] {
        let edit = serde_json::from_value(json!({"do": what, "id": id(999)})).unwrap();
        assert!(LevelView::default().apply(&levels(), &edit).is_err());
    }
}

#[test]
fn a_ceiling_view_with_a_cut_shows_everything_above_the_cut_that_is_not_hidden() {
    let list = levels();
    let view = LevelView {
        cut: Some(id(FLOOR_1)),
        ceiling: true,
        ..LevelView::default()
    };
    let plain = LevelView {
        cut: Some(id(FLOOR_1)),
        ..LevelView::default()
    };
    let (up, down) = (seen(&view, &list), seen(&plain, &list));
    assert_ne!(up, down);
    assert_eq!(up.len(), 1);
    // From the cut upwards without an end: the floors above stay.
    assert!(up[0].0 > -99.0 && up[0].1 == 99.0, "{up:?}");
    assert!(
        json!(view).get("ceiling").is_some() && json!(plain).get("ceiling").is_none(),
        "a view that is not a ceiling is saved as before"
    );
}
