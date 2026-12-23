//! The top of a wall that reaches sloped slabs, or slabs that are only over a part of it, as description 47 tells: it
//! follows the underside of what is over it, keeps its own height elsewhere, and steps upright at the edge of a slab.
//! The wall is made as high as its highest point, and what is above the underside or its own height is taken away.

use std::collections::BTreeMap;

use opo_engine::Body;
use opo_model::Lod;
use serde_json::json;

use crate::area::{self, Area};
use crate::model::{Id, Model, Wall};
use crate::opo::{Engine, SlabPlan, map};
use crate::plan::{Point, add, distance, left_of, nearest_on_segment, scale, sub, unit};
use crate::rebuild::Frame;
use crate::slab::{Slab, SlabAlignment};
use crate::slab_hole::faces_at;
use crate::slab_slope::{EdgeCut, SlabSlope};
use crate::styles::LayerKind;

/// Points closer to each other than this are the same.
const SAME: f64 = 1e-6;
/// How thick the solids are that take the top of a wall away, in metres.
const ABOVE: f64 = 50.0;

/// What the top of a wall meets.
#[derive(Debug, Default)]
pub(crate) struct Over<'a> {
    /// The slabs that are over any part of it.
    pub slabs: Vec<&'a Slab>,
    /// Whether some part of it has none of them over it.
    pub is_open: bool,
    /// The highest point of their undersides over it.
    pub highest: f64,
    /// The lowest one.
    pub lowest: f64,
}

fn covers(slab: &Slab, p: Point) -> bool {
    slab.pieces().any(|piece| {
        let near = |ring: &Vec<Point>| {
            area::edges(ring).any(|[a, b]| nearest_on_segment(p, a, b).1 <= SAME)
        };
        (near(&piece.boundary) || area::contains(&piece.boundary, p))
            && !piece.holes.iter().any(|h| !near(h) && area::contains(h, p))
    })
}

/// Where a segment goes over an edge of a slab, as parts of its length.
fn crossings(a: Point, b: Point, slab: &Slab, found: &mut Vec<f64>) {
    let d = sub(b, a);
    for [p, q] in slab.rings().flat_map(|r| area::edges(r)) {
        let e = sub(q, p);
        let turn = d[0] * e[1] - d[1] * e[0];
        if turn.abs() < SAME {
            continue;
        }
        let w = sub(p, a);
        let t = (w[0] * e[1] - w[1] * e[0]) / turn;
        let u = (w[0] * d[1] - w[1] * d[0]) / turn;
        if (0.0..=1.0).contains(&t) && (0.0..=1.0).contains(&u) {
            found.push(t);
        }
    }
}

/// The slabs that are over a wall and above its bottom. It is looked at along both faces and the middle.
pub(crate) fn over<'a>(
    slabs: impl Iterator<Item = &'a Slab>,
    [start, end]: [Point; 2],
    half: f64,
    bottom: f64,
) -> Over<'a> {
    let slabs: Vec<&Slab> = slabs.collect();
    let along = unit(sub(end, start)).unwrap_or([1.0, 0.0]);
    let aside = left_of(along);
    let mut all = Over {
        highest: f64::NEG_INFINITY,
        lowest: f64::INFINITY,
        ..Over::default()
    };
    let mut used = vec![false; slabs.len()];
    for side in [-half, 0.0, half] {
        let [a, b] = [start, end].map(|p| add(p, scale(aside, side)));
        let mut at = vec![0.0, 1.0];
        slabs.iter().for_each(|s| crossings(a, b, s, &mut at));
        at.sort_by(f64::total_cmp);
        at.dedup_by(|x, y| (*x - *y).abs() * distance(a, b) < SAME);
        for stretch in at.windows(2) {
            let point = |t: f64| add(a, scale(sub(b, a), t));
            let middle = point((stretch[0] + stretch[1]) / 2.0);
            // Of the slabs over it here, the lowest one counts.
            let mut lowest: Option<(usize, [f64; 2])> = None;
            for (i, slab) in slabs.iter().enumerate() {
                if !covers(slab, middle) {
                    continue;
                }
                let ends = [stretch[0], stretch[1]].map(|t| faces_at(slab, point(t)).0);
                let down = ends[0].min(ends[1]);
                // One whose underside goes down to the bottom of the wall there is not above it.
                if down > bottom + SAME && lowest.is_none_or(|(_, o)| down < o[0].min(o[1])) {
                    lowest = Some((i, ends));
                }
            }
            if let Some((i, ends)) = lowest {
                used[i] = true;
                all.highest = all.highest.max(ends[0].max(ends[1]));
                all.lowest = all.lowest.min(ends[0].min(ends[1]));
            }
            all.is_open |= lowest.is_none();
        }
    }
    all.slabs = slabs
        .into_iter()
        .zip(used)
        .filter_map(|(s, used)| used.then_some(s))
        .collect();
    all
}

impl Over<'_> {
    /// Whether the top is more than one level face: then something has to be taken away from the wall.
    pub fn is_stepped(&self, own_top: f64) -> bool {
        let sloped = self.slabs.iter().any(|s| s.settings.slope.is_some());
        let level_apart = self.highest - self.lowest > SAME;
        let partly = self.is_open && (self.highest - own_top).abs() > SAME;
        !self.slabs.is_empty() && (sloped || level_apart || partly)
    }

    /// How high the wall has to be made.
    pub fn top(&self, own_top: f64) -> f64 {
        match (self.slabs.is_empty(), self.is_open) {
            (true, _) => own_top,
            (false, true) => self.highest.max(own_top),
            (false, false) => self.highest,
        }
    }
}

/// For a wall whose top is more than one level face: what is over it, and its own top.
fn stepped<'a>(wall: &Wall, slabs: &'a BTreeMap<Id, Slab>) -> Option<(Over<'a>, f64)> {
    let x = wall.extended.as_ref().filter(|x| x.follows)?;
    // Its own height, not the one it has now.
    let own = x
        .own_height
        .or_else(|| Some(wall.style().ok()?.height * wall.scale))?;
    let own_top = x.own_elevation + own;
    let over = over(
        x.top.iter().filter_map(|id| slabs.get(id)),
        [wall.start, wall.end],
        wall.thickness().ok()? / 2.0,
        wall.settings.elevation,
    );
    over.is_stepped(own_top).then_some((over, own_top))
}

/// Whether the top of a wall is more than one level face.
pub(crate) fn is_stepped(wall: &Wall, slabs: &BTreeMap<Id, Slab>) -> bool {
    stepped(wall, slabs).is_some()
}

impl Engine {
    /// The solids to take from a wall with a stepped top, in its frame.
    pub(crate) fn wall_top_cutters(&self, model: &Model, wall: &Wall, frame: &Frame) -> Vec<Body> {
        if (wall.scale - 1.0).abs() > SAME {
            return Vec::new();
        }
        let Some((over, own_top)) = stepped(wall, &model.slabs) else {
            return Vec::new();
        };
        let see = |p: Point| frame.see(p, 1.0);
        let bottom = frame.origin[2];
        let mut all = Vec::new();
        for slab in &over.slabs {
            let pieces: Vec<Area> = slab.pieces().map(|a| a.mapped(see)).collect();
            let slope = slab.settings.slope.map(|s| {
                let [o, to] = [[0.0, 0.0], s.uphill()].map(see);
                let direction = (to[1] - o[1]).atan2(to[0] - o[0]).to_degrees();
                SlabSlope {
                    direction,
                    edge: EdgeCut::Plumb,
                    ..s
                }
            });
            // The lowest point of its underside.
            let corners = slab.pieces().flat_map(|a| a.boundary.iter().copied());
            let low = corners
                .map(|p| faces_at(slab, p).0)
                .fold(f64::INFINITY, f64::min);
            all.extend(self.above(pieces, slope, low - bottom));
        }
        if over.is_open {
            all.extend(self.above(open_part(&over, wall, frame), None, own_top - bottom));
        }
        all
    }

    /// Thick solids over some areas, from a face at this height, which slopes as given.
    fn above(&self, pieces: Vec<Area>, slope: Option<SlabSlope>, from: f64) -> Vec<Body> {
        let plan = SlabPlan {
            pieces,
            layers: vec![(ABOVE, LayerKind::Core)],
            alignment: SlabAlignment::Bottom,
            is_split: false,
            slope,
            near: Default::default(),
            roofs: Vec::new(),
        };
        let Ok((object, values)) = self.slab_object(&plan, from) else {
            return Vec::new();
        };
        let made = plan.pieces.iter().filter_map(|piece| {
            let slots = map([
                ("boundary", json!(piece.boundary)),
                ("holes", json!(piece.holes)),
            ]);
            let made = object.evaluate(&self.library, &values, &slots, None).ok()?;
            Some(made.model(Lod::Low).ok()?.into_iter().next()?.body)
        });
        made.collect()
    }
}

/// The plan around a wall that none of the slabs over it covers, in its frame.
fn open_part(over: &Over, wall: &Wall, frame: &Frame) -> Vec<Area> {
    let reach = wall.thickness().unwrap_or(1.0) * 2.0;
    let along = unit(sub(wall.end, wall.start)).unwrap_or([1.0, 0.0]);
    let aside = scale(left_of(along), reach);
    let from = sub(wall.start, scale(along, reach));
    let to = add(wall.end, scale(along, reach));
    let around = Area {
        boundary: vec![
            sub(from, aside),
            sub(to, aside),
            add(to, aside),
            add(from, aside),
        ],
        holes: Vec::new(),
    };
    let mut left = vec![around];
    for slab in &over.slabs {
        let taken: Vec<Area> = slab.pieces().cloned().collect();
        left = area::minus(&left, &taken, 1.0).pieces;
    }
    left.iter()
        .map(|a| a.mapped(|p| frame.see(p, 1.0)))
        .collect()
}
