//! Styles that draw their object from blocks of the file instead of from their own sizes. A block for the
//! model is the 3D look, a block for the plan is the look in plans and drawings.

use serde::{Deserialize, Serialize};

use crate::{Error, Result};

/// The blocks of a style. A block that is not given is drawn from the style itself, or left out.
#[derive(Debug, Clone, Default, PartialEq, Eq, Serialize, Deserialize)]
pub struct BlockSource {
    /// The name of the block for the model, or `None` for the style's own look in 3D.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub model: Option<String>,
    /// The name of the block for plans, or `None` for the style's own look in plans.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub plan: Option<String>,
}

impl BlockSource {
    /// Whether no block is used. Then the style is drawn from its own sizes, as it always was.
    pub fn is_empty(&self) -> bool {
        self.model.is_none() && self.plan.is_none()
    }

    /// A block must have a name. The file must hold it; that is looked at where the blocks are read.
    pub fn check(&self) -> Result<()> {
        let named = [&self.model, &self.plan].into_iter().flatten();
        if named.into_iter().any(|name| name.trim().is_empty()) {
            return Err(Error::new("A block of a style needs a name."));
        }
        Ok(())
    }
}
