//! The OPO object behind roofs.

use opo_engine::{Body, Evaluated, Part};
use opo_model::Lod;
use serde_json::json;

use crate::area::Ring;
use crate::attributes::layer_part;
use crate::layer_solids::together;
use crate::opo::{Engine, check, check_limits, layer_values, map, slab_material};
use crate::preview::{Line, base_lines};
use crate::roof::{RidgeAlong, RoofForm};
use crate::slab::SlabAlignment;
use crate::styles::LayerKind;
use crate::{Error, Result};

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
    /// The shape of a roof.
    pub fn roof_shape(&self, roof: &RoofPlan) -> Result<RoofShape> {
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
        let layer_lines = between.flat_map(|l| base_lines(&l.body)).collect();
        let parts = if roof.is_split {
            let named = layers.into_iter().enumerate().map(|(i, layer)| Part {
                part: Some(layer_part(i / count)),
                ..layer
            });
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
        check_limits(&self.roof, &values)?;
        let slots = map([
            ("boundary", json!(roof.boundary)),
            ("holes", json!(roof.holes)),
        ]);
        let made = self.roof.evaluate(&self.library, &values, &slots, None)?;
        check(&self.roof, &made)?;
        Ok(made)
    }
}
