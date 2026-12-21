//! How large the hole of a door, window or opening is: the area it shows in the properties and the volume it takes out
//! of its wall. Both are shown only; nothing can be typed there.

use crate::hole;
use crate::model::Door;

impl Door {
    /// The area of the hole seen from the front, in square metres: that of its shape, or width times height.
    pub fn hole_area(&self) -> f64 {
        match self.outline() {
            Some(shape) => hole::area(&shape).abs(),
            None => {
                let (width, height) = self.size();
                width * height
            }
        }
    }

    /// The volume it takes out of its wall, in cubic metres: its area as deep as its cut depth, or as the wall is
    /// thick. Nothing for one that is in no wall.
    pub fn hole_volume(&self, wall: Option<f64>) -> f64 {
        let depth = self
            .settings
            .cut_depth
            .map_or(wall, |own| wall.map(|w| own.min(w)));
        depth.map_or(0.0, |d| self.hole_area() * d)
    }
}
