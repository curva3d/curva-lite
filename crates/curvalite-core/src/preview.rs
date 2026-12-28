//! Light shapes for the live preview: the edges of solids as lines.

use opo_engine::{Body, Loop, NurbsCurve};

use crate::roof_hole::{Top, lift_onto};

/// Points in space joined by straight lines.
pub type Line = Vec<[f64; 3]>;

/// Straight pieces for each span of a curve (at most a quarter turn).
const PIECES: usize = 8;
/// The same where the size of a round part counts: it is right to a ten thousandth.
const FINE: usize = 64;
/// For the edge of a room around a round column: its area is right to a thousandth.
const SMOOTH: usize = 24;

/// A curve as straight lines.
pub fn curve_line(curve: &NurbsCurve) -> Line {
    line_of(curve, PIECES)
}

fn line_of(curve: &NurbsCurve, pieces: usize) -> Line {
    if curve.degree <= 1 {
        return curve.points.clone();
    }
    let spans = curve.points.len().saturating_sub(1) / curve.degree;
    let count = (spans * pieces).max(pieces);
    let first = curve.knots.first().copied().unwrap_or(0.0);
    let last = curve.knots.last().copied().unwrap_or(0.0);
    (0..=count)
        .map(|i| curve.point_at(first + (last - first) * i as f64 / count as f64))
        .collect()
}

/// A closed edge as straight lines.
pub(crate) fn loop_line(l: &Loop) -> Line {
    closed_line(l, PIECES)
}

fn closed_line(l: &Loop, pieces: usize) -> Line {
    let mut line = Line::new();
    for curve in &l.0 {
        let skip = usize::from(!line.is_empty());
        line.extend(line_of(curve, pieces).into_iter().skip(skip));
    }
    line
}

/// The lowest and highest place of a solid along each axis, without what is cut from it. `None` for
/// a solid with nothing in it.
pub fn bounds(body: &Body) -> Option<[[f64; 3]; 2]> {
    let mut edges = Vec::new();
    solid_lines(body, &mut edges, &mut Vec::new());
    let points = edges.iter().flatten().map(|p| [*p, *p]);
    points.reduce(|all, p| {
        let low = [0, 1, 2].map(|i| f64::min(all[0][i], p[0][i]));
        let high = [0, 1, 2].map(|i| f64::max(all[1][i], p[1][i]));
        [low, high]
    })
}

/// A ring of points, closed.
fn closed_ring(points: &[[f64; 3]]) -> Line {
    points.iter().chain(points.first()).copied().collect()
}

/// The outlines of the layers of a roof. The cutters of its openings are not outlines of the roof: their bottom loops lie below
/// the roof. With the top of the roof, each loop of a cutter is lifted onto the roof, where the outline of the opening is.
pub(crate) fn roof_layer_lines(body: &Body, top: Option<&Top>) -> Vec<Line> {
    let Some(top) = top else {
        return base_lines(body);
    };
    match body {
        Body::Difference { from, minus } => roof_layer_lines(from, Some(top))
            .into_iter()
            .chain(
                minus
                    .iter()
                    .flat_map(base_lines)
                    .filter_map(|l| lift_onto(top, &l)),
            )
            .collect(),
        Body::Union { of } => of
            .iter()
            .flat_map(|b| roof_layer_lines(b, Some(top)))
            .collect(),
        _ => base_lines(body),
    }
}

/// The closed edges of the bottom of a solid.
pub fn base_lines(body: &Body) -> Vec<Line> {
    match body {
        Body::Extrusion { outer, holes, .. } => {
            std::iter::once(outer).chain(holes).map(loop_line).collect()
        }
        Body::Revolution { .. } | Body::Face { .. } => Vec::new(),
        Body::Loft { sections } => sections
            .first()
            .map(|s| closed_ring(s))
            .into_iter()
            .collect(),
        Body::Union { of } => of.iter().flat_map(base_lines).collect(),
        Body::Difference { from, minus } => {
            let cut = minus.iter().flat_map(base_lines);
            base_lines(from).into_iter().chain(cut).collect()
        }
        // Kinds of solid added by a newer engine have no outline this build can draw.
        _ => Vec::new(),
    }
}

/// The outlines of the pieces of an upright solid, without its holes and without what is cut from it.
pub(crate) fn outlines(body: &Body) -> Vec<Line> {
    match body {
        Body::Extrusion { outer, .. } => vec![closed_line(outer, SMOOTH)],
        Body::Revolution { .. } | Body::Face { .. } => Vec::new(),
        Body::Loft { sections } => sections
            .first()
            .map(|s| closed_ring(s))
            .into_iter()
            .collect(),
        Body::Union { of } => of.iter().flat_map(outlines).collect(),
        Body::Difference { from, .. } => outlines(from),
        _ => Vec::new(),
    }
}

/// The edges of a solid, added to `edges`, and the edges of what is cut from it, added to
/// `cuts`.
pub fn solid_lines(body: &Body, edges: &mut Vec<Line>, cuts: &mut Vec<Line>) {
    match body {
        Body::Extrusion {
            outer,
            holes,
            direction: d,
        } => {
            let up = |p: &[f64; 3]| [p[0] + d[0], p[1] + d[1], p[2] + d[2]];
            for l in std::iter::once(outer).chain(holes) {
                let line = loop_line(l);
                if let [_round] = l.0.as_slice() {
                    // A round edge has no corners to connect, so its two sides show how far it goes.
                    let sides = [line.first(), line.get(line.len() / 2)];
                    edges.extend(sides.into_iter().flatten().map(|p| vec![*p, up(p)]));
                }
                edges.push(line.iter().map(up).collect());
                edges.push(line);
                let corners = l.0.iter().filter(|_| l.0.len() > 1);
                edges.extend(corners.filter_map(|c| c.points.first().map(|p| vec![*p, up(p)])));
            }
        }
        Body::Revolution { .. } | Body::Face { .. } => {}
        Body::Loft { sections } => {
            // The outline of each section, and a line from each of its corners to the next one.
            edges.extend(sections.iter().map(|s| closed_ring(s)));
            for pair in sections.windows(2) {
                edges.extend(pair[0].iter().zip(&pair[1]).map(|(a, b)| vec![*a, *b]));
            }
        }
        Body::Union { of } => of.iter().for_each(|b| solid_lines(b, edges, cuts)),
        Body::Difference { from, minus } => {
            if let Some([start, end]) = mitred(from, minus) {
                edges.extend([0, start.len() / 2].map(|i| vec![start[i], end[i]]));
                edges.extend([start, end]);
                return;
            }
            solid_lines(from, edges, cuts);
            let mut deeper = Vec::new();
            minus.iter().for_each(|b| solid_lines(b, cuts, &mut deeper));
        }
        _ => {}
    }
}

/// The volume of extrusions that do not overlap, without what is cut from them.
pub fn volume(body: &Body) -> f64 {
    match body {
        Body::Extrusion {
            outer,
            holes,
            direction,
        } => {
            let size = |l: &Loop| triple(&closed_line(l, FINE), *direction).abs();
            size(outer) - holes.iter().map(size).sum::<f64>()
        }
        Body::Revolution { .. } | Body::Loft { .. } => body.volume(),
        Body::Face { .. } => 0.0,
        Body::Union { of } => of.iter().map(volume).sum(),
        // What is cut away may reach beyond the body, as when a roof goes through a slab.
        Body::Difference { from, minus } => body
            .exact_volume()
            .unwrap_or_else(|_| volume(from) - minus.iter().map(|m| taken(from, m)).sum::<f64>()),
        _ => body.volume(),
    }
}

/// The two ends of a round bar whose ends are cut off by round pieces along it, as in a mitre.
fn mitred(from: &Body, minus: &[Body]) -> Option<[Line; 2]> {
    let round = |body: &Body| match body {
        Body::Extrusion { outer, .. } if outer.0.len() == 1 => Some(loop_line(outer)),
        _ => None,
    };
    let (middle, along) = axis(from)?;
    let start = round(from)?;
    let end: Line = start
        .iter()
        .map(|p| [0, 1, 2].map(|i| p[i] + along[i]))
        .collect();
    let mut ends = [start, end];
    for cutter in minus {
        let (at, way) = axis(cutter)?;
        let cut = round(cutter)?;
        let size = |v: [f64; 3]| v.iter().map(|x| x * x).sum::<f64>().sqrt();
        let same = (0..3).map(|i| along[i] * way[i]).sum::<f64>() / (size(along) * size(way));
        if same.abs() < 1.0 - 1e-9 || cut.len() != ends[0].len() {
            return None;
        }
        // One that stops inside the bar leaves something beyond it.
        let far = (0..3)
            .map(|i| (at[i] + way[i] - middle[i]) * along[i])
            .sum::<f64>();
        if (same > 0.0 && far < size(along).powi(2)) || (same < 0.0 && far > 0.0) {
            return None;
        }
        ends[usize::from(same > 0.0)] = cut;
    }
    Some(ends)
}

/// What a cutter takes from a solid. One along the solid, as the mitre of a round bar, often goes on beyond its end:
/// then only the length that the two share counts.
fn taken(from: &Body, cutter: &Body) -> f64 {
    let whole = volume(cutter);
    let (Some((start, along)), Some((from_cut, way))) = (axis(from), axis(cutter)) else {
        return whole;
    };
    let dot = |a: [f64; 3], b: [f64; 3]| (0..3).map(|i| a[i] * b[i]).sum::<f64>();
    let size = |v: [f64; 3]| dot(v, v).sqrt();
    let unit = along.map(|x| x / size(along));
    let reach = dot(way, unit);
    let is_along = size([0, 1, 2].map(|i| way[i] - unit[i] * reach)) < 1e-6 * size(way);
    let aside = [0, 1, 2].map(|i| from_cut[i] - start[i]);
    let at = dot(aside, unit);
    let is_same_axis = size([0, 1, 2].map(|i| aside[i] - unit[i] * at)) < 1e-6;
    if !is_along || !is_same_axis || reach == 0.0 {
        return whole;
    }
    let (low, high) = (at.min(at + reach), at.max(at + reach));
    let shared = high.min(size(along)) - low.max(0.0);
    whole * (shared / reach.abs()).clamp(0.0, 1.0)
}

/// The middle of the outline of a plain extrusion, and where it goes.
fn axis(body: &Body) -> Option<([f64; 3], [f64; 3])> {
    let Body::Extrusion {
        outer,
        holes,
        direction,
    } = body
    else {
        return None;
    };
    if !holes.is_empty() {
        return None;
    }
    let line = closed_line(outer, FINE);
    let first = *line.first()?;
    let (mut middle, mut all) = ([0.0; 3], 0.0);
    for pair in line.windows(2) {
        let part = triple(&[first, pair[0], pair[1]], *direction);
        all += part;
        for i in 0..3 {
            middle[i] += part * (first[i] + pair[0][i] + pair[1][i]) / 3.0;
        }
    }
    (all != 0.0).then(|| (middle.map(|m| m / all), *direction))
}

/// The area inside a closed flat line, times how far `way` goes square to it.
fn triple(line: &[[f64; 3]], way: [f64; 3]) -> f64 {
    let Some(first) = line.first() else {
        return 0.0;
    };
    let from = |p: &[f64; 3]| [0, 1, 2].map(|i| p[i] - first[i]);
    let part = |pair: &[[f64; 3]]| {
        let (a, b) = (from(&pair[0]), from(&pair[1]));
        let cross = [0, 1, 2].map(|i| {
            let (j, k) = ((i + 1) % 3, (i + 2) % 3);
            a[j] * b[k] - a[k] * b[j]
        });
        (0..3).map(|i| cross[i] * way[i]).sum::<f64>() / 2.0
    };
    line.windows(2).map(part).sum()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_box_with_a_hole_has_its_edges_and_its_cuts() {
        let body = Body::Difference {
            from: Box::new(Body::cuboid([0.0; 3], [1.0; 3])),
            minus: vec![Body::cuboid([0.2; 3], [0.8; 3])],
        };
        let (mut edges, mut cuts) = (Vec::new(), Vec::new());
        solid_lines(&body, &mut edges, &mut cuts);
        // Two closed rings and four uprights each.
        assert_eq!((edges.len(), cuts.len()), (6, 6));
        assert_eq!(edges[0].len(), 5);
        assert_eq!(edges[0].first(), edges[0].last());
    }

    #[test]
    fn an_arc_becomes_points_on_the_arc() {
        let arc = NurbsCurve::arc([0.0, 0.0], 2.0, 0.0, 1.0, 0.0);
        let line = curve_line(&arc);
        assert_eq!(line.len(), PIECES + 1);
        assert!(line.iter().all(|p| (p[0].hypot(p[1]) - 2.0).abs() < 1e-12));
    }
}
