//! What a user sees of stairs: those that an edit changed, their previews, and what a plan shows of
//! them besides their solids.

use opo_engine::Body;
use serde::Serialize;

use crate::Session;
use crate::attributes::{Looks, same_looks};
use crate::cut::{CutLines, PlanText};
use crate::drawing::ObjectLines;
use crate::model::Id;
use crate::opo::Engine;
use crate::opo_stair::StairPart;
use crate::plan::{Point, cross, distance, dot, flat, sub, unit};
use crate::plan_visibility::PlanVisibility;
use crate::preview::{Line, solid_lines};
use crate::rebuild::{BuiltStair, Frame};
use crate::session::{Changes, PreviewObject, State, enlarge, problem};
use crate::stair::Stair;
use crate::styles::Style;

/// Heights and places closer than this are the same.
const SAME: f64 = 1e-6;

/// The height of the number of a step, in metres. It is the same for every tread, as VisualARQ draws it: the digits
/// are about 120 mm high whatever the tread, the stair width or the dimension style.
const NUMBER_HEIGHT: f64 = 0.12;

/// A stair that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedStair {
    /// What to save.
    pub record: Stair,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solid is as it was.
    pub shape_changed: bool,
    /// The solid is this many times larger than `solid` says.
    pub scale: f64,
    /// The solid, in the frame. `None` when it could not be made.
    pub solid: Option<Body>,
    /// The parts that the solid is joined from, named as OPO names them. Empty when the solid could not be made.
    pub parts: Vec<StairPart>,
    /// Whether its style gives some part a material, so that Rhino draws the parts apart. A stair without one is drawn as
    /// one solid, as before.
    pub split: bool,
    /// The number of its steps.
    pub steps: u32,
    /// The height of one step.
    pub riser: f64,
    /// Its volume.
    pub volume: f64,
    /// Why its steps are not comfortable, when its style wants to say so.
    pub note: Option<String>,
    /// The turning angle of a spiral stair, in degrees.
    pub angle: Option<f64>,
    /// The points a user drags: where it starts, where it turns and where it ends.
    pub points: Vec<[f64; 3]>,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
}

fn is_same(old: &BuiltStair, new: &BuiltStair) -> bool {
    old.frame == new.frame && old.same_shape(new)
}

pub(crate) fn changed_stairs(before: &State, after: &State, out: &mut Changes) {
    for (id, record) in &after.model.stairs {
        let Some(new) = after.built.stairs.get(id) else {
            continue;
        };
        let old = before.built.stairs.get(id);
        if old.is_some_and(|o| is_same(o, new)) && before.model.stairs.get(id) == Some(record) {
            continue;
        }
        let was = before.model.stairs.get(id).map(|o| &o.style);
        let looks_same = same_looks(was, &record.style);
        let shape = new.shape.as_ref().as_ref();
        out.problems.extend(problem(*id, shape.err()));
        out.stairs.push(ChangedStair {
            record: record.clone(),
            frame: new.frame,
            shape_changed: !(looks_same && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.stairs.get(id).map(|r| &r.solids),
                    &record.solids,
                ),
            scale: record.scale,
            solid: shape.ok().map(|s| s.solid.clone()),
            parts: shape.map(|s| s.parts.clone()).unwrap_or_default(),
            split: !record.style.part_materials.is_empty(),
            steps: record.steps(),
            riser: record.riser(),
            volume: record
                .solids
                .volume(shape.map_or(0.0, |s| s.volume * new.scale.powi(3)), None),
            note: record.note(),
            angle: record.angle(),
            points: record.points().unwrap_or_default(),
            looks: record.style.looks(),
        });
    }
}

pub(crate) fn stairs_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let known = |id: &Id| before.built.stairs.get(id);
    let new = after.built.stairs.iter();
    let changed = new.filter(|(id, s)| !known(id).is_some_and(|o| is_same(o, s)));
    let object = |(id, s): (&Id, &BuiltStair)| {
        let mut lines = Vec::new();
        if let Ok(shape) = s.shape.as_ref() {
            solid_lines(&shape.solid, &mut lines, &mut Vec::new());
        }
        let mut object = PreviewObject {
            id: *id,
            frame: s.frame,
            lines,
            details: Vec::new(),
            length: None,
            space: None,
            labels: Vec::new(),
        };
        enlarge(Some(&mut object), s.scale);
        object
    };
    changed.map(object).collect()
}

/// What a level cut at this height shows of the stairs that it goes through.
pub(crate) fn cut_stairs(session: &Session, z: f64) -> Vec<CutLines> {
    let cut = |(id, stair): (&Id, &Stair)| {
        let built = session.built().stairs.get(id)?;
        let up = z - stair.settings.elevation;
        if up <= SAME || up >= stair.settings.height - SAME {
            return None;
        }
        let shown = symbols(session.engine(), built, up)?;
        let mut lines = shown.cut;
        if stair.style.shows_arrow {
            lines.extend(shown.arrow);
        }
        for value in lines.iter_mut().flatten() {
            *value = [value[0] * built.scale, value[1] * built.scale, up];
        }
        let height = NUMBER_HEIGHT * stair.scale;
        let text = |(number, at): (u32, Point)| PlanText {
            text: (i64::from(number) + i64::from(stair.settings.first_step) - 1).to_string(),
            at: built
                .frame
                .in_model([at[0] * built.scale, at[1] * built.scale, up]),
            height,
        };
        let numbers = shown.numbers.into_iter().map(text);
        Some(CutLines {
            id: *id,
            frame: built.frame,
            lines,
            arcs: Vec::new(),
            texts: numbers.filter(|_| stair.style.shows_numbers).collect(),
        })
    };
    let stairs = session.model().stairs.iter();
    stairs.filter_map(cut).collect()
}

/// The edges of the steps above a cut at this height. Stairs that start at `top` or higher are
/// left out.
pub(crate) fn stairs_above(session: &Session, z: f64, top: Option<f64>) -> Vec<ObjectLines> {
    let above = |(id, stair): (&Id, &Stair)| {
        let built = session.built().stairs.get(id)?;
        let foot = stair.settings.elevation;
        let is_shown = match stair.settings.plan_visibility {
            PlanVisibility::Hidden => false,
            // The dashes are the other part of a stair that is cut.
            PlanVisibility::Projection => foot < z - SAME,
            PlanVisibility::Overhead => true,
        };
        if !is_shown {
            return None;
        }
        if top.is_some_and(|top| foot > top - SAME) {
            return None;
        }
        let shown = symbols(session.engine(), built, z - foot)?;
        let edges = shown.above.iter().flat_map(|l| l.windows(2));
        let edges = edges.map(|e| [flat(e[0]), flat(e[1])]).collect();
        let height = stair.settings.height;
        let line = |edge: [Point; 2]| -> Line {
            let edge = edge.map(|p| [p[0] * built.scale, p[1] * built.scale, height]);
            edge.map(|p| built.frame.in_model(p)).to_vec()
        };
        let lines: Vec<Line> = whole(edges).into_iter().map(line).collect();
        (!lines.is_empty()).then_some(ObjectLines { id: *id, lines })
    };
    let stairs = session.model().stairs.iter();
    stairs.filter_map(above).collect()
}

/// What a plan shows of a stair that is cut this far above its foot. Nothing for one that has no
/// shape.
fn symbols(engine: &Engine, stair: &BuiltStair, up: f64) -> Option<crate::opo_stair::StairSymbols> {
    engine
        .stair_symbols(stair.plan.as_ref().ok()?, up / stair.scale)
        .ok()
}

/// The edges without those that come twice, and with those that go on in one line as one. Dashes
/// that start again at each step would not look like a line.
fn whole(edges: Vec<[Point; 2]>) -> Vec<[Point; 2]> {
    let near = |a: Point, b: Point| distance(a, b) < SAME;
    let mut all: Vec<[Point; 2]> = Vec::new();
    for edge in edges {
        let is_known = |e: &[Point; 2]| {
            (near(e[0], edge[0]) && near(e[1], edge[1]))
                || (near(e[0], edge[1]) && near(e[1], edge[0]))
        };
        if !near(edge[0], edge[1]) && !all.iter().any(is_known) {
            all.push(edge);
        }
    }
    let mut at = 0;
    while at < all.len() {
        let Some((other, joined)) =
            (at + 1..all.len()).find_map(|i| Some((i, joined(all[at], all[i])?)))
        else {
            at += 1;
            continue;
        };
        all[at] = joined;
        all.remove(other);
    }
    all
}

/// Two edges as one, when the second goes on where the first ends.
fn joined(a: [Point; 2], b: [Point; 2]) -> Option<[Point; 2]> {
    for (a, b) in [
        (a, b),
        (a, [b[1], b[0]]),
        ([a[1], a[0]], b),
        ([a[1], a[0]], [b[1], b[0]]),
    ] {
        let (d, e) = (unit(sub(a[1], a[0]))?, unit(sub(b[1], b[0]))?);
        if distance(a[1], b[0]) < SAME && cross(d, e).abs() < SAME && dot(d, e) > 0.0 {
            return Some([a[0], b[1]]);
        }
    }
    None
}
