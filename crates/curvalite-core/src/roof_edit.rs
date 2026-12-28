//! The edits of roofs and roof styles. They are edits like the others, kept apart so that each file stays short.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::model::{Id, Model};
use crate::plan::Point;
use crate::roof::{self, RoofSettings};
use crate::roof_style::RoofStyle;
use crate::slab::Outline;
use crate::{Result, styles};

/// One change to the roofs, or to their styles.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum RoofEdit {
    /// Make a new roof style.
    AddRoofStyle {
        /// The style.
        style: RoofStyle,
    },
    /// Give a roof style another name or other layers, and every roof that has it too.
    ChangeRoofStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: RoofStyle,
    },
    /// Delete a roof style that no roof has.
    DeleteRoofStyle {
        /// Its name.
        name: String,
    },
    /// Draw a roof.
    AddRoof {
        /// Id of the new roof.
        id: Id,
        /// Its boundary.
        outline: Outline,
        /// Settings.
        #[serde(default)]
        settings: RoofSettings,
    },
    /// Draw a roof from flat surfaces, one sloped slab for each face (VisualARQ's Composite roof).
    AddRoofFromSurfaces {
        /// Id of the new roof.
        id: Id,
        /// The corners of each flat face in space.
        faces: Vec<Vec<[f64; 3]>>,
        /// Settings.
        #[serde(default)]
        settings: RoofSettings,
    },
    /// Explode a roof made from surfaces into one roof slab for each face. The roof stays where it is.
    ExplodeRoof {
        /// The roof.
        id: Id,
    },
    /// Change some settings of roofs; the settings that are not named stay.
    ChangeRoofs {
        /// The roofs.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a corner of a roof: the opposite corner stays. A corner of a hole moves alone.
    MoveRoofCorner {
        /// The roof.
        id: Id,
        /// 0 for its outline, then its holes.
        #[serde(default)]
        ring: usize,
        /// Which corner, from 0.
        corner: usize,
        /// Where to.
        to: Point,
    },
    /// Make roofs larger by these areas, where what is left is still a rectangle.
    AddToRoofs {
        /// The roofs.
        ids: Vec<Id>,
        /// The areas.
        areas: Vec<crate::area::Area>,
    },
    /// Take these areas away from roofs, where what is left is still a rectangle.
    SubtractFromRoofs {
        /// The roofs.
        ids: Vec<Id>,
        /// The areas.
        areas: Vec<crate::area::Area>,
    },
    /// Subtract a closed boundary from roofs: what it covers becomes a courtyard, or cuts the outline (VisualARQ's Subtract Boundary).
    SubtractBoundary {
        /// The roofs.
        ids: Vec<Id>,
        /// The corners of the boundary, in plan.
        boundary: Vec<Point>,
    },
    /// Add a closed boundary to roofs: a courtyard that it covers is filled (VisualARQ's Add Boundary).
    AddBoundary {
        /// The roofs.
        ids: Vec<Id>,
        /// The corners of the boundary, in plan.
        boundary: Vec<Point>,
    },
    /// Give a layer of roofs its own thickness.
    SetRoofLayer {
        /// The roofs.
        ids: Vec<Id>,
        /// Which layer, from 0 at the top.
        layer: usize,
        /// The thickness, or nothing for that of the style.
        thickness: Option<f64>,
    },
}

/// Apply an edit that is about roofs or their styles.
pub(crate) fn apply(model: &mut Model, edit: &RoofEdit) -> Result<()> {
    match edit {
        RoofEdit::AddRoofStyle { style } => styles::add(&mut model.roof_styles, style)?,
        RoofEdit::ChangeRoofStyle { name, style } => {
            let Model {
                roofs, roof_styles, ..
            } = model;
            styles::change(roof_styles, roofs.values_mut(), name, style)?;
        }
        RoofEdit::DeleteRoofStyle { name } => {
            styles::delete(&mut model.roof_styles, model.roofs.values(), name)?;
        }
        RoofEdit::AddRoof {
            id,
            outline,
            settings,
        } => roof::add(model, *id, outline, settings)?,
        RoofEdit::AddRoofFromSurfaces {
            id,
            faces,
            settings,
        } => roof::add_faces(model, *id, faces, settings)?,
        RoofEdit::ExplodeRoof { id } => crate::roof_explode::explode(model, *id)?,
        RoofEdit::ChangeRoofs { ids, settings } => {
            for id in ids {
                roof::change(model, *id, settings)?;
            }
        }
        RoofEdit::MoveRoofCorner {
            id,
            ring,
            corner,
            to,
        } => roof::move_corner(model, *id, *ring, *corner, *to)?,
        RoofEdit::AddToRoofs { ids, areas } => {
            for id in ids {
                crate::roof_area::change(model, *id, areas, true)?;
            }
        }
        RoofEdit::SubtractFromRoofs { ids, areas } => {
            for id in ids {
                crate::roof_area::change(model, *id, areas, false)?;
            }
        }
        RoofEdit::SubtractBoundary { ids, boundary } => {
            for id in ids {
                crate::roof_area::boundary(model, *id, boundary, false)?;
            }
        }
        RoofEdit::AddBoundary { ids, boundary } => {
            for id in ids {
                crate::roof_area::boundary(model, *id, boundary, true)?;
            }
        }
        RoofEdit::SetRoofLayer {
            ids,
            layer,
            thickness,
        } => {
            for id in ids {
                roof::set_layer(model, *id, *layer, *thickness)?;
            }
        }
    }
    Ok(())
}
