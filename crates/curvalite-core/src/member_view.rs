//! What a user sees of columns and beams: those that an edit changed, their previews, and the beams
//! above the cut of a plan.

use opo_engine::Body;
use serde::Serialize;

use crate::Session;
use crate::attributes::{Looks, same_looks};
use crate::drawing::ObjectLines;
use crate::grasshopper::Run;
use crate::member::Member;
use crate::model::Id;
use crate::plan_visibility::{PlanVisibility, outlines_above};
use crate::preview::{Line, bounds, solid_lines};
use crate::profile::MemberKind;
use crate::rebuild::{BuiltMember, Frame};
use crate::session::{Changes, PreviewObject, State, enlarge, problem};
use crate::stair_view::stairs_above;
use crate::styles::Style;

/// Heights closer than this are the same.
const SAME: f64 = 1e-6;

/// A column or a beam that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedMember {
    /// What to save.
    pub record: Member,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solid is as it was.
    pub shape_changed: bool,
    /// The solid is this many times larger than `solid` says.
    pub scale: f64,
    /// The solid, in the frame. `None` when it could not be made.
    pub solid: Option<Body>,
    /// The coating around a column, a part of its own with the looks of the part Coating.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub coating: Option<Body>,
    /// The material of the solid.
    pub material: String,
    /// The length of a beam, or the height of a column.
    pub length: f64,
    /// Its volume.
    pub volume: f64,
    /// The points a user drags, in the model: the bottom and top of a column, or the ends of the
    /// line of a beam.
    pub ends: [[f64; 3]; 2],
    /// The blocks of the file that its style draws it from. Empty when it is drawn from its profile.
    pub blocks: crate::block_source::BlockSource,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
    /// How to run its Grasshopper definition. Rhino makes the shape then, and solid is None.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<Run>,
}

fn is_same(old: &BuiltMember, new: &BuiltMember) -> bool {
    old.frame == new.frame && old.same_shape(new)
}

pub(crate) fn changed_members(before: &State, after: &State, out: &mut Changes) {
    for (id, record) in &after.model.members {
        let Some(new) = after.built.members.get(id) else {
            continue;
        };
        let old = before.built.members.get(id);
        if old.is_some_and(|o| is_same(o, new)) && before.model.members.get(id) == Some(record) {
            continue;
        }
        let was = before.model.members.get(id).map(|o| &o.style);
        let looks_same = same_looks(was, &record.style)
            && before
                .model
                .members
                .get(id)
                .is_none_or(|b| b.style.blocks == record.style.blocks);
        let run = record.run();
        let shape = new.shape.as_ref().as_ref();
        if run.is_none() {
            out.problems.extend(problem(*id, shape.err()));
        }
        let run_changed = before.model.members.get(id).map(Member::run) != Some(run.clone());
        let area = shape.map_or(0.0, |s| s.area * new.scale * new.scale);
        out.members.push(ChangedMember {
            record: record.clone(),
            frame: new.frame,
            shape_changed: run_changed
                || !(looks_same && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.members.get(id).map(|r| &r.solids),
                    &record.solids,
                ),
            scale: record.scale,
            solid: shape.ok().map(|s| s.solid.clone()),
            coating: shape.ok().and_then(|s| s.coating.clone()),
            material: record.style.material.clone(),
            length: record.length(),
            volume: record.solids.volume(area * record.length(), None),
            ends: record.ends(),
            blocks: record.style.blocks.clone(),
            looks: record.style.looks(),
            grasshopper: run,
        });
    }
}

pub(crate) fn members_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let known = |id: &Id| before.built.members.get(id);
    let new = after.built.members.iter();
    let changed = new.filter(|(id, m)| !known(id).is_some_and(|o| is_same(o, m)));
    let object = |(id, m): (&Id, &BuiltMember)| {
        let (mut lines, mut cuts) = (Vec::new(), Vec::new());
        if let Ok(shape) = m.shape.as_ref() {
            solid_lines(&shape.solid, &mut lines, &mut cuts);
            lines.append(&mut cuts);
        }
        let mut object = PreviewObject {
            id: *id,
            frame: m.frame,
            lines,
            details: Vec::new(),
            length: after.model.members.get(id).map(Member::length),
            space: None,
            labels: Vec::new(),
        };
        enlarge(Some(&mut object), m.scale);
        object
    };
    changed.map(object).collect()
}

impl Session {
    /// The lines above a cut at this height, of what shows there: of a beam as far as the whole depth of a beam is
    /// higher than the cut, of a stair its upper part, and of anything else its outline when all of it is higher. With `top`, the height where the next level starts, beams that are
    /// wholly above that are left out.
    pub fn overhead(&self, z: f64, top: Option<f64>) -> Vec<ObjectLines> {
        let beams = self.model().members.iter();
        let is_shown = |m: &Member| m.settings.plan_visibility == PlanVisibility::Overhead;
        let beams = beams.filter(|(_, m)| m.kind == MemberKind::Beam && is_shown(m));
        let line = |(id, member): (&Id, &Member)| {
            let built = self.built().members.get(id)?;
            let ends = member.ends();
            let [lowest, under] = below_line(built, ends)?;
            if top.is_some_and(|top| lowest > top - SAME) {
                return None;
            }
            Some(ObjectLines {
                id: *id,
                lines: vec![part_above(ends, z - under)?],
            })
        };
        let mut all: Vec<ObjectLines> = beams.filter_map(line).collect();
        all.extend(stairs_above(self, z, top));
        all.extend(outlines_above(self.model(), self.built(), z, top));
        all
    }
}

/// The height of the lowest corner of the box around a beam, and how much lower than its line a
/// beam reaches, straight below the line.
fn below_line(beam: &BuiltMember, [a, b]: [[f64; 3]; 2]) -> Option<[f64; 2]> {
    let [low, high] = bounds(&beam.shape.as_ref().as_ref().ok()?.solid)?;
    let run = [b[0] - a[0], b[1] - a[1]];
    let length = run[0] * run[0] + run[1] * run[1];
    let is_upright = length < SAME * SAME;
    let corners = [low[1], high[1]].map(|y| [low[2], high[2]].map(|z| [0.0, y, z]));
    let corners = corners.as_flattened().iter().map(|p| {
        let p = beam.frame.in_model(p.map(|v| v * beam.scale));
        // The end of a sloping beam is not upright, so its corner is not straight below `a`.
        let along = (p[0] - a[0]) * run[0] + (p[1] - a[1]) * run[1];
        let under = if is_upright {
            0.0
        } else {
            p[2] - a[2] - along / length * (b[2] - a[2])
        };
        [p[2], under]
    });
    let [corner, under] = corners.reduce(|a, b| [a[0].min(b[0]), a[1].min(b[1])])?;
    Some([a[2].min(b[2]) + corner - a[2], under])
}

/// The part of a line that is at this height or higher.
fn part_above([a, b]: [[f64; 3]; 2], z: f64) -> Option<Line> {
    let (above, below) = if a[2] >= b[2] { (a, b) } else { (b, a) };
    if above[2] < z - SAME {
        return None;
    }
    if below[2] >= z - SAME {
        return Some(vec![a, b]);
    }
    let t = (z - below[2]) / (above[2] - below[2]);
    let at = [0, 1, 2].map(|i| below[i] + t * (above[i] - below[i]));
    let is_long = (0..3).any(|i| (above[i] - at[i]).abs() > SAME);
    is_long.then(|| vec![at, above])
}
