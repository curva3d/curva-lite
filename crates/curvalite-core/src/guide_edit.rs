//! The edits of guides. They are edits like the others, kept apart only so that each file stays
//! short.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::Transform;
use crate::guide::GuideStyle;
use crate::levels::LevelList;
use crate::model::{End, Id};
use crate::plan::Point;

/// One change to the guides, or to what lies on them.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum GuideEdit {
    /// Make a new guide style.
    AddGuideStyle {
        /// The style.
        style: GuideStyle,
    },
    /// Give a guide style another name or other values, and every guide that has it too.
    ChangeGuideStyle {
        /// The name it has.
        name: String,
        /// What it becomes.
        style: GuideStyle,
    },
    /// Delete a guide style that no guide has.
    DeleteGuideStyle {
        /// Its name.
        name: String,
    },
    /// Draw a guide. Without a name it gets the first free label of 1, 2, 3.
    AddGuide {
        /// Id of the new guide.
        id: Id,
        /// Start of its line.
        start: Point,
        /// End of its line.
        end: Point,
        /// The points of its line when it is curved, from start to end, which then are the ends of this list. Empty for a straight guide.
        #[serde(default)]
        path: Vec<Point>,
        /// The levels, to know how far up and down it reaches.
        #[serde(default)]
        levels: Option<LevelList>,
        /// The settings that are not the starting ones.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Draw a grid of guides between two corners: first the columns, which run along y, then the
    /// rows. Their labels count on from the first of each in the direction between the corners.
    AddGuideGrid {
        /// One id for each column and then each row.
        ids: Vec<Id>,
        /// The first corner.
        from: Point,
        /// The other corner.
        to: Point,
        /// How many rows.
        rows: u32,
        /// How many columns.
        columns: u32,
        /// The label of the first row.
        first_row: String,
        /// The label of the first column.
        first_column: String,
        /// The levels, to know how far up and down they reach.
        #[serde(default)]
        levels: Option<LevelList>,
        /// The settings that are not the starting ones, for all of them.
        #[serde(default)]
        settings: Map<String, Json>,
    },
    /// Change some settings of guides; the settings that are not named stay.
    ChangeGuides {
        /// The guides.
        ids: Vec<Id>,
        /// The settings to change.
        settings: Map<String, Json>,
    },
    /// Drag an end of a guide. Nothing moves with it.
    MoveGuideEnd {
        /// The guide.
        id: Id,
        /// Which end.
        end: End,
        /// Where to.
        to: Point,
    },
    /// Drag the arrow at the top of a guide.
    MoveGuideTop {
        /// The guide.
        id: Id,
        /// The new top elevation.
        z: f64,
    },
    /// Drag the arrow at the bottom of a guide.
    MoveGuideBottom {
        /// The guide.
        id: Id,
        /// The new bottom elevation.
        z: f64,
    },
    /// Transform objects, as `Transform` does, and with the guides among them also what lies on
    /// them: moved, or stretched when only an end or an edge lies on one.
    MoveWithGuides {
        /// The objects.
        ids: Vec<Id>,
        /// How.
        by: Transform,
        /// Objects that were let go from their guides.
        #[serde(default)]
        free: Vec<Id>,
    },
}
