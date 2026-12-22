//! Docs/behaviour 36: several levels, copies, offsets, sub-levels, boundaries and the link switch.

mod common;

use common::id;
use curvalite_core::level_view::{LevelView, ViewEdit};
use curvalite_core::{LevelEdit, LevelList};
use serde_json::{Value, json};

const TOWER: u128 = 1;
const GROUND: u128 = 2;

fn edit(value: Value) -> LevelEdit {
    serde_json::from_value(value).unwrap()
}

fn add(list: &LevelList, n: u128) -> LevelList {
    let add = LevelEdit::AddLevel {
        id: id(n),
        building: id(TOWER),
    };
    list.apply(&add).unwrap()
}

fn names(list: &LevelList) -> Vec<String> {
    list.buildings[0]
        .levels
        .iter()
        .map(|l| l.name.clone())
        .collect()
}

fn level(list: &LevelList, n: u128) -> &curvalite_core::levels::Level {
    list.buildings
        .iter()
        .flat_map(|b| &b.levels)
        .find(|l| l.id == id(n))
        .unwrap()
}

#[test]
fn new_levels_are_linked_and_have_offsets() {
    let list = add(&LevelList::starting(), 10);
    for l in &list.buildings[0].levels {
        assert!(l.linked);
        assert_eq!((l.top_offset, l.bottom_offset), (-0.35, -0.05));
    }
    let building = list
        .apply(&edit(
            json!({"do": "add_building", "id": id(50), "level": id(51)}),
        ))
        .unwrap();
    assert!(building.buildings[1].levels[0].linked);
}

#[test]
fn old_lists_get_no_offsets_and_stay_linked() {
    let old = json!({"version": 1, "buildings": [{"id": id(1), "name": "B", "elevation": 0.0,
        "levels": [{"id": id(2), "name": "L", "elevation": 0.0, "cut_plane_height": 1.4},
                   {"id": id(3), "name": "M", "elevation": 3.0, "cut_plane_height": 1.4}]}]});
    let list = LevelList::read(&old).unwrap();
    let l = &list.buildings[0].levels[1];
    assert!(l.linked);
    assert_eq!((l.top_offset, l.bottom_offset), (0.0, 0.0));
    // Nothing new in it: an older version may write it again.
    let renamed = list
        .apply(&edit(
            json!({"do": "change_level", "id": id(3), "name": "N"}),
        ))
        .unwrap();
    assert_eq!(renamed.version, 1);
    assert_eq!(add(&list, 9).version, 2);
}

fn window(ids: &[u128], direction: &str, first: i64, start: f64) -> LevelEdit {
    let ids: Vec<Value> = ids.iter().map(|n| json!(id(*n))).collect();
    edit(
        json!({"do": "add_levels", "building": id(TOWER), "ids": ids,
        "name_format": "Floor %<startNumber>%", "first_number": first, "height": 3.0,
        "cut_plane_height": 1.4, "top_offset": -0.35, "bottom_offset": -0.05,
        "direction": direction, "start_elevation": start}),
    )
}

#[test]
fn several_levels_up_skip_numbers_in_use() {
    let list = LevelList::starting()
        .apply(&window(&[10, 11, 12], "up", 1, 3.0))
        .unwrap();
    assert_eq!(names(&list), ["Floor 1", "Floor 2", "Floor 3", "Floor 4"]);
    let elevations: Vec<f64> = list.buildings[0]
        .levels
        .iter()
        .map(|l| l.elevation)
        .collect();
    assert_eq!(elevations, [0.0, 3.0, 6.0, 9.0]);
}

#[test]
fn several_levels_down_go_below_the_start() {
    let list = LevelList::starting()
        .apply(&window(&[10, 11, 12], "down", 0, 0.0))
        .unwrap();
    assert_eq!(names(&list), ["Floor -2", "Floor -1", "Floor 1", "Floor 0"]);
    assert_eq!(list.buildings[0].levels[0].elevation, -6.0);
    // With the number in use, it starts at -1.
    let again = list.apply(&window(&[20, 21], "down", 0, -9.0)).unwrap();
    assert_eq!(level(&again, 20).name, "Floor -3");
    assert_eq!(level(&again, 20).elevation, -9.0);
    assert_eq!(level(&again, 21).elevation, -12.0);
    assert!(
        LevelList::starting()
            .apply(&window(&[], "up", 1, 0.0))
            .is_err()
    );
}

#[test]
fn a_level_is_copied_with_its_settings_at_the_same_elevation() {
    let list = add(&LevelList::starting(), 10);
    let list = list
        .apply(&edit(
            json!({"do": "change_level", "id": id(10), "linked": true, "cut_plane_height": 1.1}),
        ))
        .unwrap();
    let copy = list
        .apply(&edit(
            json!({"do": "duplicate_level", "id": id(10), "ids": [id(30)]}),
        ))
        .unwrap();
    assert_eq!(level(&copy, 30).name, "Floor 2 - Copy 01");
    assert_eq!(level(&copy, 30).elevation, 3.0);
    assert!(level(&copy, 30).linked);
    assert_eq!(level(&copy, 30).cut_plane_height, 1.1);
    let twice = copy
        .apply(&edit(
            json!({"do": "duplicate_level", "id": id(10), "ids": [id(31)]}),
        ))
        .unwrap();
    assert_eq!(level(&twice, 31).name, "Floor 2 - Copy 02");
}

#[test]
fn a_building_is_copied_with_its_levels() {
    let list = add(&LevelList::starting(), 10);
    let ids: Vec<Value> = [40, 41, 42].iter().map(|n| json!(id(*n))).collect();
    let copy = list
        .apply(&edit(
            json!({"do": "duplicate_building", "id": id(TOWER), "ids": ids}),
        ))
        .unwrap();
    assert_eq!(copy.buildings.len(), 2);
    assert_eq!(copy.buildings[1].name, "Building - Copy 01");
    assert_eq!(copy.buildings[1].levels.len(), 2);
    assert!(
        list.apply(&edit(
            json!({"do": "duplicate_building", "id": id(TOWER), "ids": [id(40)]})
        ))
        .is_err()
    );
}

#[test]
fn a_sub_level_stands_a_metre_above_and_follows_its_level() {
    let list = add(&LevelList::starting(), 10);
    let list = list
        .apply(&edit(
            json!({"do": "change_level", "id": id(GROUND), "linked": true}),
        ))
        .unwrap();
    let list = list
        .apply(&edit(
            json!({"do": "add_sub_level", "id": id(60), "parent": id(GROUND)}),
        ))
        .unwrap();
    let sub = level(&list, 60);
    assert_eq!((sub.elevation, sub.cut_plane_height), (1.0, 1.0));
    assert!(sub.linked);
    assert_eq!((sub.top_offset, sub.bottom_offset), (0.0, 0.0));
    // The height of the level is still up to the next level, not to the sub-level.
    let heights: Vec<_> = list.places().iter().map(|p| p.height).collect();
    assert_eq!(heights, [Some(3.0), Some(2.0), None]);
    // Its switch goes along with that of the level.
    let off = list
        .apply(&edit(
            json!({"do": "change_level", "id": id(GROUND), "linked": false}),
        ))
        .unwrap();
    assert!(!level(&off, 60).linked);
    // Deleting the level takes the sub-level with it.
    let gone = list
        .apply(&edit(json!({"do": "delete_level", "id": id(GROUND)})))
        .unwrap();
    assert_eq!(gone.buildings[0].levels.len(), 1);
}

#[test]
fn a_boundary_is_convex_with_at_most_eight_corners() {
    let list = LevelList::starting();
    let set = |corners: Value| {
        list.apply(&edit(
            json!({"do": "set_boundary", "id": id(TOWER), "boundary": corners}),
        ))
    };
    let square = json!([[0, 0], [4, 0], [4, 4], [0, 4]]);
    assert_eq!(
        set(square).unwrap().buildings[0]
            .boundary
            .as_ref()
            .unwrap()
            .len(),
        4
    );
    // Clockwise is turned round.
    let turned = set(json!([[0, 0], [0, 4], [4, 4], [4, 0]])).unwrap();
    assert_eq!(
        turned.buildings[0].boundary.as_ref().unwrap()[1],
        [4.0, 4.0]
    );
    assert!(
        set(json!([[0, 0], [4, 0], [1, 1], [4, 4], [0, 4]])).is_err(),
        "inner corner"
    );
    assert!(set(json!([[0, 0], [4, 0]])).is_err());
    let nine: Vec<Value> = (0..9)
        .map(|i| {
            let a = f64::from(i) * std::f64::consts::TAU / 9.0;
            json!([a.cos() * 5.0, a.sin() * 5.0])
        })
        .collect();
    assert!(set(json!(nine)).is_err());
    assert!(set(Value::Null).unwrap().buildings[0].boundary.is_none());
    assert_eq!(turned.version, 2);
}

fn three_levels() -> LevelList {
    add(&add(&LevelList::starting(), 10), 11)
}

fn bands(list: &LevelList, hidden: &[u128], cut: Option<u128>) -> Vec<(Option<f64>, Option<f64>)> {
    let view = LevelView {
        hidden: hidden.iter().map(|n| id(*n)).collect(),
        cut: cut.map(id),
        ..LevelView::default()
    };
    view.bands(list).iter().map(|b| (b.low, b.high)).collect()
}

#[test]
fn offsets_move_the_limits_of_a_hidden_level() {
    let list = three_levels();
    // Hiding the middle level hides the gaps on both sides of it too.
    assert_eq!(
        bands(&list, &[10], None),
        [(None, Some(2.65)), (Some(5.95), None)]
    );
    // With the cut on, the offsets do not count.
    let cut = bands(&list, &[10], Some(GROUND));
    assert_eq!(cut, [(None, Some(1.4))]);
    // A level with no offsets as before.
    let plain = list
        .apply(&edit(
            json!({"do": "change_level", "id": id(10), "top_offset": 0.0, "bottom_offset": 0.0}),
        ))
        .unwrap();
    let plain = plain
        .apply(&edit(
            json!({"do": "change_level", "id": id(GROUND), "top_offset": 0.0}),
        ))
        .unwrap();
    let plain = plain
        .apply(&edit(
            json!({"do": "change_level", "id": id(11), "bottom_offset": 0.0}),
        ))
        .unwrap();
    assert_eq!(
        bands(&plain, &[10], None),
        [(None, Some(3.0)), (Some(6.0), None)]
    );
}

#[test]
fn a_shown_level_wins_where_two_overlap() {
    let list = three_levels();
    let list = list
        .apply(&edit(
            json!({"do": "change_level", "id": id(11), "bottom_offset": -0.5}),
        ))
        .unwrap();
    // The top level reaches 0.5 down and shows what the hidden middle level would hide.
    assert_eq!(
        bands(&list, &[10], None),
        [(None, Some(2.65)), (Some(5.5), None)]
    );
}

#[test]
fn a_hidden_sub_level_hides_only_its_part() {
    let list = add(&LevelList::starting(), 10);
    let list = list
        .apply(&edit(
            json!({"do": "add_sub_level", "id": id(60), "parent": id(GROUND)}),
        ))
        .unwrap();
    assert_eq!(
        bands(&list, &[60], None),
        [(None, Some(1.0)), (Some(3.0), None)]
    );
    // The switch of a row is for that row: hiding the level hides from its elevation to its first sub-level only.
    let hide = ViewEdit::Hide { id: id(GROUND) };
    let view = LevelView::default().apply(&list, &hide).unwrap();
    assert!(!view.hidden.contains(&id(60)));
    let shown: Vec<_> = view.bands(&list).iter().map(|b| (b.low, b.high)).collect();
    assert_eq!(shown, [(Some(1.0), None)]);
    let show = view
        .apply(&list, &ViewEdit::Show { id: id(GROUND) })
        .unwrap();
    assert!(show.hidden.is_empty());
}

#[test]
fn hiding_in_a_building_with_a_boundary_hides_inside_it_only() {
    let list = three_levels();
    let list = list.apply(&edit(json!({"do": "set_boundary", "id": id(TOWER), "boundary": [[0, 0], [4, 0], [4, 4], [0, 4]]}))).unwrap();
    let view = LevelView {
        hidden: vec![id(10)],
        ..LevelView::default()
    };
    let pieces = view.pieces(&list);
    // Inside: two bands with all four sides. Outside: everything, in four ways.
    let inside: Vec<_> = pieces
        .iter()
        .filter(|p| {
            p.sides.len() == 4 && p.band.high.is_some()
                || p.band.low.is_some() && p.sides.len() == 4
        })
        .collect();
    assert_eq!(inside.len(), 2);
    let outside: Vec<_> = pieces.iter().filter(|p| p.sides.len() == 1).collect();
    assert_eq!(outside.len(), 4);
    assert!(
        outside
            .iter()
            .all(|p| p.band.low.is_none() && p.band.high.is_none())
    );
    // Isolating needs a boundary, and hides the area around it.
    let isolated = LevelView::default()
        .apply(&list, &ViewEdit::IsolateBuilding { id: id(TOWER) })
        .unwrap();
    assert!(isolated.environment_hidden);
    assert!(
        LevelView::default()
            .apply(
                &three_levels(),
                &ViewEdit::IsolateBuilding { id: id(TOWER) }
            )
            .is_err()
    );
    assert!(isolated.pieces(&list).iter().all(|p| p.sides.len() == 4));
}

#[test]
fn a_list_without_a_boundary_has_the_bands_as_pieces() {
    let list = three_levels();
    let view = LevelView {
        hidden: vec![id(10)],
        ..LevelView::default()
    };
    assert_eq!(view.pieces(&list).len(), view.bands(&list).len());
}

#[test]
fn the_window_starts_as_visualarq_does_and_pads_the_number() {
    let starting = curvalite_core::level_add::AddLevels::starting(id(TOWER), vec![id(60)]);
    assert_eq!(
        (starting.name_format.as_str(), starting.first_number),
        ("Level %<number>%", 0)
    );
    let plan = starting.plan(&[], 3);
    assert_eq!(
        plan.iter().map(|p| p.0.as_str()).collect::<Vec<_>>(),
        ["Level 00", "Level 01", "Level 02"]
    );
    let down = curvalite_core::level_add::AddLevels {
        direction: curvalite_core::level_add::Direction::Down,
        ..starting
    };
    assert_eq!(
        down.plan(&[], 3)
            .iter()
            .map(|p| p.0.clone())
            .collect::<Vec<_>>(),
        ["Level 00", "Level -01", "Level -02"]
    );
}

#[test]
fn a_building_is_copied_with_copy_01() {
    let ids: Vec<_> = (40..42).map(id).collect();
    let copy = LevelList::starting()
        .apply(&edit(
            json!({"do": "duplicate_building", "id": id(TOWER), "ids": ids}),
        ))
        .unwrap();
    let name = &copy.buildings[1].name;
    assert!(name.ends_with(" - Copy 01"), "{name}");
}
