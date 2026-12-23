//! Extending walls, columns and curtain walls to slabs.

mod common;

use common::{add_wall, id, session, wall};
use curvalite_core::edit_tools::ToolEdit;
use curvalite_core::extend::{ExtendSide, Face};
use curvalite_core::profile::MemberKind;
use curvalite_core::slab::Outline;
use curvalite_core::{Edit, Session, SlabSettings, Wall};
use serde_json::{Map, json};

fn slab(n: u128, from: [f64; 2], to: [f64; 2], at: f64) -> Edit {
    let settings = SlabSettings {
        elevation: at,
        ..SlabSettings::default()
    };
    Edit::AddSlab {
        id: id(n),
        outline: Outline::Rectangle {
            from,
            to,
            along: [1.0, 0.0],
        },
        settings,
    }
}

fn extend(s: &mut Session, who: u128, side: ExtendSide, to: &[u128]) -> Vec<String> {
    let edit = Edit::Tool(ToolEdit::Extend {
        ids: vec![id(who)],
        side,
        to: to.iter().map(|n| id(*n)).collect(),
        faces: Vec::new(),
    });
    let changes = s.apply(&[edit]).unwrap();
    changes.problems.into_iter().map(|p| p.message).collect()
}

fn unextend(s: &mut Session, who: u128, to: Option<&[u128]>) {
    let edit = Edit::Tool(ToolEdit::Unextend {
        ids: vec![id(who)],
        to: to.map(|t| t.iter().map(|n| id(*n)).collect()),
    });
    s.apply(&[edit]).unwrap();
}

fn top(w: &Wall) -> f64 {
    w.settings.elevation + w.height().unwrap()
}

fn move_slab(s: &mut Session, n: u128, z: f64) {
    let mut m = Map::new();
    m.insert("elevation".into(), json!(z));
    s.apply(&[Edit::ChangeSlabs {
        ids: vec![id(n)],
        settings: m,
    }])
    .unwrap();
}

/// The height of the underside of a slab that is 4 by 4 and has its top at `z`.
fn under(s: &Session, n: u128) -> f64 {
    let slab = &s.model().slabs[&id(n)];
    slab.settings.elevation - slab.thickness()
}

fn setup() -> Session {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.5, 0.5], [3.5, 0.5]),
        slab(5, [0.0, 0.0], [4.0, 4.0], 3.5),
    ])
    .unwrap();
    s
}

#[test]
fn a_wall_goes_up_to_the_underside_of_a_slab_and_follows_it() {
    let mut s = setup();
    let t = under(&s, 5);
    assert!(extend(&mut s, 1, ExtendSide::Top, &[5]).is_empty());
    assert!((top(&wall(&s, 1)) - t).abs() < 1e-9);
    move_slab(&mut s, 5, 4.5);
    assert!((top(&wall(&s, 1)) - under(&s, 5)).abs() < 1e-9);
}

#[test]
fn a_wall_also_gets_shorter_and_gets_its_own_height_when_the_slab_is_below_its_foot() {
    let mut s = setup();
    extend(&mut s, 1, ExtendSide::Top, &[5]);
    move_slab(&mut s, 5, 2.0);
    assert!((top(&wall(&s, 1)) - under(&s, 5)).abs() < 1e-9);
    // Below the foot of the wall: its own height again.
    move_slab(&mut s, 5, -1.0);
    assert!((top(&wall(&s, 1)) - 2.7).abs() < 1e-9);
    assert!(wall(&s, 1).extended.is_some());
}

#[test]
fn deleting_the_slab_gives_back_the_own_height() {
    let mut s = setup();
    extend(&mut s, 1, ExtendSide::Top, &[5]);
    s.apply(&[Edit::Delete { ids: vec![id(5)] }]).unwrap();
    let w = wall(&s, 1);
    assert!(w.extended.is_none());
    assert_eq!(w.settings.height, None);
}

#[test]
fn of_two_slabs_above_each_other_the_lower_one_counts() {
    let mut s = setup();
    s.apply(&[slab(6, [0.0, 0.0], [4.0, 4.0], 7.0)]).unwrap();
    extend(&mut s, 1, ExtendSide::Top, &[5, 6]);
    assert!((top(&wall(&s, 1)) - under(&s, 5)).abs() < 1e-9);
    extend(&mut s, 1, ExtendSide::Top, &[6]);
    assert!(
        (top(&wall(&s, 1)) - under(&s, 5)).abs() < 1e-9,
        "adds, and keeps the first"
    );
}

#[test]
fn a_wall_steps_under_a_slab_over_a_part_of_it_and_a_column_says_why_it_cannot() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.5, 0.5], [5.5, 0.5]),
        slab(5, [0.0, 0.0], [4.0, 4.0], 3.5),
    ])
    .unwrap();
    let said = extend(&mut s, 1, ExtendSide::Top, &[5]);
    assert!(said.is_empty(), "{said:?}");
    assert!((top(&wall(&s, 1)) - under(&s, 5)).abs() < 1e-9);
}

#[test]
fn a_wall_on_the_edge_of_a_slab_is_covered() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        slab(5, [0.0, 0.0], [4.0, 4.0], 3.5),
    ])
    .unwrap();
    assert!(extend(&mut s, 1, ExtendSide::Top, &[5]).is_empty());
}

#[test]
fn a_wall_under_a_hole_is_not_covered() {
    let mut s = setup();
    let hole = curvalite_core::area::Area {
        boundary: vec![[1.0, 0.0], [2.0, 0.0], [2.0, 1.0], [1.0, 1.0]],
        holes: Vec::new(),
    };
    s.apply(&[Edit::SubtractFromSlabs {
        ids: vec![id(5)],
        areas: vec![hole],
    }])
    .unwrap();
    // The hole is a part that the slab does not cover, so the top steps around it.
    assert!(extend(&mut s, 1, ExtendSide::Top, &[5]).is_empty());
    assert_eq!(wall(&s, 1).version, curvalite_core::versions::WALL_STEPPED);
}

#[test]
fn extending_down_reaches_the_top_of_a_slab_below() {
    let mut s = session();
    let mut up = Map::new();
    up.insert("elevation".into(), json!(1.0));
    s.apply(&[
        add_wall(1, [0.5, 0.5], [3.5, 0.5]),
        Edit::ChangeWalls {
            ids: vec![id(1)],
            settings: up,
        },
        slab(5, [0.0, 0.0], [4.0, 4.0], 0.2),
    ])
    .unwrap();
    extend(&mut s, 1, ExtendSide::Bottom, &[5]);
    let w = wall(&s, 1);
    assert!((w.settings.elevation - 0.2).abs() < 1e-9);
    assert!((top(&w) - 3.7).abs() < 1e-9, "its top stays");
}

#[test]
fn unextend_lets_go_of_all_or_of_the_ones_named() {
    let mut s = setup();
    s.apply(&[slab(6, [0.0, 0.0], [4.0, 4.0], 7.0)]).unwrap();
    extend(&mut s, 1, ExtendSide::Top, &[5, 6]);
    unextend(&mut s, 1, Some(&[5]));
    assert!((top(&wall(&s, 1)) - under(&s, 6)).abs() < 1e-9);
    unextend(&mut s, 1, None);
    let w = wall(&s, 1);
    assert!(w.extended.is_none() && w.settings.height.is_none());
}

#[test]
fn a_height_that_the_user_types_is_the_own_height_afterwards() {
    let mut s = setup();
    extend(&mut s, 1, ExtendSide::Top, &[5]);
    move_slab(&mut s, 5, -1.0);
    let mut m = Map::new();
    m.insert("height".into(), json!(2.0));
    s.apply(&[Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: m,
    }])
    .unwrap();
    move_slab(&mut s, 5, 9.0);
    move_slab(&mut s, 5, -1.0);
    assert_eq!(wall(&s, 1).settings.height, Some(2.0));
}

#[test]
fn columns_and_curtain_walls_extend_too_and_beams_do_not() {
    let mut s = session();
    s.apply(&[
        Edit::AddMember {
            id: id(1),
            kind: MemberKind::Column,
            start: [1.0, 1.0, 0.0],
            end: None,
            settings: Map::new(),
        },
        Edit::AddCurtainWall {
            id: id(2),
            start: [0.5, 2.0],
            end: [3.5, 2.0],
            settings: Map::new(),
        },
        Edit::AddMember {
            id: id(3),
            kind: MemberKind::Beam,
            start: [0.0, 0.0, 3.0],
            end: Some([2.0, 0.0, 3.0]),
            settings: Map::new(),
        },
        slab(5, [0.0, 0.0], [4.0, 4.0], 3.5),
    ])
    .unwrap();
    let t = under(&s, 5);
    for who in [1, 2] {
        extend(&mut s, who, ExtendSide::Top, &[5]);
    }
    let column = &s.model().members[&id(1)];
    assert!((column.ends()[1][2] - t).abs() < 1e-9);
    let curtain = &s.model().curtain_walls[&id(2)];
    assert!((curtain.settings.elevation + curtain.height() - t).abs() < 1e-9);
    let edit = Edit::Tool(ToolEdit::Extend {
        ids: vec![id(3)],
        side: ExtendSide::Top,
        to: vec![id(5)],
        faces: Vec::new(),
    });
    assert!(s.apply(&[edit]).is_err());
    move_slab(&mut s, 5, 5.0);
    let column = &s.model().members[&id(1)];
    assert!((column.ends()[1][2] - under(&s, 5)).abs() < 1e-9);
}

#[test]
fn an_extension_survives_saving_and_opening() {
    let mut s = setup();
    extend(&mut s, 1, ExtendSide::Top, &[5]);
    let text = serde_json::to_string(&wall(&s, 1)).unwrap();
    let back: Wall = serde_json::from_str(&text).unwrap();
    assert_eq!(back, wall(&s, 1));
    assert!(back.extended.is_some());
    // A wall that was never extended has no trace of it in its record.
    let plain = serde_json::to_string(&wall(&session_with_wall(), 1)).unwrap();
    assert!(!plain.contains("extended"));
}

fn session_with_wall() -> Session {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [1.0, 0.0])]).unwrap();
    s
}

#[test]
fn a_wall_that_does_not_reach_anything_is_refused_for_other_objects() {
    let mut s = setup();
    let edit = Edit::Tool(ToolEdit::Extend {
        ids: vec![id(1)],
        side: ExtendSide::Top,
        to: vec![id(1)],
        faces: Vec::new(),
    });
    assert!(s.apply(&[edit]).unwrap_err().0.contains("slabs"));
}

#[test]
fn older_versions_leave_what_reaches_a_slab_alone() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.5, 0.5], [3.5, 0.5]),
        add_wall(6, [0.5, 3.5], [3.5, 3.5]),
        Edit::AddMember {
            id: id(2),
            kind: MemberKind::Column,
            start: [1.0, 1.0, 0.0],
            end: None,
            settings: Map::new(),
        },
        Edit::AddCurtainWall {
            id: id(3),
            start: [0.5, 2.0],
            end: [3.5, 2.0],
            settings: Map::new(),
        },
        slab(5, [0.0, 0.0], [4.0, 4.0], 3.5),
    ])
    .unwrap();
    let versions = |s: &Session| {
        let m = s.model();
        (
            m.walls.values().map(|w| w.version).collect::<Vec<_>>(),
            m.members[&id(2)].version,
            m.curtain_walls[&id(3)].version,
        )
    };
    assert_eq!(
        versions(&s),
        (vec![1, 1], 1, 1),
        "nothing reaches a slab yet"
    );
    assert_eq!(curvalite_core::model::VERSION_OF_LOOKS, 7);
    assert_eq!(curvalite_core::model::VERSION, 8);
    for who in [1, 2, 3] {
        extend(&mut s, who, ExtendSide::Top, &[5]);
    }
    // The whole model, as with openings: a version that refuses one wall still changes its neighbours.
    assert_eq!(versions(&s), (vec![7, 7], 2, 2));
    // Both versions are above what 0.1.0 reads (6, 1 and 1), so it refuses them with a message.
    let (reads_wall, reads_member, reads_curtain_wall) = (6, 1, 1);
    assert!(wall(&s, 1).version > reads_wall);
    assert!(s.model().members[&id(2)].version > reads_member);
    assert!(s.model().curtain_walls[&id(3)].version > reads_curtain_wall);
    // A reader that has not got this version refuses a record above its own, as data from a newer version.
    let mut newer = wall(&s, 1);
    newer.version = curvalite_core::versions::WALL_STEPPED + 1;
    assert!(newer.check().unwrap_err().0.contains("newer version"));
    let record = serde_json::to_value(wall(&s, 1)).unwrap();
    assert_eq!(record["version"], 7);
    assert!(record.get("extended").is_some());
    for who in [1, 2, 3] {
        unextend(&mut s, who, None);
    }
    assert_eq!(
        versions(&s),
        (vec![1, 1], 1, 1),
        "letting go gives the old versions back"
    );
}

fn face(n: u128, side: ExtendSide, z: f64, from: [f64; 2], to: [f64; 2]) -> Face {
    Face {
        id: id(n),
        side,
        z,
        boundary: vec![from, [to[0], from[1]], to, [from[0], to[1]]],
        holes: Vec::new(),
    }
}

fn reach_faces(s: &mut Session, who: u128, side: ExtendSide, faces: Vec<Face>) -> Vec<String> {
    let edit = Edit::Tool(ToolEdit::Extend {
        ids: vec![id(who)],
        side,
        to: Vec::new(),
        faces,
    });
    s.apply(&[edit])
        .unwrap()
        .problems
        .into_iter()
        .map(|p| p.message)
        .collect()
}

fn update(s: &mut Session, objects: &[u128], faces: Vec<Face>) {
    let edit = Edit::Tool(ToolEdit::UpdateReach {
        objects: objects.iter().map(|n| id(*n)).collect(),
        faces,
    });
    s.apply(&[edit]).unwrap();
}

#[test]
fn a_wall_reaches_a_level_surface_and_follows_it_when_it_moves_or_goes() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.5, 0.5], [3.5, 0.5])]).unwrap();
    let up = face(90, ExtendSide::Top, 3.4, [0.0, 0.0], [4.0, 4.0]);
    assert!(reach_faces(&mut s, 1, ExtendSide::Top, vec![up]).is_empty());
    assert!((top(&wall(&s, 1)) - 3.4).abs() < 1e-9);
    // The surface moves: the caller says so, and the wall goes along.
    update(
        &mut s,
        &[90],
        vec![face(90, ExtendSide::Top, 3.9, [0.0, 0.0], [4.0, 4.0])],
    );
    assert!((top(&wall(&s, 1)) - 3.9).abs() < 1e-9);
    // It moves away from the wall: it no longer covers it, so the wall has its own height.
    update(
        &mut s,
        &[90],
        vec![face(90, ExtendSide::Top, 3.9, [10.0, 10.0], [12.0, 12.0])],
    );
    assert!((top(&wall(&s, 1)) - 2.7).abs() < 1e-9);
    // It is gone: the link stops.
    update(&mut s, &[90], Vec::new());
    assert!(wall(&s, 1).extended.is_none());
}

#[test]
fn a_surface_and_a_slab_together_give_the_lower_one_and_the_bottom_reaches_a_face_below() {
    let mut s = setup();
    // The slab has its underside at 3.5 minus its thickness.
    let low = under(&s, 5);
    extend(&mut s, 1, ExtendSide::Top, &[5]);
    let up = face(90, ExtendSide::Top, low - 0.5, [0.0, 0.0], [4.0, 4.0]);
    reach_faces(&mut s, 1, ExtendSide::Top, vec![up]);
    assert!(
        (top(&wall(&s, 1)) - (low - 0.5)).abs() < 1e-9,
        "the lower of the two"
    );
    let down = face(91, ExtendSide::Bottom, 0.4, [0.0, 0.0], [4.0, 4.0]);
    reach_faces(&mut s, 1, ExtendSide::Bottom, vec![down]);
    assert!((wall(&s, 1).settings.elevation - 0.4).abs() < 1e-9);
}

#[test]
fn a_face_with_no_outline_is_refused_and_letting_go_of_a_surface_works() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.5, 0.5], [3.5, 0.5])]).unwrap();
    let mut bad = face(90, ExtendSide::Top, 3.4, [0.0, 0.0], [4.0, 4.0]);
    bad.boundary.truncate(2);
    let edit = Edit::Tool(ToolEdit::Extend {
        ids: vec![id(1)],
        side: ExtendSide::Top,
        to: Vec::new(),
        faces: vec![bad],
    });
    assert!(s.apply(&[edit]).is_err());
    reach_faces(
        &mut s,
        1,
        ExtendSide::Top,
        vec![face(90, ExtendSide::Top, 3.4, [0.0, 0.0], [4.0, 4.0])],
    );
    unextend(&mut s, 1, Some(&[90]));
    assert!(wall(&s, 1).extended.is_none());
    assert!((top(&wall(&s, 1)) - 2.7).abs() < 1e-9);
}

#[test]
fn a_surface_that_covers_only_a_part_says_so_and_changes_nothing() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.5, 0.5], [3.5, 0.5])]).unwrap();
    let part = face(90, ExtendSide::Top, 3.4, [0.0, 0.0], [2.0, 2.0]);
    let told = reach_faces(&mut s, 1, ExtendSide::Top, vec![part]);
    assert!(told.iter().any(|m| m.contains("part")), "{told:?}");
    assert!((top(&wall(&s, 1)) - 2.7).abs() < 1e-9);
}

#[test]
fn an_elevation_that_the_user_types_does_not_make_the_extended_height_its_own() {
    let mut s = setup();
    extend(&mut s, 1, ExtendSide::Top, &[5]);
    let mut m = Map::new();
    m.insert("elevation".into(), json!(0.5));
    s.apply(&[Edit::ChangeWalls {
        ids: vec![id(1)],
        settings: m,
    }])
    .unwrap();
    unextend(&mut s, 1, None);
    let w = wall(&s, 1);
    assert_eq!(w.settings.elevation, 0.5);
    assert_eq!(w.settings.height, None, "the height of the style again");
}

#[test]
fn a_new_unit_keeps_what_an_extended_wall_goes_back_to() {
    let mut s = setup();
    extend(&mut s, 1, ExtendSide::Top, &[5]);
    let change = Edit::ChangeUnit {
        ids: vec![id(1)],
        factor: 1000.0,
    };
    s.apply(&[change]).unwrap();
    // The slab follows too, in the new unit; the wall then settles again and must not take its height for its own.
    move_slab(&mut s, 5, 3600.0);
    unextend(&mut s, 1, None);
    let after = wall(&s, 1);
    assert_eq!(after.settings.height, None, "the height of the style again");
    assert_eq!(after.settings.elevation, 0.0);
}
