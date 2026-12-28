//! What a floor plan shows besides the cut solids: the lines between the layers of walls, the swing
//! of doors, and the arrow and the step numbers of stairs.

use serde::Serialize;

use crate::Session;
use crate::layers::{arcs_without_openings, without_openings};
use crate::model::{Id, Model};
use crate::opo::WallShape;
use crate::preview::{Line, curve_line};
use crate::rebuild::{Built, Frame};
use crate::stair_view::cut_stairs;

/// The lines of one object that is cut.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct CutLines {
    /// The object.
    pub id: Id,
    /// Where it stands.
    pub frame: Frame,
    /// The lines, in the frame, at the height of the cut.
    pub lines: Vec<Line>,
    /// The arcs of a curved wall's layers, in the frame, at the height of the cut.
    #[serde(default)]
    pub arcs: Vec<[[f64; 3]; 3]>,
    /// The numbers of the steps of a stair.
    pub texts: Vec<PlanText>,
}

/// A text in a plan, level and centred on its place.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct PlanText {
    /// The text.
    pub text: String,
    /// Its place, in the model.
    pub at: [f64; 3],
    /// The height of its letters.
    pub height: f64,
}

impl Session {
    /// The lines to draw where a level plane cuts the model at this height.
    pub fn cut_lines(&self, z: f64) -> Vec<CutLines> {
        let mut all = walls(self.model(), self.built(), z);
        all.extend(doors(self.model(), self.built(), z));
        all.extend(cut_stairs(self, z));
        all.retain(|c| !c.lines.is_empty() || !c.arcs.is_empty());
        all
    }
}

fn walls(model: &Model, built: &Built, z: f64) -> Vec<CutLines> {
    let cut = |(id, wall): (&Id, &crate::rebuild::BuiltWall)| {
        let height = model.walls.get(id)?.height().ok()?;
        let up = z - wall.frame.origin[2];
        let shape = wall.shape.as_ref().as_ref().ok()?;
        (0.0 < up && up < height).then(|| CutLines {
            id: *id,
            frame: wall.frame,
            lines: enlarged(layer_lines(shape, up / wall.scale), wall.scale),
            arcs: layer_arcs(shape, up / wall.scale),
            texts: Vec::new(),
        })
    };
    built.walls.iter().filter_map(cut).collect()
}

fn layer_lines(wall: &WallShape, height: f64) -> Vec<Line> {
    let lines = wall.layer_lines_at(height);
    without_openings(lines, &wall.holes)
}

fn layer_arcs(wall: &WallShape, height: f64) -> Vec<[[f64; 3]; 3]> {
    let arcs = wall.layer_arcs_at(height);
    arcs_without_openings(arcs, &wall.holes)
}

fn doors(model: &Model, built: &Built, z: f64) -> Vec<CutLines> {
    let cut = |(id, door): (&Id, &crate::rebuild::BuiltDoor)| {
        // What lies in a slab or a slope has its swing there, not in the plan.
        let lies = |d: &&crate::model::Door| d.slab.is_some() || d.roof.is_some();
        let height = model.doors.get(id).filter(|d| !lies(d))?.size().1;
        let up = z - door.frame.origin[2];
        let shape = door.shape.as_ref().ok()?;
        let swing = || shape.swing.iter().map(curve_line).collect();
        (0.0 < up && up < height).then(|| CutLines {
            id: *id,
            frame: door.frame,
            lines: enlarged(at_height(swing(), up / door.scale), door.scale),
            arcs: Vec::new(),
            texts: Vec::new(),
        })
    };
    built.doors.iter().filter_map(cut).collect()
}

fn at_height(mut lines: Vec<Line>, height: f64) -> Vec<Line> {
    lines.iter_mut().flatten().for_each(|p| p[2] = height);
    lines
}

pub(crate) fn enlarged(mut lines: Vec<Line>, by: f64) -> Vec<Line> {
    for value in lines.iter_mut().flatten().flatten() {
        *value *= by;
    }
    lines
}
