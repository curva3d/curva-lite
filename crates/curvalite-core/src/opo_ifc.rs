//! OPO's IFC writer: the walls with the doors and windows in them, and the objects that stand on their own.

use crate::join::gave_up;
use opo_engine::{Context, Evaluated, Placement};
use opo_ifc::{Free, Hosted, Info, Wall};
use opo_model::Lod;
use serde_json::{Map, Value as Json, json};

use crate::area::Area;
use crate::model::DoorKind;
use crate::opo::{DoorValues, Engine, Mirrored, SlabPlan, WallPlan, check_limits, map};
use crate::opo_curtain_wall::CurtainWallPlan;
use crate::opo_profile::MemberPlan;
use crate::opo_railing::RailingPlan;
use crate::opo_roof::RoofPlan;
use crate::opo_stair::StairPlan;
use crate::{Error, Result};

/// A storey of a file.
#[derive(Debug, Clone, PartialEq)]
pub struct Storey {
    /// Its name.
    pub name: String,
    /// Its elevation, from zero in the model.
    pub elevation: f64,
    /// Its height, up to the next level.
    pub height: f64,
}

impl Storey {
    fn context(&self) -> Context {
        Context {
            level_elevation: self.elevation,
            level_height: self.height,
            ..Context::default()
        }
    }
}

/// A wall of the file.
#[derive(Debug, Clone, PartialEq)]
pub struct IfcWall {
    /// What it is made of, seen from the floor of its storey.
    pub plan: WallPlan,
    /// Which storey it stands on.
    pub storey: usize,
    /// Its name, description and tag, and the key that keeps its identity.
    pub info: Info,
}

/// A door or a window in a wall of the file.
#[derive(Debug, Clone, PartialEq)]
pub struct IfcDoor {
    /// What it is made of.
    pub values: DoorValues,
    /// Which of the walls of the file it is in.
    pub wall: usize,
    /// Its insertion point along the middle line of that wall.
    pub at: f64,
    /// How far above the bottom of that wall its own bottom is.
    pub height: f64,
    /// How far its own y = 0 lies from the middle line of that wall, to the left of the line.
    pub across: f64,
    /// Whether it is turned half a turn against the wall, as the model draws one that opens to the other side.
    pub turned: bool,
    /// Its name, description and tag, and the key that keeps its identity.
    pub info: Info,
}

/// What OPO object stands on its own, as Curva Lite makes it in its own frame.
#[derive(Debug, Clone)]
pub(crate) enum Made<'a> {
    /// One piece of a slab.
    Slab(&'a SlabPlan, &'a Area),
    /// A roof.
    Roof(&'a RoofPlan),
    /// A column or a beam.
    Member(&'a MemberPlan),
    /// A stair.
    Stair(&'a StairPlan),
    /// A railing.
    Railing(&'a RailingPlan),
    /// A curtain wall of one grid.
    CurtainWall(&'a CurtainWallPlan),
}

/// An object that stands on its own, and where.
#[derive(Debug, Clone)]
pub(crate) struct IfcThing<'a> {
    pub(crate) made: Made<'a>,
    /// Where its own origin is in plan.
    pub(crate) at: [f64; 2],
    /// How far it is turned, in degrees counter-clockwise.
    pub(crate) rotation: f64,
    /// Its origin above the floor of its storey.
    pub(crate) height: f64,
    pub(crate) storey: usize,
    pub(crate) info: Info,
}

/// What was written, and what could not be.
#[derive(Debug, Clone, PartialEq)]
pub struct Written {
    /// The file.
    pub text: String,
    /// Doors and windows that OPO could not make, with the reason. They are not in the file.
    pub refused: Vec<(usize, String)>,
    /// The same for the objects that stand on their own.
    pub refused_things: Vec<(usize, String)>,
}

impl Engine {
    /// An IFC 4.3 file of these walls, doors, windows and objects.
    pub(crate) fn write_ifc(
        &self,
        walls: &[IfcWall],
        doors: &[IfcDoor],
        things: &[IfcThing<'_>],
        project: &str,
        storeys: &[Storey],
    ) -> Result<Written> {
        let made = walls
            .iter()
            .map(|w| self.evaluate_wall_in(&w.plan, &storeys[w.storey].context()))
            .collect::<Result<Vec<_>>>()?;
        // The writer below joins the walls of each storey itself, with no way to stop it.
        for (s, storey) in storeys.iter().enumerate() {
            let here: Vec<_> = walls
                .iter()
                .filter(|w| w.storey == s)
                .map(|w| w.plan.clone())
                .collect();
            match self.join(&here, &[], &storey.context()) {
                Err(e) if gave_up(&e) => {
                    return Err(Error::new(format!(
                        "The IFC file cannot be written: how the walls of a storey meet could not be worked out. {e}"
                    )));
                }
                made => made.map(|_| ())?,
            }
        }
        let hosts = made
            .iter()
            .map(Evaluated::provides)
            .collect::<std::result::Result<Vec<_>, _>>()?;
        let (mut objects, mut refused) = (Vec::new(), Vec::new());
        for (n, door) in doors.iter().enumerate() {
            let context = storeys[walls[door.wall].storey].context();
            match self.evaluate_seated(door, &hosts[door.wall], &context) {
                Ok((evaluated, offset)) => objects.push((n, door, evaluated, offset)),
                Err(e) => refused.push((n, e.0)),
            }
        }
        let placed: Vec<Hosted> = objects
            .iter()
            .map(|(_, d, e, offset)| Hosted {
                info: d.info.clone(),
                placement: {
                    // Placement is non-exhaustive, so it is made by its constructor and then given its height and offset.
                    let mut placed = Placement::new(e, d.wall, d.at);
                    placed.height = d.height;
                    placed.offset = *offset;
                    placed
                },
            })
            .collect();
        let (mut alone, mut refused_things) = (Vec::new(), Vec::new());
        for (n, thing) in things.iter().enumerate() {
            let context = storeys[thing.storey].context();
            match self.evaluate_thing(&thing.made, &context) {
                Ok(evaluated) => alone.push((thing, evaluated)),
                Err(e) => refused_things.push((n, e.0)),
            }
        }
        let free: Vec<Free> = alone
            .iter()
            .map(|(t, e)| Free {
                object: e,
                at: t.at,
                rotation: t.rotation,
                height: t.height,
                storey: t.storey,
                info: t.info.clone(),
            })
            .collect();
        let solid_walls: Vec<Wall> = made
            .iter()
            .zip(walls)
            .map(|(object, wall)| Wall {
                object,
                storey: wall.storey,
                info: wall.info.clone(),
            })
            .collect();
        let options = options(project, storeys);
        let text = opo_ifc::write_all(&solid_walls, &placed, &free, &options)
            .map_err(|e| Error(format!("The IFC file could not be made: {e}")))?;
        Ok(Written {
            text,
            refused,
            refused_things,
        })
    }

    fn evaluate_thing(&self, made: &Made<'_>, context: &Context) -> Result<Evaluated<'_>> {
        match made {
            Made::Slab(plan, piece) => self.evaluate_plan_piece(plan, piece),
            Made::Roof(plan) => self.evaluate_roof(plan),
            Made::Member(plan) => self.evaluate_member(plan),
            Made::Stair(plan) => self.evaluate_stair(plan, context),
            Made::Railing(plan) => self.evaluate_railing(plan),
            Made::CurtainWall(plan) => self.evaluate_curtain_wall(plan),
        }
    }

    /// A door or window, and how far to move it from where OPO seats its kind to where the model has it.
    fn evaluate_seated(
        &self,
        door: &IfcDoor,
        host: &Map<String, Json>,
        context: &Context,
    ) -> Result<(Evaluated<'_>, f64)> {
        let first = self.evaluate_hosted(door, host, context)?;
        let offset = door.across - first.seat(host);
        // A window is told where the faces are, as the model tells it. The hole of a door is as deep as the wall that it is
        // told of, around its own middle: one that is moved is told of a wall thick enough for the hole to go through, and
        // keeps the frame as deep as it was.
        let thickness = host.get("thickness").and_then(Json::as_f64);
        let Some(t) =
            thickness.filter(|_| door.values.kind == DoorKind::Door && offset.abs() > 1e-9)
        else {
            return Ok((first, offset));
        };
        let mut moved = door.clone();
        if let Some(plan) = &mut moved.values.plan {
            plan.frame_depth.get_or_insert(t);
        }
        let mut told = host.clone();
        told.insert("thickness".into(), json!(t + 2.0 * offset.abs()));
        Ok((self.evaluate_hosted(&moved, &told, context)?, offset))
    }

    /// A door or window made for the wall that it stands in, as that wall says it provides.
    fn evaluate_hosted(
        &self,
        placed: &IfcDoor,
        host: &Map<String, Json>,
        context: &Context,
    ) -> Result<Evaluated<'_>> {
        let door = &placed.values;
        let none = Map::new();
        let made = match (door.kind, &door.window) {
            (DoorKind::Door, _) => {
                let mut values = map([
                    ("nominal_reference", json!("opening")),
                    ("nominal_width", json!(door.width)),
                    ("nominal_height", json!(door.height)),
                ]);
                // The sizes of the frame, the stop, the leaf and the handle are those of its style.
                let plan = door.plan.clone();
                let plan =
                    plan.unwrap_or_else(|| crate::door_style::starting_door_styles()[0].plan());
                values.extend(crate::opo::door_plan_values(&plan));
                check_limits(&self.door, &values)?;
                values.insert("opening_angle".into(), json!(door.angle));
                // Half a turn is both flips, so it undoes the one of a mirror image and adds the other.
                let along = (door.mirrored == Mirrored::Along) != placed.turned;
                let across = (door.mirrored == Mirrored::Across) != placed.turned;
                flip(&mut values, along, across);
                self.door
                    .evaluate_in(&self.library, &values, &none, Some(host), context)?
            }
            // OPO's window cannot be turned round. One that is turned keeps its place when it is told of the faces the
            // other way round, and then opens to the other side, which the message says.
            (DoorKind::Window, Some(plan)) if placed.turned => {
                let mut plan = plan.clone();
                if let Some([near, far]) = plan.faces {
                    plan.faces = Some([far, near]);
                }
                plan.turned = false;
                self.evaluate_window(door.width, door.height, &plan)?
            }
            (DoorKind::Window, Some(plan)) => {
                self.evaluate_window(door.width, door.height, plan)?
            }
            (DoorKind::Window, None) => return Err(Error::new("The window has no style.")),
            (DoorKind::Opening, _) => return Err(Error::new("An opening is not written yet.")),
        };
        crate::opo::check(
            if door.kind == DoorKind::Door {
                &self.door
            } else {
                &self.window
            },
            &made,
        )?;
        Ok(made)
    }
}

/// Mirror a door or window along its wall, across it, or both.
fn flip(values: &mut Map<String, Json>, along: bool, across: bool) {
    let mut flips = Map::new();
    if along {
        flips.insert("x".into(), json!("right"));
    }
    if across {
        flips.insert("y".into(), json!("back"));
    }
    if !flips.is_empty() {
        values.insert("flip".into(), Json::Object(flips));
    }
}

fn options(project: &str, storeys: &[Storey]) -> opo_ifc::Options {
    opo_ifc::Options {
        project: project.into(),
        storeys: storeys
            .iter()
            .map(|s| opo_ifc::Storey {
                name: s.name.clone(),
                elevation: s.elevation,
            })
            .collect(),
        lod: Lod::High,
        seed: project.into(),
        timestamp: String::new(),
        ..opo_ifc::Options::default()
    }
}
