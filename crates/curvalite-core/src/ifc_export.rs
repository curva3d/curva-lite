//! Export to IFC, first part: the walls, doors and windows of one storey (`docs/behaviour/33-export.md`).
//! OPO's writer makes the file. What it cannot write yet is counted, so that the message can say so.

use std::path::Path;

use serde::{Deserialize, Serialize};

use crate::cleanup::{WallLine, clean};
use crate::hosting::middle_of_opening;
use crate::levels::{Level, LevelList};
use crate::model::{DoorKind, Id, Model};
use crate::opo::WallPlan;
use crate::opo_ifc::{IfcDoor, Storey};
use crate::plan::{dot, offset, sub, unit};
use crate::profile::MemberKind;
use crate::rebuild::{Frame, wall_plan};
use crate::session::Session;
use crate::{Error, Result};

/// What to write.
#[derive(Debug, Clone, Default, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct IfcOptions {
    /// The name of the project in the file.
    #[serde(default)]
    pub project: String,
    /// The level to write. Without one, the lowest level that has walls.
    #[serde(default)]
    pub level: Option<Id>,
    /// Only these objects, as for `Export Selected`. Without it, everything.
    #[serde(default)]
    pub only: Option<Vec<Id>>,
}

/// What came of it.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct IfcWritten {
    /// The level that the file holds.
    pub storey: String,
    /// Walls written.
    pub walls: usize,
    /// Doors written.
    pub doors: usize,
    /// Windows written.
    pub windows: usize,
    /// What is not in the file, each with the reason.
    pub left_out: Vec<String>,
    /// What to tell the user.
    pub message: String,
}

impl IfcWritten {
    /// The message for the command line.
    pub fn sentence(&self) -> String {
        let count = |n: usize, one: &str| format!("{n} {one}{}", if n == 1 { "" } else { "s" });
        let mut text = format!(
            "{} written, of the level {}: {}, {} and {}.",
            "The IFC file was",
            self.storey,
            count(self.walls, "wall"),
            count(self.doors, "door"),
            count(self.windows, "window"),
        );
        if self.left_out.is_empty() {
            text.push_str(" Nothing was left out.");
        } else {
            text.push_str(&format!(" Left out: {}.", self.left_out.join("; ")));
        }
        text
    }
}

impl Session {
    /// Write an IFC file of one storey.
    pub fn export_ifc(
        &self,
        levels: &LevelList,
        options: &IfcOptions,
        path: &Path,
    ) -> Result<IfcWritten> {
        let model = self.model();
        let places = levels.places();
        let chosen = pick_level(levels, model, options)?;
        let place = places
            .iter()
            .find(|p| p.id == chosen.id)
            .ok_or_else(|| Error::new("The level is not in the list."))?;
        let storey = Storey {
            name: chosen.name.clone(),
            elevation: place.z,
            height: place.height.unwrap_or(3.0),
        };
        let wanted = |id: &Id| options.only.as_ref().is_none_or(|all| all.contains(id));
        let on_storey = |elevation: f64| {
            levels
                .place_of(elevation)
                .is_some_and(|p| p.id == chosen.id)
        };
        let walls: Vec<_> = model
            .in_drawing_order()
            .into_iter()
            .filter(|w| wanted(&w.id) && on_storey(w.settings.elevation))
            .collect();
        let lines = walls
            .iter()
            .map(|w| WallLine::new(w))
            .collect::<Result<Vec<_>>>()?;
        let cleaned = clean(&lines);
        let frame = Frame::upright([0.0, 0.0, place.z], [1.0, 0.0]);
        let plans = walls
            .iter()
            .zip(&cleaned)
            .map(|(w, line)| wall_plan(w, line, &frame, 1.0))
            .collect::<Result<Vec<WallPlan>>>()?;
        let (mut doors, mut left_out) = (Vec::new(), Vec::new());
        let mut kinds = Vec::new();
        for door in model.doors.values().filter(|d| wanted(&d.id)) {
            let wall = door
                .host
                .as_ref()
                .and_then(|h| walls.iter().position(|w| w.id == h.wall));
            let Some(i) = wall else {
                kinds.push(door.kind);
                continue;
            };
            let (along, up) = middle_of_opening(door);
            let at_wall = door.host.as_ref().map_or(0.0, |h| h.at) + along;
            let point = offset(walls[i].start, walls[i].direction(), at_wall, 0.0);
            let path = cleaned[i].ends;
            let direction = unit(sub(path[1], path[0])).unwrap_or(walls[i].direction());
            doors.push((
                door.kind,
                IfcDoor {
                    values: crate::rebuild::door_values(door, walls[i].thickness().ok()),
                    wall: i,
                    at: dot(sub(point, path[0]), direction),
                    height: door.point[2] + up - walls[i].settings.elevation,
                },
            ));
        }
        let ifc: Vec<IfcDoor> = doors.iter().map(|(_, d)| d.clone()).collect();
        let name = if options.project.is_empty() {
            "Project"
        } else {
            &options.project
        };
        let written = self.engine().write_ifc(&plans, &ifc, name, &storey)?;
        std::fs::write(path, &written.text)
            .map_err(|e| Error(format!("The file could not be written: {e}")))?;
        let refused: Vec<usize> = written.refused.iter().map(|(n, _)| *n).collect();
        let count = |kind: DoorKind| {
            doors
                .iter()
                .enumerate()
                .filter(|(n, (k, _))| *k == kind && !refused.contains(n))
                .count()
        };
        for (n, why) in &written.refused {
            left_out.push(format!("a {}: {why}", kind_name(doors[*n].0)));
        }
        left_out.extend(unwritten(model, &wanted, &on_storey, &kinds));
        let mut result = IfcWritten {
            storey: storey.name,
            walls: walls.len(),
            doors: count(DoorKind::Door),
            windows: count(DoorKind::Window),
            left_out,
            message: String::new(),
        };
        result.message = result.sentence();
        Ok(result)
    }
}

fn kind_name(kind: DoorKind) -> &'static str {
    match kind {
        DoorKind::Door => "door",
        DoorKind::Opening => "opening",
        DoorKind::Window => "window",
    }
}

/// The level to write: the one asked for, or the lowest that has walls.
fn pick_level<'a>(levels: &'a LevelList, model: &Model, options: &IfcOptions) -> Result<&'a Level> {
    let all: Vec<&Level> = levels.levels().map(|(_, l)| l).collect();
    if let Some(id) = options.level {
        return all
            .into_iter()
            .find(|l| l.id == id)
            .ok_or_else(|| Error::new("The level is not in the list."));
    }
    let places = levels.places();
    let mut with_walls: Vec<_> = places
        .iter()
        .filter(|p| {
            model.walls.values().any(|w| {
                levels
                    .place_of(w.settings.elevation)
                    .is_some_and(|q| q.id == p.id)
            })
        })
        .collect();
    with_walls.sort_by(|a, b| a.z.total_cmp(&b.z));
    let first = with_walls.first().copied().or(places.first());
    first
        .and_then(|p| all.into_iter().find(|l| l.id == p.id))
        .ok_or_else(|| Error::new("There is no level to write."))
}

/// What the file does not have, in words.
fn unwritten(
    model: &Model,
    wanted: &impl Fn(&Id) -> bool,
    on_storey: &impl Fn(f64) -> bool,
    free: &[DoorKind],
) -> Vec<String> {
    let mut out = Vec::new();
    let mut say = |n: usize, one: &str, why: &str| {
        if n > 0 {
            out.push(format!("{n} {one}{}: {why}", if n == 1 { "" } else { "s" }));
        }
    };
    let other_walls = model
        .walls
        .values()
        .filter(|w| wanted(&w.id) && !on_storey(w.settings.elevation))
        .count();
    say(
        other_walls,
        "wall",
        "on another level, as a file has one level for now",
    );
    let free_of = |kind: DoorKind| free.iter().filter(|k| **k == kind).count();
    say(
        free_of(DoorKind::Door),
        "door",
        "free, or in a wall of another level",
    );
    say(
        free_of(DoorKind::Window),
        "window",
        "free, or in a wall of another level",
    );
    say(
        free_of(DoorKind::Opening),
        "opening",
        "openings are not written yet",
    );
    let members = |kind: MemberKind| {
        model
            .members
            .values()
            .filter(|m| wanted(&m.id) && m.kind == kind)
            .count()
    };
    say(
        model.slabs.keys().filter(|id| wanted(id)).count(),
        "slab",
        "OPO's writer takes only walls and what is in them",
    );
    say(
        model.roofs.keys().filter(|id| wanted(id)).count(),
        "roof",
        "OPO's writer takes only walls and what is in them",
    );
    say(
        members(MemberKind::Column),
        "column",
        "OPO's writer takes only walls and what is in them",
    );
    say(
        members(MemberKind::Beam),
        "beam",
        "OPO's writer takes only walls and what is in them",
    );
    say(
        model.stairs.keys().filter(|id| wanted(id)).count(),
        "stair",
        "OPO's writer takes only walls and what is in them",
    );
    say(
        model.railings.keys().filter(|id| wanted(id)).count(),
        "railing",
        "OPO's writer takes only walls and what is in them",
    );
    say(
        model.curtain_walls.keys().filter(|id| wanted(id)).count(),
        "curtain wall",
        "OPO's writer takes only walls and what is in them",
    );
    say(
        model.spaces.keys().filter(|id| wanted(id)).count(),
        "space",
        "rooms wait for OPO (library issue 141)",
    );
    out
}
