//! Helpers for the tests of curtain walls.

use curvalite_core::curtain_wall_view::ChangedCurtainWall;
use curvalite_core::plan::{Point, offset};
use curvalite_core::preview::{base_lines, solid_lines};
use curvalite_core::{CurtainWall, Edit, Session};
use geo::{Area, BooleanOps, ConvexHull, LineString, MultiPoint, Polygon};
use opo_engine::Body;
use serde_json::{Value as Json, json};

use super::{id, session};

pub fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

pub fn curtain(n: u128, start: Point, end: Point, settings: &Json) -> Edit {
    edit(json!({
        "do": "add_curtain_wall", "id": id(n), "start": start, "end": end, "settings": settings,
    }))
}

pub fn change(n: u128, settings: &Json) -> Edit {
    edit(json!({ "do": "change_curtain_walls", "ids": [id(n)], "settings": settings }))
}

/// The first style with another name and some other values.
pub fn style(name: &str, values: &Json) -> Json {
    let mut style = json!(session().model().curtain_wall_styles[0]);
    style["name"] = json!(name);
    for (key, value) in values.as_object().unwrap() {
        assert!(
            style.get(key).is_some()
                || key == "split"
                || key == "grid"
                || key == "frame"
                || key == "turns",
            "{key}"
        );
        style[key] = value.clone();
    }
    style
}

pub fn add_style(name: &str, values: &Json) -> Edit {
    edit(json!({ "do": "add_curtain_wall_style", "style": style(name, values) }))
}

pub fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

/// One along x, of a style with these values.
pub fn own(length: f64, height: f64, values: &Json) -> Result<ChangedCurtainWall, String> {
    let mut s = session();
    let settings = json!({ "style": "Own", "height": height });
    s.apply(&[
        add_style("Own", values),
        curtain(1, [0.0, 0.0], [length, 0.0], &settings),
    ])
    .map_err(|e| e.0)?;
    Ok(shape(&s, 1))
}

pub fn record(s: &Session, n: u128) -> &CurtainWall {
    &s.model().curtain_walls[&id(n)]
}

pub fn shape(s: &Session, n: u128) -> ChangedCurtainWall {
    s.shapes(&[id(n)]).unwrap().curtain_walls.remove(0)
}

pub fn refused(s: &mut Session, e: &Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(std::slice::from_ref(e)).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

/// A part of a curtain wall, in the model.
#[derive(Debug, Clone)]
pub struct Piece {
    pub material: String,
    pub plan: Polygon<f64>,
    /// Its lowest and highest place along each axis.
    pub low: [f64; 3],
    pub high: [f64; 3],
}

impl Piece {
    pub fn size(&self, axis: usize) -> f64 {
        self.high[axis] - self.low[axis]
    }

    /// Whether it is an upright member, or the cap of one.
    pub fn is_upright(&self) -> bool {
        self.material == "aluminium" && self.size(2) > 1.0
    }
}

pub fn pieces(of: &ChangedCurtainWall) -> Vec<Piece> {
    let piece = |part: &opo_engine::Part| {
        let mut lines = Vec::new();
        solid_lines(&part.body, &mut lines, &mut Vec::new());
        let place = |p: &[f64; 3]| {
            let [x, y, z] = of.frame.origin;
            let (along, left) = (p[0] * of.scale, p[1] * of.scale);
            let at = offset([x, y], of.frame.x_axis, along, left);
            [at[0], at[1], z + p[2] * of.scale]
        };
        let points: Vec<[f64; 3]> = lines.iter().flatten().map(place).collect();
        let along = |i: usize| points.iter().map(move |p| p[i]);
        let flat = |line: &[[f64; 3]]| line.iter().map(|p| [p[0], p[1]]).collect::<Vec<_>>();
        // The post in a corner can have an inner corner itself, so it is not just what its points span.
        let plan = match &part.body {
            Body::Extrusion { direction, .. } if direction[0].hypot(direction[1]) < 1e-9 => {
                let base: Vec<[f64; 3]> = base_lines(&part.body)[0].iter().map(place).collect();
                Polygon::new(LineString::from(flat(&base)), Vec::new())
            }
            _ => MultiPoint::from(flat(&points)).convex_hull(),
        };
        Piece {
            material: part.material.clone().unwrap(),
            plan,
            low: [0, 1, 2].map(|i| along(i).fold(f64::INFINITY, f64::min)),
            high: [0, 1, 2].map(|i| along(i).fold(f64::NEG_INFINITY, f64::max)),
        }
    };
    of.parts.iter().map(piece).collect()
}

/// The box around all of them.
pub fn extent(all: &[Piece]) -> [[f64; 3]; 2] {
    let low = |i: usize| all.iter().map(move |p| p.low[i]);
    let high = |i: usize| all.iter().map(move |p| p.high[i]);
    [
        [0, 1, 2].map(|i| low(i).fold(f64::INFINITY, f64::min)),
        [0, 1, 2].map(|i| high(i).fold(f64::NEG_INFINITY, f64::max)),
    ]
}

/// The volume that parts share with each other, in cubic centimetres.
pub fn shared(all: &[Piece]) -> f64 {
    let mut total = 0.0;
    for (i, a) in all.iter().enumerate() {
        for b in &all[i + 1..] {
            let common = |i: usize| a.high[i].min(b.high[i]) - a.low[i].max(b.low[i]);
            if (0..3).all(|i| common(i) > 1e-7) {
                let area = a.plan.intersection(&b.plan).unsigned_area();
                total += area * common(2) * 1e6;
            }
        }
    }
    total
}

pub fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

/// The places along an axis, each once, from low to high.
pub fn places(values: impl Iterator<Item = f64>) -> Vec<f64> {
    let mut all: Vec<f64> = values.collect();
    all.sort_by(f64::total_cmp);
    all.dedup_by(|a, b| near(*a, *b));
    all
}

pub fn near_all(a: &[f64], b: &[f64]) -> bool {
    a.len() == b.len() && a.iter().zip(b).all(|(a, b)| near(*a, *b))
}
