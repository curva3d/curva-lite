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

type Segment = [Point; 2];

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
    lines.iter().map(|l| l.map(at).to_vec()).collect()
}

/// Whether the second segment lies on the first one.
fn covers(line: &Segment, edge: &Segment) -> bool {
    let Some(direction) = unit(sub(line[1], line[0])) else {
        return false;
    };
    edge.iter().all(|p| {
        cross(direction, sub(*p, line[0])).abs() <= SAME
            && nearest_on_segment(*p, line[0], line[1]).1 <= SAME_END
    })
}

fn loop_edges(l: &Loop, out: &mut Vec<Segment>) {
    out.extend(l.0.iter().filter_map(|c| {
        let (a, b) = (c.points.first()?, c.points.last()?);
        Some([flat(*a), flat(*b)])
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

/// The lowest and highest coordinates of a solid.
fn extent(body: &Body) -> ([f64; 3], [f64; 3]) {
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
