//! Tidying the outlines of joined walls. Joining rounds its points, which leaves edges and
//! spikes far thinner than anything in a building, and outlines that touch themselves. Rhino
//! cannot make a solid from those.

use opo_engine::{Body, Loop, NurbsCurve};

use crate::plan::{Point, cross, flat, nearest_on_segment, sub};

/// Anything thinner than this is not part of the shape: a hundredth of a millimetre, as
/// exactly as Rhino is asked to join solids.
const THIN: f64 = 1e-5;

/// The same solid with clean outlines. Solids with curved or tilted outlines stay as they are.
pub fn tidy(body: Body) -> Body {
    match body {
        Body::Extrusion {
            outer,
            holes,
            direction,
        } => extrusion(outer, holes, direction),
        turned @ (Body::Revolution { .. } | Body::Loft { .. } | Body::Face { .. }) => turned,
        Body::Union { of } => {
            let mut parts = Vec::new();
            for part in of.into_iter().map(tidy) {
                match part {
                    Body::Union { of } => parts.extend(of),
                    empty if is_empty(&empty) => {}
                    one => parts.push(one),
                }
            }
            one_or_union(parts)
        }
        Body::Difference { from, minus } => Body::Difference {
            from: Box::new(tidy(*from)),
            minus,
        },
        other => other,
    }
}

/// Whether a solid has nothing in it: no outline, or nothing but empty solids. The engine can give such a piece
/// where two walls meet, and nothing that is empty may go on to Rhino.
pub fn is_empty(body: &Body) -> bool {
    match body {
        Body::Extrusion { outer, .. } => outer.0.is_empty(),
        Body::Revolution { .. } | Body::Loft { .. } => false,
        Body::Face { outer, .. } => outer.0.is_empty(),
        Body::Union { of } => of.iter().all(is_empty),
        Body::Difference { from, .. } => is_empty(from),
        _ => false,
    }
}

fn one_or_union(mut parts: Vec<Body>) -> Body {
    match parts.len() {
        1 => parts.remove(0),
        _ => Body::Union { of: parts },
    }
}

fn extrusion(outer: Loop, holes: Vec<Loop>, direction: [f64; 3]) -> Body {
    let rings = holes.iter().map(corners).collect::<Option<Vec<_>>>();
    let (Some(ring), Some(hole_rings), [0.0, 0.0, _]) = (corners(&outer), rings, direction) else {
        return Body::Extrusion {
            outer,
            holes,
            direction,
        };
    };
    let z = outer.0.first().map_or(0.0, |c| c.points[0][2]);
    let turn = area(&ring).signum();
    // Where an outline touches itself, the part that turns the other way is a hole.
    let (outers, inner): (Vec<_>, Vec<_>) = split(ring)
        .into_iter()
        .partition(|r| area(r).signum() == turn);
    let mut parts: Vec<(Vec<Point>, Vec<Loop>)> =
        outers.into_iter().map(|r| (r, Vec::new())).collect();
    for hole in inner
        .into_iter()
        .chain(hole_rings.into_iter().flat_map(split))
    {
        let inside = |r: &[Point]| hole.iter().filter(|p| contains(r, **p)).count();
        if let Some((_, holes)) = parts.iter_mut().max_by_key(|(r, _)| inside(r)) {
            holes.push(outline(&hole, z));
        }
    }
    let solid = |(ring, holes): (Vec<Point>, Vec<Loop>)| Body::Extrusion {
        outer: outline(&ring, z),
        holes,
        direction,
    };
    one_or_union(parts.into_iter().map(solid).collect())
}

/// The corners of a level outline of straight lines, or `None` for any other.
fn corners(l: &Loop) -> Option<Vec<Point>> {
    let z = l.0.first()?.points.first()?[2];
    let straight = |c: &NurbsCurve| c.points.len() == 2 && c.points.iter().all(|p| p[2] == z);
    l.0.iter()
        .all(straight)
        .then(|| l.0.iter().map(|c| flat(c.points[0])).collect())
}

fn outline(ring: &[Point], z: f64) -> Loop {
    let points: Vec<[f64; 3]> = ring.iter().map(|p| [p[0], p[1], z]).collect();
    Loop::polygon(&points)
}

/// Twice the area, positive when the ring turns to the left.
fn area(ring: &[Point]) -> f64 {
    let Some(&o) = ring.first() else { return 0.0 };
    ring.windows(2)
        .map(|e| cross(sub(e[0], o), sub(e[1], o)))
        .sum()
}

fn contains(ring: &[Point], p: Point) -> bool {
    let crosses = |i: usize| {
        let (a, b) = (ring[i], ring[(i + 1) % ring.len()]);
        (a[1] > p[1]) != (b[1] > p[1])
            && p[0] < a[0] + (p[1] - a[1]) / (b[1] - a[1]) * (b[0] - a[0])
    };
    (0..ring.len()).filter(|&i| crosses(i)).count() % 2 == 1
}

fn touches(p: Point, a: Point, b: Point) -> bool {
    nearest_on_segment(p, a, b).1 <= THIN
}

/// Take a ring apart where it touches itself, and leave out what is thin.
fn split(ring: Vec<Point>) -> Vec<Vec<Point>> {
    let (mut waiting, mut done) = (vec![ring], Vec::new());
    while let Some(ring) = waiting.pop() {
        let ring = without_thin(ring);
        if ring.len() < 3 {
            continue;
        }
        match touching(&ring) {
            // Both parts have fewer corners than the whole, so this ends.
            Some((i, j)) => {
                let n = ring.len();
                let from = |start: usize, count: usize| (0..count).map(move |k| (start + k) % n);
                let there = (j + n - i) % n;
                let first = from(i, there + 1).map(|k| ring[k]).collect();
                let rest = from(j + 1, n - there - 1).map(|k| ring[k]);
                waiting.push(std::iter::once(ring[i]).chain(rest).collect());
                waiting.push(first);
            }
            None => done.push(ring),
        }
    }
    done
}

/// A corner that lies on an edge it is no end of, and the corner where that edge starts.
fn touching(ring: &[Point]) -> Option<(usize, usize)> {
    let n = ring.len();
    (0..n)
        .flat_map(|i| (0..n).map(move |j| (i, j)))
        .filter(|&(i, j)| i != j && i != (j + 1) % n)
        .find(|&(i, j)| touches(ring[i], ring[j], ring[(j + 1) % n]))
}

/// Leave out corners that are none: doubled ones, those on a straight edge, and spikes.
fn without_thin(mut ring: Vec<Point>) -> Vec<Point> {
    let mut i = 0;
    while i < ring.len() && ring.len() >= 3 {
        let n = ring.len();
        let (before, here, after) = (ring[(i + n - 1) % n], ring[i], ring[(i + 1) % n]);
        if touches(here, before, after)
            || touches(after, here, before)
            || touches(before, here, after)
        {
            ring.remove(i);
            // Its neighbours may be no corners any more either.
            i = i.saturating_sub(2);
        } else {
            i += 1;
        }
    }
    ring
}

#[cfg(test)]
mod tests {
    use super::*;

    fn solid(ring: &[Point]) -> Body {
        Body::Extrusion {
            outer: outline(ring, 0.0),
            holes: Vec::new(),
            direction: [0.0, 0.0, 2.7],
        }
    }

    #[test]
    fn a_clean_outline_stays_the_same() {
        let body = solid(&[[0.0, 0.0], [4.0, 0.0], [4.0, 0.3], [0.0, 0.3]]);
        assert_eq!(tidy(body.clone()), body);
    }

    #[test]
    fn rounding_leaves_no_edges_or_spikes() {
        let body = solid(&[
            [0.0, 0.0],
            [4.0, 0.0],
            [4.0, 4e-9],
            [4.0, 0.3],
            [2.0, 0.3],
            [2.0, 0.5],
            [2.0 - 1e-8, 0.3],
            [0.0, 0.3],
        ]);
        let clean = solid(&[[0.0, 0.0], [4.0, 4e-9], [4.0, 0.3], [0.0, 0.3]]);
        assert_eq!(tidy(body), clean);
    }

    #[test]
    fn an_outline_that_touches_itself_becomes_two_solids() {
        let body = solid(&[
            [0.0, 0.0],
            [1.0, 0.0],
            [1.0, 1.0],
            [2.0, 1.0],
            [2.0, 2.0],
            [1.0 + 4e-8, 2.0],
            [1.0 - 4e-8, 1.0],
            [0.0, 1.0],
        ]);
        let Body::Union { of } = tidy(body) else {
            panic!("one solid");
        };
        assert_eq!(of.len(), 2);
    }

    #[test]
    fn a_loop_that_turns_the_other_way_is_a_hole() {
        // A square whose outline goes in at a corner of a smaller square inside it.
        let body = solid(&[
            [0.0, 0.0],
            [4.0, 0.0],
            [4.0, 4.0],
            [0.0, 4.0],
            [0.0, 0.0],
            [1.0, 2.0],
            [2.0, 2.0],
            [2.0, 1.0],
        ]);
        let Body::Extrusion { holes, .. } = tidy(body) else {
            panic!("more than one solid");
        };
        assert_eq!(holes.len(), 1);
    }

    #[test]
    fn a_sliver_is_nothing() {
        let body = solid(&[[0.0, 0.0], [1.0, 0.0], [1.0, 1e-7]]);
        assert_eq!(tidy(body), Body::Union { of: Vec::new() });
    }
}
