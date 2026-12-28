//! What a user sees of slabs: those that an edit changed, and their previews.

use opo_engine::{Body, Part};
use serde::Serialize;

use crate::attributes::{Looks, same_looks};
use crate::model::Id;
use crate::opo::{self, SlabShape};
use crate::preview::{Line, solid_lines};
use crate::rebuild::{BuiltSlab, Frame};
use crate::session::{Changes, PreviewObject, Problem, State, enlarge, problem};
use crate::slab::{self, Slab};
use crate::styles::{Layer, Layered, Style};

/// A slab that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedSlab {
    /// What to save.
    pub record: Slab,
    /// Where it lies.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solid is as it was.
    pub shape_changed: bool,
    /// The solid is this many times larger than `solid` says.
    pub scale: f64,
    /// The solid, in the frame. `None` when it could not be made.
    pub solid: Option<Body>,
    /// For a cut solid: for each part, the flat triangles of each of its convex pieces, for Rhino to join into solids
    /// when its own Boolean on `solid` fails. Not saved: the file keeps the cut as it is.
    /// Temporary, until OPO has a closed polyhedron body (opo-format/opo-rs#369).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub fallback: Option<Vec<crate::fallback::Triangles>>,
    /// The lines between its layers, around its sides, in the frame.
    pub layer_lines: Vec<Line>,
    /// The material of the solid: that of its core.
    pub material: &'static str,
    /// Its thickness.
    pub thickness: f64,
    /// Its area, without its holes.
    pub area: f64,
    /// Its volume, without its holes.
    pub volume: f64,
    /// The points a user drags: the corners of its boundary and then those of each hole, and so on
    /// for each of its other pieces.
    pub corners: Vec<Vec<[f64; 3]>>,
    /// How many holes each of its pieces has.
    pub holes: Vec<usize>,
    /// Its layers, from top to bottom.
    pub layers: Vec<SlabLayer>,
    /// The solids of each layer, when they look different: one for each piece. Otherwise it is empty.
    pub parts: Vec<Part>,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

/// A layer of one slab.
#[derive(Debug, Clone, Serialize)]
pub struct SlabLayer {
    /// Name.
    pub name: String,
    /// How thick it is in this slab.
    pub thickness: f64,
    /// Whether that is its own thickness, and not the one of the style.
    pub is_own: bool,
}

fn layers(slab: &Slab) -> Vec<SlabLayer> {
    let is_own = |i: usize| slab.own_thickness.get(i).is_some_and(Option::is_some);
    let layers = slab.style.layers.iter().zip(slab.layers()).enumerate();
    let layer = |(i, (layer, (thickness, _))): (usize, (&Layer, _))| SlabLayer {
        name: layer.name.clone(),
        thickness: thickness * slab.scale,
        is_own: is_own(i),
    };
    layers.map(layer).collect()
}

fn same_slab(old: &BuiltSlab, new: &BuiltSlab) -> bool {
    old.frame == new.frame && old.same_shape(new)
}

pub(crate) fn changed_slabs(before: &State, after: &State, out: &mut Changes) {
    for (id, record) in &after.model.slabs {
        let Some(new) = after.built.slabs.get(id) else {
            continue;
        };
        let old = before.built.slabs.get(id);
        if old.is_some_and(|o| same_slab(o, new)) && before.model.slabs.get(id) == Some(record) {
            continue;
        }
        let was = before.model.slabs.get(id).map(|o| &o.style);
        let looks_same = same_looks(was, &record.style);
        let shape = new.shape.as_ref().as_ref();
        out.problems.extend(problem(*id, shape.err()));
        // Said when it starts, and not again at every edit near it.
        let was_uncut =
            old.is_some_and(|o| o.shape.as_ref().as_ref().is_ok_and(|s| s.uncut.is_some()));
        if let Some(message) = shape.ok().and_then(|s| s.uncut.clone())
            && !was_uncut
        {
            out.problems.push(Problem { id: *id, message });
        }
        let (area, thickness) = shape.map_or((0.0, 0.0), |s| {
            (s.area * new.scale * new.scale, s.thickness * new.scale)
        });
        let z = record.settings.elevation;
        out.slabs.push(ChangedSlab {
            record: record.clone(),
            frame: new.frame,
            shape_changed: !(looks_same && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.slabs.get(id).map(|r| &r.solids),
                    &record.solids,
                ),
            scale: record.scale,
            solid: shape.ok().map(|s| s.solid.clone()),
            fallback: shape.ok().and_then(|s| crate::fallback::of_parts(&s.parts)),
            layer_lines: shape.map_or(Vec::new(), |s| s.layer_lines.clone()),
            material: opo::slab_material(record.style.main_kind()),
            thickness,
            area,
            volume: record.solids.volume(
                shape.map_or(0.0, |s| volume_of(s, new.scale, cuts_edges(record))),
                None,
            ),
            corners: corners(record, z),
            holes: record.pieces().map(|p| p.holes.len()).collect(),
            layers: layers(record),
            parts: shape.map_or(Vec::new(), |s| s.parts.clone()),
            looks: record.style.looks(),
        });
    }
}

/// What a slab comes to, in the size of the object: what its solid has left when others have cut it.
/// A slab with a level or square edge is measured from its solid too, as the edge takes off wedges.
pub(crate) fn volume_of(shape: &SlabShape, scale: f64, exact: bool) -> f64 {
    let own = if shape.is_cut || exact {
        crate::preview::volume(&shape.solid)
    } else {
        shape.area * shape.thickness
    };
    // Nothing left is 0, and not -0.
    own * scale * scale * scale + 0.0
}

/// Whether the outer edges of a sloped slab are cut other than plumb, so that its solid has less than its area.
pub(crate) fn cuts_edges(slab: &Slab) -> bool {
    slab.cut_slope()
        .is_some_and(|s| s.edge != crate::slab_slope::EdgeCut::Plumb)
}

/// Its corners in space. Those of a sloped slab lie on its reference face, the lowest one at its elevation.
fn corners(slab: &Slab, z: f64) -> Vec<Vec<[f64; 3]>> {
    let Some(slope) = slab.settings.slope else {
        return slab.rings().map(|r| slab::at_height(r, z)).collect();
    };
    let low = slope.lowest(slab.pieces().flat_map(|a| a.boundary.iter().copied()));
    let lift = |p: &[f64; 2]| [p[0], p[1], z + slope.rise(*p) - low];
    slab.rings().map(|r| r.iter().map(lift).collect()).collect()
}

pub(crate) fn slabs_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let known = |id: &Id| before.built.slabs.get(id);
    let new = after.built.slabs.iter();
    let changed = new.filter(|(id, s)| !known(id).is_some_and(|o| same_slab(o, s)));
    let object = |(id, s): (&Id, &BuiltSlab)| {
        let (mut lines, mut cuts, mut details) = (Vec::new(), Vec::new(), Vec::new());
        if let Ok(shape) = s.shape.as_ref() {
            solid_lines(&shape.solid, &mut lines, &mut cuts);
            lines.append(&mut cuts);
            details.clone_from(&shape.layer_lines);
        }
        let mut object = PreviewObject {
            id: *id,
            frame: s.frame,
            lines,
            details,
            length: None,
            space: None,
            labels: Vec::new(),
        };
        enlarge(Some(&mut object), s.scale);
        object
    };
    changed.map(object).collect()
}
