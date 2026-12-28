//! Styles made with Grasshopper were taken out of Curva Lite (the owner's decision, 27 December 2026). A file that
//! still holds one is refused with the reason below, and nothing is written back.

use serde::de::IgnoredAny;
use serde::{Deserialize, Deserializer, Serialize};

use crate::{Error, Result};

/// What the user reads about a file that holds a style made with Grasshopper. The file still opens in 0.1.5.
pub(crate) const REMOVED: &str = "This file has styles made with Grasshopper, which were taken out of Curva Lite. This version leaves the file as it is, and its commands do not work in it. The file still opens in Curva Lite 0.1.5.";

/// That a saved style has a Grasshopper definition. What the definition says is not read.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Definition;

impl<'de> Deserialize<'de> for Definition {
    fn deserialize<D: Deserializer<'de>>(from: D) -> std::result::Result<Self, D::Error> {
        IgnoredAny::deserialize(from).map(|_| Definition)
    }
}

/// Refuses a style that holds a Grasshopper definition, whatever that definition is.
pub(crate) fn refuse_removed(definition: Option<&Definition>) -> Result<()> {
    match definition {
        Some(_) => Err(Error::new(REMOVED)),
        None => Ok(()),
    }
}
