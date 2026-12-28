//! Slabs: their shape, what the user can change, and what is refused.

mod common;

use common::{id, objects, session};
use curvalite_core::drawing::{DrawingEdit, Source};
use curvalite_core::slab_view::ChangedSlab;
use curvalite_core::styles::{
    Layer, LayerKind, Layered, SLAB_STYLE, SlabStyle, StyleList, starting_slab_styles,
};
use curvalite_core::{Edit, Id, LevelList, Session, Slab, Transform};
use opo_engine::Body;
use serde_json::{Value as Json, json};

type Points = Vec<[f64; 2]>;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

fn square(x: f64, y: f64, size: f64) -> Points {
    vec![[x, y], [x + size, y], [x + size, y + size], [x, y + size]]
}

fn area(boundary: &Points, holes: &[Points]) -> Json {
    json!({ "boundary": boundary, "holes": holes })
}

fn add(n: u128, area: &Json, settings: &Json) -> Edit {
    edit(json!({
        "do": "add_slab", "id": id(n), "outline": { "kind": "area", "area": area },
        "settings": settings
    }))
}

/// A slab of 6 by 4 m with a hole of 1 m.
fn one() -> Session {
    let mut s = session();
    let outline = vec![[0.0, 0.0], [6.0, 0.0], [6.0, 4.0], [0.0, 4.0]];
    s.apply(&[add(
        1,
        &area(&outline, &[square(1.0, 1.0, 1.0)]),
        &json!({}),
    )])
    .unwrap();
    s
}

fn shape(s: &Session, n: u128) -> ChangedSlab {
    s.shapes(&[id(n)]).unwrap().slabs.remove(0)
}

fn slab(s: &Session, n: u128) -> &Slab {
    &s.model().slabs[&id(n)]
}

fn size(s: &Session, n: u128) -> f64 {
    shape(s, n).area
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

fn change(what: &str, areas: &[Json]) -> Edit {
    edit(json!({ "do": what, "ids": [id(1)], "areas": areas }))
}

fn refused(s: &mut Session, e: &Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(std::slice::from_ref(e)).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

/// The lowest and highest point of the solid, from the zero of the model.
fn heights(c: &ChangedSlab) -> [f64; 2] {
    let Some(Body::Extrusion {
        outer, direction, ..
    }) = &c.solid
    else {
        panic!("a slab is one extrusion: {:?}", c.solid);
    };
    let z = c.frame.origin[2] + outer.0[0].points[0][2] * c.scale;
    let other = z + direction[2] * c.scale;
    [z.min(other), z.max(other)]
}

#[test]
fn the_first_style_is_the_one_of_opo() {
    let read = |file: &str| -> Json {
        let path = objects().join("library/templates/IfcSlab").join(file);
        serde_json::from_str(&std::fs::read_to_string(path).unwrap()).unwrap()
    };
    let check = |style: &SlabStyle, layers: &Json| {
        let layers = layers.as_array().unwrap();
        assert_eq!(style.layers.len(), layers.len());
        for (own, opo) in style.layers.iter().zip(layers) {
            assert_eq!(opo["thickness"], own.thickness);
            assert_eq!(opo["core"] == true, own.kind == LayerKind::Core);
        }
    };
    let object = read("object.ifcx");
    let parameters = &object["data"][0]["attributes"]["opo::parameters"];
    let layers = parameters.as_array().unwrap().iter();
    let layers = layers.clone().find(|p| p["name"] == "layers").unwrap();
    check(&starting_slab_styles()[0], &layers["default"]);
    let limits = &layers["limits"]["thickness"];
    assert_eq!(
        json!([limits["min"], limits["max"]]),
        json!(SlabStyle::limits())
    );
    let types = read("layers/types-examples.ifcx");
    let concrete = types["data"]
        .as_array()
        .unwrap()
        .iter()
        .find(|t| t["attributes"]["bsi::ifc::prop::TypeName"] == "Concrete 200");
    check(
        &starting_slab_styles()[1],
        &concrete.unwrap()["attributes"]["opo::values"]["layers"],
    );
}

#[test]
fn a_slab_has_its_layers_its_holes_and_its_size() {
    let s = one();
    let c = shape(&s, 1);
    assert_eq!(c.record.settings.style, SLAB_STYLE);
    assert!(near(c.thickness, 0.29) && near(c.area, 23.0) && near(c.volume, 23.0 * 0.29));
    assert!(near(heights(&c)[0], -0.29) && near(heights(&c)[1], 0.0));
    // Two planes between three layers, each around the slab and its hole.
    assert_eq!(c.layer_lines.len(), 4);
    let mut z: Vec<f64> = c.layer_lines.iter().map(|l| l[0][2]).collect();
    z.sort_by(f64::total_cmp);
    for (a, b) in z.iter().zip([-0.09, -0.09, -0.06, -0.06]) {
        assert!(near(*a, b), "{z:?}");
    }
    assert_eq!(c.corners.iter().map(Vec::len).collect::<Vec<_>>(), [4, 4]);
}

#[test]
fn the_alignment_decides_which_part_lies_on_the_boundary() {
    let mut s = one();
    for (alignment, low) in [("top", 0.71), ("centre", 0.855), ("bottom", 1.0)] {
        s.apply(&[edit(json!({ "do": "change_slabs", "ids": [id(1)],
            "settings": { "alignment": alignment, "elevation": 1.0 } }))])
            .unwrap();
        let [a, b] = heights(&shape(&s, 1));
        assert!(near(a, low) && near(b, low + 0.29), "{alignment}: {a} {b}");
    }
}

#[test]
fn rectangles_are_drawn_from_two_corners_or_from_an_edge() {
    let mut s = session();
    let outlines = [
        json!({ "kind": "rectangle", "from": [1, 1], "to": [4, 3], "along": [1, 0] }),
        json!({ "kind": "rectangle", "from": [4, 3], "to": [1, 1], "along": [-1, 0] }),
        json!({ "kind": "edge", "start": [1, 1], "end": [4, 1], "width": [9, 3] }),
        json!({ "kind": "edge", "start": [1, 3], "end": [4, 3], "width": [0, 1] }),
    ];
    for (outline, n) in outlines.iter().zip(1..) {
        s.apply(&[edit(
            json!({ "do": "add_slab", "id": id(n), "outline": outline }),
        )])
        .unwrap();
        assert!(near(size(&s, n), 6.0));
        for p in [[1.0, 1.0], [4.0, 1.0], [4.0, 3.0], [1.0, 3.0]] {
            let corners = &slab(&s, n).area.boundary;
            let found = corners.iter().any(|c| near(c[0], p[0]) && near(c[1], p[1]));
            assert!(found, "{n}: {corners:?}");
        }
    }
    // Along a construction plane that is turned by 45 degrees.
    s.apply(&[edit(json!({ "do": "add_slab", "id": id(9), "outline":
        { "kind": "rectangle", "from": [0, 0], "to": [2, 0], "along": [1, 1] } }))])
        .unwrap();
    assert!(near(size(&s, 9), 2.0));
    let flat = json!({ "kind": "rectangle", "from": [0, 0], "to": [2, 0], "along": [1, 0] });
    let flat = edit(json!({ "do": "add_slab", "id": id(10), "outline": flat }));
    assert!(refused(&mut s, &flat).contains("three corners"));
}

#[test]
fn points_that_are_not_corners_are_left_out() {
    let mut s = session();
    let outline = vec![
        [0.0, 0.0],
        [0.0, 0.0],
        [2.0, 0.0],
        [4.0, 0.0],
        [4.0, 4.0],
        [0.0, 4.0],
        [0.0, 2.0],
        [0.0, 0.0],
    ];
    s.apply(&[add(1, &area(&outline, &[]), &json!({}))])
        .unwrap();
    assert_eq!(slab(&s, 1).area.boundary, square(0.0, 0.0, 4.0));
}

#[test]
fn boundaries_that_cannot_be_a_slab_say_why() {
    let big = square(0.0, 0.0, 4.0);
    let bow = vec![[0.0, 0.0], [4.0, 4.0], [4.0, 0.0], [0.0, 4.0]];
    let touching = vec![
        [0.0, 0.0],
        [4.0, 0.0],
        [2.0, 2.0],
        [4.0, 4.0],
        [0.0, 4.0],
        [2.0, 2.0],
    ];
    let spike = vec![
        [0.0, 0.0],
        [4.0, 0.0],
        [4.0, 4.0],
        [2.0, 4.0],
        [2.0, 8.0],
        [2.0, 4.0],
        [0.0, 4.0],
    ];
    let cases = [
        (bow.clone(), vec![], "boundary crosses or touches itself"),
        (touching, vec![], "boundary crosses or touches itself"),
        (spike, vec![], "boundary crosses or touches itself"),
        (vec![[0.0, 0.0], [4.0, 0.0]], vec![], "three corners"),
        (square(0.0, 0.0, 0.005), vec![], "too small"),
        (
            big.clone(),
            vec![square(3.0, 3.0, 2.0)],
            "crosses or touches the boundary",
        ),
        (
            big.clone(),
            vec![square(0.0, 1.0, 1.0)],
            "crosses or touches the boundary",
        ),
        (big.clone(), vec![square(5.0, 5.0, 1.0)], "must lie inside"),
        (
            big.clone(),
            vec![square(1.0, 1.0, 1.0), square(2.0, 2.0, 1.0)],
            "Two holes",
        ),
        (
            big.clone(),
            vec![square(1.0, 1.0, 2.0), square(1.5, 1.5, 0.5)],
            "another hole",
        ),
        (
            big.clone(),
            vec![
                bow.iter()
                    .map(|p| [1.0 + p[0] / 4.0, 1.0 + p[1] / 4.0])
                    .collect(),
            ],
            "hole crosses",
        ),
        (vec![[0.0, 0.0], [1e9, 0.0], [0.0, 1.0]], vec![], "too far"),
    ];
    let mut s = session();
    for (outline, holes, why) in cases {
        let message = refused(&mut s, &add(1, &area(&outline, &holes), &json!({})));
        assert!(message.contains(why), "{message}: {why}");
    }
}

#[test]
fn adding_grows_a_slab() {
    let add = |areas: &[Json]| {
        let mut s = one();
        s.apply(&[change("add_to_slabs", areas)]).unwrap();
        (size(&s, 1), slab(&s, 1).area.clone())
    };
    // Over the edge, along an edge, and over the hole.
    let (grown, a) = add(&[area(&square(5.0, 1.0, 2.0), &[])]);
    assert!(near(grown, 25.0));
    assert_eq!((a.boundary.len(), a.boundary[0]), (8, [0.0, 0.0]));
    assert!(near(add(&[area(&square(6.0, 0.0, 4.0), &[])]).0, 39.0));
    assert_eq!(
        add(&[area(&square(6.0, 0.0, 4.0), &[])]).1.boundary.len(),
        4
    );
    let (grown, a) = add(&[area(&square(1.0, 1.0, 1.0), &[])]);
    assert!(near(grown, 24.0) && a.holes.is_empty());
    // Two that only touch each other, but together the slab.
    let two = [
        area(&square(8.0, 0.0, 2.0), &[]),
        area(&square(6.0, 0.0, 2.0), &[]),
    ];
    assert!(near(add(&two).0, 31.0));
}

#[test]
fn a_drawn_edge_that_is_a_hair_off_leaves_no_sliver() {
    // A turned slab, so that nothing is a round number.
    let (sin, cos) = 0.3_f64.sin_cos();
    let turn = |p: [f64; 2]| [p[0] * cos - p[1] * sin, p[0] * sin + p[1] * cos];
    for off in [0.0, 1e-9, -1e-7, 2e-5, -2e-5] {
        let mut s = session();
        let start: Points = square(0.0, 0.0, 6.0).into_iter().map(turn).collect();
        let next: Points = square(6.0 + off, 1.0, 3.0).into_iter().map(turn).collect();
        s.apply(&[
            add(1, &area(&start, &[]), &json!({})),
            change("add_to_slabs", &[area(&next, &[])]),
        ])
        .unwrap();
        let a = &slab(&s, 1).area;
        assert_eq!((a.boundary.len(), a.holes.len()), (8, 0), "{off}: {a:?}");
        assert!((size(&s, 1) - 45.0).abs() < 1e-3);
        // And taken away again, what was there is there again.
        s.apply(&[change("subtract_from_slabs", &[area(&next, &[])])])
            .unwrap();
        let a = &slab(&s, 1).area;
        assert_eq!((a.boundary.len(), a.holes.len()), (4, 0), "{off}: {a:?}");
        for (p, q) in a.boundary.iter().zip(&start) {
            assert!((p[0] - q[0]).abs() < 1e-4 && (p[1] - q[1]).abs() < 1e-4);
        }
    }
}

#[test]
fn subtracting_makes_a_hole_or_changes_the_edge() {
    let take = |areas: &[Json]| {
        let mut s = one();
        s.apply(&[change("subtract_from_slabs", areas)]).unwrap();
        let a = &slab(&s, 1).area;
        (size(&s, 1), a.boundary.len(), a.holes.len())
    };
    assert_eq!(take(&[area(&square(3.0, 1.0, 1.0), &[])]), (22.0, 4, 2));
    let (left, corners, holes) = take(&[area(&square(5.0, 3.0, 2.0), &[])]);
    assert!(near(left, 22.0) && (corners, holes) == (6, 1));
    // One that joins the hole to the outside.
    let (left, corners, holes) = take(&[area(&square(-1.0, 1.0, 2.5), &[])]);
    assert!(near(left, 23.0 - 2.5 * 1.5 + 0.5) && (corners, holes) == (10, 0));
}

/// A strip from below the slab of 6 by 4 m to above it, from `x` on and half a metre wide.
fn strip(x: f64) -> Json {
    let corners = vec![[x, -1.0], [x + 0.5, -1.0], [x + 0.5, 9.0], [x, 9.0]];
    area(&corners, &[])
}

#[test]
fn a_curve_that_does_not_touch_a_slab_changes_nothing() {
    let square = |x: f64, y: f64, size: f64| area(&square(x, y, size), &[]);
    let cases = [
        ("subtract_from_slabs", square(9.0, 9.0, 1.0), 1),
        // It only shares an edge, or lies in the hole.
        ("subtract_from_slabs", square(6.0, 0.0, 1.0), 1),
        ("subtract_from_slabs", square(1.2, 1.2, 0.5), 1),
        ("add_to_slabs", square(7.0, 0.0, 1.0), 1),
        // It only touches a corner.
        ("add_to_slabs", square(6.0, 4.0, 1.0), 1),
        // It is slab already, so it touches and still changes nothing.
        ("add_to_slabs", square(3.0, 1.0, 1.0), 0),
    ];
    for (what, curve, untouched) in cases {
        let mut s = one();
        let before = s.model().clone();
        let c = s.apply(&[change(what, std::slice::from_ref(&curve))]);
        let c = c.unwrap();
        assert_eq!(c.untouched, untouched, "{what} {curve}");
        assert!(c.slabs.is_empty() && c.removed.is_empty());
        assert_eq!(*s.model(), before, "{what} {curve}");
    }
    let bow = area(&vec![[0.0, 0.0], [4.0, 4.0], [4.0, 0.0], [0.0, 4.0]], &[]);
    for what in ["subtract_from_slabs", "add_to_slabs"] {
        let message = refused(&mut one(), &change(what, std::slice::from_ref(&bow)));
        assert!(message.contains("curve crosses or touches itself"));
    }
}

#[test]
fn a_slab_that_is_cut_in_two_stays_one_slab() {
    let mut s = one();
    let c = s.apply(&[change("subtract_from_slabs", &[strip(3.0)])]);
    let c = c.unwrap();
    assert_eq!((c.slabs.len(), c.removed.len(), c.untouched), (1, 0, 0));
    let c = &c.slabs[0];
    // One area, one volume and one solid of two pieces. The hole is in the first.
    assert!(near(c.area, 21.0) && near(c.volume, 21.0 * 0.29));
    assert!(matches!(&c.solid, Some(Body::Union { of }) if of.len() == 2));
    assert_eq!(c.holes, [1, 0]);
    assert_eq!(c.corners.iter().map(Vec::len).collect::<Vec<_>>(), [4; 3]);
    assert_eq!(c.frame.origin, [0.0; 3], "it keeps its place");
    // Two planes between its layers, each around two pieces and a hole.
    assert_eq!(c.layer_lines.len(), 6);
    // It moves, is copied, and goes through a file as one.
    let by = || Transform::Move {
        by: [10.0, 0.0, 1.0],
    };
    let ids = vec![id(1)];
    s.apply(&[
        Edit::Transform { ids, by: by() },
        Edit::Copy {
            ids: vec![(id(1), id(2))],
            by: by(),
        },
    ])
    .unwrap();
    assert!(near(slab(&s, 1).more[0].boundary[0][0], 16.0) && near(size(&s, 2), 21.0));
    let record = json!(slab(&s, 2));
    assert_eq!(record["version"], 2, "an older version would lose a piece");
    let mut other = session();
    other
        .apply(&[edit(json!({ "do": "restore", "slabs": [record] }))])
        .unwrap();
    assert_eq!(slab(&other, 2), slab(&s, 2));
    // In another unit it is the same.
    s.apply(&[Edit::ChangeUnit {
        ids: vec![id(1)],
        factor: 1000.0,
    }])
    .unwrap();
    assert!(near(size(&s, 1) / 1e6, 21.0));
}

#[test]
fn the_pieces_of_a_slab_join_again() {
    let mut s = one();
    let whole = slab(&s, 1).clone();
    s.apply(&[change("subtract_from_slabs", &[strip(3.0), strip(5.0)])])
        .unwrap();
    assert_eq!(slab(&s, 1).more.len(), 2);
    let between = |x: f64| {
        let corners = vec![[x, 0.0], [x + 0.5, 0.0], [x + 0.5, 4.0], [x, 4.0]];
        area(&corners, &[])
    };
    s.apply(&[change("add_to_slabs", &[between(5.0)])]).unwrap();
    assert_eq!(slab(&s, 1).more.len(), 1);
    s.apply(&[change("add_to_slabs", &[between(3.0)])]).unwrap();
    let again = slab(&s, 1);
    assert!(again.more.is_empty() && near(size(&s, 1), 23.0));
    assert_eq!(
        (again.version, &again.area.boundary),
        (whole.version, &whole.area.boundary)
    );
}

#[test]
fn a_slab_that_loses_everything_is_removed() {
    let mut s = one();
    let tag = json!({ "do": "add_tag", "id": id(7), "element": id(1), "settings": {} });
    s.apply(&[edit(tag)]).unwrap();
    let everything = area(&square(-1.0, -1.0, 9.0), &[]);
    let c = s.apply(&[change("subtract_from_slabs", &[everything])]);
    let c = c.unwrap();
    assert_eq!((c.removed, c.untouched), (vec![id(1), id(7)], 0));
    assert!(s.model().slabs.is_empty() && s.model().tags.is_empty());
    // A crumb of a square millimetre is nothing.
    let mut s = one();
    let most = vec![
        [0.0, 0.0],
        [6.0, 0.0],
        [6.0, 4.0],
        [0.001, 4.0],
        [0.0, 3.999],
    ];
    s.apply(&[change("subtract_from_slabs", &[area(&most, &[])])])
        .unwrap();
    assert!(s.model().slabs.is_empty());
}

#[test]
fn several_slabs_change_each_on_its_own() {
    let start = || {
        let mut s = session();
        let add = |n: u128, x: f64, z: f64| {
            let outline = area(&square(x, 0.0, 4.0), &[]);
            add(n, &outline, &json!({ "elevation": z }))
        };
        s.apply(&[add(1, 0.0, 0.0), add(2, 5.0, 3.0), add(3, 20.0, 0.0)])
            .unwrap();
        s
    };
    let on_all = |what: &str, areas: &[Json]| {
        edit(json!({ "do": what, "ids": [id(1), id(2), id(3)], "areas": areas }))
    };
    // One over the first two, one that is the third, and one beside them all.
    let curves = [
        area(&square(3.0, 1.0, 3.0), &[]),
        area(&square(20.0, 0.0, 4.0), &[]),
        area(&square(40.0, 0.0, 1.0), &[]),
    ];
    let mut s = start();
    let c = s.apply(&[on_all("subtract_from_slabs", &curves)]).unwrap();
    assert_eq!((c.slabs.len(), c.removed, c.untouched), (2, vec![id(3)], 1));
    assert!(near(size(&s, 1), 13.0) && near(size(&s, 2), 13.0));
    let mut s = start();
    let c = s.apply(&[on_all("add_to_slabs", &curves)]).unwrap();
    assert_eq!((c.slabs.len(), c.removed.len(), c.untouched), (2, 0, 1));
    // They lie over each other now, and stay two.
    assert!(near(size(&s, 1), 22.0) && near(size(&s, 2), 22.0));
}

#[test]
fn the_corners_of_each_piece_can_be_dragged() {
    let mut s = one();
    s.apply(&[change("subtract_from_slabs", &[strip(3.0)])])
        .unwrap();
    let drag = |ring: usize, corner: usize, to: [f64; 2]| {
        edit(
            json!({ "do": "move_slab_corner", "id": id(1), "ring": ring, "corner": corner, "to": to }),
        )
    };
    let corners = &slab(&s, 1).more[0].boundary;
    let corner = corners.iter().position(|p| *p == [6.0, 4.0]).unwrap();
    s.apply(&[drag(2, corner, [6.0, 6.0])]).unwrap();
    assert!(near(size(&s, 1), 21.0 + 2.5));
    let corners = &slab(&s, 1).more[0].boundary;
    let corner = corners.iter().position(|p| *p == [3.5, 4.0]).unwrap();
    let message = refused(&mut s, &drag(2, corner, [2.5, 3.0]));
    assert!(message.contains("pieces of the slab cross"), "{message}");
}

#[test]
fn corners_of_the_boundary_and_of_holes_can_be_dragged() {
    let mut s = one();
    let drag = |ring: usize, corner: usize, to: [f64; 2]| {
        edit(
            json!({ "do": "move_slab_corner", "id": id(1), "ring": ring, "corner": corner, "to": to }),
        )
    };
    s.apply(&[drag(0, 2, [6.0, 6.0])]).unwrap();
    assert!(near(size(&s, 1), 29.0));
    s.apply(&[drag(1, 0, [0.5, 0.5])]).unwrap();
    assert!(near(size(&s, 1), 28.5));
    assert!(refused(&mut s, &drag(1, 0, [-1.0, 0.5])).contains("touches the boundary"));
    assert!(refused(&mut s, &drag(0, 0, [7.0, 5.0])).contains("crosses"));
    assert!(refused(&mut s, &drag(0, 7, [7.0, 5.0])).contains("no such corner"));
    assert!(refused(&mut s, &drag(3, 0, [7.0, 5.0])).contains("no such corner"));
    // A corner that comes on the line between its neighbours is none any more.
    s.apply(&[drag(0, 2, [3.0, 2.0])]).unwrap();
    assert_eq!(slab(&s, 1).area.boundary.len(), 3);
}

#[test]
fn moving_and_rotating_change_the_place_and_not_the_shape() {
    let mut s = one();
    let moves = [
        Transform::Move {
            by: [100.1, 20.2, 3.3],
        },
        Transform::Rotate {
            centre: [1.0, 2.0],
            angle: 33.0,
        },
    ];
    for by in moves {
        let c = s
            .apply(&[Edit::Transform {
                ids: vec![id(1)],
                by,
            }])
            .unwrap();
        assert!(!c.slabs[0].shape_changed);
        assert!(near(c.slabs[0].area, 23.0));
    }
    assert!(near(slab(&s, 1).settings.elevation, 3.3));
    let by = Transform::Mirror {
        point: [0.0, 0.0],
        direction: [0.0, 1.0],
    };
    s.apply(&[Edit::Transform {
        ids: vec![id(1)],
        by,
    }])
    .unwrap();
    assert!(near(size(&s, 1), 23.0));
    let by = Transform::Scale {
        centre: [0.0; 3],
        direction: [1.0, 0.0, 0.0],
        factor: 2.0,
    };
    s.apply(&[Edit::Transform {
        ids: vec![id(1)],
        by,
    }])
    .unwrap();
    assert!(near(size(&s, 1), 46.0));
    // Its thickness comes from its style.
    let by = Transform::Scale {
        centre: [0.0; 3],
        direction: [0.0, 0.0, 1.0],
        factor: 2.0,
    };
    s.apply(&[Edit::Transform {
        ids: vec![id(1)],
        by,
    }])
    .unwrap();
    assert!(near(slab(&s, 1).settings.elevation, 6.6) && near(shape(&s, 1).thickness, 0.29));
}

#[test]
fn a_copy_is_the_same_slab_elsewhere() {
    let mut s = one();
    let by = Transform::Move {
        by: [10.0, 0.0, 0.0],
    };
    let c = s
        .apply(&[Edit::Copy {
            ids: vec![(id(1), id(2))],
            by,
        }])
        .unwrap();
    assert_eq!(c.slabs.len(), 1);
    assert_eq!(slab(&s, 2).area.boundary[0], [10.0, 0.0]);
    assert!(near(size(&s, 2), 23.0));
    let c = s.apply(&[Edit::Delete { ids: vec![id(1)] }]).unwrap();
    assert_eq!((c.removed, s.model().slabs.len()), (vec![id(1)], 1));
}

#[test]
fn another_unit_changes_no_shape() {
    let mut s = one();
    let larger = |factor: f64| Edit::ChangeUnit {
        ids: vec![id(1)],
        factor,
    };
    let c = s.apply(&[larger(1000.0)]).unwrap();
    assert!(near(c.slabs[0].thickness, 290.0) && near(c.slabs[0].area / 1e6, 23.0));
    assert!(near(c.slabs[0].volume / 1e9, 23.0 * 0.29));
    let solid = c.slabs[0].solid.clone();
    s.apply(&[larger(0.001)]).unwrap();
    assert_eq!((slab(&s, 1).scale, shape(&s, 1).solid), (1.0, solid));
}

#[test]
fn slabs_follow_their_level_when_they_are_linked() {
    let level = |n: u128, z: f64| {
        json!({ "id": id(n), "name": format!("L{n}"), "elevation": z,
                "cut_plane_height": 1.2, "linked": true })
    };
    let list = |heights: [f64; 2]| -> LevelList {
        serde_json::from_value(json!({ "version": 1, "unit": 1.0, "buildings": [
            { "id": id(90), "name": "B", "elevation": 0.0,
              "levels": [level(91, heights[0]), level(92, heights[1])] }
        ] }))
        .unwrap()
    };
    let mut s = session();
    let on = |z: f64, linked: bool| json!({ "elevation": z, "link_to_level": linked });
    let outline = area(&square(0.0, 0.0, 4.0), &[]);
    s.apply(&[
        add(1, &outline, &on(0.0, true)),
        add(2, &outline, &on(3.0, true)),
        add(3, &outline, &on(3.0, false)),
    ])
    .unwrap();
    s.apply(&[Edit::FollowLevels {
        before: list([0.0, 3.0]),
        after: list([0.0, 3.5]),
    }])
    .unwrap();
    let now = [1, 2, 3].map(|n| slab(&s, n).settings.elevation);
    assert_eq!(now, [0.0, 3.5, 3.0]);
}

fn style(name: &str, thickness: f64) -> SlabStyle {
    SlabStyle {
        name: name.into(),
        layers: vec![Layer {
            name: "Core".into(),
            thickness,
            kind: LayerKind::Core,
            attributes: std::collections::BTreeMap::new(),
            wrap: curvalite_core::styles::Wrap::None,
            function: Default::default(),
        }],
        attributes: curvalite_core::attributes::StyleAttributes::default(),
        edge: Default::default(),
        grasshopper: None,
    }
}

#[test]
fn slab_styles_change_like_wall_styles() {
    let mut s = one();
    s.apply(&[Edit::AddSlabStyle {
        style: style(" Thin ", 0.1),
    }])
    .unwrap();
    s.apply(&[edit(
        json!({ "do": "change_slabs", "ids": [id(1)], "settings": { "style": "Thin" } }),
    )])
    .unwrap();
    assert!(near(shape(&s, 1).thickness, 0.1));
    let name = || "Thin".to_owned();
    let c = s
        .apply(&[Edit::ChangeSlabStyle {
            name: name(),
            style: style("Thick", 0.4),
        }])
        .unwrap();
    assert!(near(c.slabs[0].thickness, 0.4) && c.slab_styles.is_some() && c.styles.is_none());
    assert_eq!(slab(&s, 1).settings.style, "Thick");
    let refusals = [
        (
            Edit::DeleteSlabStyle {
                name: "Thick".into(),
            },
            "because a slab uses it",
        ),
        (
            Edit::DeleteSlabStyle {
                name: SLAB_STYLE.into(),
            },
            "new slabs start with",
        ),
        (
            Edit::DeleteSlabStyle { name: "No".into() },
            "no slab style named",
        ),
        (
            Edit::AddSlabStyle {
                style: style("thick", 0.2),
            },
            "already a slab style",
        ),
        (
            Edit::AddSlabStyle {
                style: style("X", 0.0005),
            },
            "between 1 mm and 3 m",
        ),
    ];
    for (e, why) in refusals {
        let message = refused(&mut s, &e);
        assert!(message.contains(why), "{message}");
    }
    // A wall style of the same name is another style.
    assert!(s.model().styles.iter().all(|w| w.name != "Thick"));
}

#[test]
fn slabs_bring_their_style_to_another_file() {
    let mut a = one();
    a.apply(&[
        Edit::AddSlabStyle {
            style: style("Own", 0.15),
        },
        edit(json!({ "do": "change_slabs", "ids": [id(1)], "settings": { "style": "Own" } })),
    ])
    .unwrap();
    let record = json!(slab(&a, 1));
    let mut b = session();
    b.apply(&[Edit::AddSlabStyle {
        style: style("Own", 0.3),
    }])
    .unwrap();
    let restore = |record: &Json, styles: Json| {
        edit(json!({ "do": "restore", "slabs": [record], "slab_styles": styles }))
    };
    b.apply(&[restore(&record, Json::Null)]).unwrap();
    assert_eq!(slab(&b, 1).settings.style, "Own 2");
    assert!(near(shape(&b, 1).thickness, 0.15));
    // Opening a file has its styles too, and puts back the same model.
    let list = json!(StyleList::new(&a.model().slab_styles));
    let mut c = session();
    c.load_all(&restore(&record, list)).unwrap();
    assert_eq!(
        (&c.model().slabs, &c.model().slab_styles),
        (&a.model().slabs, &a.model().slab_styles)
    );
    let mut newer = record.clone();
    newer["version"] = json!(curvalite_core::versions::reads::SLAB + 1);
    assert!(refused(&mut b, &restore(&newer, Json::Null)).contains("newer version"));
}

#[test]
fn a_section_shows_the_layers_outside_the_holes() {
    let mut s = one();
    let line = json!({ "do": "add_section", "id": id(5), "start": [8.0, 1.5], "end": [-1.0, 1.5] });
    s.apply(&[edit(line)]).unwrap();
    let levels = LevelList::read(&Json::Null).unwrap();
    let source = Source {
        id: id(1),
        low: [0.0, 0.0, -0.29],
        high: [6.0, 4.0, 0.0],
        shape: "a".into(),
    };
    let new = DrawingEdit::NewSection {
        section: id(5),
        settings: Default::default(),
    };
    let plan = s
        .drawing(&levels, None, Some(&new), Some(&[source]), true)
        .unwrap();
    let content = plan.content.unwrap();
    assert_eq!(content.cut, [id(1)]);
    let mut lines: Vec<[f64; 3]> = content.lines[0]
        .lines
        .iter()
        .map(|l| [l[0][0].min(l[1][0]), l[0][0].max(l[1][0]), l[0][2]])
        .collect();
    lines.sort_by(|a, b| a.partial_cmp(b).unwrap());
    let expected = [
        [0.0, 1.0, -0.09],
        [0.0, 1.0, -0.06],
        [2.0, 6.0, -0.09],
        [2.0, 6.0, -0.06],
    ];
    assert_eq!(lines.len(), 4);
    for (a, b) in lines.iter().flatten().zip(expected.iter().flatten()) {
        assert!(near(*a, *b), "{lines:?}");
    }
}

#[test]
fn a_preview_shows_the_slab_and_changes_nothing() {
    let s = one();
    let e = change("subtract_from_slabs", &[area(&square(3.0, 1.0, 1.0), &[])]);
    let p = s.preview(&[e]).unwrap();
    assert_eq!(p.objects.len(), 1);
    // Top and bottom of three edges, and an upright in each corner.
    assert_eq!(
        (p.objects[0].lines.len(), p.objects[0].details.len()),
        (6 + 12, 6)
    );
    assert!(near(size(&s, 1), 23.0));
}

#[test]
fn slabs_and_walls_leave_each_other_whole() {
    let mut s = one();
    let before = shape(&s, 1).solid;
    let c = s
        .apply(&[common::add_wall(2, [0.0, 0.0], [6.0, 0.0])])
        .unwrap();
    assert!(c.slabs.is_empty());
    assert_eq!(shape(&s, 1).solid, before);
    assert_eq!(
        common::wall(&s, 2).version,
        1,
        "older versions still read the wall"
    );
    let ids: Vec<Id> = c.walls.iter().map(|w| w.record.id).collect();
    assert_eq!(ids, [id(2)]);
}

#[test]
fn a_slab_can_have_many_corners() {
    let n = 400;
    let star: Points = (0..n)
        .map(|i| {
            let (sin, cos) = (f64::from(i) * std::f64::consts::TAU / f64::from(n)).sin_cos();
            let r = if i % 2 == 0 { 50.0 } else { 49.0 };
            [r * cos, r * sin]
        })
        .collect();
    let mut s = session();
    s.apply(&[add(1, &area(&star, &[]), &json!({}))]).unwrap();
    assert_eq!(slab(&s, 1).area.boundary.len(), 400);
    s.apply(&[change(
        "subtract_from_slabs",
        &[area(&square(0.0, 0.0, 5.0), &[])],
    )])
    .unwrap();
    assert_eq!(slab(&s, 1).area.holes.len(), 1);
}

/// The answer for areas that a slab of 6 by 4 m without a hole gets or loses.
fn on_plain(what: &str, areas: &[Json]) -> (Session, curvalite_core::Changes) {
    let mut s = session();
    s.apply(&[add(
        1,
        &area(&square_of(0.0, 0.0, 6.0, 4.0), &[]),
        &json!({}),
    )])
    .unwrap();
    let c = s.apply(&[change(what, areas)]).unwrap();
    (s, c)
}

fn square_of(x: f64, y: f64, width: f64, depth: f64) -> Points {
    vec![
        [x, y],
        [x + width, y],
        [x + width, y + depth],
        [x, y + depth],
    ]
}

#[test]
fn a_small_area_is_added_whatever_other_curves_there_are() {
    for far in [0, 60, 200] {
        let mut areas = vec![area(&square(6.0, 1.0, 0.3), &[])];
        areas.extend((0..far).map(|i| area(&square(50.0 + f64::from(i) * 6.0, 0.0, 5.0), &[])));
        let (s, c) = on_plain("add_to_slabs", &areas);
        assert!(near(size(&s, 1), 24.09), "{far} other curves");
        assert_eq!(c.untouched, far as usize);
    }
}

/// No solid can have two edges that meet in a point, so there the hole is a hair smaller.
#[test]
fn shapes_that_meet_in_a_point_are_a_slab() {
    let diamond = area(&vec![[0.0, 2.0], [1.0, 1.0], [2.0, 2.0], [1.0, 3.0]], &[]);
    // It touches the edge with a sharp corner, close to the edge on one side.
    let sharp = area(&vec![[0.0, 1.0], [2.0, 1.0], [0.1, 3.0]], &[]);
    // A corner of the slab's edge lies on the side of the hole that is left between these.
    let ring = [
        area(&square(6.0, 0.0, 1.0), &[]),
        area(&square(7.0, 1.0, 1.0), &[]),
        area(&square(6.0, 2.0, 1.0), &[]),
        area(&square(7.0, 0.0, 1.0), &[]),
    ];
    let two = [
        area(&square(1.0, 1.0, 1.0), &[]),
        area(&square(2.0, 2.0, 1.0), &[]),
    ];
    for (what, areas, wanted) in [
        ("subtract_from_slabs", &[diamond][..], 22.0),
        ("subtract_from_slabs", &[sharp], 22.0),
        ("subtract_from_slabs", &two, 22.0),
        ("add_to_slabs", &ring, 28.0),
    ] {
        let (mut s, c) = on_plain(what, areas);
        assert!(c.problems.is_empty(), "{:?}", c.problems);
        assert!((size(&s, 1) - wanted).abs() < 0.01, "{}", size(&s, 1));
        assert!(c.slabs[0].solid.is_some());
        s.apply(&[Edit::Transform {
            ids: vec![id(1)],
            by: Transform::Rotate {
                centre: [0.0, 0.0],
                angle: 33.0,
            },
        }])
        .unwrap();
    }
    // One after the other too.
    let (mut s, _) = on_plain("subtract_from_slabs", &two[..1]);
    s.apply(&[change("subtract_from_slabs", &two[1..])])
        .unwrap();
    assert_eq!(slab(&s, 1).area.holes.len(), 2);
}

#[test]
fn a_curve_that_cannot_be_used_is_skipped_and_the_rest_goes_on() {
    let bow = area(&vec![[0.0, 0.0], [2.0, 2.0], [2.0, 0.0], [0.0, 2.0]], &[]);
    let tiny = area(&square(1.0, 1.0, 0.005), &[]);
    let good = area(&square(3.0, 1.0, 1.0), &[]);
    let (s, c) = on_plain(
        "subtract_from_slabs",
        &[bow.clone(), good.clone(), tiny.clone(), bow.clone()],
    );
    assert!(near(size(&s, 1), 23.0));
    let told: Vec<&str> = c.problems.iter().map(|p| p.message.as_str()).collect();
    assert_eq!(
        told,
        [
            "2 curves were skipped. The curve crosses or touches itself.",
            "1 curve was skipped. The curve is too small."
        ]
    );
    assert_eq!(c.untouched, 0, "they are not counted twice");
    let mut s = one();
    let before = s.model().clone();
    let message = refused(&mut s, &change("add_to_slabs", &[bow, tiny]));
    assert!(message.contains("touches itself") && message.contains("too small"));
    assert_eq!(*s.model(), before);
    // A slab that is named twice is changed once.
    let twice = json!({"do": "subtract_from_slabs", "ids": [id(1), id(1)],
        "areas": [area(&square(-1.0, -1.0, 20.0), &[])]});
    let c = s.apply(&[serde_json::from_value(twice).unwrap()]).unwrap();
    assert_eq!(c.removed, [id(1)]);
}

#[test]
fn touching_level_slabs_of_one_style_share_a_joint_and_others_do_not() {
    let mut s = session();
    s.apply(&[
        edit(json!({ "do": "add_slab", "id": id(1), "outline": { "kind": "rectangle", "from": [0, 0], "to": [4, 3], "along": [1, 0] } })),
        edit(json!({ "do": "add_slab", "id": id(2), "outline": { "kind": "rectangle", "from": [4, 0], "to": [8, 3], "along": [1, 0] } })),
        edit(json!({ "do": "add_slab", "id": id(3), "outline": { "kind": "rectangle", "from": [0, 5], "to": [4, 8], "along": [1, 0] } })),
    ])
    .unwrap();
    let joints = s.joints();
    assert_eq!(joints.len(), 1, "{joints:?}");
    assert_eq!(joints[0].walls, [id(1), id(2)]);
}
