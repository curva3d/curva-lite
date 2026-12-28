//! What a user sees of roofs: their shapes, those that an edit changed, and their previews.

use std::sync::Arc;

use opo_engine::{Body, Part};
use serde::Serialize;

use crate::attributes::{Looks, same_looks};
use crate::model::Id;
use crate::opo;
use crate::opo_roof::{FacePlan, RoofPlan, RoofShape};
use crate::preview::{Line, solid_lines, volume};
use crate::rebuild::Frame;
use crate::roof::Roof;
use crate::session::{Changes, PreviewObject, State, enlarge, problem};
use crate::slab::at_height;
use crate::slab_slope::SlabSlope;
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
    pub(crate) plan: RoofPlan,
    /// The level slabs that reach it, which may cut it.
    pub(crate) slabs: Vec<crate::cuts::SlabCut>,
    /// The sloped slabs that reach it, which cut it too.
    pub(crate) slopes: Vec<crate::slope_cuts::SlopeNear>,
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<RoofShape>>,
}

impl BuiltRoof {
    /// Whether the two have the same solid.
    pub fn same_shape(&self, other: &BuiltRoof) -> bool {
        self.scale == other.scale
            && self.plan == other.plan
            && self.slabs == other.slabs
            && self.slopes == other.slopes
    }
}

/// Where a roof stands, and what decides its own shape.
pub(crate) fn plan_of(model: &crate::model::Model, roof: &Roof) -> (Frame, RoofPlan) {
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
        edge_slopes: s.edge_slopes.iter().map(|e| (e.edge, e.angle)).collect(),
        edge_cut: s.edge_cut,
        cut_height: s.cut_height / roof.scale,
        ridge_offset: s.ridge_offset / roof.scale,
        // The courtyards of the outline, then the holes that the openings cut.
        holes: roof
            .local_holes()
            .into_iter()
            .chain(crate::roof_hole::holes_in(model, roof))
            .map(|r| {
                r.into_iter()
                    .map(|p| [p[0] / roof.scale, p[1] / roof.scale])
                    .collect()
            })
            .collect(),
        faces: faces_of(roof),
    };
    (frame, plan)
}

/// The faces of a roof made from surfaces, in the frame of the roof and in its units. Empty for any other roof.
fn faces_of(roof: &Roof) -> Vec<FacePlan> {
    if !roof.is_composite() {
        return Vec::new();
    }
    let start = roof.area.boundary.first().copied().unwrap_or_default();
    let x = roof.direction();
    let y = crate::plan::left_of(x);
    let turn = x[1].atan2(x[0]).to_degrees();
    let elevation = roof.settings.elevation;
    roof.faces
        .iter()
        .map(|face| {
            let at = |p: [f64; 3]| {
                let d = crate::plan::sub(crate::plan::flat(p), start);
                [
                    crate::plan::dot(d, x) / roof.scale,
                    crate::plan::dot(d, y) / roof.scale,
                ]
            };
            // The slope comes from the surface in plan, so its direction is turned into the frame of the roof.
            let (slope, low) =
                crate::slab_slope::of_ring(face, 1e-3 * roof.scale).unwrap_or((None, 0.0));
            let slope = slope.map(|s| SlabSlope {
                direction: (s.direction - turn).rem_euclid(360.0),
                ..s
            });
            let heights = face.iter().map(|p| p[2]);
            let high = heights.clone().fold(f64::NEG_INFINITY, f64::max);
            FacePlan {
                boundary: face.iter().map(|p| at(*p)).collect(),
                slope,
                low: (low - elevation) / roof.scale,
                high: (high - elevation) / roof.scale,
            }
        })
        .collect()
}

pub(crate) fn build_roof(
    engine: &opo::Engine,
    model: &crate::model::Model,
    roof: &Roof,
    old: Option<&BuiltRoof>,
) -> BuiltRoof {
    let (frame, plan) = plan_of(model, roof);
    let slabs = crate::roof_cuts::slabs_near(model, roof, &frame);
    let slopes = crate::roof_cuts::slopes_near(model, roof, &frame);
    let shape = match old.filter(|o| o.plan == plan && o.slabs == slabs && o.slopes == slopes) {
        Some(o) => o.shape.clone(),
        None => Arc::new(
            engine
                .roof_shape(&plan, crate::roof_hole::top_of(roof).as_ref())
                .map(|mut shape| {
                    if !slabs.is_empty() || !slopes.is_empty() {
                        // Where this fails, the roof stays whole.
                        engine.cut_by_slabs(&mut shape, &plan, &slabs, &slopes).ok();
                    }
                    shape
                }),
        ),
    };
    BuiltRoof {
        frame,
        scale: roof.scale,
        plan,
        slabs,
        slopes,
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
    /// How far the ridge is above the eaves.
    pub rise: f64,
    /// The middle of its highest edge, in the model, where the arrow for the height is.
    pub top: Option<[f64; 3]>,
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
        let top = shape.ok().and_then(|s| top_of(&s.solid, &new.frame, k));
        // A by-edge roof has no one ridge, so its height is how high its top stands above the eaves.
        let rise = if record.settings.form == crate::roof::RoofForm::ByEdge {
            top.map_or(0.0, |t| t[2] - record.settings.elevation)
        } else {
            shape.map_or(0.0, |s| s.rise * k)
        };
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
            rise,
            top,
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

/// The middle of the highest points of a solid, in the model.
fn top_of(solid: &Body, frame: &Frame, scale: f64) -> Option<[f64; 3]> {
    let mut lines = Vec::new();
    solid_lines(solid, &mut lines, &mut Vec::new());
    let high = lines.iter().flatten().map(|p| p[2]).reduce(f64::max)?;
    let mut at: Vec<[f64; 3]> = lines.into_iter().flatten().collect();
    at.retain(|p| p[2] > high - 1e-6);
    at.sort_by(|a, b| a.partial_cmp(b).unwrap_or(std::cmp::Ordering::Equal));
    at.dedup_by(|a, b| (0..3).all(|i| (a[i] - b[i]).abs() < 1e-6));
    let n = at.len() as f64;
    let middle = [0, 1, 2].map(|i| at.iter().map(|p| p[i]).sum::<f64>() / n);
    Some(frame.in_model(middle.map(|v| v * scale)))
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
