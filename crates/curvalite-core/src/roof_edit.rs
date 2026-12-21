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
    /// Change some settings of roofs; the settings that are not named stay.
    ChangeRoofs {
        /// The roofs.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag a corner of a roof: the opposite corner stays.
    MoveRoofCorner {
        /// The roof.
        id: Id,
        /// Which corner, from 0.
        corner: usize,
        /// Where to.
        to: Point,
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
        RoofEdit::ChangeRoofs { ids, settings } => {
            for id in ids {
                roof::change(model, *id, settings)?;
            }
        }
        RoofEdit::MoveRoofCorner { id, corner, to } => roof::move_corner(model, *id, *corner, *to)?,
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
