//! The path of a railing: what is refused, and where it runs when it is moved sideways.

use crate::plan::{Point, add, distance, dot, flat, left_of, scale, sub, unit};
use crate::{Error, Result};

/// A point in space.
pub(crate) type Space = [f64; 3];

/// Points that are closer together than this are the same.
pub(crate) const SAME: f64 = 1e-6;

/// The smallest angle between two stretches at a corner, in degrees. With the first style, the
/// balusters next to a corner of 8.3 degrees go through each other.
const SHARPEST: f64 = 10.0;

pub(crate) fn length(path: &[Space]) -> f64 {
    let stretch = |p: &[Space]| distance(flat(p[0]), flat(p[1])).hypot(p[1][2] - p[0][2]);
    path.windows(2).map(stretch).sum()
}

/// The direction of each stretch in plan. A path that no railing can stand on is refused.
fn directions(path: &[Space]) -> Result<Vec<Point>> {
    if path.len() < 2 {
        return Err(Error::new(
            "The path of a railing needs at least two points.",
        ));
    }
    let direction = |p: &[Space]| {
        let run = sub(flat(p[1]), flat(p[0]));
        let rises = (p[1][2] - p[0][2]).abs() > SAME;
        match unit(run).filter(|_| crate::plan::length(run) > SAME) {
            Some(direction) => Ok(direction),
            None if rises => Err(Error::new(
                "The path goes straight up. A railing needs a path that also goes sideways.",
            )),
            None => Err(Error::new(
                "Two points of the path are at the same place. Move or leave out one of them.",
            )),
        }
    };
    let all: Vec<Point> = path.windows(2).map(direction).collect::<Result<_>>()?;
    let sharpest = -SHARPEST.to_radians().cos();
    if all.windows(2).any(|d| dot(d[0], d[1]) < sharpest) {
        return Err(Error(format!(
            "The path turns back on itself. The angle between two stretches must be at least \
             {SHARPEST}°."
        )));
    }
    Ok(all)
}

/// The path at this distance to its left, with a mitre at each corner. Every point keeps its
/// height.
pub(crate) fn moved_aside(path: &[Space], left: f64) -> Result<Vec<Space>> {
    let along = directions(path)?;
    if left == 0.0 {
        return Ok(path.to_vec());
    }
    let last = along.len() - 1;
    let moved = path.iter().enumerate().map(|(i, p)| {
        let (before, after) = (along[i.saturating_sub(1)], along[i.min(last)]);
        let to = add(left_of(before), left_of(after));
        let [x, y] = add(flat(*p), scale(to, left / (1.0 + dot(before, after))));
        [x, y, p[2]]
    });
    let moved: Vec<Space> = moved.collect();
    let stretches = moved.windows(2).zip(&along);
    for (p, direction) in stretches {
        if dot(sub(flat(p[1]), flat(p[0])), *direction) < SAME {
            return Err(Error::new(
                "The railing lies so far beside its path that a stretch has no length left. Make \
                 the alignment offset smaller.",
            ));
        }
    }
    Ok(moved)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn near(a: &[Space], b: &[Space]) -> bool {
        let values = a.as_flattened().iter().zip(b.as_flattened());
        a.len() == b.len() && values.into_iter().all(|(p, q)| (p - q).abs() < 1e-9)
    }

    #[test]
    fn a_corner_is_moved_with_a_mitre() {
        let path = [[0.0, 0.0, 0.0], [3.0, 0.0, 1.0], [3.0, 2.0, 1.0]];
        let left = moved_aside(&path, 0.5).unwrap();
        assert!(near(
            &left,
            &[[0.0, 0.5, 0.0], [2.5, 0.5, 1.0], [2.5, 2.0, 1.0]]
        ));
        let right = moved_aside(&path, -0.5).unwrap();
        assert!(near(
            &right,
            &[[0.0, -0.5, 0.0], [3.5, -0.5, 1.0], [3.5, 2.0, 1.0]]
        ));
    }

    #[test]
    fn a_stretch_that_is_gone_is_refused() {
        let path = [
            [0.0, 0.0, 0.0],
            [3.0, 0.0, 0.0],
            [3.0, 1.0, 0.0],
            [0.0, 1.0, 0.0],
        ];
        assert!(moved_aside(&path, 0.4).is_ok());
        assert!(moved_aside(&path, 0.5).unwrap_err().0.contains("beside"));
    }

    #[test]
    fn the_sharpest_corner_is_ten_degrees() {
        let turned = |angle: f64| {
            let (sin, cos) = angle.to_radians().sin_cos();
            let path = [[0.0, 0.0, 0.0], [2.0, 0.0, 0.0], [2.0 - cos, sin, 0.0]];
            directions(&path)
        };
        assert!(turned(10.01).is_ok());
        assert!(turned(9.99).unwrap_err().0.contains("turns back"));
        assert!(turned(0.0).is_err());
    }
}
