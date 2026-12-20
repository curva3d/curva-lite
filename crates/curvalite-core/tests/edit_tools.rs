//! Flip, split, another path and fillet.

mod common;

use common::{add_door, add_wall, door, id, openings, session, styled, wall};
use curvalite_core::area::Area;
use curvalite_core::edit_tools::ToolEdit;
use curvalite_core::model::{Alignment, End, Side};
use curvalite_core::slab::Outline;
use curvalite_core::{Edit, Session, SlabSettings, Wall};
use serde_json::{Map, json};

fn tool(t: ToolEdit) -> Edit {
    Edit::Tool(t)
}

fn flip(s: &mut Session, ids: &[u128]) {
    let ids = ids.iter().map(|n| id(*n)).collect();
    s.apply(&[tool(ToolEdit::Flip { ids })]).unwrap();
}

fn split(s: &mut Session, n: u128, at: &[[f64; 2]], new: &[u128]) -> Vec<String> {
    let edit = tool(ToolEdit::Split {
        id: id(n),
        at: at.to_vec(),
        new_ids: new.iter().map(|n| id(*n)).collect(),
    });
    let said = s.apply(&[edit]).unwrap();
    said.problems.into_iter().map(|p| p.message).collect()
}

fn set_path(s: &mut Session, n: u128, path: &[[f64; 3]]) -> Result<(), String> {
    let edit = tool(ToolEdit::SetPath {
        id: id(n),
        path: path.to_vec(),
    });
    s.apply(&[edit]).map(|_| ()).map_err(|e| e.0)
}

fn fillet(
    s: &mut Session,
    a: u128,
    b: u128,
    near: ([f64; 3], [f64; 3]),
    radius: f64,
) -> Result<(), String> {
    let edit = tool(ToolEdit::Fillet {
        first: id(a),
        second: id(b),
        near_first: near.0,
        near_second: near.1,
        radius,
        join: false,
        trim: true,
    });
    s.apply(&[edit]).map(|_| ()).map_err(|e| e.0)
}

fn two_layers() -> Edit {
    // The first style that is not the same on both sides.
    Edit::AddWall {
        id: id(1),
        start: [0.0, 0.0],
        end: [4.0, 0.0],
        refuse_double: false,
        settings: curvalite_core::WallSettings {
            style: "Outside wall 350 mm".into(),
            alignment: Alignment::Left,
            alignment_offset: 0.05,
            ..Default::default()
        },
    }
}

#[test]
fn a_flipped_wall_stays_in_place_and_flipping_twice_gives_it_back() {
    let mut s = session();
    s.apply(&[two_layers()]).unwrap();
    let before = wall(&s, 1);
    let area = common::area(&common::shape(&s, 1));
    flip(&mut s, &[1]);
    let flipped = wall(&s, 1);
    assert_eq!((flipped.start, flipped.end), (before.end, before.start));
    assert_eq!(flipped.settings.alignment, Alignment::Right);
    assert_eq!(flipped.settings.alignment_offset, -0.05);
    // Where the wall stands does not change, only which layer is on which side.
    let now = common::shape(&s, 1);
    assert!((common::area(&now) - area).abs() < 1e-9);
    flip(&mut s, &[1]);
    assert_eq!(wall(&s, 1), before);
}

#[test]
fn centre_alignment_stays_when_a_wall_is_flipped() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    flip(&mut s, &[1]);
    assert_eq!(wall(&s, 1).settings.alignment, Alignment::Centre);
}

#[test]
fn doors_in_a_flipped_wall_stay_where_they_are_and_open_the_same_way() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [1.0, 0.0])])
        .unwrap();
    let before = door(&s, 2);
    flip(&mut s, &[1]);
    let after = door(&s, 2);
    assert_eq!(after.point, before.point);
    assert_eq!(after.host.as_ref().unwrap().at, 3.0);
    assert_eq!(openings(&s, 1), 1);
    // The wall runs the other way, so the sides are named the other way.
    assert_eq!(after.settings.opens_to, Side::Right);
    assert_eq!(after.settings.hinge, End::End);
    flip(&mut s, &[1]);
    assert_eq!(door(&s, 2), before);
}

#[test]
fn a_door_that_is_flipped_turns_half_round_in_its_place() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [1.0, 0.0])])
        .unwrap();
    let before = door(&s, 2);
    flip(&mut s, &[2]);
    let after = door(&s, 2);
    assert_eq!(after.point, before.point);
    assert_eq!(after.host, before.host);
    assert_eq!(after.settings.opens_to, Side::Right);
    assert_eq!(after.settings.hinge, End::End);
    assert_eq!(after.settings.width, before.settings.width);
    flip(&mut s, &[2]);
    assert_eq!(door(&s, 2), before);
}

#[test]
fn only_what_has_a_direction_can_be_flipped() {
    let mut s = session();
    s.apply(&[Edit::AddSlab {
        id: id(5),
        outline: Outline::Rectangle {
            from: [0.0, 0.0],
            to: [2.0, 2.0],
            along: [1.0, 0.0],
        },
        settings: SlabSettings::default(),
    }])
    .unwrap();
    let edit = tool(ToolEdit::Flip { ids: vec![id(5)] });
    assert!(s.apply(&[edit]).unwrap_err().0.contains("can be flipped"));
}

#[test]
fn a_split_wall_keeps_its_settings_and_its_doors_go_with_the_part_that_has_their_middle() {
    let mut s = session();
    let mut own = Map::new();
    own.insert("name".into(), json!("North"));
    own.insert("height".into(), json!(3.1));
    s.apply(&[
        add_wall(1, [0.0, 0.0], [9.0, 0.0]),
        Edit::ChangeWalls {
            ids: vec![id(1)],
            settings: own,
        },
        add_door(10, [1.0, 0.0]),
        add_door(11, [4.5, 0.0]),
        add_door(12, [8.0, 0.0]),
    ])
    .unwrap();
    let said = split(&mut s, 1, &[[3.0, 2.0], [6.0, -1.0]], &[2, 3]);
    assert!(said.iter().any(|m| m.contains("3 parts")));
    let parts: Vec<Wall> = [1, 2, 3].map(|n| wall(&s, n)).to_vec();
    assert_eq!(
        parts
            .iter()
            .map(|w| (w.start[0], w.end[0]))
            .collect::<Vec<_>>(),
        vec![(0.0, 3.0), (3.0, 6.0), (6.0, 9.0)]
    );
    for w in &parts {
        assert_eq!(w.settings.name, "North");
        assert_eq!(w.settings.height, Some(3.1));
        assert_eq!(w.settings.style, parts[0].settings.style);
        assert_eq!(w.order, parts[0].order);
    }
    let host = |n| door(&s, n).host.unwrap();
    assert_eq!((host(10).wall, host(10).at), (id(1), 1.0));
    assert_eq!((host(11).wall, host(11).at), (id(2), 1.5));
    assert_eq!((host(12).wall, host(12).at), (id(3), 2.0));
    assert_eq!([1, 2, 3].map(|n| openings(&s, n)), [1, 1, 1]);
}

#[test]
fn a_door_over_a_cut_stays_whole_and_cuts_both_parts() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    // The door is 0.7 wide, so a cut at 2.1 lies in it. Its middle is in the first part.
    split(&mut s, 1, &[[2.1, 0.0]], &[7]);
    assert_eq!(door(&s, 2).host.unwrap().wall, id(1));
    assert_eq!((openings(&s, 1), openings(&s, 7)), (1, 1));
}

#[test]
fn a_cut_through_the_middle_of_a_door_gives_it_to_the_part_at_the_start() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    split(&mut s, 1, &[[2.0, 1.0]], &[7]);
    assert_eq!(door(&s, 2).host.unwrap().wall, id(1));
}

#[test]
fn points_at_the_ends_divide_nothing() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [4.0, 0.0])]).unwrap();
    let edit = tool(ToolEdit::Split {
        id: id(1),
        at: vec![[0.0, 0.0], [4.0, 1.0]],
        new_ids: vec![id(2), id(3)],
    });
    assert!(s.apply(&[edit]).unwrap_err().0.contains("No point divides"));
    assert_eq!(s.model().walls.len(), 1);
}

#[test]
fn beams_curtain_walls_and_railings_split_too() {
    let mut s = session();
    s.apply(&[
        Edit::AddMember {
            id: id(1),
            kind: curvalite_core::profile::MemberKind::Beam,
            start: [0.0, 0.0, 3.0],
            end: Some([4.0, 0.0, 5.0]),
            settings: Map::new(),
        },
        Edit::AddCurtainWall {
            id: id(2),
            start: [0.0, 5.0],
            end: [6.0, 5.0],
            settings: Map::new(),
        },
        Edit::AddRailing {
            id: id(3),
            points: vec![[0.0, 8.0, 0.0], [4.0, 8.0, 0.0], [4.0, 12.0, 0.0]],
            settings: Map::new(),
        },
    ])
    .unwrap();
    split(&mut s, 1, &[[1.0, 3.0]], &[11]);
    let (a, b) = (&s.model().members[&id(1)], &s.model().members[&id(11)]);
    assert_eq!(
        (a.ends()[1], b.ends()[0]),
        ([1.0, 0.0, 3.5], [1.0, 0.0, 3.5])
    );
    assert_eq!(b.ends()[1], [4.0, 0.0, 5.0]);
    split(&mut s, 2, &[[2.0, 0.0]], &[12]);
    assert_eq!(s.model().curtain_walls[&id(12)].start, [2.0, 5.0]);
    split(&mut s, 3, &[[4.0, 10.0]], &[13]);
    let (r, t) = (&s.model().railings[&id(3)], &s.model().railings[&id(13)]);
    assert_eq!(r.points().last().unwrap()[..2], [4.0, 10.0]);
    assert_eq!(t.points().len(), 2);
    assert_eq!(t.points()[0][..2], [4.0, 10.0]);
}

#[test]
fn a_slab_is_split_along_a_line() {
    let mut s = session();
    s.apply(&[Edit::AddSlab {
        id: id(5),
        outline: Outline::Rectangle {
            from: [0.0, 0.0],
            to: [4.0, 4.0],
            along: [1.0, 0.0],
        },
        settings: SlabSettings::default(),
    }])
    .unwrap();
    let edit = tool(ToolEdit::SplitSlab {
        id: id(5),
        line: vec![[1.0, -1.0], [1.0, 9.0]],
        new_id: id(6),
    });
    s.apply(&[edit]).unwrap();
    let size = |n| {
        s.model().slabs[&id(n)]
            .pieces()
            .map(Area::size)
            .sum::<f64>()
    };
    assert!((size(5) - 4.0).abs() < 1e-9 && (size(6) - 12.0).abs() < 1e-9);
    let miss = tool(ToolEdit::SplitSlab {
        id: id(5),
        line: vec![[10.0, -1.0], [10.0, 9.0]],
        new_id: id(7),
    });
    assert!(s.apply(&[miss]).is_err());
}

#[test]
fn a_wall_takes_a_new_path_and_its_doors_go_to_the_nearest_point() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [6.0, 0.0]), add_door(2, [2.0, 0.0])])
        .unwrap();
    set_path(&mut s, 1, &[[0.0, 5.0, 0.0], [0.0, 11.0, 0.0]]).unwrap();
    let w = wall(&s, 1);
    assert_eq!((w.start, w.end), ([0.0, 5.0], [0.0, 11.0]));
    let d = door(&s, 2);
    // Its place is past the start of the new path, so it is let go and stays where it was.
    assert!(d.host.is_none());
    assert_eq!(d.point[0], 2.0);
    assert_eq!(openings(&s, 1), 0);
}

#[test]
fn a_door_stays_beside_a_path_that_is_much_shorter() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [8.0, 0.0]), add_door(2, [7.0, 0.0])])
        .unwrap();
    set_path(&mut s, 1, &[[0.0, 0.0, 0.0], [2.0, 0.0, 0.0]]).unwrap();
    let d = door(&s, 2);
    assert!(d.host.is_none());
    assert_eq!(d.point[0], 7.0);
    assert_eq!(openings(&s, 1), 0);
}

#[test]
fn a_path_with_a_corner_or_a_slope_is_refused_for_a_wall() {
    let mut s = session();
    s.apply(&[add_wall(1, [0.0, 0.0], [6.0, 0.0])]).unwrap();
    let corner = [[0.0, 0.0, 0.0], [2.0, 0.0, 0.0], [2.0, 2.0, 0.0]];
    assert!(
        set_path(&mut s, 1, &corner)
            .unwrap_err()
            .contains("straight")
    );
    let up = [[0.0, 0.0, 0.0], [2.0, 0.0, 1.0]];
    assert!(set_path(&mut s, 1, &up).unwrap_err().contains("level"));
    assert_eq!(wall(&s, 1).end, [6.0, 0.0]);
}

#[test]
fn other_objects_take_another_path_too() {
    let mut s = session();
    s.apply(&[
        Edit::AddMember {
            id: id(1),
            kind: curvalite_core::profile::MemberKind::Beam,
            start: [0.0, 0.0, 3.0],
            end: Some([4.0, 0.0, 3.0]),
            settings: Map::new(),
        },
        Edit::AddRailing {
            id: id(3),
            points: vec![[0.0, 8.0, 0.0], [4.0, 8.0, 0.0]],
            settings: Map::new(),
        },
    ])
    .unwrap();
    set_path(&mut s, 1, &[[1.0, 1.0, 2.0], [1.0, 6.0, 2.0]]).unwrap();
    assert_eq!(
        s.model().members[&id(1)].ends(),
        [[1.0, 1.0, 2.0], [1.0, 6.0, 2.0]]
    );
    set_path(
        &mut s,
        3,
        &[[0.0, 0.0, 0.0], [3.0, 0.0, 0.0], [3.0, 3.0, 0.0]],
    )
    .unwrap();
    assert_eq!(s.model().railings[&id(3)].path.len(), 3);
}

#[test]
fn two_walls_meet_in_a_corner_with_a_radius_of_nothing() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [3.0, 0.0]),
        add_wall(2, [5.0, 1.0], [5.0, 4.0]),
        add_door(3, [1.0, 0.0]),
    ])
    .unwrap();
    fillet(&mut s, 1, 2, ([2.9, 0.0, 0.0], [5.0, 1.1, 0.0]), 0.0).unwrap();
    assert_eq!(wall(&s, 1).end, [5.0, 0.0]);
    assert_eq!(wall(&s, 2).start, [5.0, 0.0]);
    assert_eq!(openings(&s, 1), 1);
}

#[test]
fn a_fillet_cuts_back_what_goes_past_the_corner() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [7.0, 0.0]),
        add_wall(2, [5.0, -3.0], [5.0, 3.0]),
    ])
    .unwrap();
    fillet(&mut s, 1, 2, ([6.9, 0.0, 0.0], [5.0, 2.9, 0.0]), 0.0).unwrap();
    assert_eq!(wall(&s, 1).end, [5.0, 0.0]);
    assert_eq!(wall(&s, 2).end, [5.0, 0.0]);
}

#[test]
fn a_fillet_with_a_radius_waits_and_parallel_or_unlike_objects_are_refused() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [3.0, 0.0]),
        add_wall(2, [5.0, 1.0], [5.0, 4.0]),
        add_wall(3, [0.0, 2.0], [3.0, 2.0]),
        Edit::AddCurtainWall {
            id: id(4),
            start: [5.0, 1.0],
            end: [5.0, 4.0],
            settings: Map::new(),
        },
    ])
    .unwrap();
    let near = ([2.9, 0.0, 0.0], [5.0, 1.1, 0.0]);
    assert!(fillet(&mut s, 1, 2, near, 1.0).unwrap_err().contains("OPO"));
    assert!(
        fillet(&mut s, 1, 3, near, 0.0)
            .unwrap_err()
            .contains("parallel")
    );
    assert!(
        fillet(&mut s, 1, 4, near, 0.0)
            .unwrap_err()
            .contains("one kind")
    );
}

#[test]
fn walls_at_other_heights_are_not_in_one_plane() {
    let mut s = session();
    let mut up = Map::new();
    up.insert("elevation".into(), json!(3.0));
    s.apply(&[
        add_wall(1, [0.0, 0.0], [3.0, 0.0]),
        add_wall(2, [5.0, 1.0], [5.0, 4.0]),
        Edit::ChangeWalls {
            ids: vec![id(2)],
            settings: up,
        },
    ])
    .unwrap();
    let near = ([2.9, 0.0, 0.0], [5.0, 1.1, 3.0]);
    assert!(
        fillet(&mut s, 1, 2, near, 0.0)
            .unwrap_err()
            .contains("plane")
    );
}

#[test]
fn two_railings_can_become_one_with_join() {
    let mut s = session();
    s.apply(&[
        Edit::AddRailing {
            id: id(1),
            points: vec![[0.0, 0.0, 0.0], [3.0, 0.0, 0.0]],
            settings: Map::new(),
        },
        Edit::AddRailing {
            id: id(2),
            points: vec![[5.0, 1.0, 0.0], [5.0, 4.0, 0.0]],
            settings: Map::new(),
        },
    ])
    .unwrap();
    let edit = tool(ToolEdit::Fillet {
        first: id(1),
        second: id(2),
        near_first: [2.9, 0.0, 0.0],
        near_second: [5.0, 1.1, 0.0],
        radius: 0.0,
        join: true,
        trim: true,
    });
    s.apply(&[edit]).unwrap();
    assert!(!s.model().railings.contains_key(&id(2)));
    let p = s.model().railings[&id(1)].points();
    assert_eq!(
        p.iter().map(|q| [q[0], q[1]]).collect::<Vec<_>>(),
        vec![[0.0, 0.0], [5.0, 0.0], [5.0, 4.0]]
    );
}

#[test]
fn a_slab_is_split_along_the_whole_bent_line() {
    let mut s = session();
    s.apply(&[Edit::AddSlab {
        id: id(5),
        outline: Outline::Rectangle {
            from: [0.0, 0.0],
            to: [4.0, 4.0],
            along: [1.0, 0.0],
        },
        settings: SlabSettings::default(),
    }])
    .unwrap();
    let size = |s: &Session, n| {
        s.model().slabs[&id(n)]
            .pieces()
            .map(Area::size)
            .sum::<f64>()
    };
    // Up along x 1, then east along y 2: the line goes on past both ends.
    let bent = tool(ToolEdit::SplitSlab {
        id: id(5),
        line: vec![[1.0, -1.0], [1.0, 2.0], [3.0, 2.0]],
        new_id: id(6),
    });
    s.apply(&[bent]).unwrap();
    assert!((size(&s, 5) - 10.0).abs() < 1e-9, "left of the line");
    assert!((size(&s, 6) - 6.0).abs() < 1e-9, "right of the line");
    // A line that turns back on itself has no two sides.
    let mut s = session();
    s.apply(&[Edit::AddSlab {
        id: id(5),
        outline: Outline::Rectangle {
            from: [0.0, 0.0],
            to: [4.0, 4.0],
            along: [1.0, 0.0],
        },
        settings: SlabSettings::default(),
    }])
    .unwrap();
    let back = tool(ToolEdit::SplitSlab {
        id: id(5),
        line: vec![[1.0, -1.0], [1.0, 3.0], [2.0, 3.0], [2.0, 0.0]],
        new_id: id(6),
    });
    let error = s.apply(&[back]).unwrap_err();
    assert!(error.to_string().contains("bends back"), "{error}");
}

fn join(
    s: &mut Session,
    a: u128,
    b: u128,
    near: ([f64; 3], [f64; 3]),
) -> Result<Vec<String>, String> {
    let edit = tool(ToolEdit::Fillet {
        first: id(a),
        second: id(b),
        near_first: near.0,
        near_second: near.1,
        radius: 0.0,
        join: true,
        trim: true,
    });
    s.apply(&[edit])
        .map(|c| c.problems.into_iter().map(|p| p.message).collect())
        .map_err(|e| e.0)
}

#[test]
fn two_walls_on_one_line_become_one_wall_with_join_and_their_doors_go_along() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [3.0, 0.0]),
        add_wall(2, [3.0, 0.0], [6.0, 0.0]),
        add_door(3, [4.5, 0.0]),
    ])
    .unwrap();
    assert_eq!(door(&s, 3).host.as_ref().unwrap().wall, id(2));
    join(&mut s, 1, 2, ([2.9, 0.0, 0.0], [3.1, 0.0, 0.0])).unwrap();
    assert!(!s.model().walls.contains_key(&id(2)));
    let w = wall(&s, 1);
    assert_eq!((w.start, w.end), ([0.0, 0.0], [6.0, 0.0]));
    let host = door(&s, 3).host.clone().unwrap();
    assert_eq!(host.wall, id(1));
    assert!((host.at - 4.5).abs() < 1e-9);
    assert_eq!(openings(&s, 1), 1);
}

#[test]
fn walls_that_are_apart_or_unlike_do_not_become_one() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [3.0, 0.0]),
        add_wall(2, [4.0, 0.0], [6.0, 0.0]),
        styled(3, "Partition 100 mm", [3.0, 0.0], [5.0, 0.0]),
    ])
    .unwrap();
    let apart = join(&mut s, 1, 2, ([2.9, 0.0, 0.0], [4.1, 0.0, 0.0])).unwrap_err();
    assert!(apart.contains("apart"), "{apart}");
    let unlike = join(&mut s, 1, 3, ([2.9, 0.0, 0.0], [3.1, 0.0, 0.0])).unwrap_err();
    assert!(
        unlike.contains("another style") || unlike.contains("other settings"),
        "{unlike}"
    );
    assert!(s.model().walls.contains_key(&id(2)));
}

#[test]
fn walls_in_a_corner_with_join_meet_but_stay_two_and_say_so() {
    let mut s = session();
    s.apply(&[
        add_wall(1, [0.0, 0.0], [4.0, 0.0]),
        add_wall(2, [6.0, -3.0], [6.0, 3.0]),
    ])
    .unwrap();
    let told = join(&mut s, 1, 2, ([3.9, 0.0, 0.0], [6.0, -2.9, 0.0])).unwrap();
    assert!(
        told.iter().any(|m| m.contains("stay two objects")),
        "{told:?}"
    );
    assert_eq!(wall(&s, 1).end, [6.0, 0.0]);
    assert!(s.model().walls.contains_key(&id(2)));
}
