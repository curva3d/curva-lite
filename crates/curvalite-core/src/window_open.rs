//! How far the sashes of a window have moved from the closed position at the aperture the user set. OPO makes a window
//! closed, so the movement is done here, on our side, in step with the aperture from 0 to 100. Mark this for removal when
//! OPO moves the sashes itself (opo-format/library#133).

use opo_engine::Part;

use crate::part_body::PartBody;
use crate::preview::bounds;

/// The share of the movement of a sash that the aperture gives: 0 closed, 1 when the aperture is 100.
pub(crate) fn share(aperture: f64) -> f64 {
    (aperture / 100.0).clamp(0.0, 1.0)
}

/// The height and the thickness of the sash, from the parts with these names, when there are any.
pub(crate) fn sash_size(parts: &[Part], names: &[&str]) -> Option<(f64, f64)> {
    let boxes: Vec<[[f64; 3]; 2]> = parts
        .iter()
        .filter(|p| p.part.as_deref().is_some_and(|n| names.contains(&n)))
        .filter_map(|p| bounds(&p.body))
        .collect();
    if boxes.is_empty() {
        return None;
    }
    let low = boxes.iter().fold(f64::MAX, |l, b| l.min(b[0][2]));
    let high = boxes.iter().fold(f64::MIN, |h, b| h.max(b[1][2]));
    let (near, far) = boxes.iter().fold((f64::MAX, f64::MIN), |(n, f), b| {
        (n.min(b[0][1]), f.max(b[1][1]))
    });
    Some((high - low, far - near))
}

/// The same parts with those that have these names moved: `up` along the height of the window and `out` across its
/// thickness, away from the frame.
pub(crate) fn moved(parts: Vec<Part>, names: &[&str], up: f64, out: f64) -> Vec<Part> {
    if up == 0.0 && out == 0.0 {
        return parts;
    }
    parts
        .into_iter()
        .map(|p| {
            if p.part.as_deref().is_some_and(|n| names.contains(&n)) {
                let body = p.body.mapped(&|[x, y, z]: [f64; 3]| [x, y + out, z + up]);
                p.with_body(body)
            } else {
                p
            }
        })
        .collect()
}

/// The parts that move with a sash.
pub(crate) const SASH_PARTS: &[&str] = &["Sash", "Glazing", "Glazing bars", "Hardware"];

fn is_sash_part(p: &Part) -> bool {
    p.part.as_deref().is_some_and(|n| SASH_PARTS.contains(&n))
}

/// The middle of a part along an axis, from its box.
fn centre_of(p: &Part, axis: usize) -> Option<f64> {
    bounds(&p.body).map(|b| (b[0][axis] + b[1][axis]) / 2.0)
}

/// The same parts with those that `pick` takes moved by `by`.
fn shifted(parts: Vec<Part>, pick: impl Fn(&Part) -> bool, by: [f64; 3]) -> Vec<Part> {
    parts
        .into_iter()
        .map(|p| {
            if pick(&p) {
                let mut moved = p;
                moved.body = moved
                    .body
                    .mapped(&|[x, y, z]: [f64; 3]| [x + by[0], y + by[1], z + by[2]]);
                moved
            } else {
                p
            }
        })
        .collect()
}

/// The boxes of the sashes along an axis, as (low, high) of the parts named as sashes.
fn sash_span(parts: &[Part], axis: usize) -> Option<(f64, f64)> {
    let boxes: Vec<[[f64; 3]; 2]> = parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Sash"))
        .filter_map(|p| bounds(&p.body))
        .collect();
    if boxes.is_empty() {
        return None;
    }
    let low = boxes.iter().fold(f64::MAX, |l, b| l.min(b[0][axis]));
    let high = boxes.iter().fold(f64::MIN, |h, b| h.max(b[1][axis]));
    Some((low, high))
}

/// The parts of a single hung window with its lower sash slid up by the share of its height. The two sashes are on
/// two tracks, the lower on the room side (smaller y) and the upper on the outer side, so they are split by depth;
/// the upper sash stays where it is.
pub(crate) fn hung_lift(parts: Vec<Part>, share: f64) -> Vec<Part> {
    let Some((near, far)) = sash_span(&parts, 1) else {
        return parts;
    };
    if share == 0.0 {
        return parts;
    }
    let split = (near + far) / 2.0;
    let lower = |p: &Part| is_sash_part(p) && centre_of(p, 1).is_some_and(|y| y < split);
    let (bottom, top) = parts
        .iter()
        .filter(|p| p.part.as_deref() == Some("Sash") && centre_of(p, 1).is_some_and(|y| y < split))
        .filter_map(|p| bounds(&p.body))
        .fold((f64::MAX, f64::MIN), |(l, h), b| {
            (l.min(b[0][2]), h.max(b[1][2]))
        });
    if top <= bottom {
        return parts;
    }
    shifted(parts, lower, [0.0, 0.0, share * (top - bottom)])
}

/// The parts of a sliding window with its sashes slid by the share of their own widths: the sash on the left moves to
/// the right, and the sash on the right moves to the left, each by its width.
pub(crate) fn slide_apart(parts: Vec<Part>, share: f64) -> Vec<Part> {
    let Some((low, high)) = sash_span(&parts, 0) else {
        return parts;
    };
    if share == 0.0 {
        return parts;
    }
    let mid = (low + high) / 2.0;
    let width = |left: bool| {
        let boxes: Vec<[[f64; 3]; 2]> = parts
            .iter()
            .filter(|p| {
                p.part.as_deref() == Some("Sash")
                    && centre_of(p, 0).is_some_and(|x| (x < mid) == left)
            })
            .filter_map(|p| bounds(&p.body))
            .collect();
        let l = boxes.iter().fold(f64::MAX, |l, b| l.min(b[0][0]));
        let h = boxes.iter().fold(f64::MIN, |h, b| h.max(b[1][0]));
        h - l
    };
    let (left, right) = (width(true), width(false));
    // One pass, deciding each part from where it stood before any move.
    parts
        .into_iter()
        .map(|p| {
            let Some(x) = centre_of(&p, 0).filter(|_| is_sash_part(&p)) else {
                return p;
            };
            let dx = if x < mid {
                share * left
            } else {
                -share * right
            };
            let mut moved = p;
            moved.body = moved.body.mapped(&|[x, y, z]: [f64; 3]| [x + dx, y, z]);
            moved
        })
        .collect()
}

#[cfg(test)]
mod tests {
    use super::share;

    #[test]
    fn the_aperture_is_a_share_from_closed_to_open() {
        assert_eq!(share(0.0), 0.0);
        assert_eq!(share(50.0), 0.5);
        assert_eq!(share(100.0), 1.0);
        assert_eq!(share(150.0), 1.0, "past 100 is still fully open");
        assert_eq!(share(-5.0), 0.0);
    }
}
