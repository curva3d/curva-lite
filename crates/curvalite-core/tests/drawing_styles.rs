//! Docs/behaviour 37 and 38: drawing styles, ceiling plans, areas from a curve and what a new drawing starts with.

mod common;

use common::{id, session};
use curvalite_core::drawing::{DrawingKind, ViewDepth};
use curvalite_core::drawing_style::DrawingStyle;
use curvalite_core::style_list::{PlanStyle, SectionViewStyle, StyleEdit, StyleList};
use curvalite_core::{DrawingEdit, Edit, LevelList, SectionSettings};
use serde_json::json;

fn new_plan(extra: serde_json::Value) -> DrawingEdit {
    let ground = LevelList::starting().buildings[0].levels[0].id;
    serde_json::from_value(
        json!({"do": "new_plan", "level": ground, "corners": [[0, 0], [10, 8]], "settings": extra}),
    )
    .unwrap()
}

fn made(edit: &DrawingEdit) -> curvalite_core::drawing::DrawingPlan {
    session()
        .drawing(&LevelList::starting(), None, Some(edit), None, false)
        .unwrap()
}

#[test]
fn a_new_plan_has_its_border_on_and_a_floor_plan_without_auto_update() {
    let plan = made(&new_plan(json!({})));
    let s = &plan.drawing.settings;
    assert!(s.show_boundary);
    assert!(!s.auto_update);
    assert_eq!(s.view_depth, ViewDepth::Unlimited);
    assert_eq!(s.scale, 1.0);
    assert_eq!(
        plan.drawing.version, 1,
        "an older version can still read it"
    );
}

#[test]
fn a_ceiling_plan_looks_up_from_the_cut() {
    let floor = made(&new_plan(json!({})));
    let ceiling = made(&new_plan(
        json!({"plan_type": "ceiling", "view_depth": "level"}),
    ));
    let (f, c) = (floor.view.unwrap(), ceiling.view.unwrap());
    assert_eq!(f.cut.keeps, [0.0, 0.0, -1.0]);
    assert_eq!(c.cut.keeps, [0.0, 0.0, 1.0]);
    assert!(c.reflected && !f.reflected);
    assert_eq!(c.cut.point[2], f.cut.point[2]);
    assert_eq!(ceiling.drawing.version, 2);
    // Its depth is the level above; the starting list has one level, so nothing limits it.
    assert!(c.depth.is_none());
}

#[test]
fn an_area_from_a_curve_has_its_corners_and_a_box() {
    let ground = LevelList::starting().buildings[0].levels[0].id;
    let edit: DrawingEdit = serde_json::from_value(json!({"do": "new_plan", "level": ground,
        "corners": [[0, 0], [1, 1]], "outline": [[0, 0], [6, 0], [6, 2], [3, 5], [0, 2]]}))
    .unwrap();
    let plan = made(&edit);
    assert_eq!(plan.drawing.area, Some([[0.0, 0.0], [6.0, 5.0]]));
    assert_eq!(plan.drawing.outline.as_ref().unwrap().len(), 5);
    assert_eq!(
        plan.view.as_ref().unwrap().outline.as_ref().unwrap().len(),
        5
    );
    assert_eq!(plan.drawing.version, 2);
    // Dragging a point moves it, and the box follows.
    let drag: DrawingEdit =
        serde_json::from_value(json!({"do": "move_corner", "corner": 3, "to": [3.0, 7.0]}))
            .unwrap();
    let moved = session()
        .drawing(
            &LevelList::starting(),
            Some(plan.drawing),
            Some(&drag),
            None,
            false,
        )
        .unwrap();
    assert_eq!(moved.drawing.outline.as_ref().unwrap()[3], [3.0, 7.0]);
    assert_eq!(moved.drawing.area, Some([[0.0, 0.0], [6.0, 7.0]]));
    let few: DrawingEdit = serde_json::from_value(json!({"do": "new_plan", "level": ground,
        "corners": [[0, 0], [1, 1]], "outline": [[0, 0], [6, 0]]}))
    .unwrap();
    assert!(
        session()
            .drawing(&LevelList::starting(), None, Some(&few), None, false)
            .is_err()
    );
}

#[test]
fn a_section_drawing_title_is_the_reference_with_the_mark_and_deleting_is_the_apps_job() {
    let mut s = session();
    s.apply(&[Edit::AddSection {
        id: id(1),
        start: [0.0, 0.0],
        end: [4.0, 0.0],
        towards: Some([1.0, 3.0]),
        settings: SectionSettings {
            reference: "A".into(),
            ..SectionSettings::default()
        },
        jogs: vec![],
        style: None,
    }])
    .unwrap();
    let edit: DrawingEdit =
        serde_json::from_value(json!({"do": "new_section", "section": id(1)})).unwrap();
    let plan = s
        .drawing(&LevelList::starting(), None, Some(&edit), None, false)
        .unwrap();
    assert_eq!(plan.drawing.settings.title, "A - A'");
    assert!(plan.drawing.settings.show_projection);
    assert_eq!(plan.drawing.kind, DrawingKind::Section);
    // The title follows another section while it is the starting one.
    let change: DrawingEdit =
        serde_json::from_value(json!({"do": "change", "settings": {"show_projection": false}}))
            .unwrap();
    let off = s
        .drawing(
            &LevelList::starting(),
            Some(plan.drawing),
            Some(&change),
            None,
            false,
        )
        .unwrap();
    assert!(!off.view.unwrap().has_projection);
}

#[test]
fn a_style_travels_in_the_drawing_and_is_checked() {
    let style = DrawingStyle {
        name: "Heavy".into(),
        cut: curvalite_core::drawing_style::CutOverride {
            print_width: Some(0.5),
            colour: "#ff0000".into(),
            ..Default::default()
        },
        ..DrawingStyle::default()
    };
    let plan = made(&new_plan(json!({"drawing_style": style})));
    assert_eq!(
        plan.drawing
            .settings
            .drawing_style
            .as_ref()
            .unwrap()
            .cut
            .print_width,
        Some(0.5)
    );
    let bad = json!({"drawing_style": {"name": "", "of": "plan"}});
    assert!(
        session()
            .drawing(
                &LevelList::starting(),
                None,
                Some(&new_plan(bad)),
                None,
                false
            )
            .is_err()
    );
}

#[test]
fn the_lists_of_styles_start_with_default_and_keep_what_is_used() {
    let list = StyleList::<PlanStyle>::starting();
    assert_eq!(list.styles.len(), 1);
    assert_eq!(list.styles[0].0.name, "Default");
    let added = list
        .apply(&StyleEdit::Add {
            style: PlanStyle(DrawingStyle {
                name: "Detail".into(),
                ..Default::default()
            }),
        })
        .unwrap();
    let again = added
        .apply(&StyleEdit::Add {
            style: PlanStyle(DrawingStyle {
                name: "detail".into(),
                ..Default::default()
            }),
        })
        .unwrap();
    assert_eq!(again.styles[2].0.name, "detail 2");
    let copy = again
        .apply(&StyleEdit::Duplicate {
            name: "Detail".into(),
        })
        .unwrap();
    assert_eq!(copy.styles[3].0.name, "Detail copy");
    let used = vec!["Detail".to_owned()];
    assert!(
        copy.apply(&StyleEdit::Delete {
            name: "Detail".into(),
            used
        })
        .unwrap_err()
        .0
        .contains("still used")
    );
    assert!(
        copy.apply(&StyleEdit::Delete {
            name: "Default".into(),
            used: vec![]
        })
        .is_err()
    );
    let gone = copy
        .apply(&StyleEdit::Delete {
            name: "Detail".into(),
            used: vec![],
        })
        .unwrap();
    assert_eq!(gone.styles.len(), 3);
    // A style for sections does not go into the list of plans.
    let wrong = DrawingStyle::starting(DrawingKind::Section);
    assert!(
        list.apply(&StyleEdit::Add {
            style: PlanStyle(wrong)
        })
        .is_err()
    );
    let sections = StyleList::<SectionViewStyle>::starting();
    assert_eq!(sections.styles[0].0.of, DrawingKind::Section);
    // Damaged and newer lists.
    assert_eq!(StyleList::<PlanStyle>::read(&json!("x")).unwrap(), list);
    assert!(StyleList::<PlanStyle>::read(&json!({"version": 9, "styles": []})).is_err());
}
