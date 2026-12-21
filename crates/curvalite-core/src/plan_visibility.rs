//! How an object shows in a floor plan with its cut on: not at all, as far as it is cut or lower, or
//! also when it is higher than the cut. See `docs/behaviour/31-style-attributes.md`.

use std::collections::BTreeSet;

use serde::{Deserialize, Serialize};
use serde_json::{Value as Json, json};

use crate::drawing::ObjectLines;
use crate::model::{Id, Model};
use crate::preview::{Line, solid_lines};
use crate::rebuild::{Built, Frame};

/// A height that differs less is the same one.
const SAME: f64 = 1e-6;

/// How an object shows in a floor plan with its cut on.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum PlanVisibility {
    /// Never.
    Hidden,
    /// When it is cut, or lower than the cut.
    #[default]
    Projection,
    /// Also when it is higher than the cut, as long as it belongs to the level.
    Overhead,
}

/// Give a saved object from before this setting the value with which its plans stay as they were.
pub(crate) fn keep_old(saved: &mut Json, was: PlanVisibility) {
    if let Some(settings) = saved.get_mut("settings").and_then(Json::as_object_mut)
        && !settings.contains_key("plan_visibility")
    {
        settings.insert("plan_visibility".into(), json!(was));
    }
}

impl Model {
    /// How an object shows in a floor plan. What has no such setting shows as far as it is cut or lower.
    pub fn plan_visibility(&self, id: &Id) -> PlanVisibility {
        self.walls
            .get(id)
            .map(|o| o.settings.plan_visibility)
            .or_else(|| self.doors.get(id).map(|o| o.settings.plan_visibility))
            .or_else(|| self.slabs.get(id).map(|o| o.settings.plan_visibility))
            .or_else(|| self.roofs.get(id).map(|o| o.settings.plan_visibility))
            .or_else(|| self.members.get(id).map(|o| o.settings.plan_visibility))
            .or_else(|| self.stairs.get(id).map(|o| o.settings.plan_visibility))
            .or_else(|| self.railings.get(id).map(|o| o.settings.plan_visibility))
            .or_else(|| {
                self.curtain_walls
                    .get(id)
                    .map(|o| o.settings.plan_visibility)
            })
            .unwrap_or_default()
    }
}

/// The outlines of what is wholly above a cut and shows there, as seen from above. Beams and stairs have rules of
/// their own. With `top`, the height where the next level starts, what is wholly above that is left out.
pub(crate) fn outlines_above(
    model: &Model,
    built: &Built,
    z: f64,
    top: Option<f64>,
) -> Vec<ObjectLines> {
    let shows = |id: &Id| model.plan_visibility(id) == PlanVisibility::Overhead;
    let is_column = |id: &Id| {
        model
            .members
            .get(id)
            .is_some_and(|m| m.kind == crate::profile::MemberKind::Column)
    };
    let mut all = Vec::new();
    let mut add = |id: &Id, frame: &Frame, scale: f64, edges: Vec<Line>| {
        let lines = in_model(frame, scale, edges);
        let low = lines
            .iter()
            .flatten()
            .map(|p| p[2])
            .fold(f64::INFINITY, f64::min);
        if low >= z - SAME && top.is_none_or(|top| low < top - SAME) {
            let lines = from_above(lines);
            if !lines.is_empty() {
                all.push(ObjectLines { id: *id, lines });
            }
        }
    };
    for (id, o) in built.walls.iter().filter(|(id, _)| shows(id)) {
        if let Ok(shape) = o.shape.as_ref() {
            add(id, &o.frame, o.scale, edges([&shape.solid]));
        }
    }
    for (id, o) in built.doors.iter().filter(|(id, _)| shows(id)) {
        if let Ok(shape) = &o.shape {
            let mut lines = edges(shape.parts.iter().map(|p| &p.body));
            lines.extend(shape.outline.iter().cloned());
            add(id, &o.frame, o.scale, lines);
        }
    }
    for (id, o) in built.slabs.iter().filter(|(id, _)| shows(id)) {
        if let Ok(shape) = o.shape.as_ref() {
            add(id, &o.frame, o.scale, edges([&shape.solid]));
        }
    }
    for (id, o, shape) in built.roof_shapes().filter(|(id, _, _)| shows(id)) {
        add(id, &o.frame, o.scale, edges([&shape.solid]));
    }
    for (id, o) in built
        .members
        .iter()
        .filter(|(id, _)| shows(id) && is_column(id))
    {
        if let Ok(shape) = o.shape.as_ref() {
            add(id, &o.frame, o.scale, edges([&shape.solid]));
        }
    }
    for (id, o) in built.railings.iter().filter(|(id, _)| shows(id)) {
        if let Ok(shape) = o.shape.as_ref() {
            add(
                id,
                &o.frame,
                o.scale,
                edges(shape.parts.iter().map(|p| &p.body)),
            );
        }
    }
    for (id, o) in built.curtain_walls.iter().filter(|(id, _)| shows(id)) {
        if let Ok(shape) = o.shape.as_ref() {
            add(
                id,
                &o.frame,
                o.scale,
                edges(shape.parts.iter().map(|p| &p.body)),
            );
        }
    }
    all
}

/// The edges of solids. What is cut from them is not seen from above.
fn edges<'a>(solids: impl IntoIterator<Item = &'a opo_engine::Body>) -> Vec<Line> {
    let mut lines = Vec::new();
    for solid in solids {
        solid_lines(solid, &mut lines, &mut Vec::new());
    }
    lines
}

fn in_model(frame: &Frame, scale: f64, mut lines: Vec<Line>) -> Vec<Line> {
    for p in lines.iter_mut().flatten() {
        *p = frame.in_model(p.map(|v| v * scale));
    }
    lines
}

/// The lines that are more than a point from above, each once: the top and the bottom of an upright side are one line there.
fn from_above(lines: Vec<Line>) -> Vec<Line> {
    let mut known = BTreeSet::new();
    let place = |p: &[f64; 3]| [p[0], p[1]].map(|v| (v * 1e5).round() as i64);
    let mut is_new = |line: &Line| {
        let mut places: Vec<[i64; 2]> = line.iter().map(place).collect();
        places.dedup();
        if places.first() > places.last() {
            places.reverse();
        }
        places.len() > 1 && known.insert(places)
    };
    lines.into_iter().filter(|l| is_new(l)).collect()
}
