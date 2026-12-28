//! Helpers for the tests: small models, and the plan area of walls.
#![allow(dead_code)]

pub mod curtain;
pub mod space;
pub mod step;

use std::path::Path;

use curvalite_core::model::DoorKind;
use curvalite_core::opo::Engine;
use curvalite_core::plan::{Point, offset};
use curvalite_core::session::{ChangedWall, Changes};
use curvalite_core::{Door, DoorSettings, Edit, Id, Session, Wall, WallSettings};
use geo::{Area, BooleanOps, LineString, MultiPolygon, Polygon};
use opo_engine::Body;

pub fn objects() -> std::path::PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("../../opo")
}

pub fn engine() -> Engine {
    Engine::open(&objects()).unwrap()
}

pub fn session() -> Session {
    Session::open(&objects()).unwrap()
}

pub fn id(n: u128) -> Id {
    Id::from_u128(n)
}

pub fn add_wall(n: u128, start: Point, end: Point) -> Edit {
    Edit::AddWall {
        refuse_double: false,
        id: id(n),
        start,
        end,
        settings: WallSettings::default(),
    }
}

/// A wall of this style.
pub fn styled(n: u128, style: &str, start: Point, end: Point) -> Edit {
    Edit::AddWall {
        refuse_double: false,
        id: id(n),
        start,
        end,
        settings: WallSettings {
            style: style.into(),
            ..WallSettings::default()
        },
    }
}

/// A door of the sizes that the tests calculate with, whatever a new one starts with.
fn calculated_door() -> DoorSettings {
    DoorSettings {
        width: Some(0.7),
        aperture: 0.0,
        ..DoorSettings::default()
    }
}

pub fn add_door(n: u128, at: Point) -> Edit {
    Edit::AddDoor {
        id: id(n),
        kind: DoorKind::Door,
        at: [at[0], at[1], 0.0],
        direction: None,
        opens_towards: None,
        snap: None,
        seen: None,
        hidden: Vec::new(),
        settings: calculated_door(),
    }
}

pub fn wall(s: &Session, n: u128) -> Wall {
    s.model().walls[&id(n)].clone()
}

pub fn door(s: &Session, n: u128) -> Door {
    s.model().doors[&id(n)].clone()
}

/// Every object with its shape.
pub fn everything(s: &Session) -> Changes {
    let ids: Vec<Id> = s
        .model()
        .walls
        .keys()
        .chain(s.model().doors.keys())
        .copied()
        .collect();
    s.shapes(&ids).unwrap()
}

/// One wall with its shape.
pub fn shape(s: &Session, n: u128) -> ChangedWall {
    s.shapes(&[id(n)]).unwrap().walls.remove(0)
}

/// How many openings are cut from a wall.
pub fn openings(s: &Session, n: u128) -> usize {
    match shape(s, n).solid.unwrap() {
        Body::Difference { minus, .. } => minus.len(),
        _ => 0,
    }
}

/// The lowest height of each opening cut from a wall, above the wall's bottom.
pub fn opening_bottoms(s: &Session, n: u128) -> Vec<f64> {
    let Some(Body::Difference { minus, .. }) = shape(s, n).solid else {
        return Vec::new();
    };
    let lowest = |b: &Body| match b {
        Body::Extrusion { outer, .. } => outer
            .0
            .iter()
            .flat_map(|c| &c.points)
            .map(|p| p[2])
            .fold(f64::INFINITY, f64::min),
        _ => panic!("an opening is one extrusion"),
    };
    minus.iter().map(lowest).collect()
}

/// The plan of a wall in the world, without its openings.
pub fn plan(w: &ChangedWall) -> MultiPolygon<f64> {
    let mut out = Vec::new();
    collect(
        w.solid.as_ref().unwrap(),
        &mut |p| {
            let q = offset(
                [w.frame.origin[0], w.frame.origin[1]],
                w.frame.x_axis,
                p[0],
                p[1],
            );
            (q[0], q[1])
        },
        &mut out,
    );
    MultiPolygon(out)
}

pub fn collect(
    b: &Body,
    place: &mut impl FnMut([f64; 3]) -> (f64, f64),
    out: &mut Vec<Polygon<f64>>,
) {
    match b {
        Body::Extrusion { outer, .. } => {
            let ring: Vec<_> = outer.0.iter().map(|c| place(c.points[0])).collect();
            out.push(Polygon::new(LineString::from(ring), vec![]));
        }
        Body::Union { of } => of.iter().for_each(|x| collect(x, place, out)),
        Body::Difference { from, .. } => collect(from, place, out),
        Body::Revolution { .. } | Body::Loft { .. } => {}
        _ => {}
    }
}

/// The same at one height above the wall's bottom: walls that join it can end lower or start higher.
pub fn plan_at(w: &ChangedWall, height: f64) -> MultiPolygon<f64> {
    fn keep(b: &Body, z: f64) -> Body {
        match b {
            Body::Union { of } => Body::Union {
                of: of.iter().map(|b| keep(b, z)).collect(),
            },
            Body::Difference { from, .. } => keep(from, z),
            Body::Revolution { .. } | Body::Loft { .. } => Body::Union { of: Vec::new() },
            Body::Extrusion {
                outer, direction, ..
            } => {
                // An outline with nothing in it holds nothing.
                let Some(low) = outer.0.first().map(|c| c.points[0][2]) else {
                    return Body::Union { of: Vec::new() };
                };
                if low <= z && z <= low + direction[2] {
                    b.clone()
                } else {
                    Body::Union { of: Vec::new() }
                }
            }
            _ => Body::Union { of: Vec::new() },
        }
    }
    let solid = w.solid.as_ref().map(|b| keep(b, height / w.scale));
    plan(&ChangedWall { solid, ..w.clone() })
}

pub fn area(w: &ChangedWall) -> f64 {
    plan(w).unsigned_area()
}

pub fn overlap(a: &ChangedWall, b: &ChangedWall) -> f64 {
    plan(a).intersection(&plan(b)).unsigned_area()
}

/// The area of all walls together, counting shared area once.
pub fn union_area(walls: &[ChangedWall]) -> f64 {
    walls
        .iter()
        .fold(MultiPolygon(Vec::new()), |all, w| all.union(&plan(w)))
        .unsigned_area()
}

/// Whether two models are the same, allowing for rounding.
pub fn assert_same(a: &Session, b: &Session) {
    let json = |s: &Session| {
        let walls: Vec<_> = s.model().walls.values().collect();
        let doors: Vec<_> = s.model().doors.values().collect();
        serde_json::json!([walls, doors])
    };
    close(&json(a), &json(b), "");
}

fn close(a: &serde_json::Value, b: &serde_json::Value, at: &str) {
    use serde_json::Value::{Array, Number, Object};
    match (a, b) {
        (Number(x), Number(y)) => {
            let (x, y) = (x.as_f64().unwrap(), y.as_f64().unwrap());
            assert!((x - y).abs() < 1e-7, "{at}: {x} is not {y}");
        }
        (Array(x), Array(y)) => {
            assert_eq!(x.len(), y.len(), "{at}");
            for (i, (p, q)) in x.iter().zip(y).enumerate() {
                close(p, q, &format!("{at}/{i}"));
            }
        }
        (Object(x), Object(y)) => {
            for (k, p) in x {
                close(p, &y[k], &format!("{at}/{k}"));
            }
        }
        _ => assert_eq!(a, b, "{at}"),
    }
}

/// Give the first door style the values that every file had before the starting values were those of the tries, so that
/// a test about something else gets the door that it was written for.
pub fn older_door_style(s: &mut Session) {
    let mut style = serde_json::json!(s.model().door_styles[0]);
    style.as_object_mut().unwrap().extend(
        serde_json::json!({ "frame_width": 0.017, "frame_depth": null, "stop_width": 0.015,
            "leaf_thickness": 0.04, "handle": false, "handle_height": 1.0,
            "stop_depth": null, "handle_edge": null, "handle_side": "both", "handle_plate": "none" })
        .as_object()
        .unwrap()
        .clone(),
    );
    let name = s.model().door_styles[0].name.clone();
    let edit = serde_json::json!({ "do": "change_door_style", "name": name, "style": style });
    s.apply(&[serde_json::from_value(edit).unwrap()]).unwrap();
}

/// Give the window styles the values that every file had before the starting values were those of the tries.
pub fn older_window_styles(s: &mut Session) {
    for name in ["One leaf", "Two leaves", "Fixed pane"] {
        let old = curvalite_core::window::legacy_window_style(name).unwrap();
        let edit = serde_json::json!({ "do": "change_window_style", "name": name, "style": old });
        s.apply(&[serde_json::from_value(edit).unwrap()]).unwrap();
    }
}

/// The plan of a solid at one height, whatever pieces it has.
pub fn flat_at(b: &opo_engine::Body, z: f64) -> geo::MultiPolygon<f64> {
    use geo::{Coord, LineString, Polygon};
    use opo_engine::Body;
    let mut out = Vec::new();
    fn walk(b: &Body, z: f64, out: &mut Vec<Polygon<f64>>) {
        match b {
            Body::Union { of } => of.iter().for_each(|b| walk(b, z, out)),
            Body::Difference { from, .. } => walk(from, z, out),
            Body::Revolution { .. } | Body::Loft { .. } => {}
            Body::Extrusion {
                outer, direction, ..
            } => {
                let Some(first) = outer.0.first() else { return };
                let low = first.points[0][2];
                if low <= z && z <= low + direction[2] {
                    let ring: Vec<Coord<f64>> = outer
                        .0
                        .iter()
                        .map(|c| Coord {
                            x: c.points[0][0],
                            y: c.points[0][1],
                        })
                        .collect();
                    out.push(Polygon::new(LineString::from(ring), vec![]));
                }
            }
            _ => {}
        }
    }
    walk(b, z, &mut out);
    geo::MultiPolygon(out)
}
/// Whether a point is in a solid made of upright extrusions, unions and differences, and in a loft of two sections
/// where the second is the first raised: the space between a plane and that plane raised.
pub fn contains(b: &Body, p: [f64; 3]) -> bool {
    match b {
        Body::Loft { sections } if sections.len() == 2 => {
            let (floor, roof) = (&sections[0], &sections[1]);
            let (a, b, c) = (floor[0], floor[1], floor[2]);
            // The plane through the first three points of the floor, as z = k0 + k1 x + k2 y.
            let k1 = ((b[2] - a[2]) * (c[1] - a[1]) - (c[2] - a[2]) * (b[1] - a[1]))
                / ((b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1]));
            let k2 = ((c[2] - a[2]) - k1 * (c[0] - a[0])) / (c[1] - a[1]);
            let k0 = a[2] - k1 * a[0] - k2 * a[1];
            let plane = k0 + k1 * p[0] + k2 * p[1];
            let ring: geo::LineString<f64> = floor.iter().map(|q| (q[0], q[1])).collect();
            let inside = geo::Contains::contains(
                &geo::Polygon::new(ring, vec![]),
                &geo::Point::new(p[0], p[1]),
            );
            let rise = roof[0][2] - floor[0][2];
            inside && p[2] >= plane && p[2] <= plane + rise
        }
        Body::Extrusion {
            outer,
            holes,
            direction,
        } => {
            // The outline lies square to one axis, and the solid runs along it.
            let axis = (0..3)
                .max_by(|&a, &b| direction[a].abs().total_cmp(&direction[b].abs()))
                .unwrap();
            let flat = [(axis + 1) % 3, (axis + 2) % 3];
            let ring: Vec<_> = outer
                .0
                .iter()
                .map(|c| (c.points[0][flat[0]], c.points[0][flat[1]]))
                .collect();
            let ring_of = |l: &opo_engine::Loop| -> geo::LineString<f64> {
                l.0.iter()
                    .map(|c| (c.points[0][flat[0]], c.points[0][flat[1]]))
                    .collect()
            };
            let holes: Vec<_> = holes.iter().map(ring_of).collect();
            let polygon = geo::Polygon::new(geo::LineString::from(ring), holes);
            let from = outer.0[0].points[0][axis];
            let (low, high) = (
                from.min(from + direction[axis]),
                from.max(from + direction[axis]),
            );
            geo::Contains::contains(&polygon, &geo::Point::new(p[flat[0]], p[flat[1]]))
                && low <= p[axis]
                && p[axis] <= high
        }
        Body::Union { of } => of.iter().any(|b| contains(b, p)),
        Body::Difference { from, minus } => {
            contains(from, p) && !minus.iter().any(|m| contains(m, p))
        }
        Body::Revolution { .. } | Body::Loft { .. } => false,
        _ => false,
    }
}

/// The y of the middle of a layer.
pub fn middle(b: &Body) -> f64 {
    let mut all = Vec::new();
    fn collect(b: &Body, all: &mut Vec<f64>) {
        match b {
            Body::Extrusion { outer, .. } => all.extend(outer.0.iter().map(|c| c.points[0][1])),
            Body::Union { of } => of.iter().for_each(|b| collect(b, all)),
            Body::Difference { from, .. } => collect(from, all),
            Body::Revolution { .. } | Body::Loft { .. } => {}
            _ => {}
        }
    }
    collect(b, &mut all);
    let (low, high) = all
        .iter()
        .fold((f64::MAX, f64::MIN), |(l, h), y| (l.min(*y), h.max(*y)));
    (low + high) / 2.0
}
