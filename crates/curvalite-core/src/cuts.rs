//! Walls and slabs cut each other (docs/behaviour/27): where two share space, one keeps it and
//! the other loses it, layer by layer. OPO works it out when the walls and the slabs that touch
//! are given to it together; this gives them and takes the layers back.

use std::panic::{AssertUnwindSafe, catch_unwind};

use opo_engine::{Body, Part, Scene, build_scene_with_elements};
use opo_model::Lod;

use crate::area::Area;
use crate::attributes::layer_part;
use crate::layer_solids::together;
use crate::meetings::arrange;
use crate::opo::{Engine, WallPlan, slab_material, wall_material};
use crate::slab::SlabAlignment;
use crate::styles::LayerKind;
use crate::tidy::tidy;
use crate::{Error, Result};

/// A slab as the walls near it see it: in their frame, with its height above that frame.
#[derive(Debug, Clone, PartialEq)]
pub struct SlabCut {
    /// The boundary and holes of each piece.
    pub pieces: Vec<Area>,
    /// Its layers, from top to bottom.
    pub layers: Vec<(f64, LayerKind)>,
    /// Which part of it is at its height.
    pub alignment: SlabAlignment,
    /// How far above the frame that part is.
    pub elevation: f64,
    /// When it was made: slabs with the same number, or none, keep each other whole.
    pub order: u64,
}

/// What is left of an object after the cuts: its solid, and a solid for each layer.
pub struct Cut {
    /// The solid.
    pub solid: Body,
    /// The layers, in the order of the style. A layer of which nothing is left has none.
    pub parts: Vec<Part>,
}

impl Engine {
    /// The scene of these walls and slabs, and where the wall that was asked for is in it.
    fn cut_scene(
        &self,
        walls: &[WallPlan],
        which: usize,
        slabs: &[SlabCut],
    ) -> Result<(Scene, usize)> {
        let meet = arrange(walls, which);
        let evaluated = meet
            .walls
            .iter()
            .map(|w| self.evaluate_wall(w))
            .collect::<Result<Vec<_>>>()?;
        let mut others = Vec::new();
        for slab in slabs {
            for piece in &slab.pieces {
                others.push(self.evaluate_slab_piece(slab, piece)?);
            }
        }
        let whole = whole_slabs(evaluated.len(), slabs);
        // The polygon library under OPO can stop with a panic on some outlines. That is one cut that fails,
        // so that the object stays whole, and not a whole edit (target/opo-missing-panic.md).
        let scene = catch_unwind(AssertUnwindSafe(|| {
            build_scene_with_elements(
                &evaluated.iter().collect::<Vec<_>>(),
                &[],
                &others.iter().collect::<Vec<_>>(),
                Lod::High,
                &meet.overrides,
                &whole,
            )
        }))
        .map_err(|_| Error::new("OPO could not cut this."))??;
        Ok((scene, meet.which))
    }

    /// One wall after the slabs have taken their space from it, or nothing if they took none.
    pub(crate) fn wall_cut(
        &self,
        walls: &[WallPlan],
        which: usize,
        slabs: &[SlabCut],
        plain: &Body,
    ) -> Result<Option<Cut>> {
        let (scene, which) = self.cut_scene(walls, which, slabs)?;
        let (Some(made), Some(plan)) = (scene.walls.into_iter().nth(which), walls.get(which))
        else {
            return Ok(None);
        };
        let left: f64 = made.cut.iter().map(|c| c.volume).sum();
        if made.cut.is_empty() || left > plain.volume() - TOLERANCE {
            return Ok(None);
        }
        // OPO's layers go from the left of the wall, and a style's from its right.
        let count = made.cut.len();
        let mut parts: Vec<Part> = made
            .cut
            .into_iter()
            .enumerate()
            .filter(|(_, c)| !is_nothing(&c.body))
            .map(|(i, c)| {
                let style_index = count - 1 - i;
                let kind = plan.layers.get(i).map_or(LayerKind::Core, |l| l.1);
                Part {
                    body: tidy(c.body),
                    material: Some(wall_material(kind).into()),
                    part: Some(layer_part(style_index)),
                    category: None,
                }
            })
            .collect();
        parts.reverse();
        Ok(Some(Cut {
            solid: tidy(made.body),
            parts,
        }))
    }

    /// One slab (the `own` of these) after the walls and the other slabs have taken their space
    /// from it, or nothing if they took none.
    pub(crate) fn slab_cut(
        &self,
        walls: &[WallPlan],
        slabs: &[SlabCut],
        own: usize,
        plain: &Body,
    ) -> Result<Option<Cut>> {
        let (scene, _) = self.cut_scene(walls, 0, slabs)?;
        let first: usize = slabs[..own].iter().map(|s| s.pieces.len()).sum();
        let pieces = slabs[own].pieces.len();
        let mine = &scene.elements[first..(first + pieces).min(scene.elements.len())];
        if mine.len() != pieces {
            return Ok(None);
        }
        let left: f64 = mine.iter().flat_map(|e| &e.layers).map(|l| l.volume).sum();
        if left > plain.volume() - TOLERANCE {
            return Ok(None);
        }
        let kinds = &slabs[own].layers;
        let mut parts = Vec::new();
        for element in mine {
            for (i, layer) in element.layers.iter().enumerate() {
                if is_nothing(&layer.body) {
                    continue;
                }
                let kind = kinds.get(i).map_or(LayerKind::Core, |l| l.1);
                parts.push(Part {
                    body: tidy(layer.body.clone()),
                    material: Some(slab_material(kind).into()),
                    part: Some(layer_part(i)),
                    category: None,
                });
            }
        }
        let solids = mine.iter().map(|e| tidy(e.body.clone())).collect();
        Ok(Some(Cut {
            solid: together(solids),
            parts,
        }))
    }
}

/// Less than this of a volume is no cut: a cubic millimetre.
const TOLERANCE: f64 = 1e-9;

/// Whether nothing of a solid is left.
fn is_nothing(body: &Body) -> bool {
    match body {
        Body::Union { of } => of.iter().all(is_nothing),
        Body::Difference { from, .. } => is_nothing(from),
        _ => false,
    }
}

/// The walls and slabs that touch a slab, in its frame, as OPO needs them to cut it.
#[derive(Debug, Clone, PartialEq, Default)]
pub struct Near {
    /// The walls that touch it, and the walls that join those.
    pub walls: Vec<WallPlan>,
    /// The slabs that touch it, itself included.
    pub slabs: Vec<SlabCut>,
    /// Which of them it is.
    pub own: usize,
}

impl Near {
    /// Whether nothing touches it, so that nothing is cut.
    pub fn is_empty(&self) -> bool {
        self.walls.is_empty() && self.slabs.len() < 2
    }
}

/// A box in the model: its lowest and highest corners.
pub type Box3 = ([f64; 3], [f64; 3]);

/// Whether two boxes have space in common, or touch.
pub fn overlap(a: &Box3, b: &Box3) -> bool {
    (0..3).all(|i| a.0[i] <= b.1[i] + 1e-6 && b.0[i] <= a.1[i] + 1e-6)
}

/// The pairs of slab pieces that stay whole against each other, as positions among all elements (the walls
/// first): the pieces of slabs that were made in one go, and of old ones that have no order.
fn whole_slabs(walls: usize, slabs: &[SlabCut]) -> Vec<(usize, usize)> {
    let mut which = Vec::new();
    for (k, slab) in slabs.iter().enumerate() {
        which.extend(slab.pieces.iter().map(|_| k));
    }
    let mut whole = Vec::new();
    for (a, &x) in which.iter().enumerate() {
        for (b, &y) in which.iter().enumerate().skip(a + 1) {
            if x != y && slabs[x].order == slabs[y].order {
                whole.push((walls + a, walls + b));
            }
        }
    }
    whole
}
