//! What a user sees of railings: those that an edit changed, and their previews.

use opo_engine::{Body, Part};
use serde::Serialize;

use crate::attributes::{Looks, same_looks};
use crate::grasshopper::Run;
use crate::model::Id;
use crate::preview::{Line, base_lines, solid_lines};
use crate::railing::Railing;
use crate::rebuild::{BuiltRailing, Frame};
use crate::session::{Changes, PreviewObject, State, enlarge, problem};
use crate::styles::Style;

/// A railing that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedRailing {
    /// What to save.
    pub record: Railing,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solids are as they were.
    pub shape_changed: bool,
    /// The solids are this many times larger than `parts` says.
    pub scale: f64,
    /// The solids, in the frame. Empty when they could not be made.
    pub parts: Vec<Part>,
    /// The length of its path.
    pub length: f64,
    /// The volume of its parts together.
    pub volume: f64,
    /// The points of its path, which a user drags.
    pub points: Vec<[f64; 3]>,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
    /// How to run its Grasshopper definition. Rhino makes the shape then, and there are no parts.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<Run>,
}

fn is_same(old: &BuiltRailing, new: &BuiltRailing) -> bool {
    old.frame == new.frame && old.same_shape(new)
}

pub(crate) fn changed_railings(before: &State, after: &State, out: &mut Changes) {
    for (id, record) in &after.model.railings {
        let Some(new) = after.built.railings.get(id) else {
            continue;
        };
        let old = before.built.railings.get(id);
        if old.is_some_and(|o| is_same(o, new)) && before.model.railings.get(id) == Some(record) {
            continue;
        }
        let was = before.model.railings.get(id).map(|o| &o.style);
        let looks_same = same_looks(was, &record.style);
        let shape = new.shape.as_ref().as_ref();
        let run = record.run();
        if run.is_none() {
            out.problems.extend(problem(*id, shape.err()));
        }
        let run_changed = before.model.railings.get(id).map(Railing::run) != Some(run.clone());
        out.railings.push(ChangedRailing {
            record: record.clone(),
            frame: new.frame,
            shape_changed: run_changed
                || !(looks_same && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.railings.get(id).map(|r| &r.solids),
                    &record.solids,
                ),
            scale: record.scale,
            parts: shape.map_or(Vec::new(), |s| s.parts.clone()),
            length: record.length(),
            volume: record
                .solids
                .volume(shape.map_or(0.0, |s| s.volume * new.scale.powi(3)), None),
            points: record.points(),
            looks: record.style.looks(),
            grasshopper: run,
        });
    }
}

/// The line in the middle of a round bar.
fn middle_line(bar: &Body) -> Option<Line> {
    let direction = match bar {
        Body::Extrusion { direction, .. } => direction,
        // A mitred bar is the whole bar less what is beyond the corner.
        Body::Difference { from, .. } => return middle_line(from),
        _ => return None,
    };
    let edge = base_lines(bar).into_iter().next()?;
    // Its last point is the first one again.
    let points = edge.get(1..)?;
    let middle = [0, 1, 2].map(|i| points.iter().map(|p| p[i]).sum::<f64>() / points.len() as f64);
    Some(vec![middle, [0, 1, 2].map(|i| middle[i] + direction[i])])
}

pub(crate) fn railings_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let known = |id: &Id| before.built.railings.get(id);
    let new = after.built.railings.iter();
    let changed = new.filter(|(id, r)| !known(id).is_some_and(|o| is_same(o, r)));
    let object = |(id, r): (&Id, &BuiltRailing)| {
        let mut lines = Vec::new();
        if let Ok(shape) = r.shape.as_ref() {
            for part in &shape.parts {
                // A long railing has too many balusters to draw all their edges while it is dragged.
                if part.part.as_deref() == Some("Infill") {
                    lines.extend(middle_line(&part.body));
                } else {
                    solid_lines(&part.body, &mut lines, &mut Vec::new());
                }
            }
        }
        let mut object = PreviewObject {
            id: *id,
            frame: r.frame,
            lines,
            details: Vec::new(),
            length: after.model.railings.get(id).map(Railing::length),
            space: None,
            labels: Vec::new(),
        };
        enlarge(Some(&mut object), r.scale);
        object
    };
    changed.map(object).collect()
}
