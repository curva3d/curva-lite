//! The coating of a column: a ring around the outside of its profile, a part of its own next to the
//! solid of the column. Its outline is the outline of the profile pushed out by the thickness, so
//! it works for rectangles and circles exactly, and for any profile of straight edges, such as an
//! I section or an angle, with the corners mitred. A profile that is neither is refused.

use opo_engine::{Body, Loop, NurbsCurve};

use crate::{Error, Result};

/// Sides that are no longer than this are not sides.
const TINY: f64 = 1e-9;

/// The coating around a solid that is one extrusion: the area of its outline, pushed out by
/// `thickness`, without the area of the solid itself. The holes of the solid, such as the inside of a
/// tube, stay open and are not coated.
pub(crate) fn coating_of(solid: &Body, thickness: f64) -> Result<Body> {
    match solid {
        Body::Extrusion {
            outer, direction, ..
        } => {
            let bigger = pushed_out(outer, thickness)?;
            Ok(Body::Difference {
                from: Box::new(Body::Extrusion {
                    outer: bigger,
                    holes: Vec::new(),
                    direction: *direction,
                }),
                minus: vec![Body::Extrusion {
                    outer: outer.clone(),
                    holes: Vec::new(),
                    direction: *direction,
                }],
            })
        }
        Body::Union { of } if of.len() == 1 => coating_of(&of[0], thickness),
        // A tube is its outside with the inside cut away: the coating goes around the outside.
        Body::Difference { from, .. } => coating_of(from, thickness),
        _ => Err(Error::new(
            "The coating needs a profile that is one piece. This one is not.",
        )),
    }
}

/// The outline of a profile, pushed out by a distance.
fn pushed_out(outline: &Loop, by: f64) -> Result<Loop> {
    if let [round] = outline.0.as_slice()
        && let Some(circle) = Circle::of(round)
    {
        return Ok(circle.bigger(by));
    }
    if outline
        .0
        .iter()
        .all(|c| c.degree == 1 && c.points.len() == 2)
    {
        let corners: Vec<[f64; 3]> = outline.0.iter().map(|c| c.points[0]).collect();
        return polygon_pushed_out(&corners, by);
    }
    Err(Error::new(
        "The coating cannot go around a profile with curved sides other than a circle.",
    ))
}

/// A full circle in a horizontal plane.
struct Circle {
    centre: [f64; 2],
    radius: f64,
    z: f64,
    is_anticlockwise: bool,
}

impl Circle {
    /// The circle that OPO draws as one curve of four quarters, or `None` for any other curve.
    fn of(curve: &NurbsCurve) -> Option<Circle> {
        let p = &curve.points;
        if curve.degree != 2 || p.len() != 9 || dist2(p[0], p[8]) > TINY {
            return None;
        }
        let centre = [(p[0][0] + p[4][0]) / 2.0, (p[0][1] + p[4][1]) / 2.0];
        let radius = dist2(p[0], p[4]) / 2.0;
        // The quarter points lie on the circle and a quarter turn apart.
        let quarter = |i: usize| [p[i][0] - centre[0], p[i][1] - centre[1]];
        let (a, b) = (quarter(0), quarter(2));
        let cross = a[0] * b[1] - a[1] * b[0];
        let on_it = (dist2(p[2], [centre[0], centre[1], p[2][2]]) - radius).abs() < 1e-6 * radius;
        (radius > TINY && on_it).then_some(Circle {
            centre,
            radius,
            z: p[0][2],
            is_anticlockwise: cross > 0.0,
        })
    }

    fn bigger(&self, by: f64) -> Loop {
        let circle = Loop::circle(self.centre, self.radius + by, self.z);
        if self.is_anticlockwise {
            circle
        } else {
            circle.reversed()
        }
    }
}

fn dist2(a: [f64; 3], b: [f64; 3]) -> f64 {
    ((a[0] - b[0]).powi(2) + (a[1] - b[1]).powi(2)).sqrt()
}

/// A polygon with every side pushed out by a distance, so that its corners are mitred.
fn polygon_pushed_out(corners: &[[f64; 3]], by: f64) -> Result<Loop> {
    let n = corners.len();
    if n < 3 {
        return Err(Error::new("The coating needs a profile with an area."));
    }
    let area: f64 = (0..n)
        .map(|i| {
            let (a, b) = (corners[i], corners[(i + 1) % n]);
            a[0] * b[1] - b[0] * a[1]
        })
        .sum();
    let turn = if area > 0.0 { 1.0 } else { -1.0 };
    // The unit vector that points out of each side, from its first corner to its second.
    let out: Vec<[f64; 2]> = (0..n)
        .map(|i| {
            let (a, b) = (corners[i], corners[(i + 1) % n]);
            let (dx, dy) = (b[0] - a[0], b[1] - a[1]);
            let length = dx.hypot(dy);
            [turn * dy / length, -turn * dx / length]
        })
        .collect();
    let mut pushed = Vec::with_capacity(n);
    for (i, corner) in corners.iter().enumerate() {
        let (before, after) = (out[(i + n - 1) % n], out[i]);
        let along = 1.0 + before[0] * after[0] + before[1] * after[1];
        if along < 1e-6 {
            return Err(Error::new(
                "The coating cannot go around a corner that turns back on itself.",
            ));
        }
        let k = by / along;
        pushed.push([
            corner[0] + (before[0] + after[0]) * k,
            corner[1] + (before[1] + after[1]) * k,
            corner[2],
        ]);
    }
    if !fits(corners, &pushed, by) {
        return Err(Error::new(
            "The coating is too thick for the shape of this profile: it would run into itself.",
        ));
    }
    Ok(Loop::polygon(&pushed))
}

/// Whether the pushed out corners keep the distance from every side of the profile, and its sides
/// do not cross each other.
fn fits(corners: &[[f64; 3]], pushed: &[[f64; 3]], by: f64) -> bool {
    let n = corners.len();
    let side = |i: usize| (corners[i], corners[(i + 1) % n]);
    let far = pushed.iter().all(|p| {
        (0..n).all(|i| {
            let (a, b) = side(i);
            distance_to_side(*p, a, b) >= by * (1.0 - 1e-6)
        })
    });
    let crossing = (0..n).any(|i| {
        (i + 2..n).filter(|j| !(i == 0 && *j == n - 1)).any(|j| {
            crosses(
                (pushed[i], pushed[(i + 1) % n]),
                (pushed[j], pushed[(j + 1) % n]),
            )
        })
    });
    far && !crossing
}

fn distance_to_side(p: [f64; 3], a: [f64; 3], b: [f64; 3]) -> f64 {
    let (dx, dy) = (b[0] - a[0], b[1] - a[1]);
    let t = (((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / (dx * dx + dy * dy)).clamp(0.0, 1.0);
    (p[0] - a[0] - t * dx).hypot(p[1] - a[1] - t * dy)
}

fn crosses(one: ([f64; 3], [f64; 3]), other: ([f64; 3], [f64; 3])) -> bool {
    let turn = |a: [f64; 3], b: [f64; 3], c: [f64; 3]| {
        (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    };
    let ((a, b), (c, d)) = (one, other);
    turn(a, b, c) * turn(a, b, d) < 0.0 && turn(c, d, a) * turn(c, d, b) < 0.0
}

#[cfg(test)]
mod tests {
    use super::*;

    fn square(size: f64) -> Body {
        Body::Extrusion {
            outer: Loop::polygon(&[
                [0.0, 0.0, 0.0],
                [size, 0.0, 0.0],
                [size, size, 0.0],
                [0.0, size, 0.0],
            ]),
            holes: Vec::new(),
            direction: [0.0, 0.0, 3.0],
        }
    }

    fn outer_of(coating: &Body) -> Vec<[f64; 3]> {
        let Body::Difference { from, .. } = coating else {
            panic!("a ring is a difference");
        };
        let Body::Extrusion { outer, .. } = from.as_ref() else {
            panic!("an extrusion");
        };
        outer.0.iter().map(|c| c.points[0]).collect()
    }

    #[test]
    fn a_rectangle_is_pushed_out_on_every_side() {
        let ring = coating_of(&square(0.3), 0.02).unwrap();
        let corners = outer_of(&ring);
        let xs: Vec<f64> = corners.iter().map(|p| p[0]).collect();
        assert!((xs.iter().cloned().fold(f64::MAX, f64::min) + 0.02).abs() < 1e-9);
        assert!((xs.iter().cloned().fold(f64::MIN, f64::max) - 0.32).abs() < 1e-9);
    }

    #[test]
    fn a_circle_gets_a_larger_radius() {
        let round = Body::Extrusion {
            outer: Loop::circle([0.0, 0.0], 0.15, 0.0),
            holes: Vec::new(),
            direction: [0.0, 0.0, 3.0],
        };
        let ring = coating_of(&round, 0.02).unwrap();
        let Body::Difference { from, .. } = &ring else {
            panic!("a ring is a difference");
        };
        let Body::Extrusion { outer, .. } = from.as_ref() else {
            panic!("an extrusion");
        };
        let c = Circle::of(&outer.0[0]).unwrap();
        assert!((c.radius - 0.17).abs() < 1e-9);
    }

    #[test]
    fn an_l_shape_keeps_its_corners_at_the_distance() {
        let l = Body::Extrusion {
            outer: Loop::polygon(&[
                [0.0, 0.0, 0.0],
                [0.2, 0.0, 0.0],
                [0.2, 0.02, 0.0],
                [0.02, 0.02, 0.0],
                [0.02, 0.2, 0.0],
                [0.0, 0.2, 0.0],
            ]),
            holes: Vec::new(),
            direction: [0.0, 0.0, 3.0],
        };
        assert!(coating_of(&l, 0.01).is_ok());
    }

    #[test]
    fn a_coating_thicker_than_a_gap_is_refused() {
        // A channel whose opening is 0.02 wide cannot take a coating of 0.02 on each side.
        let channel = Body::Extrusion {
            outer: Loop::polygon(&[
                [0.0, 0.0, 0.0],
                [0.1, 0.0, 0.0],
                [0.1, 0.1, 0.0],
                [0.06, 0.1, 0.0],
                [0.06, 0.02, 0.0],
                [0.04, 0.02, 0.0],
                [0.04, 0.1, 0.0],
                [0.0, 0.1, 0.0],
            ]),
            holes: Vec::new(),
            direction: [0.0, 0.0, 3.0],
        };
        assert!(coating_of(&channel, 0.02).is_err());
        assert!(coating_of(&channel, 0.002).is_ok());
    }
}
