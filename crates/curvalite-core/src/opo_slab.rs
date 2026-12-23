//! What OPO gets for a slab. A sloped one is made with the newer slab of the library, which level slabs do not use: it
//! refuses holes that touch in a point, which a slab of an earlier file can have.

use opo_engine::{Evaluated, Object};
use serde_json::{Map, Value as Json, json};

use crate::area::Area;
use crate::opo::{Engine, SlabPlan, check_limits, layer_values, map, slab_material};
use crate::slab::SlabAlignment;
use crate::{Error, Result};

impl Engine {
    /// The OPO object for a slab and its settings. `elevation` is how far the reference face stands above height 0,
    /// and for a sloped slab the lowest point of that face does.
    pub(crate) fn slab_object(
        &self,
        slab: &SlabPlan,
        elevation: f64,
    ) -> Result<(&Object, Map<String, Json>)> {
        let reference = match slab.alignment {
            SlabAlignment::Top => "top",
            SlabAlignment::Centre => "centre",
            SlabAlignment::Bottom => "bottom",
        };
        let mut values = map([
            (
                "layers",
                layer_values(&slab.layers, &[], 1.0, slab_material),
            ),
            ("reference", json!(reference)),
            ("elevation_offset", json!(elevation)),
        ]);
        let Some(slope) = &slab.slope else {
            check_limits(&self.slab, &values)?;
            return Ok((&self.slab, values));
        };
        let corners = slab.pieces.iter().flat_map(|p| p.boundary.iter().copied());
        // OPO measures the offset square to the slope, from a plane through the origin.
        let lowest = elevation - slope.lowest(corners);
        values.insert(
            "elevation_offset".into(),
            json!(lowest * slope.angle.to_radians().cos()),
        );
        values.insert("slope_angle".into(), json!(slope.angle));
        values.insert("slope_direction".into(), json!(slope.direction));
        values.insert("edge".into(), json!(slope.edge));
        check_limits(&self.slab_sloped, &values)?;
        Ok((&self.slab_sloped, values))
    }

    /// One piece of a slab as OPO evaluates it, with its boundary at height 0.
    pub(crate) fn evaluate_plan_piece(
        &self,
        slab: &SlabPlan,
        piece: &Area,
    ) -> Result<Evaluated<'_>> {
        let (object, values) = self.slab_object(slab, 0.0)?;
        let slots = map([
            ("boundary", json!(piece.boundary)),
            ("holes", json!(piece.holes)),
        ]);
        object
            .evaluate(&self.library, &values, &slots, None)
            .map_err(|e| Error::new(e.to_string()))
    }
}
