//! The lines between the layers of a wall, as OPO gives them. They lie on top of the wall, which
//! is one solid.

use opo_engine::{Body, Loop, Profile};

use crate::plan::{Point, cross, flat, nearest_on_segment, sub, unit};
use crate::preview::{Line, solid_lines};

/// OPO makes layers a hundredth of a millimetre too long where walls meet. Lines that are no
/// further apart than this are the same one.
const SAME: f64 = 2e-5;
/// How much the ends of two such lines can differ: more, where walls meet at a sharp angle.
const SAME_END: f64 = 1e-3;

/// The two ends of an edge and a point between them. For a curve that is not straight, the
/// middle point is off the chord, so its chord does not cover edges on the chord's line.
type Segment = [Point; 3];

/// The edges of layers that are not edges of the wall too, at a height.
pub fn layer_lines(layers: &[(Profile, Option<String>)], wall: &Body, height: f64) -> Vec<Line> {
    if layers.len() < 2 {
        return Vec::new();
    }
    let (mut outline, mut edges) = (Vec::new(), Vec::new());
    body_edges(wall, &mut outline);
    for (area, _) in layers {
        area_edges(area, &mut edges);
    }
    let mut lines: Vec<Segment> = Vec::new();
    for edge in edges {
        if !outline.iter().chain(&lines).any(|l| covers(l, &edge)) {
            // A shorter one can have come first, where a layer ends at a joint.
            let place = lines.iter().position(|l| covers(&edge, l));
            lines.retain(|l| !covers(&edge, l));
            lines.insert(place.unwrap_or(lines.len()), edge);
        }
    }
    let at = |p: Point| [p[0], p[1], height];
    lines.iter().map(|l| vec![at(l[0]), at(l[1])]).collect()
}

/// Whether the second segment lies on the first one.
fn covers(line: &Segment, edge: &Segment) -> bool {
    // An arc covers what lies on it, from any sampling of it, not what lies on its chord.
    if let Some(arc) = curve_of(line) {
        return edge.iter().all(|p| arc.nearest(*p).1 <= SAME_END);
    }
    let Some(direction) = unit(sub(line[1], line[0])) else {
        return false;
    };
    edge.iter().all(|p| {
        cross(direction, sub(*p, line[0])).abs() <= SAME
            && nearest_on_segment(*p, line[0], line[1]).1 <= SAME_END
    })
}

/// The arc through an edge's ends and its middle point, when the middle is off the chord between the ends.
fn curve_of(s: &Segment) -> Option<crate::curve_path::Arc> {
    let direction = unit(sub(s[1], s[0]))?;
    if cross(direction, sub(s[2], s[0])).abs() <= SAME {
        return None;
    }
    crate::curve_path::Arc::through(s[0], s[2], s[1])
}

fn loop_edges(l: &Loop, out: &mut Vec<Segment>) {
    out.extend(l.0.iter().filter_map(|c| {
        let (a, b) = (c.points.first()?, c.points.last()?);
        let middle = c.points.get(c.points.len() / 2)?;
        Some([flat(*a), flat(*b), flat(*middle)])
    }));
}

fn area_edges(area: &Profile, out: &mut Vec<Segment>) {
    match area {
        Profile::Area { outer, holes } => {
            std::iter::once(outer)
                .chain(holes)
                .for_each(|l| loop_edges(l, out));
        }
        Profile::Union { of } => of.iter().for_each(|a| area_edges(a, out)),
        // Openings are cut from the wall afterwards, so OPO cuts nothing from its layers here.
        Profile::Difference { from, .. } => area_edges(from, out),
    }
}

fn body_edges(body: &Body, out: &mut Vec<Segment>) {
    match body {
        Body::Extrusion { outer, holes, .. } => {
            std::iter::once(outer)
                .chain(holes)
                .for_each(|l| loop_edges(l, out));
        }
        // A turned or lofted solid has no flat layers.
        Body::Revolution { .. } | Body::Loft { .. } | Body::Face { .. } => {}
        Body::Union { of } => {
            // Where two parts of a wall touch, the seam between them is no edge of the wall.
            let parts: Vec<Vec<Segment>> = of
                .iter()
                .map(|b| {
                    let mut edges = Vec::new();
                    body_edges(b, &mut edges);
                    edges
                })
                .collect();
            for (i, edges) in parts.iter().enumerate() {
                let others = || parts.iter().enumerate().filter(|(j, _)| *j != i);
                out.extend(edges.iter().filter(|e| {
                    !others().any(|(_, o)| o.iter().any(|l| covers(l, e) && covers(e, l)))
                }));
            }
        }
        Body::Difference { from, .. } => body_edges(from, out),
        // The engine may add kinds of solid this build does not draw yet; they show no layer lines.
        _ => {}
    }
}

/// Take away the parts of the lines that lie in openings: those that are at the height of the
/// lines. The lines run along the wall, so along x.
pub fn without_openings(lines: Vec<Line>, openings: &[Body]) -> Vec<Line> {
    openings.iter().fold(lines, |lines, opening| {
        let (low, high) = extent(opening);
        lines.into_iter().flat_map(|l| cut(l, low, high)).collect()
    })
}

fn cut(line: Line, low: [f64; 3], high: [f64; 3]) -> Vec<Line> {
    let [a, b] = line[..] else { return vec![line] };
    let beside = (a[1] + b[1]) / 2.0;
    let is_in = low[2] < a[2] && a[2] <= high[2] && low[1] < beside && beside < high[1];
    let (from, to) = if a[0] <= b[0] { (a, b) } else { (b, a) };
    if !is_in || high[0] <= from[0] || low[0] >= to[0] {
        return vec![line];
    }
    let at = |x: f64| [x, beside, a[2]];
    let mut left = Vec::new();
    if low[0] - from[0] > SAME_END {
        left.push(vec![from, at(low[0])]);
    }
    if to[0] - high[0] > SAME_END {
        left.push(vec![at(high[0]), to]);
    }
    left
}

/// An arc of a layer, as its start, a point on it, and its end.
pub type LayerArc = [[f64; 3]; 3];

/// Take away the parts of the arcs that lie in openings, as the lines are cut.
pub fn arcs_without_openings(arcs: Vec<LayerArc>, openings: &[Body]) -> Vec<LayerArc> {
    openings.iter().fold(arcs, |arcs, opening| {
        let (low, high) = extent(opening);
        arcs.into_iter()
            .flat_map(|a| cut_arc(a, low, high))
            .collect()
    })
}

/// The parts of an arc that lie outside an opening's box. An arc is cut where it enters or leaves
/// the box, found by sampling it and then halving each step until the edge is put within a tiny
/// fraction of the arc.
fn cut_arc(arc: LayerArc, low: [f64; 3], high: [f64; 3]) -> Vec<LayerArc> {
    let [a, m, b] = arc;
    let z = a[2];
    if z <= low[2] || high[2] < z {
        return vec![arc];
    }
    let Some(curve) = crate::curve_path::Arc::through(flat(a), flat(m), flat(b)) else {
        return vec![arc];
    };
    let (centre, radius) = (curve.centre(), curve.radius());
    let angle = |p: [f64; 3]| (p[1] - centre[1]).atan2(p[0] - centre[0]);
    let (start, middle, end) = (angle(a), angle(m), angle(b));
    let turn = std::f64::consts::TAU;
    let sweep = if (middle - start).rem_euclid(turn) < (end - start).rem_euclid(turn) {
        (end - start).rem_euclid(turn)
    } else {
        (end - start).rem_euclid(turn) - turn
    };
    let at = |t: f64| {
        let theta = start + t * sweep;
        [
            centre[0] + radius * theta.cos(),
            centre[1] + radius * theta.sin(),
            z,
        ]
    };
    let inside = |t: f64| {
        let p = at(t);
        low[0] < p[0] && p[0] < high[0] && low[1] < p[1] && p[1] < high[1]
    };
    const STEPS: usize = 512;
    let flags: Vec<bool> = (0..=STEPS)
        .map(|i| inside(i as f64 / STEPS as f64))
        .collect();
    if flags.iter().all(|f| !f) {
        return vec![arc];
    }
    if flags.iter().all(|f| *f) {
        return Vec::new();
    }
    let edge = |mut lo: f64, mut hi: f64| {
        let state = inside(lo);
        for _ in 0..60 {
            let mid = (lo + hi) / 2.0;
            if inside(mid) == state {
                lo = mid;
            } else {
                hi = mid;
            }
        }
        (lo + hi) / 2.0
    };
    let mut outside = Vec::new();
    let mut from: Option<f64> = (!flags[0]).then_some(0.0);
    for i in 0..STEPS {
        if flags[i] != flags[i + 1] {
            let t = edge(i as f64 / STEPS as f64, (i + 1) as f64 / STEPS as f64);
            if flags[i] {
                // It was in the box and now is out: an outside piece starts here.
                from = Some(t);
            } else if let Some(s) = from.take() {
                // It was out and now is in: the outside piece ends here.
                outside.push((s, t));
            }
        }
    }
    if let Some(s) = from {
        outside.push((s, 1.0));
    }
    outside
        .into_iter()
        .filter(|(s, e)| e - s > 1e-9)
        .map(|(s, e)| [at(s), at((s + e) / 2.0), at(e)])
        .collect()
}

/// The lowest and highest coordinates of a solid.
pub(crate) fn extent(body: &Body) -> ([f64; 3], [f64; 3]) {
    let (mut edges, mut cuts) = (Vec::new(), Vec::new());
    solid_lines(body, &mut edges, &mut cuts);
    let start = ([f64::INFINITY; 3], [f64::NEG_INFINITY; 3]);
    edges.iter().flatten().fold(start, |(low, high), p| {
        (
            std::array::from_fn(|i| low[i].min(p[i])),
            std::array::from_fn(|i| high[i].max(p[i])),
        )
    })
}
