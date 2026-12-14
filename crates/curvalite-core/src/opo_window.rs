//! The OPO object behind windows.

use opo_engine::{Body, Evaluated};
use opo_model::Lod;
use serde::Serialize;
use serde_json::{Map, Value as Json, json};

use crate::opo::{DoorShape, Engine, HIDDEN_PART, check, check_limits, map};
use crate::opo_profile::{Choice, options};
use crate::window::{Leaf, WindowStyle};
use crate::{Error, Result};

/// The sills of OPO's window, each with the room between the frame and the face it sticks out of.
const SILLS: [(&str, &str); 2] = [
    (
        "interior_sill",
        "(fy - fd2) - (host.y_min - sill_projection)",
    ),
    (
        "exterior_sill",
        "(host.y_max + sill_projection) - (fy + fd2)",
    ),
];

/// The thinnest sill. Less is a frame that lies on the face of the wall.
const THINNEST_SILL: f64 = 1e-6;

/// What OPO's window makes wrong without saying so. The leaves are as high and as wide as OPO
/// wants them to be wide.
const FITS: [(&str, &str); 5] = [
    (
        "zi1 - z0 - frame_width > (if count(index_of(opens, true)) > 0 then 2 * sash_width else 0) + 0.05",
        "The window is too low for its frame and leaves.",
    ),
    (
        "count(index_of(opens, true)) = 0 or glass_thickness <= sash_depth",
        "The glass is thicker than the leaf around it.",
    ),
    (
        "count(index_of(opens, false)) = 0 or glass_thickness <= frame_depth",
        "The glass is thicker than the frame around it.",
    ),
    (
        "(bar_columns = 0 or pw / (bar_columns + 1) - bar_width / 2 > sash_width) and \
         (bar_rows = 0 or (zi1 - z0 - frame_width) / (bar_rows + 1) - bar_width / 2 > sash_width) and \
         (bar_columns = 0 or pw / (bar_columns + 1) > bar_width) and \
         (bar_rows = 0 or (zi1 - z0 - frame_width) / (bar_rows + 1) > bar_width)",
        "The glazing bars are too close together.",
    ),
    (
        "(bar_rows = 0 and bar_columns = 0) or count(index_of(opens, true)) = 0 or abs(sy - fy) < glass_thickness / 2",
        "The glazing bars would not be on both sides of the glass. Make the glass thicker, or the \
         depth of the leaf closer to that of the frame.",
    ),
];

/// What decides the shape of a window besides its size.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct WindowPlan {
    /// Its style, without a name. The leaves are as OPO has them: from the left, seen from the
    /// side they open to.
    pub style: WindowStyle,
    /// How far the faces of its wall are from the middle of its frame: the one that it opens to
    /// and the other. `None` when it stands free.
    pub faces: Option<[f64; 2]>,
}

/// What a window style can be made of.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct WindowChoices {
    /// The materials of the frame.
    pub materials: Vec<Choice>,
}

impl Engine {
    /// The shape of a window. OPO's opens to the -y side.
    pub(crate) fn make_window(
        &self,
        width: f64,
        height: f64,
        plan: &WindowPlan,
    ) -> Result<DoorShape> {
        let half = plan.style.frame_depth / 2.0;
        let [near, far] = plan.faces.unwrap_or([half, half]);
        let host = map([
            ("thickness", json!(near + far)),
            ("y_min", json!(-near)),
            ("y_max", json!(far)),
        ]);
        let mut values = window_values(&plan.style, width, height);
        check_limits(&self.window, &values)?;
        self.check_material(&plan.style)?;
        let evaluate = |values: &Map<String, Json>| -> Result<Evaluated<'_>> {
            let none = Map::new();
            Ok(self
                .window
                .evaluate(&self.library, values, &none, Some(&host))?)
        };
        let mut made = evaluate(&values)?;
        check(&self.window, &made)?;
        for (rule, message) in FITS {
            if made.value(rule)? != json!(true) {
                return Err(Error::new(message));
            }
        }
        // OPO would make a sill that is nothing or inside out where the frame fills the wall.
        for (sill, room) in SILLS {
            let room = made.value(room)?.as_f64().unwrap_or(0.0);
            if room < THINNEST_SILL {
                values.insert(sill.into(), json!(false));
            }
        }
        made = evaluate(&values)?;
        let mut parts = made.model(Lod::High)?;
        parts.retain(|p| p.part.as_deref() != Some(HIDDEN_PART));
        let symbols = made.plan_symbols(Lod::High)?;
        // The wall wants the hole around its own middle.
        let middle = (far - near) / 2.0;
        let centred = |b: Body| b.mapped(&|[x, y, z]: [f64; 3]| [x, y - middle, z]);
        Ok(DoorShape {
            parts,
            opening: made.void()?.map(centred),
            depth: plan.style.frame_depth,
            swing: symbols.into_iter().flat_map(|s| s.curves).collect(),
            ..DoorShape::default()
        })
    }

    /// Whether OPO can make a window of this style in its own size.
    pub fn check_window_style(&self, style: &WindowStyle) -> Result<()> {
        let plan = WindowPlan {
            style: style.clone(),
            faces: None,
        };
        self.make_window(style.width, style.height, &plan)
            .map(|_| ())
    }

    fn check_material(&self, style: &WindowStyle) -> Result<()> {
        let wanted = &style.frame_material;
        if options(&self.window, "material")
            .iter()
            .any(|o| o.key == *wanted)
        {
            return Ok(());
        }
        Err(Error(format!(
            "A window cannot have this material: {wanted}."
        )))
    }

    /// What a window style can be made of.
    pub fn window_choices(&self) -> WindowChoices {
        WindowChoices {
            materials: options(&self.window, "material"),
        }
    }
}

fn window_values(style: &WindowStyle, width: f64, height: f64) -> Map<String, Json> {
    let mut values = map([
        ("nominal_reference", json!("opening")),
        ("width", json!(width)),
        ("height", json!(height)),
        ("sill_height", json!(0.0)),
        ("panels", json!(style.leaves.len())),
        ("opening_direction", json!("in")),
        ("frame_width", json!(style.frame_width)),
        ("frame_depth", json!(style.frame_depth)),
        ("frame_material", json!(style.frame_material)),
        ("sash_width", json!(style.leaf_width)),
        ("sash_depth", json!(style.leaf_depth)),
        ("glass_thickness", json!(style.glass_thickness)),
        ("bar_rows", json!(style.bar_rows)),
        ("bar_columns", json!(style.bar_columns)),
        ("bar_width", json!(style.bar_width)),
        ("interior_sill", json!(style.interior_sill)),
        ("exterior_sill", json!(style.exterior_sill)),
        ("sill_projection", json!(style.sill_projection)),
    ]);
    for (number, leaf) in (1..).zip(&style.leaves) {
        let operation = match leaf {
            Leaf::Fixed => "fixed",
            Leaf::SideStart => "side_left",
            Leaf::SideEnd => "side_right",
            Leaf::Tilt => "tilt",
        };
        values.insert(format!("panel_{number}_operation"), json!(operation));
    }
    values
}
