//! The OPO object behind windows.

use opo_engine::{Body, Evaluated};
use opo_model::Lod;
use serde::Serialize;
use serde_json::{Map, Value as Json, json};

use crate::door_handle::HandleFrom;
use crate::door_style::OpeningKind;
use crate::hole::{self, Shape};
use crate::leaf_place;
use crate::model::Side;
use crate::opo::{DoorShape, Engine, HIDDEN_PART, check, check_limits, map};
use crate::opo_profile::{Choice, options};
use crate::window::{Leaf, WindowStyle};
use crate::window_handle;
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

/// The parts of a window that stand in the leaves, and so move with them across the frame.
/// The parts that a sash moves with: the sash, its glass, its bars and its handle.
const SASH_PARTS: &[&str] = &["Sash", "Glazing", "Glazing bars", "Hardware"];
const WINDOW_LEAF: &[&str] = &["Sash", "Glazing", "Glazing bars", HIDDEN_PART];

/// What decides the shape of a window besides its size.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct WindowPlan {
    /// Its style, without a name. The leaves are as OPO has them: from the left, seen from the
    /// side they open to.
    pub style: WindowStyle,
    /// How far the faces of its wall are from the middle of its frame: the one that it opens to
    /// and the other. `None` when it stands free.
    pub faces: Option<[f64; 2]>,
    /// Its corners when it is not a rectangle, as large as the window. They are seen from the side it
    /// opens to, which is where OPO looks.
    pub outline: Option<Shape>,
    /// How deep its hole is, and the face it is cut from, when that is not right through its wall.
    pub recess: Option<(f64, Side)>,
    /// Whether the window is OPO's turned half round, so that its parts see the outline the other way. Its hole
    /// is in the frame of the wall, and does not turn.
    pub turned: bool,
    /// How far it is open, from 0 (closed) to 100, as the aperture the user set. Kinds that move their sashes follow it.
    pub aperture: f64,
}

/// What a window style can be made of.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct WindowChoices {
    /// The materials of the frame.
    pub materials: Vec<Choice>,
}

impl WindowPlan {
    /// A window of this style that stands in no wall.
    pub(crate) fn free(style: &WindowStyle) -> Self {
        Self {
            style: style.clone(),
            faces: None,
            outline: style.shape.clone(),
            recess: None,
            turned: false,
            aperture: 0.0,
        }
    }
}

/// How far the faces of the wall are from the frame's own middle, towards -y and +y.
fn faces(plan: &WindowPlan) -> [f64; 2] {
    let half = plan.style.frame_depth / 2.0;
    plan.faces.unwrap_or([half, half])
}

pub(crate) fn told_faces(plan: &WindowPlan) -> Map<String, Json> {
    let [near, far] = faces(plan);
    map([
        ("thickness", json!(near + far)),
        ("y_min", json!(-near)),
        ("y_max", json!(far)),
    ])
}

/// The hole of a window around the middle of its wall, where the wall wants it.
pub(crate) fn around_the_wall(plan: &WindowPlan, hole: &Body) -> Body {
    let [near, far] = faces(plan);
    let middle = (far - near) / 2.0;
    hole.mapped(&|[x, y, z]: [f64; 3]| [x, y - middle, z])
}

impl Engine {
    /// The shape of a window. OPO's opens to the -y side.
    pub(crate) fn make_window(
        &self,
        width: f64,
        height: f64,
        plan: &WindowPlan,
    ) -> Result<DoorShape> {
        match plan.style.opening {
            OpeningKind::Swing
            | OpeningKind::Folding
            | OpeningKind::DoubleSwing
            | OpeningKind::Pocket
            | OpeningKind::Awning
            // An entrance is a door: as a window it is made as the shipped window until a window entrance is offered.
            | OpeningKind::Entrance
            | OpeningKind::Hopper => {}
            OpeningKind::Sliding => return self.make_sliding_window(width, height, plan),
            OpeningKind::Hung => return self.make_hung_window(width, height, plan),
            OpeningKind::TopBottomHung => {
                return self.make_top_bottom_hung_window(width, height, plan);
            }
        }
        let host = told_faces(plan);
        let made = self.evaluate_window(width, height, plan)?;
        let mut parts = made.model(Lod::High)?;
        parts.retain(|p| plan.style.handle || p.part.as_deref() != Some(HIDDEN_PART));
        let parts = window_handle::made(parts, &plan.style.look);
        let across = leaf_place::offset(&parts, &["Sash"], plan.style.leaf_place);
        let mut parts = leaf_place::moved(parts, WINDOW_LEAF, across);
        // An awning or hopper sash slides its own height up or down, and steps out of the frame by its thickness, in
        // step with the aperture. OPO makes these closed (opo-format/library#133 would do it).
        let direction = match plan.style.opening {
            OpeningKind::Awning => 1.0,
            OpeningKind::Hopper => -1.0,
            _ => 0.0,
        };
        if let Some((height, thickness)) = crate::window_open::sash_size(&parts, &["Sash"]) {
            let share = crate::window_open::share(plan.aperture);
            parts = crate::window_open::moved(
                parts,
                SASH_PARTS,
                direction * height * share,
                direction.abs() * thickness * share,
            );
        }
        // The style can leave out the frame, the glass, or the frame of the glass, which is the edge of the leaf.
        parts.retain(|p| {
            let name = p.part.as_deref();
            (plan.style.frame || name != Some("Frame"))
                && (plan.style.glass || !matches!(name, Some("Glazing" | "Glazing bars")))
                && (plan.style.glass_frame || name != Some("Sash"))
                // The handle stands on the sash, so with no sash there is none to stand on.
                && (plan.style.glass_frame || name != Some(HIDDEN_PART))
        });
        let symbols = made.plan_symbols(Lod::High)?;
        // They go with the leaves, as far as those stand from where OPO makes them.
        let symbols = symbols.into_iter().flat_map(|s| s.curves);
        let symbols = symbols.map(|c| c.mapped(&|[x, y, z]| [x, y + across, z]));
        let own_hole = plan.recess.is_some() || (plan.turned && plan.outline.is_some());
        let hole = if own_hole {
            self.shaped_hole(width, height, plan, &host)?
        } else {
            made.void()?
        };
        Ok(DoorShape {
            parts,
            opening: hole.map(|h| around_the_wall(plan, &h)),
            depth: plan.style.frame_depth,
            swing: symbols.collect(),
            ..DoorShape::default()
        })
    }

    /// The window as OPO evaluates it for the model: told where the faces of its wall are, and without a sill that has no room.
    pub(crate) fn evaluate_window(
        &self,
        width: f64,
        height: f64,
        plan: &WindowPlan,
    ) -> Result<Evaluated<'_>> {
        let host = told_faces(plan);
        let mut values = window_values(&plan.style, width, height);
        // The newer casements start without the gap round the frame. A window keeps its frame where it is when it gets bars or an angle.
        values.insert("fitting_gap".into(), json!(0.01));
        if plan.style.uses_casement_sash() {
            values.insert("sash_angle".into(), json!(plan.style.sash_angle));
        }
        // A window with glazing bars on the leaf uses the casement that has them; one with a sash angle the casement that turns;
        // the others keep the shipped window.
        let object = if plan.style.bars_on_leaf {
            &self.casement_bars
        } else if plan.style.uses_casement_sash() {
            &self.casement_sash
        } else {
            &self.window
        };
        let mut slots = Map::new();
        if let Some(outline) = &plan.outline {
            values.insert("outline_mode".into(), json!("custom"));
            let seen = if plan.turned {
                hole::mirrored(outline)
            } else {
                outline.clone()
            };
            slots.insert("outline".into(), json!(seen));
        }
        check_limits(object, &values)?;
        self.check_material(&plan.style)?;
        let evaluate = |values: &Map<String, Json>| -> Result<Evaluated<'_>> {
            Ok(object.evaluate(&self.library, values, &slots, Some(&host))?)
        };
        let mut made = evaluate(&values)?;
        check(object, &made)?;
        for (rule, message) in FITS {
            // Its bars stand on the leaf, so the rule that they stand on both sides of the glass does not apply to it.
            if plan.style.bars_on_leaf
                && message.starts_with("The glazing bars would not be on both sides")
            {
                continue;
            }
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
        Ok(made)
    }

    /// The hole of a window that is cut to a depth: OPO's plain opening, with the shape of the window.
    fn shaped_hole(
        &self,
        width: f64,
        height: f64,
        plan: &WindowPlan,
        host: &Map<String, Json>,
    ) -> Result<Option<Body>> {
        let mut values = map([
            ("width", json!(width)),
            ("height", json!(height)),
            ("sill_height", json!(0.0)),
        ]);
        if let Some((depth, side)) = plan.recess {
            let from = if side == Side::Left { "front" } else { "back" };
            values.extend(map([
                ("predefined_type", json!("RECESS")),
                ("recess_depth", json!(depth)),
                ("recess_side", json!(from)),
            ]));
        }
        let mut slots = Map::new();
        if let Some(outline) = &plan.outline {
            values.insert("outline_mode".into(), json!("custom"));
            slots.insert("outline".into(), json!(outline));
        }
        check_limits(&self.opening, &values)?;
        let made = self
            .opening
            .evaluate(&self.library, &values, &slots, Some(host))?;
        check(&self.opening, &made)?;
        Ok(made.void()?)
    }

    /// Whether OPO can make a window of this style in its own size.
    pub fn check_window_style(&self, style: &WindowStyle) -> Result<()> {
        self.make_window(style.width, style.height, &WindowPlan::free(style))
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

/// How high OPO puts the handle above the bottom of the leaf: 0 is the middle. A handle that is counted from the middle
/// or the top of the leaf is worked out from the height of the window less its frame.
fn handle_height(style: &WindowStyle, height: f64) -> f64 {
    let leaf = (height - 2.0 * style.frame_width).max(0.0);
    let wanted = match style.handle_from {
        HandleFrom::Floor | HandleFrom::Bottom => return style.handle_height,
        HandleFrom::Middle => leaf / 2.0 + style.handle_height,
        HandleFrom::Top => leaf - style.handle_height,
    };
    // Zero is the middle for OPO, so the lowest that can be asked is a little more.
    wanted.clamp(0.001, leaf.max(0.001))
}

pub(crate) fn window_values(style: &WindowStyle, width: f64, height: f64) -> Map<String, Json> {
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
        ("handle_height", json!(handle_height(style, height))),
    ]);
    for (number, leaf) in (1..).zip(&style.leaves) {
        let operation = match leaf {
            Leaf::Fixed => "fixed",
            Leaf::SideStart => "side_left",
            Leaf::SideEnd => "side_right",
            Leaf::Tilt => "tilt",
            Leaf::Awning => "top_hung",
            Leaf::SlidingStart => "sliding_left",
            Leaf::SlidingEnd => "sliding_right",
        };
        values.insert(format!("panel_{number}_operation"), json!(operation));
    }
    values
}
