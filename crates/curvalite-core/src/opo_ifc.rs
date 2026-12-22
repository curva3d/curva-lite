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
use crate::opo_window::window_values;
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
            match self.evaluate_hosted(&door.values, &hosts[door.wall], &context) {
                Ok(evaluated) => objects.push((n, door, evaluated)),
                Err(e) => refused.push((n, e.0)),
            }
        }
        let placed: Vec<Hosted> = objects
            .iter()
            .map(|(_, d, e)| Hosted {
                info: d.info.clone(),
                placement: Placement {
                    object: e,
                    wall: d.wall,
                    at: d.at,
                    height: d.height,
                    offset: 0.0,
                    width: None,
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
            Made::Slab(plan, piece) => {
                self.evaluate_slab_piece(plan.alignment, &plan.layers, 0.0, piece)
            }
            Made::Roof(plan) => self.evaluate_roof(plan),
            Made::Member(plan) => self.evaluate_member(plan),
            Made::Stair(plan) => self.evaluate_stair(plan, context),
            Made::Railing(plan) => self.evaluate_railing(plan),
            Made::CurtainWall(plan) => self.evaluate_curtain_wall(plan),
        }
    }

    /// A door or window made for the wall that it stands in, as that wall says it provides.
    fn evaluate_hosted(
        &self,
        door: &DoorValues,
        host: &Map<String, Json>,
        context: &Context,
    ) -> Result<Evaluated<'_>> {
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
                match door.mirrored {
                    Mirrored::No => None,
                    Mirrored::Along => values.insert("flip".into(), json!({ "x": "right" })),
                    Mirrored::Across => values.insert("flip".into(), json!({ "y": "back" })),
                };
                self.door
                    .evaluate_in(&self.library, &values, &none, Some(host), context)?
            }
            (DoorKind::Window, Some(plan)) => {
                let values = window_values(&plan.style, door.width, door.height);
                check_limits(&self.window, &values)?;
                self.window
                    .evaluate_in(&self.library, &values, &none, Some(host), context)?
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
