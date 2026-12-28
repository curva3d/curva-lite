//! Doors, windows and openings that a floor plan cuts at a height of their own, such as a high window in its middle.

use serde::{Deserialize, Serialize};

use crate::Session;
use crate::cut::{CutLines, enlarged};
use crate::door::Door;
use crate::model::Id;
use crate::opo::DoorShape;
use crate::plan::Point;
use crate::plan_visibility::PlanVisibility;
use crate::preview::{Line, curve_line, solid_lines};
use crate::rebuild::BuiltDoor;

const SAME: f64 = 1e-6;

/// Where a floor plan cuts a door, a window or an opening.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum PlanCut {
    /// At the cut of the level, as everything else.
    #[default]
    Level,
    /// In the middle of its own height.
    Middle,
    /// At a height in the model.
    Height,
}

/// One that is cut at another height than its level. Seen from above, it is the same as one that stands so much
/// higher or lower and is cut with the others.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct OwnCut {
    /// The door, window or opening.
    pub id: Id,
    /// The wall that it is in.
    pub wall: Option<Id>,
    /// How far it has to be moved up to be cut with the others.
    pub shift: f64,
    /// The height of its lower edge.
    pub low: f64,
    /// The corners of its hole where it is cut, at the cut of the level. They can reach out of the wall.
    pub hole: Vec<[f64; 3]>,
    /// Its swing, at the cut of the level.
    pub lines: Vec<Line>,
}

impl Door {
    /// The height where a floor plan cuts it, or `None` for that of the level. `low` is its lower edge.
    fn own_cut(&self, low: f64) -> Option<f64> {
        if self.settings.plan_visibility == PlanVisibility::Hidden {
            return None;
        }
        let height = self.size().1;
        match self.settings.plan_cut {
            PlanCut::Level => None,
            PlanCut::Middle => Some(low + height / 2.0),
            PlanCut::Height => Some(self.settings.plan_cut_height)
                .filter(|at| low + SAME < *at && *at < low + height - SAME),
        }
    }
}

impl Session {
    /// What a floor plan cuts at a height of its own, of a level from `low` to `top` with its cut at `z`.
    pub fn own_cuts(&self, z: f64, low: Option<f64>, top: Option<f64>) -> Vec<OwnCut> {
        let is_on_level =
            |at: f64| low.is_none_or(|l| at > l - SAME) && top.is_none_or(|t| at < t - SAME);
        let own = |(id, built): (&Id, &BuiltDoor)| {
            let door = self.model().doors.get(id)?;
            let low = built.frame.origin[2];
            let at = door.own_cut(low).filter(|at| is_on_level(*at))?;
            let shape = built.shape.as_ref().ok()?;
            let place = |line: Line| -> Line {
                let line = line.iter().map(|p| built.frame.in_model(*p));
                line.map(|[x, y, _]| [x, y, z]).collect()
            };
            let swing = enlarged(shape.swing.iter().map(curve_line).collect(), built.scale);
            let hole = hole_at(shape, (at - low) / built.scale);
            Some(OwnCut {
                id: *id,
                wall: door.host.as_ref().map(|h| h.wall),
                shift: z - at,
                low,
                hole: place(enlarged(vec![hole], built.scale).remove(0)),
                lines: swing.into_iter().map(place).collect(),
            })
        };
        self.built().doors.iter().filter_map(own).collect()
    }

    /// The lines of `cut_lines` for a floor plan of which `own` are cut elsewhere: those are left out, and the lines
    /// between the layers of their walls stop at their holes.
    pub fn plan_lines(&self, z: f64, own: &[OwnCut]) -> Vec<CutLines> {
        let mut all = self.cut_lines(z);
        all.retain(|c| own.iter().all(|o| o.id != c.id));
        for cut in &mut all {
            for hole in own.iter().filter(|o| o.wall == Some(cut.id)) {
                let corners: Vec<Point> = hole
                    .hole
                    .iter()
                    .map(|p| cut.frame.see([p[0], p[1]], 1.0))
                    .collect();
                let lines = std::mem::take(&mut cut.lines);
                cut.lines = lines.iter().flat_map(|l| outside(l, &corners)).collect();
            }
        }
        // A curved wall has its layers as arcs, not lines: it stays in the plan with those.
        all.retain(|c| !c.lines.is_empty() || !c.arcs.is_empty() || !c.texts.is_empty());
        all
    }
}

/// The corners of the hole of a door at a height of its own, as a rectangle around everything that is there.
fn hole_at(shape: &DoorShape, height: f64) -> Line {
    let Some(body) = &shape.opening else {
        return Vec::new();
    };
    let mut edges = Vec::new();
    solid_lines(body, &mut edges, &mut Vec::new());
    let crossings = edges.iter().flat_map(|e| e.windows(2)).filter_map(|e| {
        let (a, b) = (e[0][2] - height, e[1][2] - height);
        let t = ((a < 0.0) != (b < 0.0)).then(|| a / (a - b))?;
        Some([0, 1].map(|i| e[0][i] + t * (e[1][i] - e[0][i])))
    });
    let around = crossings.fold(None, |box_: Option<[Point; 2]>, p| {
        let [low, high] = box_.unwrap_or([p, p]);
        Some([
            [low[0].min(p[0]), low[1].min(p[1])],
            [high[0].max(p[0]), high[1].max(p[1])],
        ])
    });
    around.map_or_else(Vec::new, |[a, b]| {
        vec![
            [a[0], a[1], height],
            [b[0], a[1], height],
            [b[0], b[1], height],
            [a[0], b[1], height],
        ]
    })
}

/// The parts of a level line that are not in a convex area.
fn outside(line: &Line, corners: &[Point]) -> Vec<Line> {
    if corners.len() < 3 {
        return vec![line.clone()];
    }
    let cross = |a: Point, b: Point, p: Point| {
        (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])
    };
    let turn = cross(corners[0], corners[1], corners[2]).signum();
    let mut left: Vec<Line> = Vec::new();
    let mut add = |a: [f64; 3], b: [f64; 3]| match left.last_mut() {
        Some(last) if last.last() == Some(&a) => last.push(b),
        _ => left.push(vec![a, b]),
    };
    for ends in line.windows(2) {
        let (a, b) = (ends[0], ends[1]);
        let at = |t: f64| [0, 1, 2].map(|i| a[i] + t * (b[i] - a[i]));
        let (mut from, mut to) = (0.0_f64, 1.0_f64);
        for i in 0..corners.len() {
            let (p, q) = (corners[i], corners[(i + 1) % corners.len()]);
            let inside = |v: [f64; 3]| turn * cross(p, q, [v[0], v[1]]);
            let (start, end) = (inside(a), inside(b));
            if start < 0.0 && end < 0.0 {
                to = -1.0;
            } else if start < 0.0 {
                from = from.max(start / (start - end));
            } else if end < 0.0 {
                to = to.min(start / (start - end));
            }
        }
        if to <= from {
            add(a, b);
            continue;
        }
        if from > SAME {
            add(a, at(from));
        }
        if to < 1.0 - SAME {
            add(at(to), b);
        }
    }
    left
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_line_stops_at_a_hole_and_goes_on_behind_it() {
        let hole = [[1.0, -1.0], [2.0, -1.0], [2.0, 1.0], [1.0, 1.0]];
        let line = vec![[0.0, 0.0, 5.0], [3.0, 0.0, 5.0]];
        let expected = vec![
            vec![[0.0, 0.0, 5.0], [1.0, 0.0, 5.0]],
            vec![[2.0, 0.0, 5.0], [3.0, 0.0, 5.0]],
        ];
        assert_eq!(outside(&line, &hole), expected);
        let mut other_way = hole;
        other_way.reverse();
        assert_eq!(outside(&line, &other_way), expected);
        let beside = vec![[0.0, 3.0, 5.0], [3.0, 3.0, 5.0], [3.0, 4.0, 5.0]];
        assert_eq!(outside(&beside, &hole), vec![beside.clone()]);
        let within = vec![[1.2, 0.0, 5.0], [1.8, 0.0, 5.0]];
        assert!(outside(&within, &hole).is_empty());
    }
}
