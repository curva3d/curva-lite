//! What one view shows of the levels: which are hidden, which is current, and the heights that are
//! left to see.

use serde::{Deserialize, Serialize};

use crate::levels::{Building, LevelList};
use crate::model::Id;
use crate::{Error, Result};

/// Heights that are closer together than this are the same.
const SAME: f64 = 1e-6;

/// What a view does with the levels. The caller keeps it with the view.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
pub struct LevelView {
    /// The hidden levels. One that is not in the list stays here, so that it is still hidden when
    /// undo brings it back.
    #[serde(default)]
    pub hidden: Vec<Id>,
    /// The current level.
    #[serde(default)]
    pub current: Option<Id>,
    /// The level whose cut plane is on.
    #[serde(default)]
    pub cut: Option<Id>,
    /// Whether the area outside every boundary is hidden.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub environment_hidden: bool,
    /// Whether the view looks up at a ceiling, so that its cut keeps what is above it, up to the next level.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub ceiling: bool,
}

/// A change to what a view shows.
#[derive(Debug, Clone, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum ViewEdit {
    /// Hide a level. When it is current, the nearest visible level below it becomes current.
    Hide {
        /// The level.
        id: Id,
    },
    /// Show a level again.
    Show {
        /// The level.
        id: Id,
    },
    /// Make a level current, and show it and the levels above it in its building.
    MakeCurrent {
        /// The level.
        id: Id,
    },
    /// Show only this level and make it current.
    Isolate {
        /// The level.
        id: Id,
    },
    /// Show every level of a building again.
    ShowBuilding {
        /// The building.
        id: Id,
    },
    /// Show one building and nothing around it: hide the others and the area outside the boundaries.
    IsolateBuilding {
        /// The building. It needs a boundary.
        id: Id,
    },
    /// Hide or show the area outside every boundary.
    Environment {
        /// Whether it is shown.
        shown: bool,
    },
    /// Show everything, without a cut.
    ShowAll,
}

/// Heights that a view shows, from zero in the model. Without a limit it goes on for ever.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Band {
    /// Where it starts.
    pub low: Option<f64>,
    /// Where it ends.
    pub high: Option<f64>,
}

impl Band {
    /// Whether it shows anything that is this low and this high. Something that only touches it is
    /// not in it.
    pub(crate) fn shows(&self, low: f64, high: f64) -> bool {
        self.high.is_none_or(|top| low < top - SAME)
            && self.low.is_none_or(|bottom| high > bottom + SAME)
    }
}

impl LevelView {
    /// Change the view.
    pub fn apply(&self, list: &LevelList, edit: &ViewEdit) -> Result<LevelView> {
        let mut next = self.clone();
        match edit {
            ViewEdit::Hide { id } => {
                let (building, at) = find(list, *id)?;
                if next.shows(*id) {
                    next.hidden.push(*id);
                }
                for inner in building.inside(*id) {
                    if next.shows(inner) {
                        next.hidden.push(inner);
                    }
                }
                if next.current == Some(*id) {
                    let mut below = building.levels[..at].iter().rev().map(|l| l.id);
                    next.current = below.find(|l| next.shows(*l));
                }
            }
            ViewEdit::Show { id } => {
                let (building, _) = find(list, *id)?;
                let inner = building.inside(*id);
                next.hidden.retain(|h| h != id && !inner.contains(h));
            }
            ViewEdit::MakeCurrent { id } => {
                let (building, at) = find(list, *id)?;
                let from_here_up = &building.levels[at..];
                next.hidden
                    .retain(|h| from_here_up.iter().all(|l| l.id != *h));
                next.current = Some(*id);
            }
            ViewEdit::Isolate { id } => {
                find(list, *id)?;
                let all = list.buildings.iter().flat_map(|b| &b.levels);
                next.hidden = all.map(|l| l.id).filter(|l| l != id).collect();
                next.current = Some(*id);
                // The cut of another level could leave nothing of this one.
                next.cut = next.cut.filter(|cut| cut == id);
            }
            ViewEdit::ShowBuilding { id } => {
                let building = list
                    .buildings
                    .iter()
                    .find(|b| b.id == *id)
                    .ok_or_else(|| Error::new("This building is not in the list."))?;
                next.hidden
                    .retain(|h| building.levels.iter().all(|l| l.id != *h));
            }
            ViewEdit::IsolateBuilding { id } => {
                let building = list
                    .buildings
                    .iter()
                    .find(|b| b.id == *id)
                    .ok_or_else(|| Error::new("This building is not in the list."))?;
                if building.boundary.is_none() {
                    return Err(Error::new(
                        "Set a boundary for this building first: isolating a building needs one.",
                    ));
                }
                let others = list
                    .buildings
                    .iter()
                    .filter(|b| b.id != *id)
                    .flat_map(|b| &b.levels);
                next.hidden = others.map(|l| l.id).collect();
                next.environment_hidden = true;
            }
            ViewEdit::Environment { shown } => next.environment_hidden = !shown,
            ViewEdit::ShowAll => {
                next.environment_hidden = false;
                next.hidden.clear();
                next.cut = None;
            }
        }
        Ok(next)
    }

    /// The heights that can be seen, from low to high, whatever the boundaries. Everything is hidden
    /// when there are none.
    pub fn bands(&self, list: &LevelList) -> Vec<Band> {
        crate::level_bands::bands(self, list)
    }

    /// What can be seen place by place, with the boundaries of buildings.
    pub fn pieces(&self, list: &LevelList) -> Vec<crate::level_bands::Piece> {
        crate::level_bands::pieces(self, list)
    }

    fn shows(&self, level: Id) -> bool {
        !self.hidden.contains(&level)
    }
}

fn find(list: &LevelList, level: Id) -> Result<(&Building, usize)> {
    let place = |b: &Building| b.levels.iter().position(|l| l.id == level);
    let mut all = list.buildings.iter();
    all.find_map(|b| Some((b, place(b)?)))
        .ok_or_else(|| Error::new("This level is not in the list."))
}
