//! The OPO object behind railings.

use opo_engine::{Evaluated, Part};
use opo_model::Lod;
use serde_json::{Value as Json, json};

use crate::opo::{Engine, check, check_between, map};
use crate::plan::{distance, flat};
use crate::preview::volume;
use crate::railing::{Infill, RailingStyle};
use crate::railing_path::{SAME, Space};
use crate::{Error, Result};

/// What decides the shape of a railing, in its own frame: its first stretch goes along x.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct RailingPlan {
    /// The line that its parts stand on.
    pub(crate) middle: Vec<Space>,
    /// From the path to the top.
    pub(crate) height: f64,
    /// Its style, without what does not change the shape.
    pub(crate) style: RailingStyle,
}

/// The shape of a railing, with the lowest point of its path at height 0.
#[derive(Debug, Clone, PartialEq)]
pub struct RailingShape {
    /// The solids: each post, each piece of the top rail and each baluster or bar. They go through
    /// each other where OPO makes them so.
    pub parts: Vec<Part>,
    /// The volume of all of them together.
    pub volume: f64,
}

impl Engine {
    /// The shape of a railing.
    pub(crate) fn railing_shape(&self, plan: &RailingPlan) -> Result<RailingShape> {
        let made = self.evaluate_railing(plan)?;
        check_apart(plan, &made)?;
        let parts = made.model(Lod::High)?;
        Ok(RailingShape {
            volume: parts.iter().map(|p| volume(&p.body)).sum(),
            parts,
        })
    }

    /// Whether OPO can make a railing of this style.
    pub(crate) fn check_railing_style(&self, style: &RailingStyle) -> Result<()> {
        let plan = RailingPlan {
            middle: vec![[0.0; 3], [1.0, 0.0, 0.0]],
            height: style.height,
            style: style.clone(),
        };
        self.evaluate_railing(&plan).map(|_| ())
    }

    pub(crate) fn evaluate_railing(&self, plan: &RailingPlan) -> Result<Evaluated<'_>> {
        let s = &plan.style;
        let object = &self.railing;
        let infill = match &s.infill {
            Infill::Balusters => "balusters",
            Infill::Bars => "rails",
            Infill::Glass => "glass",
            Infill::Mesh => "mesh",
            Infill::Other(_) => {
                return Err(Error::new(
                    "This version of Curva Lite cannot make this infill.",
                ));
            }
        };
        let mut values = map([
            ("infill", json!(infill)),
            ("mount", json!("top")),
            ("baluster_mode", json!("from_gap")),
            ("top_rail", json!("no")),
        ]);
        let mut size = |name: &str, what: &str, v: f64| {
            values.insert(name.to_owned(), json!(v));
            check_between(object, name, what, v, 1.0)
        };
        size("height", "The railing's height", plan.height)?;
        size("post_spacing", "The distance between posts", s.post_spacing)?;
        size("post_size", "The size of a post", s.post_size)?;
        if matches!(s.infill, Infill::Glass | Infill::Mesh) {
            size(
                "panel_thickness",
                "The thickness of the panel",
                s.panel_thickness,
            )?;
        } else {
            size("clear_gap", "The gap", s.clear_gap)?;
            let what = "The diameter of the infill";
            size("infill_diameter", what, s.infill_diameter)?;
        }
        size("bottom_gap", "The gap under the infill", s.bottom_gap)?;
        if let Some(diameter) = s.top_rail {
            let what = "The diameter of the top rail";
            size("top_rail_diameter", what, diameter)?;
            values.insert("top_rail".into(), json!("yes"));
        }
        let path = map([("path", json!(plan.middle))]);
        let made = object.evaluate(&self.library, &values, &path, None)?;
        check(object, &made)?;
        Ok(made)
    }
}

/// Refuse a path on which parts that have space between them would go through each other. OPO makes
/// such a railing without a word.
fn check_apart(plan: &RailingPlan, made: &Evaluated<'_>) -> Result<()> {
    let size = plan.style.post_size;
    for (a, b) in neighbours(&made.value("post_points")?) {
        let (dx, dy) = ((a[0] - b[0]).abs(), (a[1] - b[1]).abs());
        // Posts are square to the first stretch.
        if dx.max(dy) >= size - SAME {
            continue;
        }
        if steepness(a, b) > 45.0 {
            return Err(too_steep("posts", steepness(a, b)));
        }
        return Err(Error(format!(
            "A stretch of the path is too short: its posts of {:.0} mm would go through each other.",
            size * 1e3
        )));
    }
    let diameter = plan.style.infill_diameter;
    if plan.style.infill == Infill::Balusters {
        let points = made.value("baluster_points")?;
        let touching = |(a, b): &(Space, Space)| distance(flat(*a), flat(*b)) < diameter - SAME;
        if let Some((a, b)) = neighbours(&points).into_iter().find(touching) {
            return Err(too_steep("balusters", steepness(a, b)));
        }
        return Ok(());
    }
    if made.value("count(rail_levels)")?.as_f64().unwrap_or(0.0) < 2.0 {
        return Ok(());
    }
    // Bars are further apart straight up than square to their slope.
    let apart = plan.style.clear_gap + diameter;
    let slopes = plan.middle.windows(2).map(|p| steepness(p[0], p[1]));
    let steepest = slopes.fold(0.0, f64::max);
    if apart * steepest.to_radians().cos() < diameter - SAME {
        return Err(too_steep("bars", steepest));
    }
    Ok(())
}

fn too_steep(parts: &str, angle: f64) -> Error {
    Error(format!(
        "The path is too steep: it rises at {angle:.0}°, where the {parts} would go through each \
         other."
    ))
}

/// The angle of a line with level, in degrees.
fn steepness(a: Space, b: Space) -> f64 {
    let run = distance(flat(a), flat(b));
    (b[2] - a[2]).abs().atan2(run).to_degrees()
}

/// Each point with the next one, of points that OPO gives.
fn neighbours(points: &Json) -> Vec<(Space, Space)> {
    let point = |p: &Json| {
        let at = |name: &str| p.get(name)?.as_f64();
        Some([at("x")?, at("y")?, at("z")?])
    };
    let all: Vec<Space> = points
        .as_array()
        .into_iter()
        .flatten()
        .filter_map(point)
        .collect();
    all.windows(2).map(|p| (p[0], p[1])).collect()
}
