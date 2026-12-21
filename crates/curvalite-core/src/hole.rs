//! What doors, windows and openings share about the hole they make: the named sizes of a style, what a
//! style goes into, a shape with straight sides, and the way a closed curve in the model becomes one. Only
//! this file knows how a curve becomes a shape, so that the three kinds cannot differ. A shape is a closed
//! run of points across and up, in metres: the middle of its lowest edge is at zero and the points go
//! anticlockwise, seen from the front.

use serde::{Deserialize, Serialize};

use crate::model::check_size;
use crate::plan::{Point, cross, dot, flat, segment_distance, sub, unit};
use crate::{Error, Result};

/// The corners of a shape, without the first one repeated at the end.
pub type Shape = Vec<Point>;

/// Points closer than this are the same, and a curve that is further from its plane is not flat.
const SAME: f64 = 1e-6;

/// The smallest area of a shape, in square metres.
const SMALLEST: f64 = 1e-6;

/// The name of the size that a new style starts with, as in VisualARQ 3.2.
pub const DEFAULT_SIZE: &str = "Default";

/// A size of a style, with a name such as `70 x 200`.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct NamedSize {
    /// The name. No other size of the style has it.
    pub name: String,
    /// Width of the hole.
    pub width: f64,
    /// Height of the hole.
    pub height: f64,
}

impl NamedSize {
    /// A size.
    pub fn new(name: &str, width: f64, height: f64) -> NamedSize {
        NamedSize {
            name: name.into(),
            width,
            height,
        }
    }
}

/// What a style goes into: the others are not noticed while placing.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(default)]
pub struct GoesInto {
    /// Walls.
    pub walls: bool,
    /// Curtain walls.
    pub curtain_walls: bool,
    /// Slabs.
    pub slabs: bool,
    /// Roofs.
    pub roofs: bool,
}

impl Default for GoesInto {
    /// As VisualARQ's styles start.
    fn default() -> Self {
        GoesInto {
            walls: true,
            curtain_walls: true,
            slabs: false,
            roofs: false,
        }
    }
}

/// What a closed curve gives: a shape, and where it stands.
#[derive(Debug, Clone, PartialEq)]
pub struct FromCurve {
    /// The middle of the lowest edge of the shape, as a point in the model.
    pub at: [f64; 3],
    /// The direction across, in plan.
    pub direction: Point,
    /// The corners.
    pub shape: Shape,
    /// Whether the curve stood upright. A level one gives a shape that is stood up.
    pub upright: bool,
}

/// Whether a shape is a rectangle with its sides across and up.
pub fn is_rectangle(shape: &[Point]) -> bool {
    let (width, height) = size_of(shape);
    shape.len() == 4
        && shape.iter().all(|p| {
            ((p[0].abs() - width / 2.0).abs() < SAME)
                && (p[1].abs() < SAME || (p[1] - height).abs() < SAME)
        })
}

/// How wide and how high a shape is.
pub fn size_of(shape: &[Point]) -> (f64, f64) {
    let (low, high) = bounds(shape);
    (high[0] - low[0], high[1] - low[1])
}

fn bounds(shape: &[Point]) -> (Point, Point) {
    let mut low = [f64::INFINITY; 2];
    let mut high = [f64::NEG_INFINITY; 2];
    for p in shape {
        for i in 0..2 {
            low[i] = low[i].min(p[i]);
            high[i] = high[i].max(p[i]);
        }
    }
    (low, high)
}

pub(crate) fn area(shape: &[Point]) -> f64 {
    let next = shape.iter().cycle().skip(1);
    shape
        .iter()
        .zip(next)
        .map(|(a, b)| cross(*a, *b))
        .sum::<f64>()
        / 2.0
}

/// Whether a shape can be a hole: three corners or more, real sizes, and sides that do not cross.
pub fn check(shape: &[Point]) -> Result<()> {
    if shape.len() < 3 || shape.iter().flatten().any(|v| !v.is_finite()) {
        return Err(Error::new("A shape needs three corners or more."));
    }
    let (width, height) = size_of(shape);
    check_size("The width of the shape", Some(width))?;
    check_size("The height of the shape", Some(height))?;
    if area(shape).abs() < SMALLEST {
        return Err(Error::new("The shape has no area."));
    }
    let n = shape.len();
    let side = |i: usize| [shape[i], shape[(i + 1) % n]];
    for i in 0..n {
        for j in i + 1..n {
            let next_to = j == i + 1 || (i == 0 && j == n - 1);
            if !next_to && segment_distance(side(i), side(j)) < SAME {
                return Err(Error::new("The sides of the shape cross each other."));
            }
        }
    }
    Ok(())
}

/// The same shape put where it belongs: its lowest edge on zero, its middle across at zero, and
/// its corners anticlockwise. Points that repeat are left out.
pub fn normalised(points: &[Point]) -> Result<Shape> {
    let mut shape: Shape = Vec::with_capacity(points.len());
    for p in points {
        if shape
            .last()
            .is_none_or(|last| dot(sub(*p, *last), sub(*p, *last)) > SAME * SAME)
        {
            shape.push(*p);
        }
    }
    if shape.len() > 1 && shape[0] == shape[shape.len() - 1] {
        shape.pop();
    }
    check(&shape)?;
    let (low, high) = bounds(&shape);
    let middle = (low[0] + high[0]) / 2.0;
    for p in &mut shape {
        *p = [p[0] - middle, p[1] - low[1]];
    }
    if area(&shape) < 0.0 {
        shape.reverse();
    }
    Ok(shape)
}

/// The shape as large as `size`, which is the size of the hole it is for.
pub fn scaled(shape: &[Point], from: (f64, f64), to: (f64, f64)) -> Shape {
    let (kx, ky) = (to.0 / from.0, to.1 / from.1);
    shape.iter().map(|p| [p[0] * kx, p[1] * ky]).collect()
}

/// The shape as seen from the other side.
pub fn mirrored(shape: &[Point]) -> Shape {
    shape.iter().rev().map(|p| [-p[0], p[1]]).collect()
}

/// What a closed curve, given as the corners of its straight sides, makes. An upright curve stands
/// where it is. A level one gives a shape of the same outline, stood up with its width along the x axis
/// of the world, and its middle at the middle of the curve.
pub fn from_curve(corners: &[[f64; 3]]) -> Result<FromCurve> {
    let mut points: Vec<[f64; 3]> = corners.to_vec();
    if points.len() > 1 && points[0] == points[points.len() - 1] {
        points.pop();
    }
    if points.len() < 3 || points.iter().flatten().any(|v| !v.is_finite()) {
        return Err(Error::new("The curve has too few corners."));
    }
    let z = points.iter().map(|p| p[2]);
    let (lowest, highest) = (
        z.clone().fold(f64::INFINITY, f64::min),
        z.fold(f64::NEG_INFINITY, f64::max),
    );
    if highest - lowest < SAME {
        return level(&points, lowest);
    }
    let first = flat(points[0]);
    let way = points
        .iter()
        .map(|p| sub(flat(*p), first))
        .find_map(unit)
        .ok_or_else(|| Error::new("The curve is not flat."))?;
    if points
        .iter()
        .any(|p| cross(way, sub(flat(*p), first)).abs() > SAME)
    {
        return Err(Error::new("The curve is neither level nor upright."));
    }
    let along: Vec<Point> = points
        .iter()
        .map(|p| [dot(sub(flat(*p), first), way), p[2]])
        .collect();
    let (low, high) = bounds(&along);
    let middle = (low[0] + high[0]) / 2.0;
    Ok(FromCurve {
        at: [
            first[0] + way[0] * middle,
            first[1] + way[1] * middle,
            low[1],
        ],
        direction: way,
        shape: normalised(&along)?,
        upright: true,
    })
}

fn level(points: &[[f64; 3]], z: f64) -> Result<FromCurve> {
    let plan: Vec<Point> = points.iter().map(|p| flat(*p)).collect();
    let (low, high) = bounds(&plan);
    Ok(FromCurve {
        at: [(low[0] + high[0]) / 2.0, (low[1] + high[1]) / 2.0, z],
        direction: [1.0, 0.0],
        shape: normalised(&plan)?,
        upright: false,
    })
}

/// Whether a list of sizes can be used: at least one, each with a name that the others do not
/// have, and each with a width and height that can be used.
pub fn check_sizes(sizes: &[NamedSize]) -> Result<()> {
    if sizes.is_empty() {
        return Err(Error::new("A style needs at least one size."));
    }
    for (i, size) in sizes.iter().enumerate() {
        if size.name.trim().is_empty() {
            return Err(Error::new("A size needs a name."));
        }
        let name = size.name.to_lowercase();
        if sizes[..i].iter().any(|s| s.name.to_lowercase() == name) {
            return Err(Error(format!("There are two sizes named “{}”.", size.name)));
        }
        check_size("A width", Some(size.width))?;
        check_size("A height", Some(size.height))?;
    }
    Ok(())
}

/// The size with this name.
pub fn find_size<'a>(sizes: &'a [NamedSize], name: &str) -> Result<&'a NamedSize> {
    sizes
        .iter()
        .find(|s| s.name == name)
        .ok_or_else(|| Error(format!("There is no size named “{name}”.")))
}

#[cfg(test)]
mod tests {
    use super::*;

    const SQUARE: [[f64; 3]; 5] = [
        [1.0, 0.0, 1.0],
        [3.0, 0.0, 1.0],
        [3.0, 0.0, 3.0],
        [1.0, 0.0, 3.0],
        [1.0, 0.0, 1.0],
    ];

    #[test]
    fn an_upright_curve_stands_where_it_is() {
        let made = from_curve(&SQUARE).unwrap();
        assert!(made.upright);
        assert_eq!(made.at, [2.0, 0.0, 1.0]);
        assert_eq!(size_of(&made.shape), (2.0, 2.0));
        assert!(area(&made.shape) > 0.0);
    }

    #[test]
    fn a_level_curve_is_stood_up() {
        let level: Vec<[f64; 3]> = SQUARE.iter().map(|p| [p[0], p[2], 0.5]).collect();
        let made = from_curve(&level).unwrap();
        assert!(!made.upright);
        assert_eq!(made.at, [2.0, 2.0, 0.5]);
    }

    #[test]
    fn a_slanted_curve_is_refused() {
        let slanted = [[0.0, 0.0, 0.0], [1.0, 0.0, 0.0], [1.0, 1.0, 1.0]];
        assert!(from_curve(&slanted).is_err());
    }

    #[test]
    fn a_shape_that_crosses_itself_is_refused() {
        let bow = [[0.0, 0.0], [1.0, 1.0], [1.0, 0.0], [0.0, 1.0]];
        assert!(check(&bow).is_err());
    }

    #[test]
    fn mirroring_keeps_the_corners_anticlockwise() {
        let made = from_curve(&SQUARE).unwrap();
        assert!(area(&mirrored(&made.shape)) > 0.0);
    }
}
