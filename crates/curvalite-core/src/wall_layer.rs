//! The thickness of one layer of one wall, as docs/behaviour/03-layered-walls.md says: typed for this wall only, and
//! the thickness of the style again when it is taken away.
//!
//! A wall carries a copy of its style, so the copy is where the own thickness lands. What the user typed is kept next to it,
//! so that the copy can be made again when the style changes.

use crate::model::{Id, Model, Wall};
use crate::styles::{WallStyle, generic};
use crate::{Error, Result};

/// The own thickness of each layer of a style, from those for the layers of another. A layer keeps its own thickness
/// only when it is in the same place and has the same name.
pub(crate) fn kept(own: &[Option<f64>], old: &WallStyle, new: &WallStyle) -> Vec<Option<f64>> {
    let same = |i: usize| {
        old.layers
            .get(i)
            .zip(new.layers.get(i))
            .is_some_and(|(a, b)| a.name == b.name)
    };
    let all: Vec<Option<f64>> = (0..new.layers.len())
        .map(|i| own.get(i).copied().flatten().filter(|_| same(i)))
        .collect();
    if all.iter().all(Option::is_none) {
        Vec::new()
    } else {
        all
    }
}

impl Wall {
    /// Make the copy of the style from `base` with the own thicknesses of this wall.
    pub(crate) fn restyle(&mut self, base: &WallStyle) -> Result<()> {
        let mut style = base.clone();
        for (layer, own) in style.layers.iter_mut().zip(&self.own_thickness) {
            if let Some(t) = own {
                layer.thickness = *t;
            }
        }
        style.check()?;
        self.style = (style != *generic()).then_some(style);
        Ok(())
    }

    /// Give a layer its own thickness, in metres, or that of the style again.
    fn set_layer(&mut self, base: &WallStyle, layer: usize, thickness: Option<f64>) -> Result<()> {
        if layer >= base.layers.len() {
            return Err(Error::new("The wall has no such layer."));
        }
        let mut own = self.own_thickness.clone();
        own.resize(base.layers.len(), None);
        own[layer] = thickness.map(|t| t / self.scale);
        if own.iter().all(Option::is_none) {
            own.clear();
        }
        let before = std::mem::replace(&mut self.own_thickness, own);
        if let Err(e) = self.restyle(base) {
            self.own_thickness = before;
            return Err(e);
        }
        Ok(())
    }
}

/// Give a layer of these walls its own thickness, or that of the style again. Nothing changes when one wall cannot take it.
pub(crate) fn apply(
    model: &mut Model,
    ids: &[Id],
    layer: usize,
    thickness: Option<f64>,
) -> Result<()> {
    let mut done = Vec::new();
    for id in ids {
        let mut wall = model
            .walls
            .get(id)
            .cloned()
            .ok_or_else(|| Error::new("The wall is not in the model."))?;
        let base = model.style(&wall.settings.style)?.clone();
        wall.set_layer(&base, layer, thickness)?;
        done.push(wall);
    }
    for wall in done {
        model.walls.insert(wall.id, wall);
    }
    Ok(())
}
