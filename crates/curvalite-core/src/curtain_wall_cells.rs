//! Another material for the panel of one cell of one curtain wall. A cell is named by its column, counted from the start of the
//! curtain wall, and its row, counted from below, so that a choice for a cell that is lost stays and comes back with it.

use opo_engine::Part;
use serde::{Deserialize, Serialize};

use crate::model::Id;
use crate::plan::{dot, flat, sub};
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

/// Each glass panel of a curtain wall, with the column and row of its cell. `parts` are in the frame of the curtain wall.
fn glass_cells(parts: &[Part], own: &[usize]) -> Vec<(usize, [u32; 2])> {
    let middles: Vec<(usize, [f64; 2], bool)> = parts
        .iter()
        .enumerate()
        .filter(|(_, p)| p.part.as_deref() == Some("Panels"))
        .filter_map(|(i, p)| {
            let [low, high] = bounds(&p.body)?;
            let is_glass = own.contains(&i) || p.material.as_deref() == Some("glass");
            Some((
                i,
                [(low[0] + high[0]) / 2.0, (low[2] + high[2]) / 2.0],
                is_glass,
            ))
        })
        .collect();
    let rank = |value: f64, axis: usize| {
        let mut all: Vec<f64> = middles.iter().map(|m| m.1[axis]).collect();
        all.sort_by(f64::total_cmp);
        all.dedup_by(|a, b| (*a - *b).abs() < SAME);
        all.iter().filter(|v| **v < value - SAME).count() as u32
    };
    let glass = middles.iter().filter(|m| m.2);
    glass
        .map(|(i, at, _)| (*i, [rank(at[0], 0), rank(at[1], 1)]))
        .collect()
}

/// Give the glass in the chosen cells their own material.
pub(crate) fn apply(parts: &mut [Part], chosen: &[CellMaterial]) -> Vec<usize> {
    let mut done = Vec::new();
    if chosen.is_empty() {
        return done;
    }
    for (index, [column, row]) in glass_cells(parts, &[]) {
        if let Some(own) = chosen.iter().find(|c| c.column == column && c.row == row) {
            parts[index].material = Some(own.material.clone());
            done.push(index);
        }
    }
    done
}

/// The column and row of the cell nearest to this place in the frame of the curtain wall (x along it, z up).
pub fn cell_at(parts: &[Part], own: &[usize], x: f64, z: f64) -> Option<[u32; 2]> {
    let far = |i: usize| {
        let [low, high] = bounds(&parts[i].body)?;
        let past = |v: f64, a: f64, b: f64| (a - v).max(v - b).max(0.0);
        Some(past(x, low[0], high[0]).hypot(past(z, low[2], high[2])))
    };
    let cells = glass_cells(parts, own);
    let nearest = cells.iter().filter_map(|(i, cell)| Some((far(*i)?, *cell)));
    nearest
        .min_by(|a, b| a.0.total_cmp(&b.0))
        .map(|(_, cell)| cell)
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
        Ok(cell_at(&wall.parts, &wall.own_materials, x, z))
    }
}
