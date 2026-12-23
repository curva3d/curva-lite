//! What a user sees of curtain walls: their shapes, those that an edit changed, and their previews.

use std::collections::BTreeMap;
use std::sync::Arc;

use opo_engine::Part;
use rayon::prelude::*;
use serde::Serialize;

use crate::Result;
use crate::attributes::{Looks, same_looks};
use crate::curtain_wall::CurtainWall;
use crate::curtain_wall_cells::CellBox;
use crate::curtain_wall_corner::{Neighbours, corners, mitre};
use crate::door::Vertical;
use crate::grasshopper::Run;
use crate::hosting;
use crate::model::{Alignment, Id, Model};
use crate::opo::Engine;
use crate::opo_curtain_wall::{CurtainWallPlan, CurtainWallShape};
use crate::plan::{Point, add, distance, dot, flat, left_of, offset, scale};
use crate::preview::{Line, solid_lines};
use crate::rebuild::{Frame, round};
use crate::session::{Changes, PreviewObject, State, WallHandles, enlarge, problem};
use crate::styles::Style;

/// A curtain wall with its shape.
#[derive(Debug, Clone)]
pub struct BuiltCurtainWall {
    /// Where it stands.
    pub frame: Frame,
    /// How many times larger it is than its shape.
    pub scale: f64,
    /// Where its front and its back are, in the frame.
    sides: [f64; 2],
    pub(crate) plan: CurtainWallPlan,
    /// Its lean in degrees, and how far to the side of the frame the line it leans about is.
    lean: [f64; 2],
    /// Its shape, or why it could not be made.
    pub shape: Arc<Result<CurtainWallShape>>,
}

impl BuiltCurtainWall {
    /// Whether the two have the same solids.
    pub fn same_shape(&self, other: &BuiltCurtainWall) -> bool {
        self.scale == other.scale && self.plan == other.plan && self.lean == other.lean
    }

    fn is_same(&self, other: &BuiltCurtainWall) -> bool {
        self.frame == other.frame && self.same_shape(other)
    }

    /// The corners of the box that it fills, in the model.
    pub(crate) fn in_plan(&self) -> [Point; 4] {
        let ([front, back], length) = (self.sides, self.plan.length);
        let corners = [[0.0, front], [length, front], [length, back], [0.0, back]];
        corners.map(|[x, y]| flat(self.frame.in_model([x * self.scale, y * self.scale, 0.0])))
    }

    /// From its front to its back.
    fn thickness(&self) -> f64 {
        (self.sides[1] - self.sides[0]) * self.scale
    }
}

/// How far OPO's line is to the left of the drawn line.
fn aside(wall: &CurtainWall, [front, back]: [f64; 2]) -> f64 {
    let aligned = match wall.settings.alignment {
        Alignment::Left => -back,
        Alignment::Centre => -(front + back) / 2.0,
        Alignment::Right => -front,
    };
    aligned * wall.scale + wall.settings.alignment_offset
}

/// The solids of an upright wall turned about its line, so that its top goes towards its front.
fn leaning(mut shape: CurtainWallShape, [lean, line]: [f64; 2]) -> CurtainWallShape {
    if lean != 0.0 {
        let (sin, cos) = lean.to_radians().sin_cos();
        let turn = [
            [1.0, 0.0, 0.0, 0.0],
            [0.0, cos, -sin, line * (1.0 - cos)],
            [0.0, sin, cos, -line * sin],
        ];
        for part in &mut shape.parts {
            part.body = part.body.transformed(&turn);
        }
    }
    shape
}

/// Make the shapes of the curtain walls of a model. `fast` leaves out the parts of those that take
/// too long to follow the cursor.
pub(crate) fn build(
    engine: &Engine,
    model: &Model,
    old: &BTreeMap<Id, BuiltCurtainWall>,
    fast: bool,
) -> BTreeMap<Id, BuiltCurtainWall> {
    // The post in a corner takes its depth from both sides, at both ends.
    let has_room = |wall: &CurtainWall| {
        if wall.style.grasshopper.is_some() {
            return false;
        }
        let sides = engine.curtain_wall_sides(&wall.style).unwrap_or_default();
        let least = 2.0 * (sides[1] - sides[0]) + wall.style.shortest();
        wall.length() > least * wall.scale
    };
    let corners = corners(&model.curtain_walls, has_room);
    let build = |(id, wall): (&Id, &CurtainWall)| {
        let neighbours = corners.get(id).copied().unwrap_or_default();
        let holes = openings_of(model, id, wall);
        let built = build_one(engine, wall, neighbours, holes, old.get(id), fast);
        (*id, built)
    };
    model.curtain_walls.par_iter().map(build).collect()
}

/// The openings of the doors and windows that lie in a curtain wall, as outlines in its own units: u along its line
/// from its start, v up from the bottom that OPO makes. A door that has no width or height of its own is left out for now.
fn openings_of(model: &Model, id: &Id, wall: &CurtainWall) -> Vec<Vec<[f64; 2]>> {
    let half = wall.style.transom_width / 2.0;
    model
        .doors
        .values()
        .filter_map(|door| {
            let host = door.curtain.as_ref().filter(|h| h.curtain_wall == *id)?;
            let (_, height) = (door.settings.width?, door.settings.height?);
            // The door's edges come from its horizontal alignment, and its bottom from its vertical one.
            let (left, right) = hosting::edges_of(door);
            let (u0, u1) = (
                (host.at + left) / wall.scale,
                (host.at + right) / wall.scale,
            );
            let bottom = match door.settings.vertical_alignment {
                Vertical::Bottom => door.settings.elevation,
                Vertical::Top => door.settings.elevation - height,
            };
            let v = bottom / wall.scale - half;
            let h = height / wall.scale;
            Some(vec![[u0, v], [u1, v], [u1, v + h], [u0, v + h]])
        })
        .collect()
}

fn build_one(
    engine: &Engine,
    wall: &CurtainWall,
    neighbours: Neighbours,
    holes: Vec<Vec<[f64; 2]>>,
    old: Option<&BuiltCurtainWall>,
    fast: bool,
) -> BuiltCurtainWall {
    // A definition has no sides that are known before it runs.
    let made_by_rhino = wall.style.grasshopper.is_some();
    let sides = if made_by_rhino {
        Ok([0.0; 2])
    } else {
        engine.curtain_wall_sides(&wall.style)
    };
    let known = sides.as_ref().copied().unwrap_or_default();
    let (along, left) = (wall.direction(), aside(wall, known));
    let [before, after] = neighbours;
    let [start, end] = if made_by_rhino {
        wall.drawn()
    } else {
        [
            mitre(wall.start, before.unwrap_or(along), along, left),
            mitre(wall.end, along, after.unwrap_or(along), left),
        ]
    };
    let seen = |way| [dot(way, along), dot(way, left_of(along))].map(round);
    let plan = CurtainWallPlan {
        length: round(distance(start, end) / wall.scale),
        height: round(wall.height() / wall.scale),
        neighbours: neighbours.map(|n| n.map(seen)),
        style: wall.style.without_names(),
        cells: wall.cell_shapes.clone(),
        holes,
    };
    let lean = [wall.settings.lean, round(-left / wall.scale)];
    let shape = match (old.filter(|o| o.plan == plan && o.lean == lean), sides) {
        _ if made_by_rhino => Arc::new(Ok(CurtainWallShape::default())),
        (Some(o), _) => o.shape.clone(),
        (None, Err(e)) => Arc::new(Err(e)),
        (None, Ok(_)) if fast && plan.is_slow() => {
            Arc::new(plan.check().map(|()| CurtainWallShape::default()))
        }
        (None, Ok(_)) => Arc::new(engine.curtain_wall_shape(&plan).map(|s| leaning(s, lean))),
    };
    BuiltCurtainWall {
        frame: Frame::upright([start[0], start[1], wall.settings.elevation], along),
        scale: wall.scale,
        sides: known,
        plan,
        lean,
        shape,
    }
}

/// A curtain wall that changed: what to save and what to draw.
#[derive(Debug, Clone, Serialize)]
pub struct ChangedCurtainWall {
    /// What to save.
    pub record: CurtainWall,
    /// Where it stands.
    pub frame: Frame,
    /// False when only its place or its settings changed, so the solids are as they were.
    pub shape_changed: bool,
    /// The solids are this many times larger than `parts` says.
    pub scale: f64,
    /// The solids, in the frame. Empty when they could not be made.
    pub parts: Vec<Part>,
    /// Which of the parts have a material that a cell chose for them.
    pub own_materials: Vec<usize>,
    /// Where each cell is, to find the one that was clicked.
    #[serde(skip)]
    pub cells: Vec<CellBox>,
    /// The length of its line.
    pub length: f64,
    /// Its length times its height.
    pub area: f64,
    /// From its front to its back.
    pub thickness: f64,
    /// The volume of its parts together.
    pub volume: f64,
    /// Control points.
    pub handles: WallHandles,
    /// How its parts look, where that is not as the object itself says.
    #[serde(skip_serializing_if = "Looks::is_empty")]
    pub looks: Looks,
    /// How to run its Grasshopper definition. Rhino makes the shape then, and there are no parts.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<Run>,
}

fn handles(wall: &CurtainWall, built: &BuiltCurtainWall) -> WallHandles {
    let (s, [front, back]) = (&wall.settings, built.sides);
    let left = aside(wall, built.sides) + (front + back) / 2.0 * wall.scale;
    let half = scale(add(wall.start, wall.end), 0.5);
    let m = offset(half, wall.direction(), 0.0, left);
    WallHandles {
        start: [wall.start[0], wall.start[1], s.elevation],
        end: [wall.end[0], wall.end[1], s.elevation],
        top: [m[0], m[1], s.elevation + wall.height()],
        bottom: [m[0], m[1], s.elevation],
        unextend: wall
            .extended
            .as_ref()
            .map(|_| [m[0], m[1], s.elevation + wall.height()]),
    }
}

pub(crate) fn changed_curtain_walls(before: &State, after: &State, out: &mut Changes) {
    for (id, record) in &after.model.curtain_walls {
        let Some(new) = after.built.curtain_walls.get(id) else {
            continue;
        };
        let old = before.built.curtain_walls.get(id);
        let was = before.model.curtain_walls.get(id);
        if old.is_some_and(|o| o.is_same(new)) && was == Some(record) {
            continue;
        }
        let was_style = before.model.curtain_walls.get(id).map(|o| &o.style);
        let looks_same = same_looks(was_style, &record.style);
        let shape = new.shape.as_ref().as_ref();
        let (parts, own_materials) = shape.map_or((Vec::new(), Vec::new()), |s| {
            with_cells(s, &record.cell_materials)
        });
        out.problems.extend(problem(*id, shape.err()));
        let run = record.run();
        let run_changed = was.map(CurtainWall::run) != Some(run.clone());
        out.curtain_walls.push(ChangedCurtainWall {
            record: record.clone(),
            frame: new.frame,
            shape_changed: run_changed
                || !(looks_same && old.is_some_and(|o| o.same_shape(new)))
                || crate::attached::changed(
                    before.model.curtain_walls.get(id).map(|r| &r.solids),
                    &record.solids,
                )
                || was.is_none_or(|w| w.cell_materials != record.cell_materials),
            scale: record.scale,
            parts,
            own_materials,
            cells: shape.map_or_else(|_| Vec::new(), |s| s.cells.clone()),
            length: record.length(),
            area: record.length() * record.height(),
            thickness: new.thickness(),
            volume: record
                .solids
                .volume(shape.map_or(0.0, |s| s.volume * new.scale.powi(3)), None),
            handles: handles(record, new),
            looks: record.style.looks(),
            grasshopper: run,
        });
    }
}

/// The edges of the box that a curtain wall fills.
fn outline(wall: &BuiltCurtainWall) -> Vec<Line> {
    let ([front, back], length) = (wall.sides, wall.plan.length);
    let corners = [[0.0, front], [length, front], [length, back], [0.0, back]];
    let at = |z: f64| corners.map(|[x, y]| [x, y, z]);
    let ring = |z: f64| at(z).into_iter().chain([[0.0, front, z]]).collect();
    let top = wall.plan.height;
    let upright = at(0.0).into_iter().zip(at(top));
    let upright = upright.map(|(low, high)| vec![low, high]);
    upright.chain([ring(0.0), ring(top)]).collect()
}

pub(crate) fn curtain_walls_preview(before: &State, after: &State) -> Vec<PreviewObject> {
    let known = |id: &Id| before.built.curtain_walls.get(id);
    let new = after.built.curtain_walls.iter();
    let changed = new.filter(|(id, w)| !known(id).is_some_and(|o| o.is_same(w)));
    let object = |(id, w): (&Id, &BuiltCurtainWall)| {
        let mut lines = Vec::new();
        if let Ok(shape) = w.shape.as_ref() {
            for part in &shape.parts {
                solid_lines(&part.body, &mut lines, &mut Vec::new());
            }
            if shape.parts.is_empty() {
                lines = outline(w);
            }
        }
        let wall = after.model.curtain_walls.get(id);
        let mut object = PreviewObject {
            id: *id,
            frame: w.frame,
            lines,
            details: Vec::new(),
            length: wall.map(CurtainWall::length),
            space: None,
            labels: Vec::new(),
        };
        enlarge(Some(&mut object), w.scale);
        object
    };
    changed.map(object).collect()
}

/// The parts of a shape, with the materials that cells have of their own.
fn with_cells(
    shape: &CurtainWallShape,
    cells: &[crate::curtain_wall_cells::CellMaterial],
) -> (Vec<Part>, Vec<usize>) {
    let mut parts = shape.parts.to_vec();
    let own = crate::curtain_wall_cells::apply(&mut parts, &shape.cells, cells);
    (parts, own)
}
