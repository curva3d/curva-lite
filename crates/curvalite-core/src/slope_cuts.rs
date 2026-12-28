//! Sloped slabs and the walls and slabs that they touch, which cut each other as level ones do: the core of a wall takes
//! its space from every layer of the slab, and the core of the slab takes the finishes of the wall. OPO works out the
//! meeting of level slabs in plan, which a sloped one does not have, so here the solids of the layers are taken from
//! each other. Between slabs, core goes before normal, and of two layers of the same kind the slab made first keeps
//! the space (docs/behaviour/27). A slab with no order (0) stays whole against the others of its kind.

use opo_engine::Body;
use opo_model::Lod;

use crate::Result;
use crate::attributes::layer_part;
use crate::cuts::SlabCut;
use crate::layer_solids::together;
use crate::opo::{Engine, SlabPlan, SlabShape, WallPlan, WallShape};
use crate::roof_cuts::{Beats, Piece, cut, cut_in_turn, of_parts};
use crate::styles::LayerKind;

/// A slab near a sloped or level one, in its frame, with how high its lowest point is there and when it was made.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct SlopeNear {
    pub plan: SlabPlan,
    pub elevation: f64,
    pub order: u64,
}

/// Any layer cuts a wall's finish, and a wall's core is taken by none of the slab's layers.
fn beats_all(_: LayerKind, _: LayerKind) -> bool {
    true
}

/// Between slabs of one kind the slab made first keeps the space; a core also takes the finishes of the other.
fn beats_same_or_core(cutter: LayerKind, mine: LayerKind) -> bool {
    cutter == mine || (cutter == LayerKind::Core && mine == LayerKind::Finish)
}

/// A roof's core takes every layer of the slab, and its finish takes the finish of the slab.
fn beats_roof(roof: LayerKind, slab: LayerKind) -> bool {
    roof == LayerKind::Core || slab == LayerKind::Finish
}

/// A slab made later still loses its finish to the core of an earlier one, but keeps its own core.
fn beats_finish_by_core(cutter: LayerKind, mine: LayerKind) -> bool {
    cutter == LayerKind::Core && mine == LayerKind::Finish
}

/// The layers of a wall in the order of its style, which is the other way round than from left to right.
fn wall_layer_kinds(wall: &WallPlan) -> Vec<(f64, LayerKind)> {
    wall.layers.iter().rev().copied().collect()
}

/// The solids that take space from a slab: those of slabs made before it, in every layer, and those of slabs made
/// after it, in their cores only.
#[derive(Default)]
struct Neighbours {
    early: Vec<(LayerKind, Body)>,
    late: Vec<(LayerKind, Body)>,
}

impl Engine {
    /// The solids of the layers of a sloped slab, with its lowest point at this height.
    pub(crate) fn sloped_pieces(&self, plan: &SlabPlan, elevation: f64) -> Result<Vec<Piece>> {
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

    /// The cutters of the slabs near a slab made at `order`, sorted by which of them were made first.
    fn neighbours(&self, near: &[SlopeNear], order: u64) -> Result<Neighbours> {
        let mut out = Neighbours::default();
        for slope in near {
            let early = order != 0 && slope.order != 0 && slope.order < order;
            for piece in self.sloped_pieces(&slope.plan, slope.elevation)? {
                let kind = piece.kind;
                if early {
                    out.early.push((kind, piece.part.body));
                } else if kind == LayerKind::Core {
                    out.late.push((kind, piece.part.body));
                }
            }
        }
        Ok(out)
    }

    /// Take from a sloped slab what the walls and slabs near it keep.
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
        // A roof's core takes every layer of the slab, and its finish takes the finish of the slab (docs/behaviour/27).
        let mut roofs = Vec::new();
        for roof in &plan.roofs {
            for piece in self.roof_pieces(&roof.plan)? {
                roofs.push((piece.kind, piece.part.body.transformed(&roof.place)));
            }
        }
        let near = self.neighbours(&plan.near.slopes, plan.near.order)?;
        let mine = if shape.parts.is_empty() {
            self.sloped_pieces(plan, 0.0)?
        } else {
            of_parts(&shape.parts, &plan.layers)
        };
        let turns: [(&[(LayerKind, Body)], Beats); 4] = [
            (cutters.as_slice(), beats_all),
            (near.early.as_slice(), beats_same_or_core),
            (near.late.as_slice(), beats_finish_by_core),
            (roofs.as_slice(), beats_roof),
        ];
        if let Some(parts) = cut_in_turn(mine, &plan.layers, &turns) {
            shape.solid = together(parts.iter().map(|p| p.body.clone()).collect());
            shape.parts = parts;
            shape.is_cut = true;
        }
        Ok(())
    }

    /// Take from a level slab what the sloped slabs near it keep, by the same rules as for a sloped slab.
    /// The other level slabs are cut in plan by OPO, as before.
    pub(crate) fn cut_by_slopes(&self, shape: &mut SlabShape, plan: &SlabPlan) -> Result<()> {
        let near = self.neighbours(&plan.near.slopes, plan.near.order)?;
        let own = SlabCut {
            pieces: plan.pieces.clone(),
            layers: plan.layers.clone(),
            alignment: plan.alignment,
            elevation: 0.0,
            order: plan.near.order,
        };
        let mine = if shape.parts.is_empty() {
            self.slab_pieces(&own)?
        } else {
            of_parts(&shape.parts, &plan.layers)
        };
        let turns: [(&[(LayerKind, Body)], Beats); 2] = [
            (near.early.as_slice(), beats_same_or_core),
            (near.late.as_slice(), beats_finish_by_core),
        ];
        if let Some(parts) = cut_in_turn(mine, &plan.layers, &turns) {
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
