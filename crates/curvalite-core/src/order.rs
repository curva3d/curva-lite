//! The order in which walls were drawn. It decides which wall runs through where walls cross.

use std::collections::BTreeSet;

use crate::model::{Id, Model, Wall};

impl Model {
    /// The walls as they were drawn, the first one first. Where walls cross, the earlier one
    /// runs through.
    pub fn in_drawing_order(&self) -> Vec<&Wall> {
        let mut walls: Vec<&Wall> = self.walls.values().collect();
        walls.sort_by_key(|w| (w.order, w.id));
        walls
    }

    /// Add a wall that was drawn after all others.
    pub fn draw(&mut self, mut wall: Wall) {
        wall.order = self.last_order(&BTreeSet::new()).saturating_add(1);
        self.walls.insert(wall.id, wall);
    }

    /// Make copies later than all other walls. They keep the order of their originals, so the
    /// same wall runs through among the copies. `copies` are pairs of the id of an original,
    /// which can be in another file, and the id of its copy, which still has the original's
    /// order. Copies of one original are in the order they have here.
    pub(crate) fn draw_last(&mut self, copies: &[(Id, Id)]) {
        let last = self.last_order(&copies.iter().map(|c| c.1).collect());
        let mut walls: Vec<(u64, Id, Id)> = copies
            .iter()
            .filter_map(|(old, new)| Some((self.walls.get(new)?.order, *old, *new)))
            .collect();
        walls.sort_by_key(|w| (w.0, w.1));
        for (order, (_, _, new)) in (last.saturating_add(1)..).zip(walls) {
            if let Some(wall) = self.walls.get_mut(&new) {
                wall.order = order;
            }
        }
    }

    /// The highest order of the walls that are not in `except`.
    fn last_order(&self, except: &BTreeSet<Id>) -> u64 {
        let others = self.walls.values().filter(|w| !except.contains(&w.id));
        others.map(|w| w.order).max().unwrap_or(0)
    }
}
