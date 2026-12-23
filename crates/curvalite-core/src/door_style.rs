//! Door styles: sizes, what the style goes into, and the parts of OPO's door that it can change.
//! Other shapes and glass wait for OPO (library 147, 151).

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::attributes::{self, StyleAttributes};
use crate::block_source::BlockSource;
use crate::door_handle::{HandleFrom, HandleSide};
use crate::hole::{DEFAULT_SIZE, GoesInto, NamedSize, check_sizes};
use crate::leaf_place::LeafPlace;

/// How the leaves of a door move. Swing is the default: older files have no other.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum OpeningKind {
    /// Hung on hinges and turned to open.
    #[default]
    Swing,
    /// Slid along a track to one side.
    Sliding,
    /// Hung in a frame, both sashes sliding up and down (a double hung window).
    Hung,
    /// Folded: the leaf is in panels that fold back along a track, to one side or both.
    Folding,
    /// Two leaves, each hung on its own side and turned to open.
    DoubleSwing,
    /// The leaf slides into a pocket in the wall, to one side.
    Pocket,
    /// Hung in a frame, the top sash and the bottom sash each sliding in its own half (a top and bottom hung window).
    TopBottomHung,
    /// The sash slides up its own height and steps out of the frame by its thickness, as an awning window does.
    Awning,
    /// The sash slides down its own height and steps out of the frame by its thickness, as a hopper window does.
    Hopper,
}

impl OpeningKind {
    /// Whether it is a swing door, the one that is left out of a file.
    pub fn is_swing(&self) -> bool {
        matches!(self, OpeningKind::Swing)
    }
}
use crate::model::{Door, check_size};
use crate::styles::{DOOR_STYLE, Style, check_name};
use crate::window_handle::{HandleLook, Plate};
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
    /// What the height is counted from: the floor, or the bottom, the middle or the top of the leaf.
    #[serde(default, skip_serializing_if = "HandleFrom::is_floor")]
    pub handle_from: HandleFrom,
    /// How deep the stop is, or `None` for OPO's own. It shows where the frame is not a block.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub stop_depth: Option<f64>,
    /// From the inner edge of the frame to the middle of the handle, or `None` for OPO's own.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub handle_edge: Option<f64>,
    /// Which side of the leaf has a handle.
    #[serde(default, skip_serializing_if = "HandleSide::is_both")]
    pub handle_side: HandleSide,
    /// Whether the leaf opens the other way than the object says: the same turn of its opening side.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub invert_opening: bool,
    /// Where the leaf stands in the frame: at the interior side as it starts, in the middle, or at the exterior side.
    #[serde(default, skip_serializing_if = "LeafPlace::is_interior")]
    pub leaf_place: LeafPlace,
    /// How the leaves move: swung on hinges, or slid along a track. Swing is what older files mean.
    #[serde(default, skip_serializing_if = "OpeningKind::is_swing")]
    pub opening: OpeningKind,
    /// Whether it has its frame. A style can leave it out; the stop and the leaf stay.
    #[serde(default = "yes", skip_serializing_if = "is_true")]
    pub frame: bool,
    /// What the handle and the plate under it look like.
    #[serde(flatten)]
    pub look: HandleLook,
    /// Blocks that draw it instead of its parts.
    #[serde(default, skip_serializing_if = "BlockSource::is_empty")]
    pub blocks: BlockSource,
    /// The definition that makes the shape, for a door made from a Grasshopper file. Its sizes are then plain inputs of the definition.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::grasshopper::GrasshopperStyle>,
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
        handle_from: HandleFrom::Floor,
        leaf_place: LeafPlace::Interior,
        opening: OpeningKind::Swing,
        frame: true,
        invert_opening: false,
        stop_depth: Some(0.03),
        handle_edge: Some(0.025),
        handle_side: HandleSide::Interior,
        look: HandleLook {
            plate: Plate::Rectangle,
            ..HandleLook::default()
        },
        blocks: BlockSource::default(),
        grasshopper: None,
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
        handle_from: HandleFrom::Floor,
        leaf_place: LeafPlace::Interior,
        opening: OpeningKind::Swing,
        frame: true,
        invert_opening: false,
        stop_depth: None,
        handle_edge: None,
        handle_side: HandleSide::Both,
        look: HandleLook::default(),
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
    const LATEST: u32 = 3;
    const PLAIN: u32 = 1;
    const PART: &'static str = "sizes and parts";

    fn needs_newest(&self) -> bool {
        self.stop_depth.is_some()
            || self.handle_edge.is_some()
            || !self.handle_side.is_both()
            || self.look.is_new()
    }

    fn needs_015(&self) -> bool {
        !self.opening.is_swing()
    }

    fn needs_latest(&self) -> bool {
        !self.handle_from.is_floor() || self.look.is_round() || self.invert_opening
    }

    // The attributes of the stop are kept by 0.1.3, but it would not show them.
    fn needs_next(&self) -> bool {
        self.grasshopper.is_some()
            || !self.leaf_place.is_interior()
            || !self.frame
            || self.attributes.parts.contains_key("Stop")
    }

    // The stop is a part of its own when the frame is left out, and then keeps the look it had.
    fn follows_part(&self) -> Option<(&'static str, &'static str)> {
        (!self.frame).then_some(("Stop", "Frame"))
    }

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
        if let Some(gh) = &self.grasshopper {
            gh.check()?;
        }
        check_size("The frame width", Some(self.frame_width))?;
        check_size("The frame depth", self.frame_depth)?;
        check_size("The leaf thickness", Some(self.leaf_thickness))?;
        if self.stop_width < 0.0 || !self.stop_width.is_finite() {
            return Err(Error::new("The stop width cannot be less than zero."));
        }
        self.blocks.check()?;
        check_size("The stop depth", self.stop_depth)?;
        check_size("The handle distance from the edge", self.handle_edge)?;
        if self.handle_from == HandleFrom::Middle {
            if !self.handle_height.is_finite() {
                return Err(Error::new("The handle height must be a number."));
            }
            return Ok(());
        }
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
            // The colours of the parts do not change the shape, but the name of a part that has attributes of its own does
            // (the stop, in door_parts), so only the names of the parts are kept.
            attributes: StyleAttributes {
                parts: self
                    .attributes
                    .parts
                    .keys()
                    .map(|name| (name.clone(), Default::default()))
                    .collect(),
                ..StyleAttributes::default()
            },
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
        let own = (style != &*LEGACY).then(|| style.clone());
        // What Rhino got from a definition holds as long as the style is the same, as when a file is read.
        if own != self.door_style {
            self.hole_box = None;
            self.hole_shape = None;
        }
        self.door_style = own;
        crate::grasshopper::keep_values(self);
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

fn yes() -> bool {
    true
}

fn is_true(b: &bool) -> bool {
    *b
}
