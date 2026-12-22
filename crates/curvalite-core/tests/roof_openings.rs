//! Doors, windows and openings that lie in the slope of a roof and cut it, as they do in slabs: the hole follows the slope, only the
//! plane that the object lies on is cut, and the object goes where its roof goes.

mod common;

use common::*;
use curvalite_core::model::DoorKind;
use curvalite_core::roof_view::ChangedRoof;
use curvalite_core::versions::WALL as VERSION;
use curvalite_core::{Edit, Session, Transform};
use serde_json::{Value as Json, json};

const ROOF: u128 = 1;
const OPENING: u128 = 2;
/// Slope of 30 degrees.
const TAN: f64 = 0.577_350_269_189_625_7;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-3
}

/// A roof of 10 by 6 m with the ridge along x, over a slab-free model, with the styles of doors, windows and openings going into roofs.
fn roof(form: &str, goes: bool) -> Session {
    let mut s = session();
    s.apply(&[edit(json!({ "do": "add_roof", "id": id(ROOF),
        "outline": { "kind": "rectangle", "from": [0.0, 0.0], "to": [10.0, 6.0], "along": [1.0, 0.0] },
        "settings": { "form": form, "slope": 30.0, "ridge_along": "first_edge" } }))])
    .unwrap();
    let mut style = json!(s.model().opening_styles[0]);
    style["goes_into"]["roofs"] = json!(goes);
    s.apply(&[edit(
        json!({ "do": "change_opening_style", "name": "Standard", "style": style }),
    )])
    .unwrap();
    let found = s
        .model()
        .window_styles
        .iter()
        .find(|w| w.name == "One leaf");
    let mut window = json!(found.unwrap());
    window["goes_into"] =
        json!({ "walls": true, "curtain_walls": true, "slabs": false, "roofs": goes });
    s.apply(&[edit(
        json!({ "do": "change_window_style", "name": "One leaf", "style": window }),
    )])
    .unwrap();
    let found = s
        .model()
        .door_styles
        .iter()
        .find(|w| w.name == s.model().door_styles[0].name);
    let mut door = json!(found.unwrap());
    door["goes_into"]["roofs"] = json!(goes);
    let name = s.model().door_styles[0].name.clone();
    s.apply(&[edit(
        json!({ "do": "change_door_style", "name": name, "style": door }),
    )])
    .unwrap();
    s
}

/// A curve of 2 m along the ridge by 1 m in plan, on the near slope of a gable roof, from y = 1 to y = 2.
fn on_the_slope(y0: f64, y1: f64) -> Vec<[f64; 3]> {
    vec![
        [4.0, y0, y0 * TAN],
        [6.0, y0, y0 * TAN],
        [6.0, y1, y1 * TAN],
        [4.0, y1, y1 * TAN],
    ]
}

fn from_curve(
    s: &mut Session,
    kind: &str,
    n: u128,
    corners: &[[f64; 3]],
) -> curvalite_core::Result<()> {
    let mut settings = json!(DoorKind::Opening.starting_settings());
    match kind {
        "window" => settings = json!(DoorKind::Window.starting_settings()),
        "door" => settings = json!(DoorKind::Door.starting_settings()),
        _ => settings["style"] = json!("Standard"),
    }
    s.apply(&[edit(
        json!({ "do": "add_door_from_curve", "id": id(n), "kind": kind,
        "corners": corners, "settings": settings }),
    )])
    .map(|_| ())
}

fn shape(s: &Session) -> ChangedRoof {
    s.shapes(&[id(ROOF)]).unwrap().roofs.remove(0)
}

#[test]
fn a_curve_in_the_slope_gives_an_opening_that_lies_in_the_roof_and_cuts_it_by_its_footprint() {
    let mut s = roof("gable", true);
    assert!(near(shape(&s).area, 60.0));
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    let d = door(&s, OPENING);
    assert_eq!(d.roof.as_ref().map(|h| h.roof), Some(id(ROOF)));
    // The height of the hole is measured up the slope.
    let (width, height) = d.size();
    assert!(
        near(width, 2.0) && near(height, 1.0 / 30f64.to_radians().cos()),
        "{width} {height}"
    );
    assert!(
        near(d.point[2], TAN),
        "the base stands on the roof at {}",
        d.point[2]
    );
    assert!(near(shape(&s).area, 58.0), "{}", shape(&s).area);
    assert!(shape(&s).solid.is_some());
}

#[test]
fn an_opening_in_a_roof_waits_for_its_style_to_go_into_roofs() {
    let mut s = roof("gable", false);
    assert!(from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).is_err());
    assert!(near(shape(&s).area, 60.0));
}

#[test]
fn a_hole_over_two_planes_cuts_only_the_plane_it_lies_on() {
    let mut s = roof("gable", true);
    // From y = 2.5 to 3.5: the ridge is at y = 3.
    let corners = vec![
        [4.0, 2.5, 2.5 * TAN],
        [6.0, 2.5, 2.5 * TAN],
        [6.0, 3.5, 2.5 * TAN],
        [4.0, 3.5, 2.5 * TAN],
    ];
    from_curve(&mut s, "opening", OPENING, &corners).unwrap();
    assert!(near(shape(&s).area, 60.0 - 2.0 * 0.5), "{}", shape(&s).area);
}

#[test]
fn a_hip_roof_is_cut_on_the_plane_of_the_object_only() {
    let mut s = roof("hip", true);
    // Near the south eave, on the plane that rises from y = 0.
    from_curve(&mut s, "opening", OPENING, &on_the_slope(0.5, 1.5)).unwrap();
    assert!(near(shape(&s).area, 58.0), "{}", shape(&s).area);
}

#[test]
fn a_shed_roof_takes_the_opening_in_its_one_plane() {
    let mut s = roof("shed", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    assert!(near(shape(&s).area, 58.0), "{}", shape(&s).area);
    // And on the high side, where a gable roof would fall away from the ridge, the one plane goes on.
    let mut other = roof("shed", true);
    from_curve(&mut other, "opening", OPENING, &on_the_slope(4.0, 5.0)).unwrap();
    assert!(near(shape(&other).area, 58.0));
}

#[test]
fn a_window_in_a_roof_has_its_parts_in_the_slope() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "window", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    let d = shapes_of(&s);
    assert!(!d.parts.is_empty(), "the window has its parts");
    let axes = d.frame.axes.expect("tilted");
    // Its height runs up the slope: the z axis is the cross product of the two.
    let z = [
        axes[0][1] * axes[1][2] - axes[0][2] * axes[1][1],
        axes[0][2] * axes[1][0] - axes[0][0] * axes[1][2],
        axes[0][0] * axes[1][1] - axes[0][1] * axes[1][0],
    ];
    assert!(
        near(z[2], 0.5) && near(z[1], 30f64.to_radians().cos()),
        "{z:?}"
    );
    assert!(near(shape(&s).area, 58.0));
}

fn shapes_of(s: &Session) -> curvalite_core::session::ChangedDoor {
    s.shapes(&[id(OPENING)]).unwrap().doors.remove(0)
}

#[test]
fn a_door_in_a_roof_is_cut_like_the_others() {
    let mut s = roof("gable", true);
    let narrow: Vec<[f64; 3]> = on_the_slope(0.2, 2.2)
        .into_iter()
        .map(|[x, y, z]| [if x < 5.0 { 4.5 } else { 5.5 }, y, z])
        .collect();
    from_curve(&mut s, "door", OPENING, &narrow).unwrap();
    assert!(door(&s, OPENING).roof.is_some());
    assert!(near(shape(&s).area, 58.0), "{}", shape(&s).area);
}

#[test]
fn a_click_on_the_slope_lies_in_the_roof_and_a_click_in_the_air_does_not() {
    let mut s = roof("gable", true);
    let mut settings = json!(DoorKind::Opening.starting_settings());
    settings["style"] = json!("Standard");
    settings["width"] = json!(2.0);
    settings["height"] = json!(1.0);
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(OPENING), "kind": "opening",
        "at": [5.0, 1.0, TAN], "direction": [1.0, 0.0], "settings": settings }),
    )])
    .unwrap();
    assert!(door(&s, OPENING).roof.is_some());
    let area = shape(&s).area;
    assert!(area < 60.0 - 1.0, "{area}");
    let mut s = roof("gable", true);
    s.apply(&[edit(
        json!({ "do": "add_door", "id": id(OPENING), "kind": "opening",
        "at": [5.0, 1.0, 2.0], "direction": [1.0, 0.0], "settings": settings }),
    )])
    .unwrap();
    assert!(door(&s, OPENING).roof.is_none());
    assert!(near(shape(&s).area, 60.0));
}

#[test]
fn the_object_goes_with_its_roof_when_the_roof_is_moved_raised_or_rotated() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[Edit::Transform {
        ids: vec![id(ROOF)],
        by: Transform::Move {
            by: [20.0, 0.0, 3.0],
        },
    }])
    .unwrap();
    let d = door(&s, OPENING);
    assert!(
        near(d.point[0], 25.0) && near(d.point[2], 3.0 + TAN),
        "{:?}",
        d.point
    );
    assert!(near(shape(&s).area, 58.0));
    s.apply(&[Edit::Transform {
        ids: vec![id(ROOF)],
        by: Transform::Rotate {
            centre: [20.0, 0.0],
            angle: 90.0,
        },
    }])
    .unwrap();
    assert!(near(shape(&s).area, 58.0), "{}", shape(&s).area);
    assert!(door(&s, OPENING).roof.is_some());
}

#[test]
fn a_mirrored_roof_with_its_opening_keeps_the_hole_on_the_slope() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    let before = door(&s, OPENING).point;
    s.apply(&[Edit::Transform {
        ids: vec![id(ROOF), id(OPENING)],
        by: Transform::Mirror {
            point: [0.0, 10.0],
            direction: [1.0, 0.0],
        },
    }])
    .unwrap();
    let d = door(&s, OPENING);
    assert!(d.roof.is_some());
    assert!(near(d.point[2], before[2]), "{} {}", d.point[2], before[2]);
    assert!(near(shape(&s).area, 58.0), "{}", shape(&s).area);
}

#[test]
fn a_roof_stretched_along_its_ridge_keeps_the_opening_in_it() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[Edit::Transform {
        ids: vec![id(ROOF), id(OPENING)],
        by: Transform::Scale {
            centre: [0.0, 0.0, 0.0],
            direction: [1.0, 0.0, 0.0],
            factor: 2.0,
        },
    }])
    .unwrap();
    assert!(door(&s, OPENING).roof.is_some());
    assert!(near(shape(&s).area, 120.0 - 4.0), "{}", shape(&s).area);
}

#[test]
fn a_copied_roof_with_its_opening_cuts_only_its_own_roof() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[Edit::Copy {
        ids: vec![(id(ROOF), id(11)), (id(OPENING), id(12))],
        by: Transform::Move {
            by: [2.0, 1.0, 0.0],
        },
    }])
    .unwrap();
    assert_eq!(door(&s, 12).roof.map(|h| h.roof), Some(id(11)));
    for n in [ROOF, 11] {
        let area = s.shapes(&[id(n)]).unwrap().roofs[0].area;
        assert!(near(area, 58.0), "{area}");
    }
}

#[test]
fn deleting_the_roof_deletes_what_lies_in_it_and_deleting_the_opening_gives_the_roof_back() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[Edit::Delete {
        ids: vec![id(OPENING)],
    }])
    .unwrap();
    assert!(near(shape(&s).area, 60.0));
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[Edit::Delete {
        ids: vec![id(ROOF)],
    }])
    .unwrap();
    assert!(!s.model().doors.contains_key(&id(OPENING)));
}

#[test]
fn an_opening_moved_off_its_roof_stands_free_and_the_roof_is_whole() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[Edit::Transform {
        ids: vec![id(OPENING)],
        by: Transform::Move {
            by: [30.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    assert!(door(&s, OPENING).roof.is_none());
    assert!(near(shape(&s).area, 60.0));
}

#[test]
fn a_roof_raised_by_a_setting_takes_what_lies_in_it_up() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[edit(
        json!({ "do": "change_roofs", "ids": [id(ROOF)], "settings": { "elevation": 2.0 } }),
    )])
    .unwrap();
    assert!(near(door(&s, OPENING).point[2], 2.0 + TAN));
}

#[test]
fn only_what_lies_in_a_roof_has_the_newest_version() {
    let mut s = roof("gable", true);
    let wall = add_wall(5, [20.0, 0.0], [24.0, 0.0]);
    s.apply(&[wall]).unwrap();
    from_curve(&mut s, "opening", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    assert_eq!(door(&s, OPENING).version, VERSION);
    // A style that was changed has made the file 7 for everything since 0.1.2, but a roof makes no wall newer than that.
    assert!(s.model().walls[&id(5)].version <= curvalite_core::model::VERSION_OF_LOOKS);
    assert_eq!(s.model().roofs[&id(ROOF)].version, 1);
    let record = serde_json::to_string(&door(&s, OPENING)).unwrap();
    assert!(record.contains("\"roof\""), "{record}");
    s.apply(&[Edit::Delete {
        ids: vec![id(OPENING)],
    }])
    .unwrap();
    let plain = serde_json::to_string(&s.model().walls[&id(5)]).unwrap();
    assert!(!plain.contains("roof"));
}

#[test]
fn what_lies_in_a_roof_is_read_again_from_its_record() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "window", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    let text = serde_json::to_string(&door(&s, OPENING)).unwrap();
    let back: curvalite_core::Door = serde_json::from_str(&text).unwrap();
    assert_eq!(back.roof, door(&s, OPENING).roof);
}

/// The height that a roof gives to what lies in it is the height of its solid, whichever part of the roof lies at the boundary.
#[test]
fn the_object_stands_on_the_top_of_the_solid_whichever_part_of_the_roof_is_at_the_boundary() {
    for alignment in ["top", "centre", "bottom"] {
        let mut s = roof("gable", true);
        s.apply(&[edit(json!({ "do": "change_roofs", "ids": [id(ROOF)], "settings": { "alignment": alignment } }))])
            .unwrap();
        let ridge = {
            let mut edges = Vec::new();
            let c = shape(&s);
            curvalite_core::preview::solid_lines(
                c.solid.as_ref().unwrap(),
                &mut edges,
                &mut Vec::new(),
            );
            edges
                .iter()
                .flatten()
                .map(|p| p[2])
                .fold(f64::MIN, f64::max)
                * c.scale
        };
        // A click on the top of the solid, one metre from the ridge in plan, is on the roof when the roof knows where its top is.
        let mut settings = json!(DoorKind::Opening.starting_settings());
        settings["style"] = json!("Standard");
        s.apply(&[edit(
            json!({ "do": "add_door", "id": id(OPENING), "kind": "opening",
            "at": [5.0, 2.0, ridge - TAN], "direction": [1.0, 0.0], "settings": settings }),
        )])
        .unwrap();
        assert!(
            door(&s, OPENING).roof.is_some(),
            "{alignment}: the top is not where the solid has it ({ridge})"
        );
    }
}

#[test]
fn the_tag_of_a_window_in_a_roof_goes_where_the_roof_goes_and_away_with_it() {
    let mut s = roof("gable", true);
    from_curve(&mut s, "window", OPENING, &on_the_slope(1.0, 2.0)).unwrap();
    s.apply(&[edit(
        json!({ "do": "add_tag", "id": id(7), "element": id(OPENING), "settings": {} }),
    )])
    .unwrap();
    let base = |s: &Session| {
        let tag = &s.model().tags[&id(7)];
        (tag.point, door(s, OPENING).point[2])
    };
    let (before, z) = base(&s);
    assert!(near(z, TAN));
    s.apply(&[Edit::Transform {
        ids: vec![id(ROOF)],
        by: Transform::Move {
            by: [1.0, 0.0, 0.0],
        },
    }])
    .unwrap();
    let (after, _) = base(&s);
    assert!(near(after[0] - before[0], 1.0), "{before:?} {after:?}");
    s.apply(&[edit(json!({ "do": "delete", "ids": [id(ROOF)] }))])
        .unwrap();
    assert!(s.model().tags.is_empty() && s.model().doors.is_empty());
}
