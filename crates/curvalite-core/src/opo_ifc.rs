//! OPO's IFC writer: walls, and the doors and windows in them, of one storey.

use opo_engine::{Context, Evaluated, Placement};
use opo_model::Lod;
use serde_json::{Map, Value as Json, json};

use crate::model::DoorKind;
use crate::opo::{DoorValues, Engine, Mirrored, WallPlan, check_limits, map};
use crate::opo_window::window_values;
use crate::{Error, Result};

/// The storey of a file: IFC has one for each file, as OPO writes it.
#[derive(Debug, Clone, PartialEq)]
pub struct Storey {
    /// Its name.
    pub name: String,
    /// Its elevation, from zero in the model.
    pub elevation: f64,
    /// Its height, up to the next level.
    pub height: f64,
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
}

/// What was written, and what could not be.
#[derive(Debug, Clone, PartialEq)]
pub struct Written {
    /// The file.
    pub text: String,
    /// Doors and windows that OPO could not make, with the reason. They are not in the file.
    pub refused: Vec<(usize, String)>,
}

impl Engine {
    /// An IFC 4.3 file of these walls with the doors and windows in them, on one storey.
    pub fn write_ifc(
        &self,
        walls: &[WallPlan],
        doors: &[IfcDoor],
        project: &str,
        storey: &Storey,
    ) -> Result<Written> {
        let context = Context {
            level_elevation: storey.elevation,
            level_height: storey.height,
            ..Context::default()
        };
        let made = walls
            .iter()
            .map(|w| self.evaluate_wall_in(w, &context))
            .collect::<Result<Vec<_>>>()?;
        let hosts = made
            .iter()
            .map(Evaluated::provides)
            .collect::<std::result::Result<Vec<_>, _>>()?;
        let (mut objects, mut refused) = (Vec::new(), Vec::new());
        for (n, door) in doors.iter().enumerate() {
            match self.evaluate_hosted(&door.values, &hosts[door.wall], &context) {
                Ok(evaluated) => objects.push((n, door, evaluated)),
                Err(e) => refused.push((n, e.0)),
            }
        }
        let placed: Vec<Placement> = objects
            .iter()
            .map(|(_, d, e)| Placement {
                object: e,
                wall: d.wall,
                at: d.at,
                height: d.height,
                offset: 0.0,
                width: None,
            })
            .collect();
        let options = opo_ifc::Options {
            project: project.into(),
            storey: storey.name.clone(),
            context,
            lod: Lod::High,
            seed: project.into(),
            timestamp: String::new(),
            ..opo_ifc::Options::default()
        };
        let walls: Vec<&Evaluated> = made.iter().collect();
        let text = opo_ifc::write(&walls, &placed, &options)
            .map_err(|e| Error(format!("The IFC file could not be made: {e}")))?;
        Ok(Written { text, refused })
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
