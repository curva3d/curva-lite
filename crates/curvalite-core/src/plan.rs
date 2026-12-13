//! Small helpers for points and directions in plan.

/// A point or direction in plan.
pub type Point = [f64; 2];

/// `a + b`.
pub fn add(a: Point, b: Point) -> Point {
    [a[0] + b[0], a[1] + b[1]]
}

/// `a - b`.
pub fn sub(a: Point, b: Point) -> Point {
    [a[0] - b[0], a[1] - b[1]]
}

/// `a` times `k`.
pub fn scale(a: Point, k: f64) -> Point {
    [a[0] * k, a[1] * k]
}

/// The dot product.
pub fn dot(a: Point, b: Point) -> f64 {
    a[0] * b[0] + a[1] * b[1]
}

/// The cross product: positive when `b` is to the left of `a`.
pub fn cross(a: Point, b: Point) -> f64 {
    a[0] * b[1] - a[1] * b[0]
}

/// The length of a vector.
pub fn length(a: Point) -> f64 {
    a[0].hypot(a[1])
}

/// The distance between two points.
pub fn distance(a: Point, b: Point) -> f64 {
    length(sub(a, b))
}

/// The direction of a vector with length 1, or `None` for a vector with no length.
pub fn unit(a: Point) -> Option<Point> {
    let l = length(a);
    (l > 1e-12 && l.is_finite()).then(|| scale(a, 1.0 / l))
}

/// The direction turned a quarter turn to the left.
pub fn left_of(a: Point) -> Point {
    [-a[1], a[0]]
}

/// The point at `along` from `origin` in `direction`, then `left` to its left.
pub fn offset(origin: Point, direction: Point, along: f64, left: f64) -> Point {
    add(
        add(origin, scale(direction, along)),
        scale(left_of(direction), left),
    )
}

/// The x and y of a point in space.
pub fn flat(p: [f64; 3]) -> Point {
    [p[0], p[1]]
}

/// How far along the segment (0 to 1) its nearest point to `p` is, and how far away `p` is.
pub fn nearest_on_segment(p: Point, a: Point, b: Point) -> (f64, f64) {
    let d = sub(b, a);
    let l2 = dot(d, d);
    let t = if l2 < 1e-24 {
        0.0
    } else {
        (dot(sub(p, a), d) / l2).clamp(0.0, 1.0)
    };
    (t, distance(p, add(a, scale(d, t))))
}

/// Where two lines cross: the distance along each from its own point, or `None` when they are
/// parallel. Directions have length 1.
pub fn crossing(p: Point, d: Point, q: Point, e: Point) -> Option<(f64, f64)> {
    let k = cross(d, e);
    if k.abs() < 1e-6 {
        return None;
    }
    let w = sub(q, p);
    Some((cross(w, e) / k, cross(w, d) / k))
}

/// The shortest distance between two segments.
pub fn segment_distance(a: [Point; 2], b: [Point; 2]) -> f64 {
    let side = |p: Point, s: [Point; 2]| cross(sub(s[1], s[0]), sub(p, s[0]));
    let apart = |s: [Point; 2], t: [Point; 2]| side(t[0], s) * side(t[1], s) < 0.0;
    if apart(a, b) && apart(b, a) {
        return 0.0;
    }
    let end = |p: Point, s: [Point; 2]| nearest_on_segment(p, s[0], s[1]).1;
    end(a[0], b)
        .min(end(a[1], b))
        .min(end(b[0], a))
        .min(end(b[1], a))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn crossing_segments_have_no_distance() {
        let d = segment_distance([[-1.0, 0.0], [1.0, 0.0]], [[0.0, -1.0], [0.0, 1.0]]);
        assert_eq!(d, 0.0);
        let d = segment_distance([[0.0, 0.0], [1.0, 0.0]], [[2.0, -1.0], [2.0, 1.0]]);
        assert_eq!(d, 1.0);
    }

    #[test]
    fn left_is_a_quarter_turn() {
        assert_eq!(offset([1.0, 1.0], [1.0, 0.0], 2.0, 3.0), [3.0, 4.0]);
    }
}
