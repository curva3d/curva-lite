//! The parts of a finished door: the stop goes with the leaf, and can have a name of its own, so that it can have its
//! own attributes and stays when the frame is left out.

use opo_engine::Part;

use crate::part_body::PartBody;

use crate::door_style::DoorStyle;
use crate::leaf_place::LeafPlace;
use crate::preview::bounds;

/// The name of the stop as a part. OPO makes it as a part of the frame.
const STOP: &str = "Stop";

fn is_frame(part: &Part) -> bool {
    part.part.as_deref() == Some("Frame")
}

/// Which of the frame's pieces, given by their widths, are the stop. OPO's stop is the narrowest: the lining and the
/// casing reach further out. A style with a stop of no width has none.
fn stops(widths: &[Option<f64>], has_stop: bool) -> Vec<bool> {
    let narrowest = widths.iter().flatten().copied().fold(f64::MAX, f64::min);
    widths
        .iter()
        .map(|w| has_stop && w.is_some_and(|w| w < narrowest + 0.001))
        .collect()
}

/// Where the stop goes across the frame when the leaf stands elsewhere. It lies behind the leaf. In the middle it gets
/// shorter, so that it still ends at the leaf; where no room is left behind the leaf, it stands mirrored on the other
/// side of the frame's middle.
fn moved_stop(part: Part, place: LeafPlace, across: f64, middle: f64) -> Part {
    let Some([low, high]) = bounds(&part.body).map(|b| [b[0][1], b[1][1]]) else {
        return part;
    };
    // The leaf moves away from the side that it starts at, where the stop touches it.
    let (near, far) = if across < 0.0 {
        (high, low)
    } else {
        (low, high)
    };
    let new_near = near + across;
    let has_room = (new_near - far) * (near - far) > 1e-6;
    let body = if place == LeafPlace::Centre && has_room {
        let share = (new_near - far) / (near - far);
        part.body
            .mapped(&|[x, y, z]: [f64; 3]| [x, far + (y - far) * share, z])
    } else {
        let by = 2.0 * middle - low - high;
        part.body.mapped(&|[x, y, z]: [f64; 3]| [x, y + by, z])
    };
    part.with_body(body)
}

/// The parts as the style wants them, when the leaf has moved by `across` over the frame. The stop gets its own name
/// only when it must be told from the frame, so that the doors of older files keep their parts: when the style gives the
/// stop attributes, or leaves the frame out.
pub(crate) fn finished(parts: Vec<Part>, style: &DoorStyle, across: f64) -> Vec<Part> {
    let named = !style.frame || style.attributes.parts.contains_key(STOP);
    if !named && across == 0.0 {
        return parts;
    }
    let widths: Vec<Option<f64>> = parts
        .iter()
        .map(|p| {
            let width = bounds(&p.body).map(|b| b[1][0] - b[0][0]);
            width.filter(|_| is_frame(p))
        })
        .collect();
    let is_stop = stops(&widths, style.stop_width > 0.0);
    let depth = parts
        .iter()
        .filter(|p| is_frame(p))
        .filter_map(|p| bounds(&p.body))
        .fold((f64::MAX, f64::MIN), |(l, h), b| {
            (l.min(b[0][1]), h.max(b[1][1]))
        });
    let middle = (depth.0 + depth.1) / 2.0;
    parts
        .into_iter()
        .zip(is_stop)
        .filter_map(|(mut p, stop)| {
            if stop && across != 0.0 {
                p = moved_stop(p, style.leaf_place, across, middle);
            }
            if stop && named {
                p.part = Some(STOP.into());
            }
            (style.frame || !is_frame(&p)).then_some(p)
        })
        .collect()
}

#[cfg(test)]
mod tests {
    use super::stops;

    #[test]
    fn a_stop_stays_the_stop_when_every_piece_is_as_wide() {
        let all = [Some(0.8), Some(0.8), None];
        assert_eq!(stops(&all, true), [true, true, false]);
        assert_eq!(stops(&all, false), [false, false, false]);
        assert_eq!(stops(&[Some(0.89), Some(0.79)], true), [false, true]);
    }
}
