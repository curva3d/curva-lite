//! The turn of the mullion and transom profiles of a curtain wall style: how far each one is turned about its own
//! axis. A style without turns keeps all of them at 0 degrees, as before.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json, json};

use crate::{Error, Result};

/// The turn of each kind of profile, in degrees, as OPO takes them.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Turns {
    /// Turn of the upright members, in degrees.
    pub mullion: f64,
    /// Turn of the level members, in degrees.
    pub transom: f64,
}

impl Turns {
    /// Checks both turns are within a half turn either way.
    pub fn check(&self) -> Result<()> {
        for (name, turn) in [("mullions", self.mullion), ("transoms", self.transom)] {
            if !(-180.0..=180.0).contains(&turn) {
                return Err(Error::new(format!(
                    "The turn of the {name} is from -180 to 180 degrees, not {turn}."
                )));
            }
        }
        Ok(())
    }

    /// The values OPO takes for the turns.
    pub fn opo_values(&self, values: &mut Map<String, Json>) {
        values.insert("mullion_turn".into(), json!(self.mullion));
        values.insert("transom_turn".into(), json!(self.transom));
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_turn_beyond_a_half_turn_is_refused_with_a_message() {
        let refused = Turns {
            mullion: 200.0,
            transom: 0.0,
        }
        .check()
        .unwrap_err();
        assert!(refused.to_string().contains("mullions"), "{refused}");
    }

    #[test]
    fn the_turns_reach_the_engine_under_their_own_keys() {
        let mut values = Map::new();
        Turns {
            mullion: 90.0,
            transom: 0.0,
        }
        .opo_values(&mut values);
        assert_eq!(values["mullion_turn"], json!(90.0));
        assert_eq!(values["transom_turn"], json!(0.0));
    }
}
