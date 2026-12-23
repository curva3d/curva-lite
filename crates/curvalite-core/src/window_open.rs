//! How far the sashes of a window have moved from the closed position at the aperture the user set. OPO makes a window
//! closed, so the movement is done here, on our side, in step with the aperture from 0 to 100. Mark this for removal when
//! OPO moves the sashes itself (opo-format/library#133).

use opo_engine::Part;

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
                Part {
                    body: p.body.mapped(&|[x, y, z]: [f64; 3]| [x, y + out, z + up]),
                    ..p
                }
            } else {
                p
            }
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
