//! Opening styles: sizes, a shape with straight sides, and what the style goes into. OPO's opening has no
//! frame, so a style has none either (library 151 for the rest).

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::attributes::{self, StyleAttributes};
use crate::block_source::BlockSource;
use crate::hole::{self, DEFAULT_SIZE, GoesInto, NamedSize, Shape, check_sizes};
use crate::model::Door;
use crate::styles::{Style, check_name};
use crate::{Error, Result};

/// The name of the opening style that every file has.
pub const OPENING_STYLE: &str = "Standard";

/// An opening style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct OpeningStyle {
    /// Name. No other opening style in the file has it.
    pub name: String,
    /// The sizes an opening of this style can have. The first one is the start.
    pub sizes: Vec<NamedSize>,
    /// The shape of the hole when it is not a rectangle: straight sides through these corners. The size of an
    /// opening stretches it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub shape: Option<Shape>,
    /// What it goes into.
    pub goes_into: GoesInto,
    /// Blocks that draw it instead of its parts.
    #[serde(default, skip_serializing_if = "BlockSource::is_empty")]
    pub blocks: BlockSource,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

static STARTING: LazyLock<[OpeningStyle; 1]> = LazyLock::new(|| {
    [OpeningStyle {
        name: OPENING_STYLE.into(),
        sizes: vec![NamedSize::new(DEFAULT_SIZE, 0.9, 1.0)],
        shape: None,
        goes_into: GoesInto::default(),
        blocks: BlockSource::default(),
        attributes: StyleAttributes::default(),
    }]
});

/// The opening styles that a new file has.
pub fn starting_opening_styles() -> &'static [OpeningStyle] {
    &*STARTING
}

impl Style for OpeningStyle {
    const VERSION: u32 = 2;
    const PLAIN: u32 = 1;
    const PART: &'static str = "sizes and shape";

    fn of(&self) -> &'static str {
        "opening"
    }

    fn starting_like(&self) -> &'static [OpeningStyle] {
        starting_opening_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn has_blocks(&self) -> bool {
        !self.blocks.is_empty()
    }

    fn attributes(&self) -> &StyleAttributes {
        &self.attributes
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        attributes::check(self)?;
        check_sizes(&self.sizes)?;
        self.blocks.check()?;
        self.shape.as_deref().map_or(Ok(()), hole::check)
    }
}

impl Door {
    /// Its opening style, when it is an opening.
    pub fn opening_style(&self) -> Result<&OpeningStyle> {
        match &self.opening_style {
            Some(style) => Ok(style),
            None if self.settings.style == OPENING_STYLE => Ok(&starting_opening_styles()[0]),
            None => Err(Error(format!(
                "There is no opening style named “{}”.",
                self.settings.style
            ))),
        }
    }

    /// Give it an opening style.
    pub(crate) fn set_opening_style(&mut self, style: &OpeningStyle) {
        self.settings.style.clone_from(&style.name);
        self.opening_style = (style != &starting_opening_styles()[0]).then(|| style.clone());
    }
}
