//! Plan and section drawings: what they show, how they change, and when they are out of date.

mod common;

use common::{add_door, add_wall, id, session, styled};
use curvalite_core::drawing::{DrawingKind, DrawingPlan, Source, ViewDepth};
use curvalite_core::levels::LevelEdit;
use curvalite_core::plan::Point;
use curvalite_core::{Drawing, DrawingEdit, Edit, Id, LevelList, SectionSettings, Session};
use serde_json::json;

const FIRST: u128 = 100;
const SECOND: u128 = 101;

/// Levels at 0, 3 and 6 m. The first one has the id of a new file.
fn levels() -> (LevelList, Id) {
    let mut list = LevelList::starting();
    let ground = list.buildings[0].levels[0].id;
    let building = list.buildings[0].id;
    for n in [FIRST, SECOND] {
        let edit = LevelEdit::AddLevel {
            id: id(n),
            building,
        };
        list = list.apply(&edit).unwrap();
    }
    for (n, z) in [(FIRST, 3.0), (SECOND, 6.0)] {
        let edit = json!({ "do": "change_level", "id": id(n), "elevation": z });
        list = list.apply(&serde_json::from_value(edit).unwrap()).unwrap();
    }
    (list, ground)
}

fn object(n: u128, low: [f64; 3], high: [f64; 3]) -> Source {
    Source {
        id: id(n),
        low,
        high,
        shape: format!("{low:?}{high:?}"),
    }
}

fn plan(s: &Session, list: &LevelList, level: Id, corners: [Point; 2]) -> DrawingPlan {
    let edit = DrawingEdit::NewPlan {
        level,
        corners,
        outline: None,
        settings: Default::default(),
    };
    s.drawing(list, None, Some(&edit), None, false).unwrap()
}

fn change(settings: serde_json::Value) -> DrawingEdit {
    serde_json::from_value(json!({ "do": "change", "settings": settings })).unwrap()
}

fn shown(s: &Session, list: &LevelList, drawing: &Drawing, all: &[Source]) -> Vec<u128> {
    let made = s
        .drawing(list, Some(drawing.clone()), None, Some(all), false)
        .unwrap();
    let shown = made.content.unwrap().shown;
    shown.iter().map(|i| i.as_u128()).collect()
}

/// A drawing made from these objects.
fn made(s: &Session, list: &LevelList, drawing: Drawing, all: &[Source]) -> Drawing {
    let made = s.drawing(list, Some(drawing), None, Some(all), true);
    let made = made.unwrap();
    assert!(made.content.unwrap().is_current);
    made.drawing
}

fn is_current(s: &Session, list: &LevelList, drawing: &Drawing, all: &[Source]) -> bool {
    let now = s.drawing(list, Some(drawing.clone()), None, Some(all), false);
    now.unwrap().content.unwrap().is_current
}

fn add_section(n: u128, start: Point, end: Point, towards: Point) -> Edit {
    Edit::AddSection {
        id: id(n),
        start,
        end,
        towards: Some(towards),
        settings: SectionSettings::default(),
        jogs: Vec::new(),
        style: None,
    }
}

#[test]
fn a_new_plan_has_the_name_and_the_cut_of_its_level() {
    let (list, ground) = levels();
    let made = plan(&session(), &list, ground, [[5.0, 4.0], [1.0, 2.0]]);
    let d = &made.drawing;
    assert_eq!(d.kind, DrawingKind::Plan);
    assert_eq!(d.settings.title, list.buildings[0].levels[0].name);
    assert_eq!(d.settings.view_depth, ViewDepth::Unlimited);
    assert!(
        d.settings.show_boundary,
        "the border starts on, as in VisualARQ 3.2"
    );
    assert_eq!(d.area, Some([[1.0, 2.0], [5.0, 4.0]]));
    let view = made.view.unwrap();
    assert_eq!(view.origin, [1.0, 2.0, 0.0]);
    assert_eq!((view.width, view.height), (4.0, Some(2.0)));
    assert_eq!(view.cut.point[2], list.places()[0].cut_z);
    assert!(view.depth.is_none(), "as much as a live floor plan");
}

#[test]
fn a_new_plan_shows_the_slab_that_the_level_lies_on() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[0.0, 0.0], [9.0, 9.0]]).drawing;
    let floor = object(1, [1.0, 1.0, -0.3], [8.0, 8.0, 0.0]);
    assert_eq!(shown(&s, &list, &d, &[floor]), [1]);
}

#[test]
fn an_area_without_size_is_refused() {
    let (list, level) = levels();
    let edit = DrawingEdit::NewPlan {
        level,
        corners: [[0.0, 0.0], [4.0, 0.0]],
        outline: None,
        settings: Default::default(),
    };
    let refused = session().drawing(&list, None, Some(&edit), None, false);
    assert!(refused.unwrap_err().0.contains("too small"));
}

#[test]
fn each_depth_shows_other_objects() {
    let (s, (list, _)) = (session(), levels());
    let area = [[0.0, 0.0], [10.0, 10.0]];
    let mut d = plan(&s, &list, id(SECOND), area).drawing;
    let at = |n, low, high| object(n, [1.0, 1.0, low], [2.0, 2.0, high]);
    let all = [
        at(1, 6.0, 8.7),
        at(2, 6.0, 7.0),
        at(3, 8.0, 9.0),
        // Flat on the level, a slab under it, and something through it.
        at(4, 6.0, 6.0),
        at(5, 5.7, 6.0),
        at(6, 5.0, 6.5),
        at(7, 3.0, 5.0),
        at(8, 3.0, 3.0),
        at(9, 0.0, 2.7),
        at(10, 0.0, 12.0),
    ];
    let mut with = |depth: &str| {
        let edit = change(json!({ "view_depth": depth }));
        d = s
            .drawing(&list, Some(d.clone()), Some(&edit), None, false)
            .unwrap()
            .drawing;
        shown(&s, &list, &d, &all)
    };
    assert_eq!(with("level"), [1, 2, 4, 6, 10]);
    assert_eq!(with("level_below"), [1, 2, 4, 5, 6, 7, 8, 10]);
    assert_eq!(with("unlimited"), [1, 2, 4, 5, 6, 7, 8, 9, 10]);
    assert_eq!(with("no_projection"), [1, 10]);
}

#[test]
fn under_the_lowest_level_there_is_none_to_go_down_to() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[0.0, 0.0], [9.0, 9.0]]).drawing;
    let edit = change(json!({ "view_depth": "level_below" }));
    let view = s.drawing(&list, Some(d), Some(&edit), None, false).unwrap();
    assert_eq!(view.view.unwrap().depth.unwrap().point[2], 0.0);
}

#[test]
fn only_what_is_in_the_area_is_shown() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[0.0, 0.0], [4.0, 4.0]]).drawing;
    let at = |n, x: f64, wide: f64| object(n, [x, 1.0, 0.0], [x + wide, 2.0, 2.0]);
    // Inside, over the edge, against it from outside, and flat on the edge.
    let all = [
        at(1, 1.0, 1.0),
        at(2, -1.0, 2.0),
        at(3, 4.0, 1.0),
        at(4, -1.0, 1.0),
        at(5, 4.0, 0.0),
        at(6, 7.0, 1.0),
    ];
    assert_eq!(shown(&s, &list, &d, &all), [1, 2, 5]);
}

#[test]
fn a_cut_of_its_own_replaces_that_of_the_level() {
    let (s, (list, _)) = (session(), levels());
    let d = plan(&s, &list, id(FIRST), [[0.0, 0.0], [4.0, 4.0]]).drawing;
    let high = change(json!({ "cut_plane_height": 2.0 }));
    let own = s.drawing(&list, Some(d), Some(&high), None, false).unwrap();
    assert_eq!(own.view.unwrap().cut.point[2], 5.0);
    let back = change(json!({ "cut_plane_height": null }));
    let d = Some(own.drawing.clone());
    let follows = s.drawing(&list, d, Some(&back), None, false).unwrap();
    assert_eq!(follows.view.unwrap().cut.point[2], list.places()[1].cut_z);
    let none = change(json!({ "cut_plane_height": 0.0 }));
    let refused = s.drawing(&list, Some(own.drawing), Some(&none), None, false);
    assert!(refused.unwrap_err().0.contains("more than zero"));
}

#[test]
fn the_title_follows_another_level_until_it_is_changed() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[0.0, 0.0], [4.0, 4.0]]).drawing;
    let to = |d: Drawing, edit: serde_json::Value| {
        let made = s.drawing(&list, Some(d), Some(&change(edit)), None, false);
        made.unwrap().drawing
    };
    let d = to(d, json!({ "level": id(FIRST) }));
    assert_eq!(d.settings.title, list.buildings[0].levels[1].name);
    let d = to(d, json!({ "title": "My plan" }));
    let d = to(d, json!({ "level": id(SECOND) }));
    assert_eq!(d.settings.title, "My plan");
}

#[test]
fn dragging_a_corner_keeps_the_opposite_one() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[1.0, 1.0], [5.0, 4.0]]).drawing;
    let drag = |corner, to| {
        let edit = DrawingEdit::MoveCorner { corner, to };
        s.drawing(&list, Some(d.clone()), Some(&edit), None, false)
    };
    // The places are from the first corner, as the user sees them in the drawing.
    for (corner, to, area, shift) in [
        (0, [-1.0, 0.5], [[0.0, 1.5], [5.0, 4.0]], [-1.0, 0.5]),
        (1, [6.0, 0.5], [[1.0, 1.5], [7.0, 4.0]], [0.0, 0.5]),
        (2, [6.0, 5.0], [[1.0, 1.0], [7.0, 6.0]], [0.0, 0.0]),
        (3, [-1.0, 5.0], [[0.0, 1.0], [5.0, 6.0]], [-1.0, 0.0]),
        // Past the opposite corner the area turns over.
        (2, [-2.0, 1.0], [[-1.0, 1.0], [1.0, 2.0]], [-2.0, 0.0]),
    ] {
        let made = drag(corner, to).unwrap();
        assert_eq!((made.drawing.area, made.shift), (Some(area), shift));
    }
    assert!(drag(2, [0.0, 3.0]).is_err(), "no width is left");
    assert!(drag(4, [2.0, 3.0]).is_err(), "there are four");
}

#[test]
fn a_drawing_is_out_of_date_when_what_it_shows_changes() {
    let (mut s, (list, ground)) = (session(), levels());
    s.apply(&[
        styled(1, "Outside wall 350 mm", [0.0, 2.0], [4.0, 2.0]),
        add_door(2, [2.0, 2.0]),
    ])
    .unwrap();
    let all = vec![
        object(1, [0.0, 1.8, 0.0], [4.0, 2.2, 2.7]),
        object(2, [1.5, 1.8, 0.0], [2.5, 2.2, 2.0]),
        object(3, [1.0, 1.0, 0.0], [2.0, 1.5, 1.0]),
        object(4, [1.0, 1.0, 3.0], [2.0, 1.5, 4.0]),
        object(5, [8.0, 1.0, 0.0], [9.0, 1.5, 1.0]),
    ];
    let d = plan(&s, &list, ground, [[-1.0, -1.0], [5.0, 5.0]]).drawing;
    let d = made(&s, &list, d, &all);
    assert!(is_current(&s, &list, &d, &all));
    let with = |n: usize| {
        let mut other = all.clone();
        other[n].shape += "x";
        other
    };
    assert!(!is_current(&s, &list, &d, &with(0)), "a wall changed");
    assert!(!is_current(&s, &list, &d, &with(2)), "an object changed");
    assert!(is_current(&s, &list, &d, &with(3)), "above the cut");
    assert!(is_current(&s, &list, &d, &with(4)), "beside the area");
    assert!(!is_current(&s, &list, &d, &all[1..]), "one is gone");
    let mut turned = all.clone();
    turned.reverse();
    assert!(is_current(&s, &list, &d, &turned), "another order");
    let lower = json!({ "do": "change_level", "id": ground, "cut_plane_height": 1.2 });
    let lower = list.apply(&serde_json::from_value(lower).unwrap()).unwrap();
    assert!(!is_current(&s, &lower, &d, &all), "another cut");
    let wider =
        json!({ "do": "change_doors", "ids": [id(2)], "settings": { "maximum_aperture": 90.0 } });
    s.apply(&[serde_json::from_value(wider).unwrap()]).unwrap();
    assert!(!is_current(&s, &list, &d, &all), "the door opens further");
}

#[test]
fn names_and_titles_do_not_make_it_out_of_date() {
    let (s, (list, ground)) = (session(), levels());
    let all = [object(1, [1.0; 3], [2.0; 3])];
    let d = plan(&s, &list, ground, [[0.0, 0.0], [4.0, 4.0]]).drawing;
    let d = made(&s, &list, d, &all);
    let edit = change(json!({ "title": "A", "name": "B", "show_boundary": true }));
    let d = s.drawing(&list, Some(d), Some(&edit), None, false);
    assert!(is_current(&s, &list, &d.unwrap().drawing, &all));
}

#[test]
fn a_plan_without_its_level_says_why_it_stays() {
    let (s, (list, _)) = (session(), levels());
    let d = plan(&s, &list, id(FIRST), [[0.0, 0.0], [4.0, 4.0]]).drawing;
    let gone = list.apply(&LevelEdit::DeleteLevel { id: id(FIRST) });
    let gone = gone.unwrap();
    let now = s.drawing(&gone, Some(d.clone()), None, Some(&[]), true);
    let now = now.unwrap();
    assert!(now.lost.unwrap().contains("level of drawing"));
    assert!(now.view.is_none() && now.content.is_none());
    assert_eq!(now.drawing, d, "it stays as it is");
    let edit = change(json!({ "level": id(SECOND) }));
    let other = s.drawing(&gone, Some(d), Some(&edit), None, false);
    assert!(other.unwrap().lost.is_none(), "it can get another level");
}

#[test]
fn a_section_looks_from_its_line() {
    let (mut s, (list, _)) = (session(), levels());
    // Both ways along the line, and to both sides of it.
    for (n, start, end, towards, origin, right) in [
        (
            1,
            [0.0, 0.0],
            [4.0, 0.0],
            [1.0, 3.0],
            [0.0, 0.0],
            [1.0, 0.0],
        ),
        (
            2,
            [4.0, 0.0],
            [0.0, 0.0],
            [1.0, 3.0],
            [0.0, 0.0],
            [1.0, 0.0],
        ),
        (
            3,
            [0.0, 0.0],
            [4.0, 0.0],
            [1.0, -3.0],
            [4.0, 0.0],
            [-1.0, 0.0],
        ),
        (
            4,
            [0.0, 0.0],
            [0.0, 4.0],
            [3.0, 0.0],
            [0.0, 4.0],
            [0.0, -1.0],
        ),
    ] {
        s.apply(&[add_section(n, start, end, towards)]).unwrap();
        let edit = DrawingEdit::NewSection {
            section: id(n),
            settings: Default::default(),
        };
        let made = s.drawing(&list, None, Some(&edit), None, false).unwrap();
        assert_eq!(made.drawing.settings.title, format!("S{n} - S{n}'"));
        let view = made.view.unwrap();
        assert_eq!([view.origin[0], view.origin[1]], origin, "{n}");
        assert_eq!([view.x_axis[0], view.x_axis[1]], right, "{n}");
        assert_eq!((view.width, view.height), (4.0, None));
    }
}

#[test]
fn a_section_shows_what_is_between_its_limits() {
    let (mut s, (list, _)) = (session(), levels());
    s.apply(&[add_section(1, [0.0, 0.0], [4.0, 0.0], [1.0, 3.0])])
        .unwrap();
    let edit = DrawingEdit::NewSection {
        section: id(1),
        settings: Default::default(),
    };
    let d = s.drawing(&list, None, Some(&edit), None, false).unwrap();
    let at = |n, x: f64, y: f64| object(n, [x, y, -5.0], [x + 1.0, y + 1.0, 50.0]);
    let all = [
        at(1, 1.0, -0.5),
        at(2, 1.0, 1.0),
        at(3, 1.0, 2.5),
        at(4, 1.0, -1.0),
        at(5, 1.0, 3.0),
        at(6, -1.0, 1.0),
        at(7, 3.5, 1.0),
    ];
    let made = s.drawing(&list, Some(d.drawing), None, Some(&all), true);
    let made = made.unwrap();
    let content = made.content.unwrap();
    assert_eq!(content.shown, [1, 2, 3, 7].map(id));
    assert_eq!(content.cut, [id(1)]);
    s.apply(&[Edit::ReverseSections { ids: vec![id(1)] }])
        .unwrap();
    assert!(!is_current(&s, &list, &made.drawing, &all), "turned around");
    s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    let gone = s.drawing(&list, Some(made.drawing), None, Some(&all), false);
    assert!(gone.unwrap().lost.unwrap().contains("section line"));
}

#[test]
fn the_layers_of_a_wall_show_in_a_plan_and_in_a_section() {
    let (mut s, (list, ground)) = (session(), levels());
    s.apply(&[
        styled(1, "Outside wall 350 mm", [2.0, 0.0], [2.0, 4.0]),
        add_wall(2, [6.0, 0.0], [6.0, 4.0]),
        add_section(3, [0.0, 1.0], [8.0, 1.0], [1.0, 3.0]),
    ])
    .unwrap();
    let all = [
        object(1, [1.8, 0.0, 0.0], [2.2, 4.0, 2.7]),
        object(2, [5.8, 0.0, 0.0], [6.2, 4.0, 2.7]),
    ];
    let borders = 3; // Between the four layers of this style.
    let d = plan(&s, &list, ground, [[0.0, 0.0], [8.0, 8.0]]).drawing;
    let lines = |d: Drawing| {
        let made = s.drawing(&list, Some(d), None, Some(&all), false);
        made.unwrap().content.unwrap().lines
    };
    let in_plan = lines(d);
    assert_eq!(in_plan.len(), 1, "a wall of one layer has none");
    assert_eq!((in_plan[0].id, in_plan[0].lines.len()), (id(1), borders));
    let edit = DrawingEdit::NewSection {
        section: id(3),
        settings: Default::default(),
    };
    let d = s.drawing(&list, None, Some(&edit), None, false).unwrap();
    let upright = lines(d.drawing);
    assert_eq!((upright.len(), upright[0].lines.len()), (1, borders));
    let line = &upright[0].lines[0];
    assert_eq!(
        (line[0][2], line[1][2]),
        (0.0, s.model().walls[&id(1)].height().unwrap())
    );
    assert!((line[0][1] - 1.0).abs() < 1e-9 && line[0][0] == line[1][0]);
    assert!((line[0][0] - 2.0).abs() < 0.18, "inside the wall");
    // A live section asks for the same lines without a drawing.
    assert_eq!(s.wall_layers_at([0.0, 1.0], [0.0, 1.0]), upright);
    assert!(s.wall_layers_at([0.0, 9.0], [0.0, 1.0]).is_empty());
}

#[test]
fn the_swing_of_a_door_shows_in_a_plan_that_cuts_it() {
    let (mut s, (list, ground)) = (session(), levels());
    s.apply(&[add_wall(1, [0.0, 2.0], [4.0, 2.0]), add_door(2, [2.0, 2.0])])
        .unwrap();
    let all = [
        object(1, [0.0, 1.85, 0.0], [4.0, 2.15, 2.7]),
        object(2, [1.5, 1.85, 0.0], [2.5, 2.15, 2.0]),
    ];
    let d = plan(&s, &list, ground, [[0.0, 0.0], [8.0, 8.0]]).drawing;
    let made = s.drawing(&list, Some(d.clone()), None, Some(&all), false);
    let lines = made.unwrap().content.unwrap().lines;
    assert_eq!(lines.iter().map(|l| l.id).collect::<Vec<_>>(), [id(2)]);
    let edit = change(json!({ "cut_plane_height": 2.4 }));
    let above = s.drawing(&list, Some(d), Some(&edit), Some(&all), false);
    assert!(above.unwrap().content.unwrap().lines.is_empty());
}

#[test]
fn another_unit_makes_the_area_larger() {
    let (s, (list, ground)) = (session(), levels());
    let mut d = plan(&s, &list, ground, [[1.0, 1.0], [2.0, 3.0]]).drawing;
    d.settings.cut_plane_height = Some(1.5);
    d.settings.tolerance = Some(0.01);
    d.settings.angle_tolerance = Some(5.0);
    d.enlarge(2.0);
    assert_eq!(d.area, Some([[2.0, 2.0], [4.0, 6.0]]));
    assert_eq!(d.settings.cut_plane_height, Some(3.0));
    // A length goes with the unit; an angle does not.
    assert_eq!(
        (d.settings.tolerance, d.settings.angle_tolerance),
        (Some(0.02), Some(5.0))
    );
}

#[test]
fn a_drawing_of_a_newer_version_is_left_alone() {
    let (s, (list, ground)) = (session(), levels());
    let mut d = plan(&s, &list, ground, [[1.0, 1.0], [2.0, 3.0]]).drawing;
    d.version = 99;
    let refused = s.drawing(&list, Some(d), None, None, false);
    assert!(refused.unwrap_err().0.contains("newer version"));
}

#[test]
fn a_plan_shows_the_spaces_on_its_level_and_a_section_none() {
    let (list, ground) = levels();
    let mut s = session();
    let square = |x: f64| [[x, 0.0], [x + 4.0, 0.0], [x + 4.0, 3.0], [x, 3.0]];
    for (n, x, z) in [(1, 0.0, 0.0), (2, 0.0, 3.0), (3, 50.0, 0.0), (4, 0.0, 1.0)] {
        let area = json!({ "boundary": square(x), "holes": [] });
        let add = json!({ "do": "add_space", "id": id(n), "z": z,
            "place": { "kind": "outline", "area": area } });
        s.apply(&[serde_json::from_value(add).unwrap()]).unwrap();
    }
    s.apply(&[add_section(9, [-1.0, 1.0], [5.0, 1.0], [2.0, 3.0])])
        .unwrap();
    let all = [(1, 0.0, 0.0), (2, 0.0, 3.0), (3, 50.0, 0.0), (4, 0.0, 1.0)]
        .map(|(n, x, z)| object(n, [x, 0.0, z], [x + 4.0, 3.0, z]));
    let drawn = |d: &Drawing, all: &[Source]| -> Vec<u128> {
        let now = s.drawing(&list, Some(d.clone()), None, Some(all), false);
        let content = now.unwrap().content.unwrap();
        assert!(content.shown.is_empty());
        content.spaces.iter().map(|s| s.id.as_u128()).collect()
    };
    let first = plan(&s, &list, ground, [[-1.0, -1.0], [10.0, 10.0]]).drawing;
    assert_eq!(drawn(&first, &all), [1, 4]);
    // One on a layer that is off is not among the objects that can be drawn.
    assert_eq!(drawn(&first, &all[1..]), [4]);
    let second = plan(&s, &list, id(FIRST), [[-1.0, -1.0], [10.0, 10.0]]).drawing;
    assert_eq!(drawn(&second, &all), [2]);

    let new = DrawingEdit::NewSection {
        section: id(9),
        settings: Default::default(),
    };
    let section = s.drawing(&list, None, Some(&new), None, false).unwrap();
    assert!(drawn(&section.drawing, &all).is_empty());

    // Another name on the label is another drawing.
    let before = made(&s, &list, first, &all);
    let name = json!({ "do": "change_spaces", "ids": [id(1)], "settings": { "name": "Hall" } });
    s.apply(&[serde_json::from_value(name).unwrap()]).unwrap();
    assert!(!is_current(&s, &list, &before, &all));
}

#[test]
fn a_plan_shows_the_tags_of_objects_on_its_level_and_a_section_none() {
    let (list, ground) = levels();
    let mut s = session();
    let tag = |n: u128, of: u128| {
        json!({ "do": "add_tag", "id": id(n), "element": id(of),
        "at": [1.0, -2.0], "settings": { "text": "Wall %<name>%" } })
    };
    let up = json!({ "do": "change_walls", "ids": [id(2)], "settings": { "elevation": 3.0 } });
    let edits = [up, tag(11, 1), tag(12, 2)].map(|e| serde_json::from_value(e).unwrap());
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [0.0, 0.0], [4.0, 0.0]),
    ])
    .unwrap();
    s.apply(&edits).unwrap();
    // Both lie at the same height: the level of the object counts, not that of the tag.
    let move_down = json!({ "do": "change_tags", "ids": [id(12)],
        "settings": { "position": [1.0, -2.0, 0.0] } });
    s.apply(&[
        serde_json::from_value(move_down).unwrap(),
        add_section(9, [-1.0, -2.0], [5.0, -2.0], [2.0, 3.0]),
    ])
    .unwrap();
    let all = [11, 12].map(|n| object(n, [0.5, -2.1, 0.0], [1.5, -1.9, 0.0]));
    let drawn = |d: &Drawing, all: &[Source]| -> Vec<u128> {
        let now = s.drawing(&list, Some(d.clone()), None, Some(all), false);
        let content = now.unwrap().content.unwrap();
        assert!(content.shown.is_empty());
        content.tags.iter().map(|t| t.id.as_u128()).collect()
    };
    let area = [[-1.0, -3.0], [10.0, 10.0]];
    let first = plan(&s, &list, ground, area).drawing;
    assert_eq!(drawn(&first, &all), [11]);
    assert!(drawn(&first, &all[1..]).is_empty());
    let second = plan(&s, &list, id(FIRST), area).drawing;
    assert_eq!(drawn(&second, &all), [12]);
    let beside = plan(&s, &list, ground, [[2.0, -3.0], [10.0, 10.0]]).drawing;
    assert!(drawn(&beside, &all).is_empty());

    let new = DrawingEdit::NewSection {
        section: id(9),
        settings: Default::default(),
    };
    let section = s.drawing(&list, None, Some(&new), None, false).unwrap();
    assert!(drawn(&section.drawing, &all).is_empty());

    // What the tag shows is part of the drawing.
    let before = made(&s, &list, first, &all);
    let name = json!({ "do": "change_walls", "ids": [id(1)], "settings": { "name": "North" } });
    s.apply(&[serde_json::from_value(name).unwrap()]).unwrap();
    assert!(!is_current(&s, &list, &before, &all));
}

#[test]
fn a_drawing_has_its_own_tolerances_or_those_of_the_file() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[0.0, 0.0], [9.0, 9.0]]).drawing;
    assert!(
        s.drawing(&list, Some(d.clone()), None, None, false)
            .unwrap()
            .view
            .unwrap()
            .tolerance
            .is_none()
    );
    let edit = change(json!({ "tolerance": 0.005, "angle_tolerance": 2.0 }));
    let made = s
        .drawing(&list, Some(d.clone()), Some(&edit), None, false)
        .unwrap();
    let view = made.view.unwrap();
    assert_eq!(
        (view.tolerance, view.angle_tolerance),
        (Some(0.005), Some(2.0))
    );
    // A drawing with its own tolerances is saved in the newer version, and one without keeps the old.
    assert_eq!((d.version, made.drawing.version), (1, 3));
    for bad in [
        json!({ "tolerance": 0.0 }),
        json!({ "angle_tolerance": 120.0 }),
    ] {
        let edit = change(bad);
        assert!(
            s.drawing(&list, Some(d.clone()), Some(&edit), None, false)
                .is_err()
        );
    }
    let none = change(json!({ "tolerance": null }));
    let back = s
        .drawing(&list, Some(made.drawing), Some(&none), None, false)
        .unwrap();
    assert!(back.view.unwrap().tolerance.is_none());
}

#[test]
fn a_drawing_has_own_fields_and_a_title_offset_and_is_saved_in_the_newer_version_only_with_them() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[1.0, 1.0], [2.0, 3.0]]).drawing;
    assert_eq!(d.version, 1);
    let before = json!(d).to_string();
    for edit in [
        change(json!({ "fields": { "Sheet": "A-101", "Revision": 3 } })),
        change(json!({ "title_offset": [0.5, -0.25] })),
    ] {
        let made = s
            .drawing(&list, Some(d.clone()), Some(&edit), None, false)
            .unwrap();
        // 0.1.3 reads drawings up to 3, so it refuses this one.
        assert_eq!(made.drawing.version, 4);
    }
    let edit = change(json!({ "fields": { "Sheet": "A-101" }, "title_offset": [0.5, -0.25] }));
    let made = s
        .drawing(&list, Some(d.clone()), Some(&edit), None, false)
        .unwrap()
        .drawing;
    assert_eq!(made.settings.fields.len(), 1);
    let bad = change(json!({ "title_offset": [1e9, 0.0] }));
    assert!(
        s.drawing(&list, Some(d.clone()), Some(&bad), None, false)
            .is_err()
    );
    let mut bigger = made;
    bigger.enlarge(2.0);
    assert_eq!(bigger.settings.title_offset, Some([1.0, -0.5]));
    // Without them it stays as it was.
    let plain = s
        .drawing(&list, Some(d), None, None, false)
        .unwrap()
        .drawing;
    assert_eq!(plain.version, 1);
    // Without the new things the record is byte for byte the one that was there before.
    assert_eq!(json!(plain).to_string(), before);
    assert!(json!(plain.settings).get("fields").is_none());
    assert!(json!(plain.settings).get("title_offset").is_none());
}

#[test]
fn a_drawing_whose_style_has_own_fields_is_saved_in_the_newer_version() {
    let (s, (list, ground)) = (session(), levels());
    let d = plan(&s, &list, ground, [[1.0, 1.0], [2.0, 3.0]]).drawing;
    let mut style = curvalite_core::drawing_style::DrawingStyle::starting(DrawingKind::Plan);
    style
        .fields
        .add(curvalite_core::fields::FieldDef::new(
            "Sheet",
            curvalite_core::fields::FieldKind::Text,
        ))
        .unwrap();
    let edit = change(json!({ "drawing_style": style }));
    let made = s.drawing(&list, Some(d), Some(&edit), None, false).unwrap();
    // Above the 3 that 0.1.3 reads.
    assert_eq!(made.drawing.version, 4);
}
