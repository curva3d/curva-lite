//! Docs/behaviour 37: section lines with jogs, their styles and arrows.

mod common;

use common::{id, session};
use curvalite_core::model::End;
use curvalite_core::section_style::{ArrowKind, SectionStyle};
use curvalite_core::{Edit, Section, SectionSettings, Session};
use serde_json::{Value, json};

fn line(jogs: Vec<[f64; 2]>) -> Edit {
    Edit::AddSection {
        id: id(1),
        start: [0.0, 0.0],
        end: [8.0, 0.0],
        towards: Some([1.0, 3.0]),
        settings: SectionSettings::default(),
        jogs,
        style: None,
    }
}

fn section(s: &Session) -> Section {
    s.model().sections[&id(1)].clone()
}

fn edit(value: Value) -> Edit {
    serde_json::from_value(value).unwrap()
}

#[test]
fn a_jog_comes_at_the_nearest_place_of_the_line() {
    let mut s = session();
    s.apply(&[line(vec![])]).unwrap();
    s.apply(&[edit(
        json!({"do": "add_section_jog", "id": id(1), "near": [3.0, 2.0]}),
    )])
    .unwrap();
    assert_eq!(section(&s).jogs, [[3.0, 0.0]]);
    // Dragging the point makes the step.
    let moved = s
        .apply(&[edit(
            json!({"do": "move_section_jog", "id": id(1), "index": 0, "to": [3.0, 2.0]}),
        )])
        .unwrap();
    assert_eq!(section(&s).jogs, [[3.0, 2.0]]);
    // The line is a path of three points, and each piece that shows something has its own limits.
    assert_eq!(moved.sections[0].pieces.len(), 2);
    assert_eq!(section(&s).version, 2);
}

#[test]
fn a_jog_goes_and_its_neighbours_are_joined() {
    let mut s = session();
    s.apply(&[line(vec![[3.0, 2.0], [5.0, 2.0]])]).unwrap();
    s.apply(&[edit(
        json!({"do": "remove_section_jog", "id": id(1), "near": [4.9, 2.5]}),
    )])
    .unwrap();
    assert_eq!(section(&s).jogs, [[3.0, 2.0]]);
    s.apply(&[edit(
        json!({"do": "remove_section_jog", "id": id(1), "near": [0.0, 0.0]}),
    )])
    .unwrap();
    assert!(section(&s).jogs.is_empty());
    let refused = s.apply(&[edit(
        json!({"do": "remove_section_jog", "id": id(1), "near": [0.0, 0.0]}),
    )]);
    assert!(refused.unwrap_err().0.contains("no jog"));
}

#[test]
fn a_line_that_crosses_itself_is_refused() {
    let mut s = session();
    let crossing = s.apply(&[line(vec![
        [6.0, 2.0],
        [6.0, -2.0],
        [2.0, -2.0],
        [2.0, 2.0],
        [7.0, 1.0],
    ])]);
    assert!(crossing.unwrap_err().0.contains("cross"));
    let mut s = session();
    s.apply(&[line(vec![[3.0, 2.0], [5.0, -2.0]])]).unwrap();
    // A jog dragged so that the last piece cuts the first.
    let bad = s.apply(&[edit(
        json!({"do": "move_section_jog", "id": id(1), "index": 1, "to": [1.0, 2.0]}),
    )]);
    assert!(bad.is_err());
    assert_eq!(
        section(&s).jogs,
        [[3.0, 2.0], [5.0, -2.0]],
        "nothing changed"
    );
}

#[test]
fn a_piece_along_the_viewing_direction_cuts_nothing() {
    let mut s = session();
    let made = s
        .apply(&[line(vec![[3.0, 0.0], [3.0, 2.0], [5.0, 2.0]])])
        .unwrap();
    // Four pieces, of which the one that runs in the viewing direction has no limits: the line looks up.
    let pieces = &made.sections[0].pieces;
    assert_eq!(pieces.len(), 3, "{pieces:?}");
    // The depth is measured from the first piece for all of them.
    assert!(pieces.iter().all(|p| p[1].point == pieces[0][1].point));
}

#[test]
fn the_start_shows_the_reference_and_the_end_shows_it_with_a_mark() {
    let mut s = session();
    let made = s.apply(&[line(vec![])]).unwrap();
    let texts: Vec<_> = made.sections[0]
        .texts
        .iter()
        .map(|t| t.text.as_str())
        .collect();
    assert_eq!(texts, ["S1", "S1'"]);
    let style = SectionStyle {
        end_text: "%<referenceText>% / A-201".into(),
        start_text: String::new(),
        ..SectionStyle::default()
    };
    let set = Edit::SetSectionStyle {
        ids: vec![id(1)],
        style,
    };
    let made = s.apply(&[set]).unwrap();
    let texts: Vec<_> = made.sections[0]
        .texts
        .iter()
        .map(|t| t.text.as_str())
        .collect();
    assert_eq!(texts, ["S1 / A-201"], "an empty text shows nothing");
}

#[test]
fn a_section_line_of_an_older_file_looks_as_it_did() {
    let old = json!({"version": 1, "id": id(1), "start": [0, 0], "end": [4, 0], "looks_to": "left",
        "settings": {"reference": "S1", "depth": 3.0}});
    let section: Section = serde_json::from_value(old).unwrap();
    assert_eq!(section.style.name, "Original");
    let mut s = session();
    let restore = Edit::Restore(Box::new(curvalite_core::saved::Saved {
        sections: vec![section],
        ..Default::default()
    }));
    let made = s.apply(&[restore]).unwrap();
    let texts: Vec<_> = made.sections[0]
        .texts
        .iter()
        .map(|t| t.text.as_str())
        .collect();
    assert_eq!(texts, ["S1", "S1"], "the same text at both ends, as before");
    assert_eq!(
        made.sections[0].record.version, 1,
        "an older version can still read it"
    );
}

#[test]
fn every_arrow_has_its_own_shape() {
    let mut shapes = Vec::new();
    for arrow in [
        ArrowKind::None,
        ArrowKind::Triangle,
        ArrowKind::Arrow,
        ArrowKind::RibbonUpright,
        ArrowKind::RibbonLevel,
        ArrowKind::Line,
        ArrowKind::Circle,
        ArrowKind::Block,
    ] {
        let style = SectionStyle {
            arrow,
            filled: true,
            block: "Mark".into(),
            ..SectionStyle::default()
        };
        let mut s = session();
        s.apply(&[line(vec![])]).unwrap();
        let made = s
            .apply(&[Edit::SetSectionStyle {
                ids: vec![id(1)],
                style,
            }])
            .unwrap();
        let drawn = &made.sections[0];
        let ends = drawn.lines.len() - 1;
        match arrow {
            ArrowKind::None => assert_eq!(ends, 0),
            ArrowKind::Line => assert_eq!(ends, 2),
            _ => assert!(ends >= 2, "{arrow:?}"),
        }
        // A filled shape has its outline to fill, except for what cannot be filled.
        let can_fill = !matches!(arrow, ArrowKind::None | ArrowKind::Line | ArrowKind::Block);
        assert_eq!(!drawn.fills.is_empty(), can_fill, "{arrow:?}");
        assert_eq!(
            drawn.blocks.len(),
            if arrow == ArrowKind::Block { 2 } else { 0 }
        );
        shapes.push(drawn.lines.clone());
    }
    shapes.dedup();
    assert!(shapes.len() >= 7);
}

#[test]
fn a_triangle_is_twice_as_wide_as_high_and_the_offset_moves_it_off_the_line() {
    let mut s = session();
    let made = s.apply(&[line(vec![])]).unwrap();
    let triangle = &made.sections[0].lines[2];
    let xs: Vec<f64> = triangle.iter().map(|p| p[0]).collect();
    let ys: Vec<f64> = triangle.iter().map(|p| p[1]).collect();
    let wide =
        xs.iter().cloned().fold(f64::MIN, f64::max) - xs.iter().cloned().fold(f64::MAX, f64::min);
    let high =
        ys.iter().cloned().fold(f64::MIN, f64::max) - ys.iter().cloned().fold(f64::MAX, f64::min);
    assert_eq!((wide, high), (1.0, 0.5));
    assert_eq!(
        ys.iter().cloned().fold(f64::MAX, f64::min),
        0.5,
        "the offset is 500 mm"
    );
}

#[test]
fn texts_move_with_their_end_and_can_be_dragged() {
    let mut s = session();
    s.apply(&[line(vec![])]).unwrap();
    let moved = s
        .apply(&[Edit::MoveSectionText {
            id: id(1),
            end: End::End,
            to: [9.0, -1.0],
        }])
        .unwrap();
    let handles = &moved.sections[0].handles;
    assert!((handles.end_text[0] - 9.0).abs() < 1e-9 && (handles.end_text[1] + 1.0).abs() < 1e-9);
    // The end moves and the text keeps its place beside it.
    let moved = s
        .apply(&[Edit::MoveSectionEnd {
            id: id(1),
            end: End::End,
            to: [10.0, 0.0],
        }])
        .unwrap();
    assert!((moved.sections[0].handles.end_text[0] - 11.0).abs() < 1e-9);
}

#[test]
fn the_style_checks_its_values() {
    let bad = SectionStyle {
        arrow_size: -1.0,
        ..SectionStyle::default()
    };
    assert!(bad.check().is_err());
    let colour = SectionStyle {
        colour: "red".into(),
        ..SectionStyle::default()
    };
    assert!(colour.check().is_err());
    assert!(SectionStyle::default().check().is_ok());
}
