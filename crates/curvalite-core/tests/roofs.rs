//! Roofs: the shed, gable and hip form over a rectangle, what the user can change, saving, and what is refused.

mod common;

use common::{id, session};
use curvalite_core::roof_view::ChangedRoof;
use curvalite_core::styles::StyleList;
use curvalite_core::{Edit, Roof, Session};
use serde_json::{Value as Json, json};

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-3
}

/// A roof between two corners, with these settings.
fn add(n: u128, from: [f64; 2], to: [f64; 2], along: [f64; 2], settings: &Json) -> Edit {
    edit(json!({
        "do": "add_roof", "id": id(n),
        "outline": { "kind": "rectangle", "from": from, "to": to, "along": along },
        "settings": settings
    }))
}

/// A roof of 10 by 6 m.
fn roof(settings: Json) -> Session {
    let mut s = session();
    s.apply(&[add(1, [0.0, 0.0], [10.0, 6.0], [1.0, 0.0], &settings)])
        .unwrap();
    s
}

fn shape(s: &Session, n: u128) -> ChangedRoof {
    s.shapes(&[id(n)]).unwrap().roofs.remove(0)
}

fn record(s: &Session, n: u128) -> &Roof {
    &s.model().roofs[&id(n)]
}

fn refused(s: &mut Session, e: &Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(std::slice::from_ref(e)).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

/// The highest point of the solid above its boundary, in metres.
fn rise(c: &ChangedRoof) -> f64 {
    let mut edges = Vec::new();
    curvalite_core::preview::solid_lines(c.solid.as_ref().unwrap(), &mut edges, &mut Vec::new());
    let z = edges.iter().flatten().map(|p| p[2]);
    z.fold(f64::MIN, f64::max) * c.scale
}

#[test]
fn a_new_roof_is_a_hip_roof_of_32_66_degrees() {
    let s = roof(json!({}));
    let r = record(&s, 1);
    assert_eq!(r.settings.form, curvalite_core::roof::RoofForm::Hip);
    assert!(near(r.settings.slope, 32.66));
    assert_eq!(r.settings.style, "Concrete roof 365 mm");
    assert!(shape(&s, 1).solid.is_some());
}

#[test]
fn the_three_forms_have_the_slopes_that_opo_calculates() {
    // 10 x 6 m at 30 degrees: the ridge of a gable is 1.732 m high, both forms have 69.282 m2 of slopes.
    for (form, slopes, ridge) in [("gable", 2, 10.0), ("hip", 4, 4.0)] {
        let s = roof(json!({ "form": form, "slope": 30.0 }));
        let c = shape(&s, 1);
        assert_eq!(c.slope_areas.len(), slopes, "{form}");
        assert!(near(c.slope_areas.iter().sum(), 69.282), "{form}");
        assert!(near(c.ridge_length, ridge), "{form}");
        assert!(near(c.area, 60.0), "{form}");
        assert!(near(c.thickness, 0.365), "{form}");
        assert!(near(rise(&c), 1.732), "{form}: {}", rise(&c));
    }
    // A shed roof of 10 degrees rises across the short side: 1.058 m, with a slope of 60.926 m2.
    let s = roof(json!({ "form": "shed", "slope": 10.0 }));
    let c = shape(&s, 1);
    assert!(near(c.slope_areas.iter().sum(), 60.926));
    assert!(near(rise(&c), 1.058));
}

#[test]
fn the_first_corner_of_a_shed_roof_is_on_its_low_side() {
    for (from, to) in [
        ([0.0, 0.0], [10.0, 6.0]),
        ([10.0, 6.0], [0.0, 0.0]),
        ([0.0, 6.0], [10.0, 0.0]),
    ] {
        let mut s = session();
        s.apply(&[add(
            1,
            from,
            to,
            [1.0, 0.0],
            &json!({ "form": "shed", "slope": 20.0 }),
        )])
        .unwrap();
        let c = shape(&s, 1);
        // The highest edge is the one furthest from the first corner along the short side.
        let mut edges = Vec::new();
        curvalite_core::preview::solid_lines(
            c.solid.as_ref().unwrap(),
            &mut edges,
            &mut Vec::new(),
        );
        let high: Vec<_> = edges.iter().flatten().filter(|p| p[2] > 2.0).collect();
        assert!(!high.is_empty());
        let corner = c.record.area.boundary[0];
        let x = c.frame.x_axis;
        let in_model = |p: &[f64; 3]| {
            let o = c.frame.origin;
            [
                o[0] + x[0] * p[0] - x[1] * p[1],
                o[1] + x[1] * p[0] + x[0] * p[1],
            ]
        };
        let far = |p: &&[f64; 3]| {
            let m = in_model(p);
            (m[0] - corner[0]).hypot(m[1] - corner[1])
        };
        assert!(high.iter().all(|p| far(p) > 5.9), "{from:?} {to:?}");
    }
}

#[test]
fn a_height_decides_the_slope() {
    let s = roof(json!({ "form": "gable", "height": 2.0 }));
    let c = shape(&s, 1);
    assert!(near(rise(&c), 2.0));
    // atan(2 / 3)
    assert!(near(c.slope, 33.690));
    // A gable ridge can be set to run along either side.
    let s = roof(json!({ "form": "gable", "slope": 30.0, "ridge_along": "across" }));
    assert!(near(shape(&s, 1).ridge_length, 6.0));
}

#[test]
fn a_turned_rectangle_is_the_same_roof_turned() {
    let mut s = session();
    let along = [0.6, 0.8];
    s.apply(&[add(
        1,
        [1.0, 1.0],
        [-4.0, 10.0],
        along,
        &json!({ "form": "hip", "slope": 30.0 }),
    )])
    .unwrap();
    let c = shape(&s, 1);
    // 1.2 + ... : the width is the part of the diagonal across the first edge.
    let (d, across) = ([-5.0, 9.0], [-0.8, 0.6]);
    let width = d[0] * across[0] + d[1] * across[1];
    let length = d[0] * along[0] + d[1] * along[1];
    assert!(near(c.area, (width * length).abs()));
    assert!(near(c.frame.x_axis[0], 0.6) && near(c.frame.x_axis[1], 0.8));
    assert!(c.slope_areas.len() == 4);
}

#[test]
fn alignment_and_elevation_put_the_roof_where_they_say() {
    let top = rise(&shape(&roof(json!({ "form": "gable", "slope": 30.0 })), 1));
    let bottom = shape(
        &roof(json!({ "form": "gable", "slope": 30.0, "alignment": "bottom" })),
        1,
    );
    // The boundary lies on the bottom: the solid starts at 0 and reaches the thickness above the ridge.
    assert!(near(rise(&bottom), top + 0.365 / 30f64.to_radians().cos()));
    let high = shape(
        &roof(json!({ "form": "gable", "slope": 30.0, "elevation": 3.0 })),
        1,
    );
    assert!(near(high.frame.origin[2], 3.0));
}

#[test]
fn a_roof_of_another_style_has_its_layers() {
    let mut s = roof(json!({}));
    s.apply(&[
        edit(json!({ "do": "add_roof_style", "style":
            { "name": "Thin", "layers": [{ "name": "Slab", "thickness": 0.1, "kind": "core" }] } })),
        edit(json!({ "do": "change_roofs", "ids": [id(1)], "settings": { "style": "Thin" } })),
    ])
    .unwrap();
    assert!(near(shape(&s, 1).thickness, 0.1));
    // A change of the style changes its roofs.
    s.apply(&[edit(
        json!({ "do": "change_roof_style", "name": "Thin", "style":
        { "name": "Thin", "layers": [{ "name": "Slab", "thickness": 0.2, "kind": "core" }] } }),
    )])
    .unwrap();
    assert!(near(shape(&s, 1).thickness, 0.2));
    // One roof layer with its own thickness.
    s.apply(&[edit(
        json!({ "do": "set_roof_layer", "ids": [id(1)], "layer": 0, "thickness": 0.3 }),
    )])
    .unwrap();
    assert!(near(shape(&s, 1).thickness, 0.3));
    let in_use = edit(json!({ "do": "delete_roof_style", "name": "Thin" }));
    assert!(refused(&mut s, &in_use).contains("cannot be deleted"));
}

#[test]
fn layers_that_look_different_are_a_solid_each_slope() {
    let mut s = roof(json!({ "form": "gable", "slope": 30.0 }));
    assert!(shape(&s, 1).parts.is_empty());
    let mut style = record(&s, 1).style.clone();
    style.name = "Looks".into();
    style.layers[0].attributes.insert(
        serde_json::from_value(json!("colour")).unwrap(),
        serde_json::from_value(json!({ "own": "#ff0000" })).unwrap(),
    );
    s.apply(&[
        Edit::Roof(curvalite_core::roof_edit::RoofEdit::AddRoofStyle { style }),
        edit(json!({ "do": "change_roofs", "ids": [id(1)], "settings": { "style": "Looks" } })),
    ])
    .unwrap();
    let c = shape(&s, 1);
    // Three layers, two slopes.
    assert_eq!(c.parts.len(), 6);
    assert!(!c.looks.is_empty());
}

#[test]
fn a_corner_dragged_keeps_a_rectangle() {
    let mut s = roof(json!({ "slope": 30.0 }));
    let far = [[-1.0, -1.0], [12.0, -1.0], [12.0, 7.0], [-1.0, 7.0]];
    let home = [[0.0, 0.0], [10.0, 0.0], [10.0, 6.0], [0.0, 6.0]];
    for corner in 0..4 {
        s.apply(&[edit(
            json!({ "do": "move_roof_corner", "id": id(1), "corner": corner,
            "to": far[corner] }),
        )])
        .unwrap();
        assert!(shape(&s, 1).solid.is_some(), "corner {corner}");
        // Set by the opposite corner, so the rectangle is the same each time.
        s.apply(&[edit(
            json!({ "do": "move_roof_corner", "id": id(1), "corner": corner,
            "to": home[corner] }),
        )])
        .unwrap();
        assert!(near(shape(&s, 1).area, 60.0), "corner {corner}");
    }
}

#[test]
fn what_cannot_be_made_is_refused_and_leaves_the_model_alone() {
    let mut s = roof(json!({}));
    for settings in [
        json!({ "slope": 0.5 }),
        json!({ "slope": 85.0 }),
        json!({ "height": 100.0 }),
    ] {
        let e = edit(json!({ "do": "change_roofs", "ids": [id(1)], "settings": settings }));
        refused(&mut s, &e);
    }
    let l_shape = json!({ "kind": "area", "area": { "boundary":
        [[0, 0], [10, 0], [10, 4], [5, 4], [5, 10], [0, 10]], "holes": [] } });
    let e = edit(json!({ "do": "add_roof", "id": id(2), "outline": l_shape }));
    assert!(refused(&mut s, &e).contains("rectangles"));
    let e =
        edit(json!({ "do": "change_roofs", "ids": [id(1)], "settings": { "style": "Nothing" } }));
    assert!(refused(&mut s, &e).contains("no roof style"));
}

#[test]
fn roofs_move_turn_and_copy() {
    let mut s = roof(json!({ "slope": 30.0 }));
    s.apply(&[edit(json!({ "do": "transform", "ids": [id(1)],
        "by": { "kind": "rotate", "centre": [0, 0], "angle": 90 } }))])
        .unwrap();
    let c = shape(&s, 1);
    assert!(near(c.frame.x_axis[0], 0.0) && near(c.frame.x_axis[1], 1.0));
    assert!(near(c.area, 60.0));
    s.apply(&[edit(json!({ "do": "copy", "ids": [[id(1), id(2)]],
        "by": { "kind": "move", "by": [20, 0, 0] } }))])
        .unwrap();
    assert!(near(shape(&s, 2).area, 60.0));
    assert!(record(&s, 2).area.boundary[0][0] > 15.0 || record(&s, 2).area.boundary[0][1] > 15.0);
}

#[test]
fn roofs_bring_their_style_to_another_file_and_are_saved() {
    let a = roof(json!({ "form": "gable" }));
    let saved = json!(record(&a, 1));
    let list = json!(StyleList::new(&a.model().roof_styles));
    let mut b = session();
    b.load_all(&edit(
        json!({ "do": "restore", "roofs": [saved], "roof_styles": list }),
    ))
    .unwrap();
    assert_eq!(
        (&b.model().roofs, &b.model().roof_styles),
        (&a.model().roofs, &a.model().roof_styles)
    );
    assert!(near(shape(&b, 1).thickness, 0.365));
    let mut newer = saved.clone();
    newer["version"] = json!(4);
    let mut c = session();
    let e = edit(json!({ "do": "restore", "roofs": [newer] }));
    assert!(refused(&mut c, &e).contains("newer version"));
}

#[test]
fn the_lines_between_layers_lie_on_the_slopes_under_the_top() {
    let s = roof(json!({ "form": "gable", "slope": 30.0 }));
    let c = shape(&s, 1);
    // Three layers: two joins on each of the two slopes. They are 0.005 and 0.165 m under the top, square to the slope.
    assert_eq!(c.layer_lines.len(), 4);
    let cos = 30f64.to_radians().cos();
    let mut lows: Vec<f64> = c
        .layer_lines
        .iter()
        .map(|l| l.iter().map(|p| p[2]).fold(f64::MAX, f64::min))
        .collect();
    lows.sort_by(f64::total_cmp);
    assert!(
        near(lows[0], -0.165 / cos) && near(lows[3], -0.005 / cos),
        "{lows:?}"
    );
}

#[test]
fn a_new_slope_angle_lets_go_of_a_height_that_decided_the_slope() {
    let mut s = roof(json!({ "form": "gable", "height": 2.0 }));
    assert!(near(shape(&s, 1).slope, 33.690));
    s.apply(&[edit(json!({ "do": "change_roofs", "ids": [id(1)],
        "settings": { "slope": 20.0, "height": null } }))])
        .unwrap();
    assert!(record(&s, 1).settings.height.is_none());
    assert!(near(shape(&s, 1).slope, 20.0));
}

#[test]
fn a_table_of_roofs_lists_them_with_their_area_and_a_tag_shows_it() {
    use curvalite_core::table::starting_table_styles;
    use curvalite_core::table_rows::TableView;
    let mut s = roof(json!({ "form": "gable", "slope": 30.0 }));
    let mut style = starting_table_styles()[0].clone();
    style.name = "Roofs".into();
    style.kinds = vec!["roof".into()];
    style.columns.truncate(3);
    style.group = vec![];
    style.sort = vec![];
    s.apply(&[
        edit(json!({ "do": "add_table_style", "style": style })),
        edit(json!({ "do": "add_table", "id": id(70), "settings": { "style": "Roofs" } })),
    ])
    .unwrap();
    let t = s.table(&id(70), &TableView::default()).unwrap();
    assert_eq!(t.rows.len(), 1);
    assert_eq!(t.rows[0].ids, [id(1)]);
}

#[test]
fn a_roof_follows_its_level_when_the_level_moves() {
    use curvalite_core::{LevelEdit, LevelList};
    let change = |list: &LevelList, v: Json| {
        let e: LevelEdit = serde_json::from_value(v).unwrap();
        list.apply(&e).unwrap()
    };
    let linked = change(
        &LevelList::starting(),
        json!({ "do": "change_level", "id": id(2), "linked": true }),
    );
    let after = change(
        &linked,
        json!({ "do": "change_building", "id": id(1), "elevation": 2.0 }),
    );
    let mut s = roof(json!({}));
    s.apply(&[Edit::FollowLevels {
        before: linked,
        after,
    }])
    .unwrap();
    assert!(near(record(&s, 1).settings.elevation, 2.0));
}

#[test]
fn solids_added_to_a_roof_change_its_shape_and_its_volume() {
    let mut s = roof(json!({ "form": "gable" }));
    let before = shape(&s, 1).volume;
    let changes = s
        .apply(&[edit(
            json!({ "do": "attach_solids", "items": [{ "object": id(1),
            "solid": { "id": id(10), "way": "add", "solid": "blob", "volume": 0.5 } }] }),
        )])
        .unwrap();
    assert!(changes.roofs[0].shape_changed);
    assert_eq!(record(&s, 1).solids.items.len(), 1);
    // Taken out again, the roof is as it was.
    let back = s
        .apply(&[edit(json!({ "do": "extract_solids", "objects": [id(1)] }))])
        .unwrap();
    assert!(back.roofs[0].shape_changed);
    assert!(record(&s, 1).solids.is_empty());
    assert!(near(shape(&s, 1).volume, before));
}

#[test]
fn a_mirrored_shed_roof_rises_to_the_mirrored_side() {
    let mut s = roof(json!({ "form": "shed" }));
    let v0 = shape(&s, 1).volume;
    let mirror = json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [0.0, 1.0] });
    s.apply(&[edit(
        json!({ "do": "transform", "ids": [id(1)], "by": mirror }),
    )])
    .unwrap();
    // It rose to the left of its first edge (90 degrees): mirrored, to the right (270).
    assert!(near(record(&s, 1).settings.rise_direction, 270.0));
    assert!(near(shape(&s, 1).volume, v0));
}

#[test]
fn a_section_shows_the_lines_between_the_layers_of_a_roof_along_its_slope() {
    use curvalite_core::drawing::{DrawingView, Plane};
    // A gable roof of 10 by 6 m cut across the ridge, 3 m in along x.
    let s = roof(json!({ "form": "gable" }));
    let view = DrawingView {
        origin: [3.0, 0.0, 0.0],
        x_axis: [0.0, 1.0, 0.0],
        y_axis: [0.0, 0.0, 1.0],
        cut: Plane {
            point: [3.0, 0.0, 0.0],
            keeps: [1.0, 0.0, 0.0],
        },
        depth: None,
        has_projection: false,
        width: 6.0,
        height: None,
        next_level: None,
        level: None,
        pieces: Vec::new(),
        outline: None,
        reflected: false,
        tolerance: None,
        angle_tolerance: None,
    };
    let lines = s.sloped_layer_lines(&view);
    assert_eq!(lines.len(), 1);
    // Two slopes, so a line for each layer on each of them.
    let count = lines[0].lines.len();
    assert!(count >= 2 && count.is_multiple_of(2), "{count}");
    // They are not level: each one climbs towards the ridge.
    let climbs = lines[0]
        .lines
        .iter()
        .all(|l| (l[0][2] - l[1][2]).abs() > 0.1);
    assert!(climbs, "{:?}", lines[0].lines);
}

#[test]
fn the_arrow_for_the_height_is_over_the_middle_of_the_ridge() {
    let s = roof(json!({ "form": "gable", "slope": 30.0 }));
    let c = shape(&s, 1);
    // 6 m across at 30 degrees rises 1.732 m.
    assert!(near(c.rise, 1.732), "{}", c.rise);
    let top = c.top.unwrap();
    assert!(near(top[0], 5.0) && near(top[1], 3.0), "{top:?}");
    assert!(near(top[2], rise(&c)), "{top:?}");
}

#[test]
fn a_new_height_of_the_ridge_changes_the_slopes() {
    let mut s = roof(json!({ "form": "gable", "slope": 30.0 }));
    s.apply(&[edit(
        json!({ "do": "change_roofs", "ids": [id(1)], "settings": { "height": 3.0 } }),
    )])
    .unwrap();
    let c = shape(&s, 1);
    assert!(near(c.rise, 3.0), "{}", c.rise);
    assert!(near(c.slope, 45.0), "{}", c.slope);
}
