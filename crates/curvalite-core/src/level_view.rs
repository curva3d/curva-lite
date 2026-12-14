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
                if next.current == Some(*id) {
                    let mut below = building.levels[..at].iter().rev().map(|l| l.id);
                    next.current = below.find(|l| next.shows(*l));
                }
            }
            ViewEdit::Show { id } => {
                find(list, *id)?;
                next.hidden.retain(|h| h != id);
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
            ViewEdit::ShowAll => {
                next.hidden.clear();
                next.cut = None;
            }
        }
        Ok(next)
    }

    /// The heights that can be seen, from low to high. Everything is hidden when there are none.
    pub fn bands(&self, list: &LevelList) -> Vec<Band> {
        let places = list.places();
        let place = |id: Id| places.iter().find(|p| p.id == id);
        let has_visible = |b: &&Building| b.levels.iter().any(|l| self.shows(l.id));
        if list.buildings.iter().filter(has_visible).count() == 0 {
            return Vec::new();
        }
        let mut gaps = Vec::new();
        // What belongs to which building is not known. So a building that is hidden as a whole
        // must not take away the heights of the others.
        for building in list.buildings.iter().filter(has_visible) {
            let bottoms: Vec<f64> = building
                .levels
                .iter()
                .filter_map(|l| Some(place(l.id)?.z))
                .collect();
            for (i, level) in building.levels.iter().enumerate() {
                if !self.shows(level.id) {
                    let low = if i == 0 {
                        f64::NEG_INFINITY
                    } else {
                        bottoms[i]
                    };
                    gaps.push((low, bottoms.get(i + 1).copied().unwrap_or(f64::INFINITY)));
                }
            }
        }
        if let Some(cut) = self.cut.and_then(place) {
            gaps.push((cut.cut_z, f64::INFINITY));
        }
        between(gaps)
    }

    fn shows(&self, level: Id) -> bool {
        !self.hidden.contains(&level)
    }
}

/// What is left between gaps.
fn between(mut gaps: Vec<(f64, f64)>) -> Vec<Band> {
    gaps.sort_by(|a, b| a.0.total_cmp(&b.0));
    gaps.push((f64::INFINITY, f64::INFINITY));
    let limit = |v: f64| v.is_finite().then_some(v);
    let mut bands = Vec::new();
    let mut from = f64::NEG_INFINITY;
    for (low, high) in gaps {
        if low > from {
            bands.push(Band {
                low: limit(from),
                high: limit(low),
            });
        }
        from = from.max(high);
    }
    bands
}

fn find(list: &LevelList, level: Id) -> Result<(&Building, usize)> {
    let place = |b: &Building| b.levels.iter().position(|l| l.id == level);
    let mut all = list.buildings.iter();
    all.find_map(|b| Some((b, place(b)?)))
        .ok_or_else(|| Error::new("This level is not in the list."))
}
