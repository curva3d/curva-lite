//! The frame round the edge of a curtain wall style: whether it is there, and the profile of its members. Each
//! of the two profiles, for the top and bottom and for the sides, is saved, though until OPO can take two the
//! engine gets the side profile for all of the edge, and the window sets both to the same value.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json, json};

use crate::{Error, Result};

/// Narrowest and widest face of a member of the frame, in metres, as OPO takes them.
const WIDTH: (f64, f64) = (0.02, 0.3);
/// Shallowest and deepest of a member of the frame, in metres, as OPO takes them.
const DEPTH: (f64, f64) = (0.03, 0.6);

/// The width and depth of one profile of the frame.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Profile {
    /// Width of the face, in metres.
    pub width: f64,
    /// Depth from the face into the wall, in metres.
    pub depth: f64,
}

/// The frame round the edge of a curtain wall style. A style without one keeps the members of its mullions and
/// transoms round the edge, as it did before.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Frame {
    /// Whether the frame is there. Off leaves the jambs, the head and the sill out; the corner posts stay.
    pub on: bool,
    /// The top and bottom members.
    pub top_and_bottom: Profile,
    /// The side members.
    pub sides: Profile,
}

impl Frame {
    /// A frame with one profile for all of its members, as the window gives it until the two can differ.
    pub fn with_one_profile(width: f64, depth: f64) -> Self {
        let profile = Profile { width, depth };
        Self {
            on: true,
            top_and_bottom: profile,
            sides: profile,
        }
    }

    /// Checks the sizes of both profiles against what OPO takes.
    pub fn check(&self) -> Result<()> {
        for (name, profile) in [
            ("top and bottom", self.top_and_bottom),
            ("sides", self.sides),
        ] {
            if !(WIDTH.0..=WIDTH.1).contains(&profile.width) {
                return Err(Error::new(format!(
                    "The frame's {name} is from {} to {} m wide, not {} m.",
                    WIDTH.0, WIDTH.1, profile.width
                )));
            }
            if !(DEPTH.0..=DEPTH.1).contains(&profile.depth) {
                return Err(Error::new(format!(
                    "The frame's {name} is from {} to {} m deep, not {} m.",
                    DEPTH.0, DEPTH.1, profile.depth
                )));
            }
        }
        Ok(())
    }

    /// The values OPO takes for the edge of a curtain wall: the frame on or off, and the side profile for all of
    /// the edge until it can take one for the top and bottom too.
    pub fn opo_values(&self, values: &mut Map<String, Json>) {
        values.insert("has_edge_frame".into(), json!(self.on));
        values.insert("edge_profile".into(), json!(true));
        values.insert("edge_width".into(), json!(self.sides.width));
        values.insert("edge_depth".into(), json!(self.sides.depth));
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn one_profile_is_saved_in_both_slots() {
        let frame = Frame::with_one_profile(0.05, 0.15);
        assert_eq!(frame.top_and_bottom, frame.sides);
        assert!(frame.on);
    }

    #[test]
    fn a_size_outside_what_opo_takes_is_refused_with_a_message() {
        let width = Frame::with_one_profile(0.5, 0.15).check().unwrap_err();
        assert!(width.to_string().contains("wide"), "{width}");
        let depth = Frame::with_one_profile(0.05, 0.01).check().unwrap_err();
        assert!(depth.to_string().contains("deep"), "{depth}");
    }

    #[test]
    fn the_engine_gets_the_side_profile_and_the_frame_on_or_off() {
        let mut values = Map::new();
        Frame::with_one_profile(0.05, 0.15).opo_values(&mut values);
        assert_eq!(values["has_edge_frame"], json!(true));
        assert_eq!(values["edge_width"], json!(0.05));
        assert_eq!(values["edge_depth"], json!(0.15));
        let mut off = Frame::with_one_profile(0.05, 0.15);
        off.on = false;
        let mut values = Map::new();
        off.opo_values(&mut values);
        assert_eq!(values["has_edge_frame"], json!(false));
    }
}
