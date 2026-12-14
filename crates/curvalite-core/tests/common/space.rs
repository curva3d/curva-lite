//! Helpers for the tests of spaces.

use curvalite_core::area::Area;
use curvalite_core::plan::Point;
use curvalite_core::space_view::ChangedSpace;
use curvalite_core::{Edit, Session, Space};
use serde_json::{Value as Json, json};

use super::curtain::edit;
use super::{add_wall, id, session};

/// Four walls whose lines are the sides of a rectangle. The starting wall is 0.3 m thick.
pub fn walls(first: u128, low: Point, high: Point) -> Vec<Edit> {
    let corners = [low, [high[0], low[1]], high, [low[0], high[1]]];
    let wall = |i: usize| add_wall(first + i as u128, corners[i], corners[(i + 1) % 4]);
    (0..4).map(wall).collect()
}

pub fn room(at: Point) -> Json {
    json!({ "kind": "room", "at": at })
}

pub fn add(n: u128, place: &Json, settings: &Json) -> Edit {
    edit(json!({
        "do": "add_space", "id": id(n), "place": place, "z": 0.0, "settings": settings,
    }))
}

/// The space that fills the room around a point of a model with these walls.
pub fn fill(edits: &[Edit], at: Point, settings: &Json) -> Result<Space, String> {
    let mut s = session();
    s.apply(edits).map_err(|e| e.0)?;
    s.apply(&[add(900, &room(at), settings)]).map_err(|e| e.0)?;
    Ok(space(&s, 900).clone())
}

pub fn space(s: &Session, n: u128) -> &Space {
    &s.model().spaces[&id(n)]
}

pub fn seen(s: &Session, n: u128) -> ChangedSpace {
    s.shapes(&[id(n)]).unwrap().spaces.remove(0)
}

pub fn texts(s: &Session, n: u128) -> Vec<String> {
    let drawn = seen(s, n).drawn;
    drawn.texts.into_iter().map(|t| t.text).collect()
}

/// The area of the box around an outline, and how many corners it has.
pub fn size(area: &Area) -> ([f64; 4], usize) {
    let all = |i: usize| area.boundary.iter().map(move |p| p[i]);
    let low = |i| all(i).fold(f64::INFINITY, f64::min);
    let high = |i| all(i).fold(f64::NEG_INFINITY, f64::max);
    ([low(0), low(1), high(0), high(1)], area.boundary.len())
}

pub fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6 * b.abs().max(1.0)
}
