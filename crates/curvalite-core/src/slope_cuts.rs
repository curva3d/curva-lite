//! Sloped slabs and the walls that they touch, which cut each other as level ones do: the core of a wall takes its space
//! from every layer of the slab, and the core of the slab takes the finishes of the wall. OPO works out the meeting of
//! level slabs in plan, which a sloped one does not have, so here the solids of the layers are taken from each other.

use opo_model::Lod;

use crate::Result;
use crate::attributes::layer_part;
use crate::layer_solids::together;
use crate::opo::{Engine, SlabPlan, SlabShape, WallPlan, WallShape};
use crate::roof_cuts::{Piece, cut, of_parts};
use crate::styles::LayerKind;

/// A sloped slab near a wall, in the frame of the wall, and how high its lowest point is there.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct SlopeNear {
    pub plan: SlabPlan,
    pub elevation: f64,
}

/// The layers of a wall in the order of its style, which is the other way round than from left to right.
fn wall_layer_kinds(wall: &WallPlan) -> Vec<(f64, LayerKind)> {
    wall.layers.iter().rev().copied().collect()
}

impl Engine {
    /// The solids of the layers of a sloped slab, with its lowest point at this height.
    fn sloped_pieces(&self, plan: &SlabPlan, elevation: f64) -> Result<Vec<Piece>> {
        let mut all = Vec::new();
        for area in &plan.pieces {
            let (object, values) = self.slab_object(plan, elevation)?;
            let slots = crate::opo::map([
                ("boundary", serde_json::json!(area.boundary)),
                ("holes", serde_json::json!(area.holes)),
            ]);
            let made = object.evaluate(&self.library, &values, &slots, None)?;
            let parts = made.model(Lod::High)?.into_iter().enumerate();
            all.extend(parts.map(|(i, part)| Piece::new(i, &plan.layers, part)));
        }
        Ok(all)
    }

    /// Take from a sloped slab what the walls near it keep.
    pub(crate) fn cut_sloped_slab(&self, shape: &mut SlabShape, plan: &SlabPlan) -> Result<()> {
        let mut cutters = Vec::new();
        let walls = &plan.near.walls;
        for (which, wall) in walls.iter().enumerate() {
            let kinds = wall_layer_kinds(wall);
            for piece in of_parts(&self.wall_layers(walls, which)?, &kinds) {
                if piece.kind == LayerKind::Core {
                    let mut body = piece.part.body;
                    // A wall stands above or below the frame of the slab by what its plan says.
                    body = body.transformed(&[
                        [1.0, 0.0, 0.0, 0.0],
                        [0.0, 1.0, 0.0, 0.0],
                        [0.0, 0.0, 1.0, wall.bottom],
                    ]);
                    cutters.push((piece.kind, body));
                }
            }
        }
        let mine = if shape.parts.is_empty() {
            self.sloped_pieces(plan, 0.0)?
        } else {
            of_parts(&shape.parts, &plan.layers)
        };
        if let Some(parts) = cut(mine, &cutters, |_, _| true) {
            shape.solid = together(parts.iter().map(|p| p.body.clone()).collect());
            shape.parts = parts;
            shape.is_cut = true;
        }
        Ok(())
    }

    /// Take from a wall what the sloped slabs near it keep.
    pub(crate) fn cut_wall_by_slopes(
        &self,
        shape: &mut WallShape,
        walls: &[WallPlan],
        which: usize,
        slopes: &[SlopeNear],
    ) -> Result<()> {
        let Some(wall) = walls.get(which) else {
            return Ok(());
        };
        let kinds = wall_layer_kinds(wall);
        if !kinds.iter().any(|l| l.1 == LayerKind::Finish) {
            return Ok(());
        }
        let mut cutters = Vec::new();
        for slope in slopes {
            let pieces = self.sloped_pieces(&slope.plan, slope.elevation)?;
            cutters.extend(pieces.into_iter().map(|p| (p.kind, p.part.body)));
        }
        let mine = if shape.parts.is_empty() {
            of_parts(&self.wall_layers(walls, which)?, &kinds)
        } else {
            of_parts(&shape.parts, &kinds)
        };
        let beats =
            |slab: LayerKind, wall: LayerKind| slab == LayerKind::Core && wall == LayerKind::Finish;
        if let Some(mut parts) = cut(mine, &cutters, beats) {
            for (i, part) in parts.iter_mut().enumerate() {
                part.part.get_or_insert_with(|| layer_part(i));
            }
            shape.solid = together(parts.iter().map(|p| p.body.clone()).collect());
            shape.parts = parts;
            shape.is_cut = true;
        }
        Ok(())
    }
}
