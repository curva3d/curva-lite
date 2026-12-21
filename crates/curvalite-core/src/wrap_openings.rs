//! Layers that wrap round openings (docs/behaviour/03, "Ends and openings"): a strip of the
//! wrapping layer, as wide as the layer is thick, lines each side of a hole and runs across the
//! layers inside it. OPO draws what is round the ends of a wall; the holes are cut here, so this
//! is too.

use opo_engine::{Body, Loop, Part};

use crate::layer_solids::together;

use crate::opo::WallPlan;
use crate::styles::{LayerKind, Wrap};

/// The lowest and the highest corner of a box.
type Corners = ([f64; 3], [f64; 3]);

/// How far a strip reaches across the wall, far more than any wall is thick.
const ACROSS: f64 = 100.0;

/// Take the strips beside each opening from the layers inside the wrapping layers and give them
/// to the wrapping layers. `parts` are the solids of the layers in the order of the style, `holes`
/// the bodies cut from the wall, in the wall's frame. Only a hole with straight, upright sides
/// gets one: for any other the layers are cut as they are.
pub fn wrap_openings(parts: &mut [Part], wall: &WallPlan, holes: &[Body]) {
    let count = wall.layers.len();
    if parts.len() != count || wall.wraps.len() != count {
        return;
    }
    // The plan lists the layers from the left of the wall, the parts from its right.
    let wrap = |i: usize| wall.wraps[count - 1 - i];
    let thickness = |i: usize| wall.layers[count - 1 - i].0;
    for w in 0..count {
        if !matches!(wrap(w), Wrap::Openings | Wrap::Both)
            || wall.layers[count - 1 - w].1 == LayerKind::Core
        {
            continue;
        }
        // The layers inside are those on the other side of the wall's middle from this layer.
        let inside: Vec<usize> = if w < count - 1 - w {
            (w + 1..count).collect()
        } else if w > count - 1 - w {
            (0..w).collect()
        } else {
            continue;
        };
        for hole in holes {
            let Some(strip) = around(hole, thickness(w)) else {
                continue;
            };
            let mut taken = Vec::new();
            for &i in &inside {
                let own = parts[i].body.clone();
                match split(&own, &strip.1) {
                    Some((taken_here, left)) => {
                        taken.extend(taken_here);
                        parts[i].body = together(left);
                    }
                    None => {
                        taken.push(Body::Difference {
                            from: Box::new(own.clone()),
                            minus: vec![Body::Difference {
                                from: Box::new(own.clone()),
                                minus: vec![strip.0.clone()],
                            }],
                        });
                        parts[i].body = Body::Difference {
                            from: Box::new(own),
                            minus: vec![strip.0.clone()],
                        };
                    }
                }
            }
            let own = parts[w].body.clone();
            let mut of = vec![own];
            of.extend(taken);
            parts[w].body = together(of);
        }
    }
}

/// The box round a hole, `by` larger on each side along the wall and upwards, and running across
/// the whole wall. `None` for a hole that is not a box.
fn around(hole: &Body, by: f64) -> Option<(Body, Corners)> {
    let Body::Extrusion {
        outer,
        holes,
        direction,
    } = hole
    else {
        return None;
    };
    if !holes.is_empty() || outer.0.len() != 4 {
        return None;
    }
    let corners: Vec<[f64; 3]> = outer.0.iter().map(|c| c.points[0]).collect();
    let moved = |p: &[f64; 3]| [p[0], p[1], p[2]];
    let all: Vec<[f64; 3]> = corners
        .iter()
        .map(moved)
        .chain(corners.iter().map(|p| {
            [
                p[0] + direction[0],
                p[1] + direction[1],
                p[2] + direction[2],
            ]
        }))
        .collect();
    let (mut low, mut high) = ([f64::INFINITY; 3], [f64::NEG_INFINITY; 3]);
    for p in &all {
        for i in 0..3 {
            low[i] = low[i].min(p[i]);
            high[i] = high[i].max(p[i]);
        }
    }
    // Every corner must be a corner of the box that holds the hole, or it is not a box.
    let is_box = all
        .iter()
        .all(|p| (0..3).all(|i| (p[i] - low[i]).abs() < 1e-9 || (p[i] - high[i]).abs() < 1e-9));
    if !is_box {
        return None;
    }
    let (x0, x1, z0, z1) = (low[0] - by, high[0] + by, low[2] - by, high[2] + by);
    let (a, b) = ([x0, -ACROSS, z0], [x1, ACROSS, z1]);
    Some((upright(a, b)?, (a, b)))
}

/// A body that is an upright box lined up with the wall: its lowest and highest corners.
fn as_box(body: &Body) -> Option<Corners> {
    let Body::Extrusion {
        outer,
        holes,
        direction,
    } = body
    else {
        return None;
    };
    if !holes.is_empty() || outer.0.len() != 4 || direction[0] != 0.0 || direction[1] != 0.0 {
        return None;
    }
    let corners: Vec<[f64; 3]> = outer.0.iter().map(|c| c.points[0]).collect();
    let (mut low, mut high) = ([f64::INFINITY; 3], [f64::NEG_INFINITY; 3]);
    for p in &corners {
        for i in 0..3 {
            low[i] = low[i].min(p[i]);
            high[i] = high[i].max(p[i]);
        }
    }
    let is_box = corners
        .iter()
        .all(|p| (0..2).all(|i| (p[i] - low[i]).abs() < 1e-9 || (p[i] - high[i]).abs() < 1e-9));
    let z = corners[0][2];
    let (z0, z1) = (z.min(z + direction[2]), z.max(z + direction[2]));
    is_box.then_some(([low[0], low[1], z0], [high[0], high[1], z1]))
}

/// An upright box from its lowest and highest corners, or nothing when it has no volume.
fn upright(low: [f64; 3], high: [f64; 3]) -> Option<Body> {
    if (0..3).any(|i| high[i] - low[i] < 1e-9) {
        return None;
    }
    let ring = [
        [low[0], low[1], low[2]],
        [high[0], low[1], low[2]],
        [high[0], high[1], low[2]],
        [low[0], high[1], low[2]],
    ];
    Some(Body::Extrusion {
        outer: Loop::polygon(&ring),
        holes: Vec::new(),
        direction: [0.0, 0.0, high[2] - low[2]],
    })
}

/// A box cut in two by the box of a strip: what is in the strip, and what is left of it.
fn split(own: &Body, strip: &Corners) -> Option<(Vec<Body>, Vec<Body>)> {
    if let Body::Union { of } = own {
        let (mut inside, mut left) = (Vec::new(), Vec::new());
        for one in of {
            let (i, l) = split(one, strip)?;
            inside.extend(i);
            left.extend(l);
        }
        return Some((inside, left));
    }
    let (low, high) = as_box(own)?;
    let (s0, s1) = (strip.0, strip.1);
    let inside_low = [low[0].max(s0[0]), low[1], low[2].max(s0[2])];
    let inside_high = [high[0].min(s1[0]), high[1], high[2].min(s1[2])];
    let inside = upright(inside_low, inside_high);
    if inside.is_none() {
        return Some((Vec::new(), vec![own.clone()]));
    }
    let mut left = Vec::new();
    // Left and right of the strip over the whole height, then below and above it in between.
    let pieces = [
        (low, [inside_low[0], high[1], high[2]]),
        ([inside_high[0], low[1], low[2]], high),
        (
            [inside_low[0], low[1], low[2]],
            [inside_high[0], high[1], inside_low[2]],
        ),
        (
            [inside_low[0], low[1], inside_high[2]],
            [inside_high[0], high[1], high[2]],
        ),
    ];
    for (a, b) in pieces {
        left.extend(upright(a, b));
    }
    Some((inside.into_iter().collect(), left))
}

/// The lowest and highest corners of a hole that is a box, whichever way it runs.
fn hole_box(hole: &Body) -> Option<Corners> {
    let Body::Extrusion {
        outer,
        holes,
        direction,
    } = hole
    else {
        return None;
    };
    if !holes.is_empty() || outer.0.len() != 4 {
        return None;
    }
    let (mut low, mut high) = ([f64::INFINITY; 3], [f64::NEG_INFINITY; 3]);
    for c in &outer.0 {
        let p = c.points[0];
        for i in 0..3 {
            for q in [p[i], p[i] + direction[i]] {
                low[i] = low[i].min(q);
                high[i] = high[i].max(q);
            }
        }
    }
    Some((low, high))
}

/// Whether a hole can take anything from a part. Rhino gives nothing back when it cuts a hole
/// from a solid that it does not reach, so such holes are left out. Where that is not known, the
/// hole is cut.
pub fn reaches(part: &Body, hole: &Body) -> bool {
    let (Some((hl, hh)), Some(pieces)) = (hole_box(hole), pieces(part)) else {
        return true;
    };
    pieces
        .iter()
        .any(|(pl, ph)| (0..3).all(|i| pl[i].max(hl[i]) + 1e-9 < ph[i].min(hh[i])))
}

/// The boxes that a part is made of, if it is made of nothing else.
fn pieces(part: &Body) -> Option<Vec<Corners>> {
    match part {
        Body::Union { of } => {
            let mut all = Vec::new();
            for one in of {
                all.extend(pieces(one)?);
            }
            Some(all)
        }
        one => as_box(one).map(|b| vec![b]),
    }
}
