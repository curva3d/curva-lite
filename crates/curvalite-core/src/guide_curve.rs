//! Guides along curves. A curved guide keeps the points of its curve, close enough together to look smooth; a straight guide has
//! none and is saved as before.

use crate::guide::Guide;
use crate::model::check_place_at;
use crate::plan::{Point, distance, nearest_on_segment, sub, unit};
use crate::{Error, Result};

/// What is said when the end of a curved guide is dragged.
pub(crate) const CURVED_END: &str = "The end of a curved guide cannot be moved on its own, because the guide would lose its shape. Move or copy the whole guide.";

/// The most points of one curved guide.
const MOST: usize = 5_000;

impl Guide {
    /// Whether it follows a curve and not a straight line.
    pub fn is_curved(&self) -> bool {
        self.path.len() > 2
    }

    /// The points of its line from start to end, in the model.
    pub fn line(&self) -> Vec<Point> {
        if self.is_curved() {
            self.path.clone()
        } else {
            vec![self.start, self.end]
        }
    }

    /// Whether the points of a curved guide can be used.
    pub(crate) fn check_path(&self) -> Result<()> {
        if self.path.is_empty() {
            return Ok(());
        }
        if self.path.len() < 3 || self.path.len() > MOST {
            return Err(Error::new(
                "The curve of the guide has too few or too many points.",
            ));
        }
        check_place_at(self.scale, self.path.as_flattened())?;
        let ends = [
            (self.path[0], self.start),
            (self.path[self.path.len() - 1], self.end),
        ];
        if ends
            .iter()
            .any(|(a, b)| distance(*a, *b) > 1e-9 * self.scale.max(1.0))
        {
            return Err(Error::new(
                "The curve of the guide does not start and end where the guide does.",
            ));
        }
        Ok(())
    }

    /// How far a point is from its line, and where along the line it is nearest: its distance from the start.
    pub fn nearest(&self, p: Point) -> (f64, f64) {
        let line = self.line();
        let mut best = (f64::INFINITY, 0.0);
        let mut before = 0.0;
        for pair in line.windows(2) {
            let (t, away) = nearest_on_segment(p, pair[0], pair[1]);
            let length = distance(pair[0], pair[1]);
            if away < best.0 {
                best = (away, before + t * length);
            }
            before += length;
        }
        best
    }

    /// The way its line runs at its start and at its end, as unit vectors from start to end.
    pub fn tangents(&self) -> (Point, Point) {
        let line = self.line();
        let (first, last) = (line[0], line[line.len() - 1]);
        let way = unit(sub(last, first)).unwrap_or([1.0, 0.0]);
        let start = line.windows(2).find_map(|p| unit(sub(p[1], p[0])));
        let end = line.windows(2).rev().find_map(|p| unit(sub(p[1], p[0])));
        (start.unwrap_or(way), end.unwrap_or(way))
    }
}

impl Guide {
    /// How long its line is, along its curve.
    pub fn length(&self) -> f64 {
        self.line().windows(2).map(|p| distance(p[0], p[1])).sum()
    }

    /// Whether its curve comes back to where it started, as a circle does.
    pub fn is_closed(&self) -> bool {
        self.is_curved() && distance(self.start, self.end) < 1e-9 * self.scale.max(1.0)
    }
}
