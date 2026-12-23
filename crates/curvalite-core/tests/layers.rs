//! What OPO does with the layers of walls that meet, compared with
//! docs/behaviour/03-layered-walls.md. The walls here go straight to OPO.
//!
//! The tests whose names start with `gap` say what OPO does now where that is not what the
//! description asks, each with the smallest input that shows it. They fail when OPO changes:
//! the gap can then be taken out of docs/architecture.md.

mod common;

use common::objects;
use geo::{Area, BooleanOps, BoundingRect, LineString, MultiPolygon, Polygon};
use opo_engine::{Body, Evaluated, Library, Loop, Object, Placement, Profile, build_scene};
use opo_model::Lod;
use serde_json::{Map, json};

type Line = [[f64; 2]; 2];
type Shape = MultiPolygon<f64>;

/// Six layers: two finishes of 10 and 15 mm on each side of a core of 50 and 200 mm.
const SIX: [f64; 6] = [0.01, 0.015, 0.05, 0.2, 0.015, 0.01];
const SIX_CORE: [usize; 2] = [2, 3];

/// The smallest wall with a core between two finishes.
const THREE: [f64; 3] = [0.01, 0.1, 0.01];

/// OPO's joins round to single precision.
const ROUNDING: f64 = 2e-6;

struct Joined {
    layers: Vec<Shape>,
    body: Shape,
}

fn ring(l: &Loop) -> LineString<f64> {
    l.0.iter()
        .map(|c| (c.points[0][0], c.points[0][1]))
        .collect()
}

fn polygon(outer: &Loop, holes: &[Loop]) -> Polygon<f64> {
    Polygon::new(ring(outer), holes.iter().map(ring).collect())
}

fn area_of(p: &Profile) -> Shape {
    let all = |of: &[Profile]| of.iter().fold(none(), |a, p| a.union(&area_of(p)));
    match p {
        Profile::Area { outer, holes } => MultiPolygon(vec![polygon(outer, holes)]),
        Profile::Union { of } => all(of),
        Profile::Difference { from, minus } => area_of(from).difference(&all(minus)),
    }
}

fn plan_of(b: &Body) -> Shape {
    match b {
        Body::Extrusion { outer, holes, .. } => MultiPolygon(vec![polygon(outer, holes)]),
        Body::Union { of } => of.iter().fold(none(), |a, b| a.union(&plan_of(b))),
        Body::Difference { from, .. } => plan_of(from),
        Body::Revolution { .. } | Body::Loft { .. } => none(),
        _ => none(),
    }
}

fn none() -> Shape {
    MultiPolygon(Vec::new())
}

fn load(name: &str) -> (Library, Object) {
    let library = Library::new(&objects());
    let object = library.load(&objects().join(name)).unwrap();
    (library, object)
}

fn evaluate<'a>(
    lib: &Library,
    wall: &'a Object,
    line: Line,
    layers: &[f64],
    core: &[usize],
) -> Evaluated<'a> {
    let layers: Vec<_> = layers
        .iter()
        .enumerate()
        .map(|(i, t)| {
            let core = core.contains(&i);
            json!({"material": if core {"concrete_block"} else {"plaster"}, "thickness": t,
               "function": if core {"structure"} else {"finish"}, "core": core})
        })
        .collect();
    let mut values = Map::new();
    values.insert("layers".into(), json!(layers));
    values.insert("location_line".into(), json!("wall_centre"));
    let mut path = Map::new();
    path.insert("path".into(), json!(line));
    wall.evaluate(lib, &values, &path, None).unwrap()
}

fn join(walls: &[(Line, &[f64], &[usize])]) -> Vec<Joined> {
    let (lib, wall) = load("library/templates/IfcWall");
    let made: Vec<_> = walls
        .iter()
        .map(|(l, t, c)| evaluate(&lib, &wall, *l, t, c))
        .collect();
    let scene = build_scene(&made.iter().collect::<Vec<_>>(), &[], Lod::High).unwrap();
    scene
        .walls
        .iter()
        .map(|w| Joined {
            layers: w.layers.iter().map(|(p, _)| area_of(p)).collect(),
            body: plan_of(&w.body),
        })
        .collect()
}

fn six(line: Line) -> (Line, &'static [f64], &'static [usize]) {
    (line, &SIX, &SIX_CORE)
}

fn three(line: Line) -> (Line, &'static [f64], &'static [usize]) {
    (line, &THREE, &[1])
}

fn union<'a>(shapes: impl IntoIterator<Item = &'a Shape>) -> Shape {
    shapes.into_iter().fold(none(), |all, s| all.union(s))
}

fn near(value: f64, wanted: f64) {
    assert!((value - wanted).abs() < ROUNDING, "{value} is not {wanted}");
}

/// Lowest and highest x and y.
fn extent(s: &Shape) -> [f64; 4] {
    let r = s.bounding_rect().unwrap();
    [r.min().x, r.max().x, r.min().y, r.max().y]
}

fn quad(corners: [[f64; 2]; 4]) -> Shape {
    let ring = corners.iter().map(|p| (p[0], p[1])).collect();
    MultiPolygon(vec![Polygon::new(ring, vec![])])
}

/// A straight wall, a corner, a T joint, a crossing and three ends in one point.
fn places() -> [(Vec<Line>, f64); 5] {
    let along = [[0.0, 0.0], [4.0, 0.0]];
    let halves = [[[0.0, 0.0], [2.0, 0.0]], [[2.0, 0.0], [4.0, 0.0]]];
    let up = [[2.0, 0.0], [2.0, 3.0]];
    let tee = 4.0 * 0.3 + 2.85 * 0.3;
    [
        (vec![along], 1.2),
        (vec![along, [[4.0, 0.0], [4.0, 3.0]]], 2.1),
        (vec![along, up], tee),
        (vec![along, [[2.0, -2.0], [2.0, 2.0]]], 1.2 + 3.7 * 0.3),
        (vec![halves[0], halves[1], up], tee),
    ]
}

#[test]
fn the_layers_fill_the_space_of_a_wall_of_one_layer() {
    for (lines, area) in places() {
        let joined = join(&lines.iter().map(|l| six(*l)).collect::<Vec<_>>());
        let one: Vec<(Line, &[f64], &[usize])> =
            lines.iter().map(|l| (*l, &[0.3][..], &[0][..])).collect();
        let plain = union(join(&one).iter().map(|w| &w.body));
        near(plain.unsigned_area(), area);
        let layers = union(joined.iter().flat_map(|w| &w.layers));
        near(layers.unsigned_area(), area);
        near(layers.intersection(&plain).unsigned_area(), area);
        // The walls themselves share nothing.
        let sum: f64 = joined.iter().map(|w| w.body.unsigned_area()).sum();
        near(sum, area);
    }
}

#[test]
fn the_first_layer_is_on_the_left() {
    let faces = |line| extent(&join(&[six(line)])[0].layers[0]);
    let there = faces([[0.0, 0.0], [4.0, 0.0]]);
    near(there[2], 0.14);
    near(there[3], 0.15);
    let back = faces([[4.0, 0.0], [0.0, 0.0]]);
    near(back[2], -0.15);
    near(back[3], -0.14);
}

#[test]
fn every_layer_runs_round_a_corner() {
    let joined = join(&[six([[0.0, 0.0], [4.0, 0.0]]), six([[4.0, 0.0], [4.0, 3.0]])]);
    let mut left = 0.15;
    for (i, thickness) in SIX.iter().enumerate() {
        // The mitre goes through the points as far from the corner in x as in y.
        let (l, r) = (left, left - thickness);
        left = r;
        let first = quad([[0.0, l], [4.0 - l, l], [4.0 - r, r], [0.0, r]]);
        let second = quad([[4.0 - l, l], [4.0 - l, 3.0], [4.0 - r, 3.0], [4.0 - r, r]]);
        for (layer, wanted) in [
            (&joined[0].layers[i], first),
            (&joined[1].layers[i], second),
        ] {
            near(layer.xor(&wanted).unsigned_area(), 0.0);
        }
    }
}

/// Wanted: the core stops where the finishes that wrap round it begin, here at 0.01 and 0.99.
#[test]
fn gap_nothing_wraps_round_the_end_of_a_wall() {
    let wall = &join(&[three([[0.0, 0.0], [1.0, 0.0]])])[0];
    for layer in &wall.layers {
        let [start, end, ..] = extent(layer);
        near(start, 0.0);
        near(end, 1.0);
    }
}

/// Wanted: the finishes line the hole on all four sides, and the core is cut back behind them.
/// The layers are areas in plan, at one height, so they could not say so above and below it.
#[test]
fn gap_nothing_wraps_round_an_opening() {
    let (lib, wall) = load("library/templates/IfcWall");
    let opening = lib
        .load(&objects().join("library/templates/IfcOpeningElement"))
        .unwrap();
    let made = evaluate(&lib, &wall, [[0.0, 0.0], [3.0, 0.0]], &THREE, &[1]);
    let none = Map::new();
    let hole = opening
        .evaluate(&lib, &none, &none, Some(&made.provides().unwrap()))
        .unwrap();
    let placed = Placement::new(&hole, 0, 1.5);
    let scene = build_scene(&[&made], &[placed], Lod::High).unwrap();
    // The hole is 1 m wide, and so is the gap in every layer.
    for ((layer, _), thickness) in scene.walls[0].layers.iter().zip(THREE) {
        near(area_of(layer).unsigned_area(), 2.0 * thickness);
    }
}

/// Wanted: the core of the first wall runs through and the other stops against it. Here the cores
/// are 100 mm, between finishes of 10 and 20 mm, and each loses half of the square they share.
#[test]
fn gap_the_cores_of_walls_with_opposite_layers_meet_in_a_mitre() {
    let layers = [0.01, 0.1, 0.02];
    let joined = join(&[
        ([[0.0, 0.0], [1.0, 0.0]], &layers, &[1]),
        ([[1.0, 1.0], [1.0, 0.0]], &layers, &[1]),
    ]);
    // The first core is 1.055 m long on its outer side and 0.955 m on the other.
    near(
        joined[0].layers[1].unsigned_area(),
        0.1 * (1.055 + 0.955) / 2.0,
    );
    near(
        joined[1].layers[1].unsigned_area(),
        0.1 * (1.045 + 0.945) / 2.0,
    );
}

/// The core of the side wall goes on to the other core, the finishes on that side are interrupted
/// there, and the finish on the far side runs on.
#[test]
fn at_a_t_joint_the_core_stops_at_the_other_core() {
    let joined = join(&[
        three([[0.0, 0.0], [1.0, 0.0]]),
        three([[0.5, 0.0], [0.5, 1.0]]),
    ]);
    near(extent(&joined[1].layers[1])[2], 0.05);
    near(joined[0].layers[0].unsigned_area(), 0.01 * (1.0 - 0.1));
    near(joined[0].layers[1].unsigned_area(), 0.1);
    near(joined[0].layers[2].unsigned_area(), 0.01);
    for finish in [0, 2] {
        // The two finishes meet without a gap.
        let met = joined[1].layers[finish].union(&joined[0].layers[0]);
        assert!(met.0.len() <= 2, "{met:?}");
    }
}

/// The core of the first wall runs through and the other stops on both sides of it. The finishes
/// of both meet at the four corners.
#[test]
fn at_a_crossing_the_first_core_runs_through() {
    let joined = join(&[
        three([[0.0, 0.0], [1.0, 0.0]]),
        three([[0.5, -0.5], [0.5, 0.5]]),
    ]);
    near(joined[0].layers[1].unsigned_area(), 0.1);
    near(joined[1].layers[1].unsigned_area(), 0.1 * (1.0 - 0.1));
    for wall in &joined {
        for finish in [0, 2] {
            // A core's width is gone, and half of each corner of 10 by 10 mm.
            near(
                wall.layers[finish].unsigned_area(),
                0.01 * (1.0 - 0.1) - 1e-4,
            );
        }
    }
}

#[test]
fn layers_share_no_space_where_walls_meet() {
    for (lines, _) in places() {
        let joined = join(&lines.iter().map(|l| six(*l)).collect::<Vec<_>>());
        let all: Vec<&Shape> = joined.iter().flat_map(|w| &w.layers).collect();
        for (i, &a) in all.iter().enumerate() {
            for &b in &all[i + 1..] {
                near(a.intersection(b).unsigned_area(), 0.0);
            }
        }
    }
}

/// The outer faces meet in one point, here at (1.05, -0.15), and so do the inner ones.
#[test]
fn walls_of_two_thicknesses_make_a_clean_corner() {
    let joined = join(&[
        ([[0.0, 0.0], [1.0, 0.0]], &[0.3], &[0]),
        ([[1.0, 0.0], [1.0, 1.0]], &[0.1], &[0]),
    ]);
    let wanted = quad([[0.0, 0.15], [0.95, 0.15], [1.05, -0.15], [0.0, -0.15]]);
    near(joined[0].body.xor(&wanted).unsigned_area(), 0.0);
    let wanted = quad([[0.95, 0.15], [0.95, 1.0], [1.05, 1.0], [1.05, -0.15]]);
    near(joined[1].body.xor(&wanted).unsigned_area(), 0.0);
}

#[test]
fn a_layer_that_is_gone_keeps_its_place_in_the_list() {
    let joined = join(&[
        ([[0.0, 0.0], [1.0, 0.0]], &[0.4], &[0]),
        ([[0.0, 0.2], [1.0, 0.2]], &[0.1, 0.1], &[0, 1]),
    ]);
    assert_eq!(joined[1].layers.len(), 2);
    let gone = joined[1].layers.iter().filter(|l| l.unsigned_area() < 1e-9);
    assert_eq!(gone.count(), 1);
}
