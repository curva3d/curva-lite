//! A roof and a slab cut each other, layer by layer (docs/behaviour/27): core goes before normal, and
//! between two layers of the same kind the roof keeps the space. OPO's table has only the normal case,
//! so the cut is made here, from the solids of the layers.

use opo_engine::{Body, Part};
use opo_model::Lod;
use opo_recipe::convex::{Convex, from_body};

use crate::Result;
use crate::attributes::layer_part;
use crate::cuts::{Box3, SlabCut, overlap};
use crate::layer_solids::together;
use crate::model::Model;
use crate::opo::{Engine, SlabShape};
use crate::opo_roof::{RoofPlan, RoofShape};
use crate::rebuild::{Frame, slab_box, slab_cut, slab_near};
use crate::roof::Roof;
use crate::slab::Slab;
use crate::slope_cuts::SlopeNear;
use crate::styles::LayerKind;

/// A roof as a slab near it sees it: what it is, and how its frame lies in that of the slab.
#[derive(Debug, Clone, PartialEq)]
pub struct RoofNear {
    /// What decides its shape.
    pub plan: RoofPlan,
    /// Rows of `[x, y, z, move]` from the frame of the roof to that of the slab.
    pub place: [[f64; 4]; 3],
}

/// Less than this of a volume is no cut: a cubic millimetre.
const TOLERANCE: f64 = 1e-9;

/// The roofs that reach where a slab is, in the frame of the slab.
pub(crate) fn roofs_near(model: &Model, slab: &Slab, frame: &Frame) -> Vec<RoofNear> {
    if !is_plain(slab.scale) {
        return Vec::new();
    }
    let around = slab_box(slab);
    let roofs = model.roofs.values().filter(|r| is_plain(r.scale));
    roofs
        .filter(|r| overlap(&roof_box(r), &around))
        .map(|r| {
            let (own, plan) = crate::roof_view::plan_of(model, r);
            RoofNear {
                plan,
                place: between(&own, frame),
            }
        })
        .collect()
}

/// The sloped slabs that reach where a roof is, in the frame of the roof. They cut it as level slabs do, from their solids.
pub(crate) fn slopes_near(model: &Model, roof: &Roof, frame: &Frame) -> Vec<SlopeNear> {
    if !is_plain(roof.scale) {
        return Vec::new();
    }
    let around = roof_box(roof);
    let mut slabs: Vec<&Slab> = model
        .slabs
        .values()
        .filter(|s| is_plain(s.scale) && s.settings.slope.is_some())
        .collect();
    slabs.retain(|s| overlap(&slab_box(s), &around));
    slabs.sort_by_key(|s| (s.order, s.id));
    slabs
        .into_iter()
        .map(|s| slab_near(s, &crate::slab_hole::pieces_of(model, s), frame))
        .collect()
}

/// The slabs that reach where a roof is, in the frame of the roof.
pub(crate) fn slabs_near(model: &Model, roof: &Roof, frame: &Frame) -> Vec<SlabCut> {
    if !is_plain(roof.scale) {
        return Vec::new();
    }
    let around = roof_box(roof);
    let mut slabs: Vec<&Slab> = model
        .slabs
        .values()
        .filter(|s| is_plain(s.scale) && s.settings.slope.is_none())
        .collect();
    slabs.retain(|s| overlap(&slab_box(s), &around));
    slabs.sort_by_key(|s| (s.order, s.id));
    slabs
        .into_iter()
        .map(|s| slab_cut(s, &crate::slab_hole::pieces_of(model, s), frame))
        .collect()
}

/// The box that a roof can take up in the model, generous above and below.
fn roof_box(roof: &Roof) -> Box3 {
    let (mut low, mut high) = ([f64::INFINITY; 2], [f64::NEG_INFINITY; 2]);
    for p in roof.rings().flat_map(|r| r.iter()) {
        for i in 0..2 {
            low[i] = low[i].min(p[i]);
            high[i] = high[i].max(p[i]);
        }
    }
    let s = &roof.settings;
    let span = (high[0] - low[0]).max(high[1] - low[1]);
    let rise = s
        .height
        .unwrap_or_else(|| span * s.slope.to_radians().tan());
    let thick = 2.0 * roof.thickness();
    let z = s.elevation;
    (
        [low[0], low[1], z - thick],
        [high[0], high[1], z + rise + thick],
    )
}

/// How a point of one upright frame is seen from another.
fn between(from: &Frame, to: &Frame) -> [[f64; 4]; 3] {
    let (a, b) = (from.directions(), to.directions());
    let apart = [0, 1, 2].map(|i| from.origin[i] - to.origin[i]);
    let dot = |x: [f64; 3], y: [f64; 3]| x[0] * y[0] + x[1] * y[1] + x[2] * y[2];
    [0, 1, 2].map(|i| {
        [
            dot(b[i], a[0]),
            dot(b[i], a[1]),
            dot(b[i], a[2]),
            dot(b[i], apart),
        ]
    })
}

/// One layer of an object: its place in the style, whether it carries, and its solid.
pub(crate) struct Piece {
    layer: usize,
    pub(crate) kind: LayerKind,
    pub(crate) part: Part,
}

impl Piece {
    pub(crate) fn new(layer: usize, layers: &[(f64, LayerKind)], part: Part) -> Piece {
        Piece {
            layer,
            kind: kind_of(layers, layer),
            part,
        }
    }
}

impl Engine {
    pub(crate) fn roof_pieces(&self, plan: &RoofPlan) -> Result<Vec<Piece>> {
        let made = self.evaluate_roof(plan)?;
        // The layers come from the top, each with a solid for every slope.
        let slopes = made.model(Lod::Low)?.len().max(1);
        let parts = made.model(Lod::High)?.into_iter().enumerate();
        Ok(parts
            .map(|(i, part)| Piece {
                layer: i / slopes,
                kind: kind_of(&plan.layers, i / slopes),
                part,
            })
            .collect())
    }

    pub(crate) fn slab_pieces(&self, slab: &SlabCut) -> Result<Vec<Piece>> {
        let mut all = Vec::new();
        for area in &slab.pieces {
            let made =
                self.evaluate_slab_piece(slab.alignment, &slab.layers, slab.elevation, area)?;
            let parts = made.model(Lod::High)?.into_iter().enumerate();
            all.extend(parts.map(|(i, part)| Piece {
                layer: i,
                kind: kind_of(&slab.layers, i),
                part,
            }));
        }
        Ok(all)
    }

    /// Take from a slab what the roofs near it keep. It stays as it is where they take nothing.
    pub(crate) fn cut_by_roofs(
        &self,
        shape: &mut SlabShape,
        slab: &SlabCut,
        roofs: &[RoofNear],
    ) -> Result<()> {
        let mut cutters = Vec::new();
        for roof in roofs {
            for piece in self.roof_pieces(&roof.plan)? {
                cutters.push((piece.kind, piece.part.body.transformed(&roof.place)));
            }
        }
        // What walls and other slabs have left of it, when they have cut it or its layers are apart.
        let mine = if shape.parts.is_empty() {
            self.slab_pieces(slab)?
        } else {
            of_parts(&shape.parts, &slab.layers)
        };
        // A roof's core keeps against every layer, its finish against the finish of the slab.
        let beats =
            |roof: LayerKind, slab: LayerKind| roof == LayerKind::Core || slab == LayerKind::Finish;
        if let Some(parts) = cut(mine, &cutters, beats) {
            shape.solid = together(parts.iter().map(|p| p.body.clone()).collect());
            shape.parts = parts;
            shape.is_cut = true;
        }
        Ok(())
    }

    /// Take from a roof what the slabs near it keep: only a core takes anything, and only from a finish.
    /// The level slabs are in `slabs`, the sloped ones in `slopes`.
    pub(crate) fn cut_by_slabs(
        &self,
        shape: &mut RoofShape,
        plan: &RoofPlan,
        slabs: &[SlabCut],
        slopes: &[SlopeNear],
    ) -> Result<()> {
        let is_finish = |l: &(f64, LayerKind)| l.1 == LayerKind::Finish;
        if !plan.layers.iter().any(is_finish) {
            return Ok(());
        }
        let mut cutters = Vec::new();
        for slab in slabs {
            let pieces = self.slab_pieces(slab)?;
            cutters.extend(pieces.into_iter().map(|p| (p.kind, p.part.body)));
        }
        for slope in slopes {
            let pieces = self.sloped_pieces(&slope.plan, slope.elevation)?;
            cutters.extend(pieces.into_iter().map(|p| (p.kind, p.part.body)));
        }
        let beats =
            |slab: LayerKind, roof: LayerKind| slab == LayerKind::Core && roof == LayerKind::Finish;
        if let Some(parts) = cut(self.roof_pieces(plan)?, &cutters, beats) {
            shape.solid = together(parts.iter().map(|p| p.body.clone()).collect());
            shape.parts = parts;
        }
        Ok(())
    }
}

/// Which layers a set of cutters may take: `beats(cutter, mine)`.
pub(crate) type Beats = fn(LayerKind, LayerKind) -> bool;

/// Cuts in turn, each set of cutters with its own rule, so that a layer that one set has taken is not
/// taken again. The result is the parts with their names, or nothing when no set took anything.
pub(crate) fn cut_in_turn(
    mine: Vec<Piece>,
    layers: &[(f64, LayerKind)],
    turns: &[(&[(LayerKind, Body)], Beats)],
) -> Option<Vec<Part>> {
    let mut current: Vec<Piece> = mine
        .into_iter()
        .map(|mut p| {
            p.part.part = Some(layer_part(p.layer));
            p
        })
        .collect();
    let mut taken = false;
    for (cutters, beats) in turns {
        if cutters.is_empty() {
            continue;
        }
        let before: Vec<Part> = current.iter().map(|p| p.part.clone()).collect();
        match cut(current, cutters, *beats) {
            Some(parts) => {
                taken = true;
                current = of_parts(&parts, layers);
            }
            None => current = of_parts(&before, layers),
        }
    }
    taken.then(|| current.into_iter().map(|p| p.part).collect())
}

fn kind_of(layers: &[(f64, LayerKind)], i: usize) -> LayerKind {
    layers.get(i).map_or(LayerKind::Core, |l| l.1)
}

/// The parts of a slab as layers again, by their names.
pub(crate) fn of_parts(parts: &[Part], layers: &[(f64, LayerKind)]) -> Vec<Piece> {
    let layer_of = |name: &Option<String>| {
        (0..layers.len())
            .find(|i| name.as_deref() == Some(layer_part(*i).as_str()))
            .unwrap_or(0)
    };
    parts
        .iter()
        .map(|part| {
            let layer = layer_of(&part.part);
            Piece {
                layer,
                kind: kind_of(layers, layer),
                part: part.clone(),
            }
        })
        .collect()
}

/// The layers after the cutters that beat them have taken their space, or nothing when none did.
/// A layer of which nothing is left is gone.
pub(crate) fn cut(
    mine: Vec<Piece>,
    cutters: &[(LayerKind, Body)],
    beats: impl Fn(LayerKind, LayerKind) -> bool,
) -> Option<Vec<Part>> {
    let solids: Vec<Option<Vec<Convex>>> = cutters.iter().map(|(_, b)| from_body(b)).collect();
    let mut taken = false;
    let mut parts = Vec::new();
    for piece in mine {
        let name = layer_part(piece.layer);
        let mut part = piece.part;
        part.part = Some(name);
        let Some(mut left) = from_body(&part.body) else {
            parts.push(part);
            continue;
        };
        let mut minus = Vec::new();
        for ((kind, body), solid) in cutters.iter().zip(&solids) {
            let Some(solid) = solid.as_ref().filter(|_| beats(*kind, piece.kind)) else {
                continue;
            };
            let was: f64 = left.iter().map(Convex::volume).sum();
            for one in solid {
                left = left.iter().flat_map(|p| p.minus(one)).collect();
            }
            if left.iter().map(Convex::volume).sum::<f64>() < was - TOLERANCE {
                minus.push(body.clone());
            }
        }
        if !minus.is_empty() {
            taken = true;
            if left.iter().map(Convex::volume).sum::<f64>() < TOLERANCE {
                continue;
            }
            // One difference with all the cutters, as the volume of a difference in a difference is not exact.
            part.body = match part.body {
                Body::Difference {
                    from,
                    minus: mut all,
                } => {
                    all.extend(minus);
                    Body::Difference { from, minus: all }
                }
                body => Body::Difference {
                    from: Box::new(body),
                    minus,
                },
            };
        }
        parts.push(part);
    }
    taken.then_some(parts)
}

/// Only what is of the size of its style cuts and is cut.
fn is_plain(scale: f64) -> bool {
    (scale - 1.0).abs() < 1e-9
}
