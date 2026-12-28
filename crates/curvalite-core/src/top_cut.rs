//! A sloped top: the plane that cuts the top of an object which reaches a sloped thing, such as a stair. The object
//! goes up to the highest height of the plane over its footprint, and its solid is cut down to the plane.

use opo_engine::Body;
use serde::{Deserialize, Serialize};

use crate::stair_layout::Underside;

/// A plane that cuts a top, as a height over a point of plan.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct TopCut {
    /// Where the plane starts, in plan.
    pub origin: [f64; 2],
    /// The direction in which it rises, in plan.
    pub way: [f64; 2],
    /// Its height at the origin.
    pub at: f64,
    /// How much it rises for each metre along the way.
    pub slope: f64,
}

impl TopCut {
    /// Its height over a point of plan.
    pub fn height(&self, p: [f64; 2]) -> f64 {
        let d = [p[0] - self.origin[0], p[1] - self.origin[1]];
        self.at + self.slope * (d[0] * self.way[0] + d[1] * self.way[1])
    }

    /// The same plane for a model that is this many times larger.
    pub fn enlarged(&self, factor: f64) -> TopCut {
        TopCut {
            origin: self.origin.map(|v| v * factor),
            at: self.at * factor,
            ..*self
        }
    }

    /// The plane of a stair's underside.
    pub fn of(under: &Underside) -> TopCut {
        TopCut {
            origin: under.origin,
            way: under.way,
            at: under.at,
            slope: under.slope,
        }
    }
}

/// How far a cutter reaches on each side of the line it cuts, in metres.
const MARGIN: f64 = 1.0;
/// How high a cutter reaches over the plane, in metres: more than any object is high.
const REACH: f64 = 20.0;

/// The solid above the plane, over the line that an object stands on and a margin on each side, in world
/// coordinates. The object's solid is cut by it.
pub fn cutter(cut: &TopCut, line: [[f64; 2]; 2]) -> Body {
    let [start, end] = line;
    let d = unit([end[0] - start[0], end[1] - start[1]]);
    let n = [-d[1], d[0]];
    let corner = |base: [f64; 2], along: f64, across: f64| {
        [
            base[0] + d[0] * along + n[0] * across,
            base[1] + d[1] * along + n[1] * across,
        ]
    };
    let w = 1.0;
    let plan = [
        corner(start, -MARGIN, -w),
        corner(end, MARGIN, -w),
        corner(end, MARGIN, w),
        corner(start, -MARGIN, w),
    ];
    // A loft's sections run counter-clockwise seen along it, so from above, where it goes up, they go clockwise.
    let mut floor: Vec<[f64; 3]> = plan.iter().map(|p| [p[0], p[1], cut.height(*p)]).collect();
    floor.reverse();
    let roof: Vec<[f64; 3]> = floor.iter().map(|p| [p[0], p[1], p[2] + REACH]).collect();
    Body::Loft {
        sections: vec![floor, roof],
    }
}

fn unit(v: [f64; 2]) -> [f64; 2] {
    let length = v[0].hypot(v[1]);
    if length < 1e-12 {
        [1.0, 0.0]
    } else {
        [v[0] / length, v[1] / length]
    }
}
