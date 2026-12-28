//! The OPO object behind roofs.

use opo_engine::{Body, Evaluated, Part};
use opo_model::Lod;
use serde_json::json;

use crate::area::{Area, Ring};
use crate::attributes::layer_part;
use crate::layer_solids::together;
use crate::opo::{Engine, SlabPlan, check, check_limits, layer_values, map, slab_material};
use crate::plan::Point;
use crate::preview::{Line, roof_layer_lines};
use crate::roof::{EdgeCut, RidgeAlong, RoofForm};
use crate::roof_hole::Top;
use crate::slab::SlabAlignment;
use crate::slab_slope::SlabSlope;
use crate::styles::LayerKind;
use crate::{Error, Result};

/// The area of a flat outline seen from above.
fn shoelace(ring: &[Point]) -> f64 {
    let n = ring.len();
    let twice: f64 = (0..n)
        .map(|i| {
            let (a, b) = (ring[i], ring[(i + 1) % n]);
            a[0] * b[1] - b[0] * a[1]
        })
        .sum();
    twice.abs() / 2.0
}

/// What decides the shape of a roof, in its own frame: its first corner is the origin and its first edge runs along x.
#[derive(Debug, Clone, PartialEq)]
pub struct RoofPlan {
    /// The corners of its rectangle.
    pub boundary: Ring,
    /// Its layers, from top to bottom, measured square to the slopes.
    pub layers: Vec<(f64, LayerKind)>,
    /// Which part of it is at height 0.
    pub alignment: SlabAlignment,
    /// Shed, gable or hip.
    pub form: RoofForm,
    /// The slope in degrees.
    pub slope: f64,
    /// The height of the ridge, when that decides the slope.
    pub height: Option<f64>,
    /// Which side a gable ridge runs along.
    pub ridge_along: RidgeAlong,
    /// The direction in which a shed roof rises, in degrees.
    pub rise_direction: f64,
    /// Whether its layers look different, so that each is a solid of its own.
    pub is_split: bool,
    /// The holes that doors, windows and openings in it cut, in the same frame, each a vertical prism.
    pub holes: Vec<Ring>,
    /// The slope of each edge that has its own, as (edge from 1, angle in degrees), for the form "by_edge".
    pub edge_slopes: Vec<(usize, f64)>,
    /// How the layers end at the eaves. Square makes the newer roof object.
    pub edge_cut: EdgeCut,
    /// The height of the flat cut-off above the eaves, in the units of the shape; 0 is none. Makes the newer roof object.
    pub cut_height: f64,
    /// How far a gable ridge is moved from the middle across the span, in the units of the shape; 0 is the middle. Makes the newer
    /// roof object.
    pub ridge_offset: f64,
    /// The flat faces of a roof made from surfaces. Empty for a roof over a rectangle, which uses OPO's roof instead.
    pub faces: Vec<FacePlan>,
}

/// One flat face of a roof made from surfaces, as a sloped slab: its outline in the frame of the roof, and how far it stands above
/// the elevation of the roof, all measured in the units of the roof's shape.
#[derive(Debug, Clone, PartialEq)]
pub struct FacePlan {
    /// Its outline seen from above.
    pub boundary: Ring,
    /// Its slope, with the direction in the frame of the roof. None when it is level.
    pub slope: Option<SlabSlope>,
    /// The height of its lowest corner.
    pub low: f64,
    /// The height of its highest corner.
    pub high: f64,
}

/// The shape of a roof, with its boundary at height 0.
#[derive(Debug, Clone, PartialEq)]
pub struct RoofShape {
    /// The solid.
    pub solid: Body,
    /// How far the ridge is above the eaves.
    pub rise: f64,
    /// The lines between its layers, on each slope.
    pub layer_lines: Vec<Line>,
    /// The solids of each layer, when they look different: one for each slope. Otherwise it is empty.
    pub parts: Vec<Part>,
    /// Its area seen from above.
    pub plan_area: f64,
    /// The area of each slope, measured on the slope.
    pub slope_areas: Vec<f64>,
    /// The length of its ridge.
    pub ridge_length: f64,
    /// Its thickness, square to a slope.
    pub thickness: f64,
    /// The slope in degrees, also when the height decided it.
    pub slope: f64,
}

impl Engine {
    /// The shape of a roof made from surfaces: one sloped slab for each face, with the layers of the roof.
    fn faces_shape(&self, roof: &RoofPlan) -> Result<RoofShape> {
        let (mut solids, mut layer_lines, mut parts, mut slope_areas) =
            (Vec::new(), Vec::new(), Vec::new(), Vec::new());
        let (mut thickness, mut plan_area) = (0.0, 0.0);
        let (mut low, mut high) = (f64::INFINITY, f64::NEG_INFINITY);
        for face in &roof.faces {
            let plan = SlabPlan {
                pieces: vec![Area {
                    boundary: face.boundary.clone(),
                    holes: Vec::new(),
                }],
                layers: roof.layers.clone(),
                alignment: roof.alignment,
                is_split: roof.is_split,
                slope: face.slope,
                near: Default::default(),
                roofs: Vec::new(),
            };
            let shape = self.slab_shape_at(&plan, face.low)?;
            solids.push(shape.solid);
            layer_lines.extend(shape.layer_lines);
            parts.extend(shape.parts);
            slope_areas.push(shape.area);
            thickness = shape.thickness;
            plan_area += shoelace(&face.boundary);
            low = low.min(face.low);
            high = high.max(face.high);
        }
        Ok(RoofShape {
            solid: together(solids),
            rise: high - low,
            layer_lines,
            parts,
            plan_area,
            slope_areas,
            ridge_length: 0.0,
            thickness,
            slope: 0.0,
        })
    }

    /// The shape of a roof.
    pub(crate) fn roof_shape(&self, roof: &RoofPlan, top: Option<&Top>) -> Result<RoofShape> {
        if !roof.faces.is_empty() {
            return self.faces_shape(roof);
        }
        let made = self.evaluate_roof(roof)?;
        let number = |name: &str| Ok::<_, Error>(made.value(name)?.as_f64().unwrap_or(0.0));
        let slopes = made.model(Lod::Low)?;
        let count = slopes.len();
        if count == 0 {
            return Err(Error::new("OPO made no solid for the roof."));
        }
        let layers = made.model(Lod::High)?;
        // The layers come from the top, each with a solid for every slope.
        // The outer edge of a layer is its top, so the first one is the top of the roof itself.
        let between = layers.iter().skip(count);
        let layer_lines = between
            .flat_map(|l| roof_layer_lines(&l.body, top))
            .collect();
        let parts = if roof.is_split {
            let named = layers
                .into_iter()
                .enumerate()
                .map(|(i, layer)| layer.with_part(layer_part(i / count)));
            named.collect()
        } else {
            Vec::new()
        };
        let areas = made.value("slope_areas")?;
        let slope_areas = areas.as_array().map_or(Vec::new(), |a| {
            a.iter().filter_map(serde_json::Value::as_f64).collect()
        });
        Ok(RoofShape {
            rise: number("rise")?,
            solid: together(slopes.into_iter().map(|s| s.body).collect()),
            layer_lines,
            parts,
            plan_area: number("net_area")?,
            slope_areas,
            ridge_length: number("ridge_length")?,
            thickness: number("total_thickness")?,
            slope: number("pitch")?,
        })
    }

    /// A roof as OPO evaluates it, in its own frame.
    pub(crate) fn evaluate_roof(&self, roof: &RoofPlan) -> Result<Evaluated<'_>> {
        let reference = match roof.alignment {
            SlabAlignment::Top => "top",
            SlabAlignment::Centre => "centre",
            SlabAlignment::Bottom => "bottom",
        };
        let form = match roof.form {
            RoofForm::Shed => "shed",
            RoofForm::Gable => "gable",
            RoofForm::Hip => "hip",
            RoofForm::ByEdge => "by_edge",
        };
        let ridge = match roof.ridge_along {
            RidgeAlong::Longer => "auto",
            RidgeAlong::FirstEdge => "x",
            RidgeAlong::Across => "y",
        };
        let mut values = map([
            (
                "layers",
                layer_values(&roof.layers, &[], 1.0, slab_material),
            ),
            ("reference", json!(reference)),
            ("elevation_offset", json!(0.0)),
            ("form", json!(form)),
            ("slope", json!(roof.slope)),
            ("ridge_along", json!(ridge)),
            ("shed_direction", json!(roof.rise_direction)),
        ]);
        if let Some(height) = roof.height {
            values.insert("slope_mode".into(), json!("height"));
            values.insert("ridge_height".into(), json!(height));
        }
        // Only a roof with a square cut or a flat cut-off goes to the newer object; every other roof is worked out as before.
        let newer =
            roof.edge_cut == EdgeCut::Square || roof.cut_height > 0.0 || roof.ridge_offset != 0.0;
        let object = if newer { &self.roof_newer } else { &self.roof };
        if newer {
            values.insert(
                "edge_cut".into(),
                json!(match roof.edge_cut {
                    EdgeCut::Plumb => "plumb",
                    EdgeCut::Square => "square",
                }),
            );
            values.insert("cut_height".into(), json!(roof.cut_height));
            values.insert("ridge_offset".into(), json!(roof.ridge_offset));
        }
        check_limits(object, &values)?;
        let edges: Vec<[serde_json::Value; 2]> = roof
            .edge_slopes
            .iter()
            .map(|(edge, angle)| [json!(edge), json!(angle)])
            .collect();
        let slots = map([
            ("boundary", json!(roof.boundary)),
            ("holes", json!(roof.holes)),
            ("edge_slopes", json!(edges)),
        ]);
        let made = object.evaluate(&self.library, &values, &slots, None)?;
        check(object, &made)?;
        Ok(made)
    }
}
