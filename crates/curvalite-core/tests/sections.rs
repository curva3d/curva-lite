//! Section lines: how they are drawn, changed and named, and what limits the view.

mod common;

use common::{add_wall, id, session};
use curvalite_core::model::{End, Side};
use curvalite_core::plan::Point;
use curvalite_core::session::Changes;
use curvalite_core::{Edit, Section, SectionSettings, Session, Transform};
use serde_json::json;

fn draw(n: u128, start: Point, end: Point, towards: Point) -> Edit {
    Edit::AddSection {
        id: id(n),
        start,
        end,
        towards: Some(towards),
        settings: SectionSettings::default(),
    }
}

/// A line along x that looks up, 3 m deep.
fn one(n: u128) -> Edit {
    draw(n, [0.0, 0.0], [4.0, 0.0], [1.0, 3.0])
}

fn section(s: &Session, n: u128) -> Section {
    s.model().sections[&id(n)].clone()
}

fn reference(s: &Session, n: u128) -> String {
    section(s, n).settings.reference
}

fn name(n: u128, reference: &str) -> Edit {
    let settings = json!({ "reference": reference });
    Edit::ChangeSections {
        ids: vec![id(n)],
        settings: settings.as_object().unwrap().clone(),
    }
}

/// Whether everything that limits the view keeps this point.
fn sees(changes: &Changes, p: Point) -> bool {
    changes.sections[0]
        .limits
        .iter()
        .all(|l| (p[0] - l.point[0]) * l.keeps[0] + (p[1] - l.point[1]) * l.keeps[1] > 0.0)
}

#[test]
fn the_side_and_the_depth_come_from_a_point() {
    let mut s = session();
    let made = s.apply(&[one(1)]).unwrap();
    let first = section(&s, 1);
    assert_eq!((first.looks_to, first.settings.depth), (Side::Left, 3.0));
    assert_eq!(made.sections[0].looks, [0.0, 1.0]);
    s.apply(&[draw(2, [0.0, 0.0], [4.0, 0.0], [9.0, -2.0])])
        .unwrap();
    let second = section(&s, 2);
    assert_eq!((second.looks_to, second.settings.depth), (Side::Right, 2.0));
}

#[test]
fn the_view_ends_at_the_line_the_depth_and_both_ends() {
    let mut s = session();
    let seen = s.apply(&[one(1)]).unwrap();
    assert!(sees(&seen, [2.0, 1.0]));
    for outside in [[2.0, -0.1], [2.0, 3.1], [-0.1, 1.0], [4.1, 1.0]] {
        assert!(!sees(&seen, outside), "{outside:?}");
    }
    let turned = s.apply(&[Edit::ReverseSections { ids: vec![id(1)] }]);
    let turned = turned.unwrap();
    assert!(sees(&turned, [2.0, -1.0]) && !sees(&turned, [2.0, 1.0]));
}

#[test]
fn a_slanted_section_is_limited_along_its_own_line() {
    let mut s = session();
    let seen = s
        .apply(&[draw(1, [0.0, 0.0], [3.0, 3.0], [0.0, 2.0])])
        .unwrap();
    assert!(sees(&seen, [1.0, 2.0]));
    assert!(!sees(&seen, [0.0, 2.9]) && !sees(&seen, [2.0, 1.0]));
}

#[test]
fn the_elevation_does_not_change_the_cut() {
    let mut s = session();
    let before = s.apply(&[one(1)]).unwrap().sections[0].clone();
    let by = Transform::Move {
        by: [0.0, 0.0, 6.0],
    };
    let up = s
        .apply(&[Edit::Transform {
            ids: vec![id(1)],
            by,
        }])
        .unwrap();
    let up = &up.sections[0];
    assert_eq!(up.record.settings.elevation, 6.0);
    assert_eq!((up.limits, up.shape_changed), (before.limits, false));
}

#[test]
fn a_new_one_gets_the_next_free_reference() {
    let mut s = session();
    s.apply(&[one(1), one(2), one(3)]).unwrap();
    assert_eq!([1, 2, 3].map(|n| reference(&s, n)), ["S1", "S2", "S3"]);
    s.apply(&[name(2, "s1 ")]).unwrap();
    assert_eq!(s.model().next_reference(), "S2");
    s.apply(&[Edit::Delete { ids: vec![id(1)] }, one(4)])
        .unwrap();
    assert_eq!(reference(&s, 4), "S2");
}

#[test]
fn a_copy_gets_the_next_free_reference_and_a_lone_one_keeps_its_own() {
    let mut s = session();
    s.apply(&[one(1), name(1, "A")]).unwrap();
    let by = Transform::Move {
        by: [0.0, 9.0, 0.0],
    };
    let ids = vec![(id(1), id(2)), (id(1), id(3))];
    s.apply(&[Edit::Copy { ids, by }]).unwrap();
    assert_eq!([1, 2, 3].map(|n| reference(&s, n)), ["A", "S1", "S2"]);
    // As for a paste: they are put back with the reference they had.
    let mut pasted = [section(&s, 1), section(&s, 2)];
    (pasted[0].id, pasted[1].id) = (id(4), id(5));
    pasted[1].settings.reference = "B".into();
    let restore = Edit::Restore {
        walls: Vec::new(),
        doors: Vec::new(),
        sections: pasted.to_vec(),
        slabs: Vec::new(),
        members: Vec::new(),
        stairs: Vec::new(),
        railings: Vec::new(),
        curtain_walls: Vec::new(),
        spaces: Vec::new(),
        slab_styles: None,
        column_styles: None,
        beam_styles: None,
        window_styles: None,
        stair_styles: None,
        railing_styles: None,
        curtain_wall_styles: None,
        space_styles: None,
        removed: Vec::new(),
        styles: None,
    };
    let ids = vec![id(4), id(5)];
    s.apply(&[restore, Edit::RenumberSections { ids }]).unwrap();
    assert_eq!([4, 5].map(|n| reference(&s, n)), ["S3", "B"]);
    assert_eq!(s.model().section_list().next, "S4");
}

#[test]
fn the_list_is_by_reference() {
    let mut s = session();
    s.apply(&[one(1), one(2), one(3), name(1, "S10")]).unwrap();
    s.apply(&[name(3, "B")]).unwrap();
    assert_eq!(s.model().section_list().order, [id(3), id(2), id(1)]);
}

#[test]
fn control_points_change_the_ends_and_the_depth() {
    let mut s = session();
    s.apply(&[one(1)]).unwrap();
    let end = Edit::MoveSectionEnd {
        id: id(1),
        end: End::End,
        to: [0.0, 5.0],
    };
    let moved = s.apply(&[end]).unwrap();
    let h = &moved.sections[0].handles;
    assert_eq!((h.start, h.end), ([0.0; 3], [0.0, 5.0, 0.0]));
    assert_eq!(h.depth, [-3.0, 2.5, 0.0]);
    let to = [4.0, 1.0];
    s.apply(&[Edit::MoveSectionDepth { id: id(1), to }])
        .unwrap();
    let after = section(&s, 1);
    assert_eq!((after.looks_to, after.settings.depth), (Side::Right, 4.0));
}

#[test]
fn it_keeps_looking_at_the_same_things_when_it_is_transformed() {
    let mut s = session();
    s.apply(&[one(1)]).unwrap();
    let mut transform = |by: Transform| {
        let ids = vec![id(1)];
        s.apply(&[Edit::Transform { ids, by }]).unwrap().sections[0].clone()
    };
    let mirrored = transform(Transform::Mirror {
        point: [0.0, 0.0],
        direction: [1.0, 0.0],
    });
    assert_eq!(mirrored.looks, [0.0, -1.0]);
    let turned = transform(Transform::Rotate {
        centre: [0.0, 0.0],
        angle: 180.0,
    });
    assert_eq!(turned.looks, [0.0, 1.0]);
    // Its text must not be upside down.
    assert!(turned.texts.iter().all(|t| t.turned));
    let deeper = transform(Transform::Scale {
        centre: [0.0; 3],
        direction: [0.0, 1.0, 0.0],
        factor: 2.0,
    });
    assert_eq!(deeper.record.settings.depth, 6.0);
    let longer = transform(Transform::Scale {
        centre: [0.0; 3],
        direction: [1.0, 0.0, 0.0],
        factor: 2.0,
    });
    assert_eq!(longer.record.settings.depth, 6.0);
    assert_eq!(longer.handles.end, [-8.0, 0.0, 0.0]);
}

#[test]
fn another_unit_changes_the_sizes_and_back_again() {
    let mut s = session();
    s.apply(&[one(1)]).unwrap();
    let before = section(&s, 1);
    let unit = |factor: f64| Edit::ChangeUnit {
        ids: vec![id(1)],
        factor,
    };
    let small = s.apply(&[unit(0.001)]).unwrap();
    assert!((small.sections[0].record.settings.depth - 0.003).abs() < 1e-12);
    // The arrows become smaller too, so the block stays as it is.
    assert_eq!(small.sections[0].scale, 0.001);
    s.apply(&[unit(1000.0)]).unwrap();
    let after = section(&s, 1);
    assert_eq!(after.scale, 1.0);
    assert!((after.settings.depth - before.settings.depth).abs() < 1e-12);
}

#[test]
fn unusable_ones_are_refused_and_nothing_changes() {
    let mut s = session();
    s.apply(&[one(1), add_wall(9, [0.0, 1.0], [4.0, 1.0])])
        .unwrap();
    let before = s.model().clone();
    let refused = [
        draw(2, [0.0, 0.0], [0.0, 0.0], [1.0, 1.0]),
        draw(2, [0.0, 0.0], [4.0, 0.0], [9.0, 0.0]),
        draw(2, [0.0, f64::NAN], [4.0, 0.0], [1.0, 1.0]),
        draw(9, [0.0, 0.0], [4.0, 0.0], [1.0, 1.0]),
        name(1, "  "),
        Edit::ReverseSections { ids: vec![id(9)] },
    ];
    for edit in refused {
        assert!(s.apply(std::slice::from_ref(&edit)).is_err(), "{edit:?}");
        assert_eq!(s.model(), &before);
    }
    let mut newer = section(&s, 1);
    newer.version += 1;
    assert!(newer.check().unwrap_err().0.contains("newer version"));
}

#[test]
fn a_preview_shows_what_it_would_see() {
    let s = session();
    let shown = s.preview(&[one(1)]).unwrap();
    assert_eq!(shown.objects[0].length, Some(4.0));
    assert_eq!(shown.objects[0].details[0][2], [4.0, 3.0, 0.0]);
}

#[test]
fn walls_do_not_mind_a_section_line() {
    let mut s = session();
    s.apply(&[add_wall(9, [0.0, 1.0], [4.0, 1.0])]).unwrap();
    let made = s.apply(&[one(1)]).unwrap();
    assert!(made.walls.is_empty() && made.removed.is_empty());
    let gone = s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    assert_eq!((gone.removed, gone.walls.len()), (vec![id(1)], 0));
}
