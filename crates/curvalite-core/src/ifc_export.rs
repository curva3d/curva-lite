//! Export to IFC (`docs/behaviour/33-export.md`). OPO's writer makes the file. The walls, doors and windows are here, and
//! the other objects in `ifc_things`. What the writer cannot take is counted, so that the message can say so.

use std::collections::BTreeSet;
use std::path::Path;

use serde::{Deserialize, Serialize};

use crate::cleanup::{WallLine, clean};
use crate::ifc_doors::{self, kind_name};
use crate::ifc_things::{Gathered, KINDS, gather};
use crate::levels::LevelList;
use crate::model::{DoorKind, Id, Wall};
use crate::opo_ifc::{IfcDoor, IfcWall, Storey};
use crate::rebuild::{Frame, wall_plan};
use crate::session::Session;
use crate::{Error, Result};
use opo_ifc::Info;

/// What to write.
#[derive(Debug, Clone, Default, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct IfcOptions {
    /// The name of the project in the file.
    #[serde(default)]
    pub project: String,
    /// The level to write. Without one, every level.
    #[serde(default)]
    pub level: Option<Id>,
    /// Only these objects, as for `Export Selected`. Without it, everything.
    #[serde(default)]
    pub only: Option<Vec<Id>>,
}

/// What came of it.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct IfcWritten {
    /// The level that the file holds, or how many levels.
    pub storey: String,
    /// Walls written.
    pub walls: usize,
    /// Doors written.
    pub doors: usize,
    /// Windows written.
    pub windows: usize,
    /// The other objects written, such as "2 slabs".
    pub others: Vec<String>,
    /// What is not in the file, each with the reason.
    pub left_out: Vec<String>,
    /// Walls and slabs that are written whole though others cut them in the model.
    pub uncut: usize,
    /// What to tell the user.
    pub message: String,
}

pub(crate) fn count(n: usize, one: &str) -> String {
    format!("{n} {one}{}", if n == 1 { "" } else { "s" })
}

impl IfcWritten {
    /// The message for the command line.
    pub fn sentence(&self) -> String {
        let mut written = vec![
            count(self.walls, "wall"),
            count(self.doors, "door"),
            count(self.windows, "window"),
        ];
        written.extend(self.others.iter().cloned());
        let last = written.pop().unwrap_or_default();
        let of = if self.storey.starts_with(char::is_numeric) {
            "of"
        } else {
            "of the level"
        };
        let mut text = format!(
            "The IFC file was written, {of} {}: {} and {last}.",
            self.storey,
            written.join(", "),
        );
        if self.left_out.is_empty() {
            text.push_str(" Nothing was left out.");
        } else {
            text.push_str(&format!(" Left out: {}.", self.left_out.join("; ")));
        }
        match self.uncut {
            0 => {}
            1 => text.push_str(" 1 object that another cuts in the model is written uncut."),
            n => text.push_str(&format!(
                " {n} objects that cut each other in the model are written uncut."
            )),
        }
        text
    }
}

/// The levels of the file as storeys, from the bottom, and which of them the file has.
pub(crate) struct Storeys {
    /// The elevation of every level, from the bottom.
    all: Vec<f64>,
    /// The one level of the file, or none when it has them all.
    only: Option<usize>,
    /// The storeys of the file.
    list: Vec<Storey>,
}

impl Storeys {
    fn new(levels: &LevelList, chosen: Option<Id>) -> Result<Storeys> {
        let mut places = levels.places();
        places.sort_by(|a, b| a.z.total_cmp(&b.z));
        let names: Vec<_> = levels
            .levels()
            .map(|(_, l)| (l.id, l.name.clone()))
            .collect();
        let only = match chosen {
            Some(id) => {
                let at = places.iter().position(|p| p.id == id);
                Some(at.ok_or_else(|| Error::new("The level is not in the list."))?)
            }
            None => None,
        };
        let storey = |p: &crate::levels::LevelPlace| Storey {
            name: names
                .iter()
                .find(|(id, _)| *id == p.id)
                .map_or_else(String::new, |(_, n)| n.clone()),
            elevation: p.z,
            height: p.height.unwrap_or(3.0),
        };
        let list: Vec<Storey> = match only {
            Some(i) => vec![storey(&places[i])],
            None => places.iter().map(storey).collect(),
        };
        if list.is_empty() {
            return Err(Error::new("There is no level to write."));
        }
        Ok(Storeys {
            all: places.iter().map(|p| p.z).collect(),
            only,
            list,
        })
    }

    /// The storey of the file that something at this height stands on, if the file has it. It is the highest level
    /// that is not above it, and the lowest one for what is below them all.
    pub(crate) fn index_of(&self, z: f64) -> Option<usize> {
        let at = self.all.iter().rposition(|l| *l <= z + 1e-6).unwrap_or(0);
        match self.only {
            Some(only) => (only == at).then_some(0),
            None => Some(at),
        }
    }

    pub(crate) fn elevation(&self, storey: usize) -> f64 {
        self.list[storey].elevation
    }

    fn name(&self) -> String {
        match &self.list[..] {
            [one] => one.name.clone(),
            all => count(all.len(), "level"),
        }
    }
}

impl Session {
    /// Write an IFC file.
    pub fn export_ifc(
        &self,
        levels: &LevelList,
        options: &IfcOptions,
        path: &Path,
    ) -> Result<IfcWritten> {
        let storeys = Storeys::new(levels, options.level)?;
        let wanted = |id: &Id| options.only.as_ref().is_none_or(|all| all.contains(id));
        let mut all = gather(self, &storeys, &wanted);
        let (walls, hosts) = ifc_walls(self, &storeys, &wanted, &mut all)?;
        let hosted = ifc_doors::gather(self, &hosts, &wanted, &mut all);
        let doors = &hosted.made;
        let ifc: Vec<IfcDoor> = doors.iter().map(|(_, d)| d.clone()).collect();
        let name = if options.project.is_empty() {
            "Project"
        } else {
            &options.project
        };
        let written = self
            .engine()
            .write_ifc(&walls, &ifc, &all.things, name, &storeys.list)?;
        std::fs::write(path, &written.text)
            .map_err(|e| Error(format!("The file could not be written: {e}")))?;
        let refused: Vec<usize> = written.refused.iter().map(|(n, _)| *n).collect();
        let made = |kind: DoorKind| {
            let all = doors.iter().enumerate();
            all.filter(|(n, (k, _))| *k == kind && !refused.contains(n))
                .count()
        };
        let mut left_out: Vec<String> = written
            .refused
            .iter()
            .map(|(n, why)| {
                let (kind, door) = &doors[*n];
                let named = door.info.name.as_ref();
                let named = named.map_or(String::new(), |name| format!(" “{name}”"));
                format!("a {}{named}: {why}", kind_name(*kind))
            })
            .collect();
        left_out.extend(hosted.explained(&refused));
        left_out.extend(never_written(self, &wanted));
        let others = others(&all, &written.refused_things);
        for (n, why) in &written.refused_things {
            all.leave(all.owners[*n].0, why.clone());
        }
        left_out.extend(explained(&all));
        let mut result = IfcWritten {
            storey: storeys.name(),
            walls: walls.len(),
            doors: made(DoorKind::Door),
            windows: made(DoorKind::Window),
            others,
            left_out,
            uncut: all.uncut.len(),
            message: String::new(),
        };
        result.message = result.sentence();
        Ok(result)
    }
}

/// A wall of the file, with what its doors and windows need of it.
pub(crate) struct HostWall<'a> {
    pub(crate) wall: &'a Wall,
    /// The ends of its line after the joints.
    pub(crate) ends: [crate::plan::Point; 2],
}

/// The walls of the wanted ones, storey by storey, joined as the model draws them.
fn ifc_walls<'a>(
    session: &'a Session,
    storeys: &Storeys,
    wanted: &impl Fn(&Id) -> bool,
    all: &mut Gathered<'_>,
) -> Result<(Vec<IfcWall>, Vec<HostWall<'a>>)> {
    let drawn: Vec<&Wall> = session
        .model()
        .in_drawing_order()
        .into_iter()
        .filter(|w| wanted(&w.id))
        .collect();
    let (mut walls, mut hosts) = (Vec::new(), Vec::new());
    for wall in &drawn {
        if storeys.index_of(wall.settings.elevation).is_none() {
            all.leave("wall", "on another level than the one of the file");
        }
    }
    for storey in 0..storeys.list.len() {
        let here: Vec<&Wall> = drawn
            .iter()
            .copied()
            .filter(|w| storeys.index_of(w.settings.elevation) == Some(storey))
            .collect();
        let lines = here
            .iter()
            .map(|w| WallLine::new(w))
            .collect::<Result<Vec<_>>>()?;
        let frame = Frame::upright([0.0, 0.0, storeys.elevation(storey)], [1.0, 0.0]);
        for (wall, line) in here.into_iter().zip(clean(&lines)) {
            let s = &wall.settings;
            all.note(wall.id, &wall.fields, !wall.solids.is_empty());
            let built = session.built().walls.get(&wall.id);
            if built.is_some_and(|b| b.shape.as_ref().as_ref().is_ok_and(|s| s.is_cut)) {
                all.uncut.insert(wall.id);
            }
            walls.push(IfcWall {
                plan: wall_plan(wall, &line, &frame, 1.0)?,
                storey,
                info: info_of(&s.name, &s.description, &s.tag, wall.id),
            });
            hosts.push(HostWall {
                wall,
                ends: line.ends,
            });
        }
    }
    Ok((walls, hosts))
}

/// What the file calls an object: its name, description and tag where it has them, and its id as the key, so that its
/// identity stays when others come, go or change places.
pub(crate) fn info_of(name: &str, description: &str, tag: &str, id: Id) -> Info {
    let some = |t: &str| (!t.trim().is_empty()).then(|| t.trim().to_string());
    let mut info = Info::new();
    info.name = some(name);
    info.description = some(description);
    info.tag = some(tag);
    info.key = Some(id.to_string());
    info
}

/// The rooms and the furniture, which no file has yet.
fn never_written(session: &Session, wanted: &impl Fn(&Id) -> bool) -> Vec<String> {
    let model = session.model();
    // Every kind of object that the file does not hold, with its name in the singular and the plural.
    let counts = [
        (
            model.spaces.keys().filter(|id| wanted(id)).count(),
            "space",
            "spaces",
            "rooms wait for OPO (library issue 141)",
        ),
        (
            model.furniture.keys().filter(|id| wanted(id)).count(),
            "piece of furniture",
            "pieces of furniture",
            "OPO's writer takes none",
        ),
        (
            model.tags.keys().filter(|id| wanted(id)).count(),
            "tag",
            "tags",
            "annotations, not building elements",
        ),
        (
            model.sections.keys().filter(|id| wanted(id)).count(),
            "section",
            "sections",
            "cut lines for drawings, not building elements",
        ),
        (
            model.guides.keys().filter(|id| wanted(id)).count(),
            "guide",
            "guides",
            "guide lines, not building elements",
        ),
    ];
    counts
        .into_iter()
        .filter(|(n, ..)| *n > 0)
        .map(|(n, one, many, why)| {
            let what = if n == 1 {
                format!("1 {one}")
            } else {
                format!("{n} {many}")
            };
            format!("{what}: {why}")
        })
        .collect()
}

/// How many objects of each kind are in the file, apart from walls, doors and windows.
fn others(all: &Gathered<'_>, refused: &[(usize, String)]) -> Vec<String> {
    let refused: BTreeSet<Id> = refused.iter().map(|(n, _)| all.owners[*n].1).collect();
    KINDS
        .iter()
        .filter_map(|kind| {
            let of_kind = all
                .owners
                .iter()
                .filter(|(k, id)| k == kind && !refused.contains(id));
            let ids: BTreeSet<Id> = of_kind.map(|(_, id)| *id).collect();
            (!ids.is_empty()).then(|| count(ids.len(), kind))
        })
        .collect()
}

/// What stays out, in words.
fn explained(all: &Gathered<'_>) -> Vec<String> {
    let mut out: Vec<String> = all
        .left
        .iter()
        .map(|((kind, why), n)| format!("{}: {why}", count(*n, kind)))
        .collect();
    if !all.with_fields.is_empty() {
        out.push(format!(
            "the own fields of {}: OPO's writer takes none",
            count(all.with_fields.len(), "object")
        ));
    }
    if !all.with_extras.is_empty() {
        out.push(format!(
            "the added solids and coatings of {}: OPO's writer takes none",
            count(all.with_extras.len(), "object")
        ));
    }
    out
}
