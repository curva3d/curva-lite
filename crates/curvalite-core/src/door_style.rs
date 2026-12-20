//! Door styles: sizes, what the style goes into, and the parts of OPO's door that it can change.
//! Double, sliding and folding doors, other shapes and glass wait for OPO (library 147, 151).

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::attributes::{self, StyleAttributes};
use crate::block_source::BlockSource;
use crate::hole::{DEFAULT_SIZE, GoesInto, NamedSize, check_sizes};
use crate::model::{Door, check_size};
use crate::styles::{DOOR_STYLE, Style, check_name};
use crate::{Error, Result};

/// A door style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct DoorStyle {
    /// Name. No other door style in the file has it.
    pub name: String,
    /// The sizes a door of this style can have. The first one is the start.
    pub sizes: Vec<NamedSize>,
    /// What it goes into.
    pub goes_into: GoesInto,
    /// Width of the frame, as seen from the front.
    pub frame_width: f64,
    /// Depth of the frame through the wall, or `None` for as deep as the wall. A door that stands
    /// free is then 200 mm deep.
    pub frame_depth: Option<f64>,
    /// Width of the stop that the leaf closes against.
    pub stop_width: f64,
    /// Thickness of the leaf.
    pub leaf_thickness: f64,
    /// Whether the leaf has a handle.
    pub handle: bool,
    /// Height of the handle above the floor.
    pub handle_height: f64,
    /// Blocks that draw it instead of its parts.
    #[serde(default, skip_serializing_if = "BlockSource::is_empty")]
    pub blocks: BlockSource,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

/// What a new file starts with: frame 50 x 100 mm, stop 20 mm, a leaf of 50 mm and a lever 900 mm above the floor.
fn hinged() -> DoorStyle {
    DoorStyle {
        name: DOOR_STYLE.into(),
        sizes: vec![NamedSize::new(DEFAULT_SIZE, 0.9, 2.0)],
        goes_into: GoesInto::default(),
        frame_width: 0.05,
        frame_depth: Some(0.1),
        stop_width: 0.02,
        leaf_thickness: 0.05,
        handle: true,
        handle_height: 0.9,
        blocks: BlockSource::default(),
        attributes: StyleAttributes::default(),
    }
}

/// What the first door style was before the starting values were those of the tries. A door of an older file that has no
/// style of its own in its record still means this one.
fn legacy() -> DoorStyle {
    DoorStyle {
        frame_width: 0.017,
        frame_depth: None,
        stop_width: 0.015,
        leaf_thickness: 0.04,
        handle: false,
        handle_height: 1.0,
        ..hinged()
    }
}

static STARTING: LazyLock<[DoorStyle; 1]> = LazyLock::new(|| [hinged()]);
static LEGACY: LazyLock<DoorStyle> = LazyLock::new(legacy);

/// The door styles that a new file has.
pub fn starting_door_styles() -> &'static [DoorStyle] {
    &*STARTING
}

impl Style for DoorStyle {
    const VERSION: u32 = 2;
    const PLAIN: u32 = 1;
    const PART: &'static str = "sizes and parts";

    fn of(&self) -> &'static str {
        "door"
    }

    fn starting_like(&self) -> &'static [DoorStyle] {
        starting_door_styles()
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

    /// OPO says whether the sizes fit its limits. That needs its objects, so it is asked later.
    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        attributes::check(self)?;
        check_sizes(&self.sizes)?;
        check_size("The frame width", Some(self.frame_width))?;
        check_size("The frame depth", self.frame_depth)?;
        check_size("The leaf thickness", Some(self.leaf_thickness))?;
        if self.stop_width < 0.0 || !self.stop_width.is_finite() {
            return Err(Error::new("The stop width cannot be less than zero."));
        }
        self.blocks.check()?;
        check_size("The handle height", Some(self.handle_height))
    }
}

impl DoorStyle {
    /// What decides the shape besides the size: the style without its name and sizes.
    pub fn plan(&self) -> DoorStyle {
        DoorStyle {
            name: String::new(),
            sizes: Vec::new(),
            goes_into: GoesInto::default(),
            blocks: BlockSource::default(),
            attributes: StyleAttributes::default(),
            ..self.clone()
        }
    }
}

impl Door {
    /// Its door style, when it is a door.
    pub fn door_style(&self) -> Result<&DoorStyle> {
        match &self.door_style {
            Some(style) => Ok(style),
            None if self.settings.style == DOOR_STYLE => Ok(&LEGACY),
            None => Err(Error(format!(
                "There is no door style named “{}”.",
                self.settings.style
            ))),
        }
    }

    /// Give it a door style. The first style, as every file starts with it, is not kept in the record.
    pub(crate) fn set_door_style(&mut self, style: &DoorStyle) {
        self.settings.style.clone_from(&style.name);
        self.door_style = (style != &*LEGACY).then(|| style.clone());
    }
}

impl Door {
    /// How its parts look, as the style of a door, an opening or a window says.
    pub(crate) fn looks(&self) -> crate::attributes::Looks {
        match self.kind {
            crate::model::DoorKind::Door => self.door_style().map(Style::looks).unwrap_or_default(),
            crate::model::DoorKind::Opening => {
                self.opening_style().map(Style::looks).unwrap_or_default()
            }
            crate::model::DoorKind::Window => {
                self.style.as_ref().map(Style::looks).unwrap_or_default()
            }
        }
    }
}
