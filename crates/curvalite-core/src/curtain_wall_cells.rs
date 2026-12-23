//! What one cell of one curtain wall has of its own: another material for its panel, no panel, or a grid inside it. A cell is
//! named by its column, counted from the start of the curtain wall, and its row, counted from below, so that a choice for a
//! cell that is lost stays and comes back with it.

use opo_engine::Part;
use serde::{Deserialize, Serialize};
use serde_json::{Value as Json, json};

use crate::model::Id;
use crate::plan::{Point, dot, flat, sub};
use crate::preview::bounds;
use crate::{Error, Result, Session};

/// Panels closer than this, in metres, are in the same column or row.
const SAME: f64 = 1e-3;

/// The material of the panel in one cell.
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
pub struct CellMaterial {
    /// From the start of the curtain wall, from 0.
    pub column: u32,
    /// From the bottom, from 0.
    pub row: u32,
    /// The material, by the key that OPO gives it.
    pub material: String,
}

/// The most cells across or up that a grid inside a cell can have.
const MOST_DIVISIONS: u32 = 10;

/// A cell that is not one panel.
#[derive(Debug, Clone, Default, PartialEq, Eq, Serialize, Deserialize)]
pub struct CellShape {
    /// From the start of the curtain wall, from 0.
    pub column: u32,
    /// From the bottom, from 0.
    pub row: u32,
    /// Whether it has no panel: an open cell.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub empty: bool,
    /// How many panes across and up, with bars between them.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grid: Option<[u32; 2]>,
}

/// Where a cell of a curtain wall is, in the frame of the curtain wall (x along it, z up).
#[derive(Debug, Clone, Copy, PartialEq)]
pub struct CellBox {
    /// Its column and row.
    pub cell: [u32; 2],
    /// From its start to its end.
    pub x: [f64; 2],
    /// From its bottom to its top.
    pub z: [f64; 2],
}

/// A cell as OPO names it, in one strip of a curtain wall.
#[derive(Debug, Clone)]
pub(crate) struct Named {
    /// The strip.
    pub(crate) region: usize,
    /// OPO's id of the cell in that strip.
    pub(crate) id: String,
    pub(crate) x: [f64; 2],
    pub(crate) z: [f64; 2],
    /// Its middle in plan, to leave out the cells of a neighbour.
    pub(crate) place: Point,
}

/// How far along a line in plan the point of it that is nearest to a place is.
fn along(line: &[Point], place: Point) -> f64 {
    let mut before = 0.0;
    let mut best = (f64::INFINITY, 0.0);
    for piece in line.windows(2) {
        let (from, way) = (piece[0], sub(piece[1], piece[0]));
        let length = way[0].hypot(way[1]);
        if length < SAME {
            continue;
        }
        let at = (dot(sub(place, from), way) / length).clamp(0.0, length);
        let aside = sub(
            sub(place, from),
            [way[0] * at / length, way[1] * at / length],
        );
        let far = aside[0].hypot(aside[1]);
        if far < best.0 {
            best = (far, before + at);
        }
        before += length;
    }
    best.1
}

/// The cells of one strip as OPO numbers them, read from its panels: each cell has one, or two behind
/// each other, so their columns count along the line and their rows from below. `parts` are those of the
/// strip while no cell has a shape of its own.
pub(crate) fn named(region: usize, parts: &[Part], line: &[Point]) -> Vec<Named> {
    let panels = parts.iter().filter(|p| p.part.as_deref() == Some("Panels"));
    let panels: Vec<([f64; 3], [f64; 3], f64)> = panels
        .filter_map(|p| {
            let [low, high] = bounds(&p.body)?;
            let middle = [
                f64::midpoint(low[0], high[0]),
                f64::midpoint(low[1], high[1]),
            ];
            Some((low, high, along(line, middle)))
        })
        .collect();
    let columns = ordered(panels.iter().map(|p| p.2).collect());
    let rows = ordered(
        panels
            .iter()
            .map(|p| f64::midpoint(p.0[2], p.1[2]))
            .collect(),
    );
    let mut cells: Vec<([u32; 2], Named)> = Vec::new();
    for (low, high, s) in panels {
        let cell = [
            rank(&columns, s),
            rank(&rows, f64::midpoint(low[2], high[2])),
        ];
        if cells.iter().any(|c| c.0 == cell) {
            continue;
        }
        let x = [low[0], high[0]];
        cells.push((
            cell,
            Named {
                region,
                id: format!("c{}.{}", cell[0], cell[1]),
                x,
                z: [low[2], high[2]],
                place: [f64::midpoint(x[0], x[1]), f64::midpoint(low[1], high[1])],
            },
        ));
    }
    cells.into_iter().map(|c| c.1).collect()
}

/// Positions in order, without those that are twice.
fn ordered(mut all: Vec<f64>) -> Vec<f64> {
    all.sort_by(f64::total_cmp);
    all.dedup_by(|a, b| (*a - *b).abs() < SAME);
    all
}

fn rank(all: &[f64], v: f64) -> u32 {
    all.iter().filter(|a| **a < v - SAME).count() as u32
}

/// The column and row of each cell, counted over all strips together.
pub(crate) fn boxes(cells: &[Named]) -> Vec<CellBox> {
    let middle = |span: [f64; 2]| f64::midpoint(span[0], span[1]);
    let across = ordered(cells.iter().map(|c| middle(c.x)).collect());
    let up = ordered(cells.iter().map(|c| middle(c.z)).collect());
    let boxes = cells.iter().map(|c| CellBox {
        cell: [rank(&across, middle(c.x)), rank(&up, middle(c.z))],
        x: c.x,
        z: c.z,
    });
    boxes.collect()
}

/// What OPO is told about the cells of one strip that are not one panel.
pub(crate) fn overrides(
    cells: &[Named],
    boxes: &[CellBox],
    region: usize,
    own: &[CellShape],
) -> Vec<Json> {
    let divided = |count: u32| json!({ "pattern": [{ "size": count }], "distribution": "count" });
    let of_region = cells.iter().zip(boxes).filter(|(c, _)| c.region == region);
    of_region
        .filter_map(|(c, b)| {
            let shape = own.iter().find(|s| [s.column, s.row] == b.cell)?;
            match shape.grid {
                _ if shape.empty => Some(json!({ "cell": c.id, "component": null })),
                Some([u, v]) => Some(json!({
                    "cell": c.id, "grid": { "u": divided(u), "v": divided(v) }
                })),
                None => None,
            }
        })
        .collect()
}

/// Give cells a shape of their own, or one panel again. No cells named is every cell that has one.
pub(crate) fn set_shapes(
    own: &mut Vec<CellShape>,
    cells: &[[u32; 2]],
    empty: bool,
    grid: Option<[u32; 2]>,
) -> Result<()> {
    if let Some([u, v]) = grid
        && (empty
            || u * v < 2
            || !(1..=MOST_DIVISIONS).contains(&u)
            || !(1..=MOST_DIVISIONS).contains(&v))
    {
        return Err(Error(format!(
            "A grid inside a cell has 1 to {MOST_DIVISIONS} panes across and up, two at least together."
        )));
    }
    let named = |c: &CellShape| cells.is_empty() || cells.contains(&[c.column, c.row]);
    own.retain(|c| !named(c));
    if empty || grid.is_some() {
        own.extend(cells.iter().map(|[column, row]| CellShape {
            column: *column,
            row: *row,
            empty,
            grid,
        }));
        own.sort_by_key(|c| (c.column, c.row));
        own.dedup();
    }
    Ok(())
}

/// Give the glass in the chosen cells their own material.
pub(crate) fn apply(parts: &mut [Part], cells: &[CellBox], chosen: &[CellMaterial]) -> Vec<usize> {
    let mut done = Vec::new();
    if chosen.is_empty() {
        return done;
    }
    for (index, part) in parts.iter_mut().enumerate() {
        let is_glass =
            part.part.as_deref() == Some("Panels") && part.material.as_deref() == Some("glass");
        let Some([low, high]) = bounds(&part.body).filter(|_| is_glass) else {
            continue;
        };
        let (x, z) = (
            f64::midpoint(low[0], high[0]),
            f64::midpoint(low[2], high[2]),
        );
        let inside =
            |c: &&CellBox| (c.x[0]..=c.x[1]).contains(&x) && (c.z[0]..=c.z[1]).contains(&z);
        let Some([column, row]) = cells.iter().find(inside).map(|c| c.cell) else {
            continue;
        };
        if let Some(own) = chosen.iter().find(|c| c.column == column && c.row == row) {
            part.material = Some(own.material.clone());
            done.push(index);
        }
    }
    done
}

/// The column and row of the cell nearest to this place in the frame of the curtain wall (x along it, z up).
pub fn cell_at(cells: &[CellBox], x: f64, z: f64) -> Option<[u32; 2]> {
    let far = |c: &CellBox| {
        let past = |v: f64, [a, b]: [f64; 2]| (a - v).max(v - b).max(0.0);
        past(x, c.x).hypot(past(z, c.z))
    };
    let nearest = cells.iter().min_by(|a, b| far(a).total_cmp(&far(b)));
    nearest.map(|c| c.cell)
}

impl Session {
    /// The column and row of the cell of a curtain wall that is nearest to a place in the model.
    pub fn curtain_wall_cell(&self, id: Id, at: [f64; 3]) -> Result<Option<[u32; 2]>> {
        let mut all = self.shapes(&[id])?.curtain_walls;
        let Some(wall) = all.pop() else {
            return Err(Error::new("The curtain wall is not in the model."));
        };
        let from = sub(flat(at), flat(wall.frame.origin));
        let x = dot(from, wall.frame.x_axis) / wall.scale;
        let z = (at[2] - wall.frame.origin[2]) / wall.scale;
        Ok(cell_at(&wall.cells, x, z))
    }
}
