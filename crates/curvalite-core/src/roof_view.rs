//! What a user sees of roofs: their shapes, those that an edit changed, and their previews.

use std::sync::Arc;

use opo_engine::{Body, Part};
use serde::Serialize;

use crate::attributes::{Looks, same_looks};
use crate::model::Id;
use crate::opo;
use crate::opo_roof::{RoofPlan, RoofShape};
use crate::preview::{Line, solid_lines, volume};
use crate::rebuild::Frame;
use crate::roof::Roof;
use crate::session::{Changes, PreviewObject, State, enlarge, problem};
use crate::slab::at_height;
use crate::slab_view::SlabLayer;
use crate::styles::{Layer, Layered, Style};
use crate::{Result, rebuild::Built};

/// A roof with its shape.
#[derive(Debug, Clone)]
pub struct BuiltRoof {
    /// Where it stands.
    pub frame: Frame,
    /// How many times larger it is than its shape.
    pub scale: f64,
    plan: RoofPlan,
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<RoofShape>>,
}

impl BuiltRoof {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltRoof) -> bool {
        self.scale == other.scale && self.plan == other.plan
    }
}

pub(crate) fn build_roof(engine: &opo::Engine, roof: &Roof, old: Option<&BuiltRoof>) -> BuiltRoof {
    let start = roof.area.boundary.first().copied().unwrap_or_default();
    let origin = [start[0], start[1], roof.settings.elevation];
    let frame = Frame::upright(origin, roof.direction());
    let s = &roof.settings;
    let plan = RoofPlan {
        boundary: roof
            .local_ring()
            .iter()
            .map(|p| [p[0] / roof.scale, p[1] / roof.scale])
            .collect(),
        layers: roof.layers().collect(),
        alignment: s.alignment,
        form: s.form,
        slope: s.slope,
        height: s.height.map(|h| h / roof.scale),
        ridge_along: s.ridge_along,
        rise_direction: s.rise_direction,
        is_split: roof.style.is_split(),
    };
    let shape = match old.filter(|o| o.plan == plan) {
        Some(o) => o.shape.clone(),
        None => Arc::new(engine.roof_shape(&plan)),
    };
    BuiltRoof {
        frame,
        scale: roof.scale,
        plan,
        shape,
    }
}

/// A roof that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedRoof {
    /// What to save.
    pub record: Roof,
    /// Where it lies.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solid is as it was.
    pub shape_changed: bool,
    /// The solid is this many times larger than `solid` says.
    pub scale: f64,
    /// The solid, in the frame. `None` when it could not be made.
    pub solid: Option<Body>,
    /// The lines between its layers, in the frame.
    pub layer_lines: Vec<Line>,
    /// The material of the solid: that of its core.
    pub material: &'static str,
    /// Its thickness, square to a slope.
    pub thickness: f64,
    /// Its area seen from above.
    pub area: f64,
    /// The area of each slope.
    pub slope_areas: Vec<f64>,
    /// The length of its ridge.
    pub ridge_length: f64,
    /// Its slope in degrees, also when the height decided it.
    pub slope: f64,
    /// Its volume.
    pub volume: f64,
    /// The points a user drags: the corners of its boundary.
    pub corners: Vec<Vec<[f64; 3]>>,
    /// Its layers, from top to bottom.
    pub layers: Vec<SlabLayer>,
    /// The solids of each layer, when they look different: one for each slope. Otherwise it is empty.
    pub parts: Vec<Part>,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

fn layers(roof: &Roof) -> Vec<SlabLayer> {
    let is_own = |i: usize| roof.own_thickness.get(i).is_some_and(Option::is_some);
    let layers = roof.style.layers.iter().zip(roof.layers()).enumerate();
    let layer = |(i, (layer, (thickness, _))): (usize, (&Layer, _))| SlabLayer {
        name: layer.name.clone(),
        thickness: thickness * roof.scale,
        is_own: is_own(i),
    };
    layers.map(layer).collect()
}

fn same_roof(old: &BuiltRoof, new: &BuiltRoof) -> bool {
    old.frame == new.frame && old.same_shape(new)
}

pub(crate) fn changed_roofs(before: &State, after: &State, out: &mut Changes) {
    for (id, record) in &after.model.roofs {
        let Some(new) = after.built.roofs.get(id) else {
            continue;
        };
        let old = before.built.roofs.get(id);
        if old.is_some_and(|o| same_roof(o, new)) && before.model.roofs.get(id) == Some(record) {
            continue;
        }
        let was = before.model.roofs.get(id).map(|o| &o.style);
        let looks_same = same_looks(was, &record.style);
        let shape = new.shape.as_ref().as_ref();
        out.problems.extend(problem(*id, shape.err()));
        let k = new.scale;
        let z = record.settings.elevation;
        out.roofs.push(ChangedRoof {
            record: record.clone(),
            frame: new.frame,
            shape_changed: !(looks_same && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.roofs.get(id).map(|r| &r.solids),
                    &record.solids,
                ),
            scale: record.scale,
            solid: shape.ok().map(|s| s.solid.clone()),
            layer_lines: shape.map_or(Vec::new(), |s| s.layer_lines.clone()),
            material: opo::slab_material(record.style.main_kind()),
            thickness: shape.map_or(0.0, |s| s.thickness * k),
            area: shape.map_or(0.0, |s| s.plan_area * k * k),
            slope_areas: shape.map_or(Vec::new(), |s| {
                s.slope_areas.iter().map(|a| a * k * k).collect()
            }),
            ridge_length: shape.map_or(0.0, |s| s.ridge_length * k),
            slope: shape.map_or(record.settings.slope, |s| s.slope),
            volume: record
                .solids
                .volume(shape.map_or(0.0, |s| volume(&s.solid) * k * k * k), None),
            corners: record.rings().map(|r| at_height(r, z)).collect(),
            layers: layers(record),
            parts: shape.map_or(Vec::new(), |s| s.parts.clone()),
            looks: record.style.looks(),
        });
    }
}

pub(crate) fn roofs_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let known = |id: &Id| before.built.roofs.get(id);
    let new = after.built.roofs.iter();
    let changed = new.filter(|(id, s)| !known(id).is_some_and(|o| same_roof(o, s)));
    let object = |(id, s): (&Id, &BuiltRoof)| {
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

impl Built {
    /// The roofs with a solid, to draw.
    pub(crate) fn roof_shapes(&self) -> impl Iterator<Item = (&Id, &BuiltRoof, &RoofShape)> {
        self.roofs
            .iter()
            .filter_map(|(id, r)| Some((id, r, r.shape.as_ref().as_ref().ok()?)))
    }
}
