//! The edit tools of walls, curtain walls, beams, railings, doors and windows: flip, split, give another path, fillet,
//! and extend or unextend. Each is in its own module; this one tells them apart.

use serde::{Deserialize, Serialize};

use crate::extend::ExtendSide;
use crate::model::{Id, Model};
use crate::plan::Point;
use crate::{Result, extend, fillet, flip, set_path, split};

/// One edit tool.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum ToolEdit {
    /// Turn objects round: the start becomes the end, and the inside the outside. A door or window turns half round in its place.
    Flip {
        /// The objects.
        ids: Vec<Id>,
    },
    /// Divide a wall, curtain wall, beam or railing at points near its path. The part at the start stays the object; each
    /// other part is a new object with the next of the new ids.
    Split {
        /// The object.
        id: Id,
        /// The points, anywhere: each cuts square to the path where it is nearest.
        at: Vec<Point>,
        /// Ids for the new parts, at least as many as points.
        new_ids: Vec<Id>,
    },
    /// Divide a slab along a line of straight pieces, which goes on straight past its ends. The part on the left of the line stays the slab.
    SplitSlab {
        /// The slab.
        id: Id,
        /// The points of the line, at least two.
        line: Vec<Point>,
        /// The id of the new slab.
        new_id: Id,
    },
    /// Give a layer of walls their own thickness, or that of the style again.
    SetWallLayer {
        /// The walls.
        ids: Vec<Id>,
        /// Which layer, from 0 on the right of the wall.
        layer: usize,
        /// The thickness in metres, or nothing for that of the style.
        thickness: Option<f64>,
    },
    /// Give a wall, curtain wall, beam or railing another path.
    SetPath {
        /// The object.
        id: Id,
        /// The points of the path.
        path: Vec<[f64; 3]>,
    },
    /// Join two objects of one kind at a corner, with a rounded corner of a radius.
    Fillet {
        /// The first object.
        first: Id,
        /// The second.
        second: Id,
        /// A point near the end of the first that is joined.
        near_first: [f64; 3],
        /// The same for the second.
        near_second: [f64; 3],
        /// The radius of the arc. Only 0 can be made for now.
        #[serde(default)]
        radius: f64,
        /// Whether the three become one object. Only railings can be.
        #[serde(default)]
        join: bool,
        /// Whether what goes past the meeting point is cut off. It is also made longer where it falls short.
        #[serde(default = "yes")]
        trim: bool,
    },
    /// Make walls, columns or curtain walls follow the slabs they reach.
    Extend {
        /// The objects.
        ids: Vec<Id>,
        /// Which end.
        #[serde(default)]
        side: ExtendSide,
        /// The slabs.
        #[serde(default)]
        to: Vec<Id>,
        /// Level faces of other things that it reaches, found by the caller.
        #[serde(default)]
        faces: Vec<crate::extend::Face>,
    },
    /// The caller says what the faces of these objects are now: they moved, changed or went. What an extended object reaches
    /// follows. Only faces that were there are replaced; none are added.
    UpdateReach {
        /// The objects that were looked at again.
        objects: Vec<Id>,
        /// Their faces now.
        faces: Vec<crate::extend::Face>,
    },
    /// Let go of the slabs, of all or of the ones named.
    Unextend {
        /// The objects.
        ids: Vec<Id>,
        /// The slabs, or nothing for all.
        #[serde(default)]
        to: Option<Vec<Id>>,
    },
}

fn yes() -> bool {
    true
}

impl ToolEdit {
    /// The ids of the objects that it draws.
    pub(crate) fn new_ids(&self) -> Vec<Id> {
        match self {
            ToolEdit::Split { new_ids, .. } => new_ids.clone(),
            ToolEdit::SplitSlab { new_id, .. } => vec![*new_id],
            _ => Vec::new(),
        }
    }
}

/// Do what a tool says.
pub(crate) fn apply(model: &mut Model, edit: &ToolEdit) -> Result<()> {
    match edit {
        ToolEdit::Flip { ids } => flip::apply(model, ids),
        ToolEdit::Split { id, at, new_ids } => split::apply(model, *id, at, new_ids),
        ToolEdit::SplitSlab { id, line, new_id } => split::apply_slab(model, *id, line, *new_id),
        ToolEdit::SetWallLayer {
            ids,
            layer,
            thickness,
        } => crate::wall_layer::apply(model, ids, *layer, *thickness),
        ToolEdit::SetPath { id, path } => set_path::apply(model, *id, path),
        ToolEdit::Fillet { .. } => fillet::apply(model, edit),
        ToolEdit::Extend { .. } | ToolEdit::Unextend { .. } | ToolEdit::UpdateReach { .. } => {
            extend::apply(model, edit)
        }
    }
}

/// What the user must be told about an edit that is made.
pub(crate) fn notes(model: &Model, edit: &ToolEdit) -> Vec<String> {
    match edit {
        ToolEdit::Split { id, at, .. } => split::notes(model, *id, at),
        ToolEdit::Fillet { .. } => fillet::notes(model, edit),
        ToolEdit::Extend { .. } | ToolEdit::Unextend { .. } => extend::notes(model, edit),
        _ => Vec::new(),
    }
}
