//! Windows: their styles, and what they have that doors do not. In the model a window is a
//! [`Door`], so everything about its wall and its place is the same code.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::attributes::{self, StyleAttributes};
use crate::block_source::BlockSource;
use crate::door_handle::HandleFrom;
use crate::door_style::OpeningKind;
use crate::edit::Edit;
use crate::hole::{self, DEFAULT_SIZE, GoesInto, NamedSize, Shape, check_sizes};
use crate::leaf_place::LeafPlace;
use crate::model::{Door, DoorKind, DoorSettings, Model, check_size};
use crate::styles::{self, Style, Styled, check_name};
use crate::window_handle::HandleLook;
use crate::{Error, Result};

/// The starting window style.
pub const WINDOW_STYLE: &str = "One leaf";

/// The most leaves side by side that OPO makes.
const MOST_LEAVES: usize = 3;

/// How a leaf opens.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Leaf {
    /// Not at all: glass in the frame.
    Fixed,
    /// At the side, with its hinges towards the start of the wall.
    SideStart,
    /// At the side, with its hinges towards the end of the wall.
    SideEnd,
    /// It tilts in at the top, with its hinges at the bottom: a hopper.
    #[serde(alias = "hopper")]
    Tilt,
    /// Its hinges are at the top, and its lower edge swings out: an awning.
    Awning,
    /// It slides sideways, towards the start of the wall when it opens.
    SlidingStart,
    /// It slides sideways, towards the end of the wall when it opens.
    SlidingEnd,
}

impl Leaf {
    /// The leaf of the mirror image.
    pub(crate) fn mirrored(self) -> Leaf {
        match self {
            Leaf::SideStart => Leaf::SideEnd,
            Leaf::SideEnd => Leaf::SideStart,
            Leaf::SlidingStart => Leaf::SlidingEnd,
            Leaf::SlidingEnd => Leaf::SlidingStart,
            other => other,
        }
    }
}

/// A window style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct WindowStyle {
    /// Name. No other window style in the file has it.
    pub name: String,
    /// Width of a window that has none of its own.
    pub width: f64,
    /// Height of a window that has none of its own.
    pub height: f64,
    /// The leaves, from the start of the wall to its end.
    pub leaves: Vec<Leaf>,
    /// Width of the frame, and of the posts between leaves.
    pub frame_width: f64,
    /// Depth of the frame.
    pub frame_depth: f64,
    /// Material of the frame and the leaves, by the key that OPO gives it.
    pub frame_material: String,
    /// Width of the edge of a leaf.
    pub leaf_width: f64,
    /// Depth of the edge of a leaf.
    pub leaf_depth: f64,
    /// Thickness of the glass.
    pub glass_thickness: f64,
    /// How many glazing bars lie above each other.
    pub bar_rows: u32,
    /// How many glazing bars stand beside each other in each leaf.
    pub bar_columns: u32,
    /// Width of the glazing bars.
    pub bar_width: f64,
    /// Whether its glazing bars are on the leaf, as the casement of 0.1.5 has them. Set for a style with bars that is made
    /// or changed in 0.1.5; an older style has none, so it keeps the old casement. See `casement_bars`.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub bars_on_leaf: bool,
    /// Whether it has a sill on the side it opens to.
    pub interior_sill: bool,
    /// Whether it has one on the other side.
    pub exterior_sill: bool,
    /// How far the sills stick out of the wall.
    pub sill_projection: f64,
    /// Blocks that draw the window instead of its parts.
    #[serde(default, skip_serializing_if = "BlockSource::is_empty")]
    pub blocks: BlockSource,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// A Grasshopper definition in a file of 0.1.5 or older. A style that has one is refused.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<crate::removed::Definition>,
    /// Whether the leaves that open have a handle.
    #[serde(default, skip_serializing_if = "is_false")]
    pub handle: bool,
    /// The angle the sash of a casement opens by in 3D, in degrees. 0 is closed, and the shipped casement is made. A style
    /// with an angle uses the newer casement object beside it.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub sash_angle: f64,
    /// What the height of the handle is counted from: the bottom of the leaf as before, or its middle or its top.
    #[serde(default, skip_serializing_if = "HandleFrom::is_floor")]
    pub handle_from: HandleFrom,
    /// How high the handle is above the bottom of the leaf, or 0 for the middle.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub handle_height: f64,
    /// What it goes into. Walls and curtain walls as it starts; a window in a roof is a roof window.
    #[serde(default, skip_serializing_if = "is_default_goes")]
    pub goes_into: GoesInto,
    /// Sizes besides the one of `width` and `height`, which is `Default`: a window takes one by its name.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub sizes: Vec<NamedSize>,
    /// A shape with straight sides instead of a rectangle, as large as `width` and `height`.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub shape: Option<Shape>,
    /// Whether it has its frame. A style can leave it out.
    #[serde(default = "yes", skip_serializing_if = "is_true")]
    pub frame: bool,
    /// Whether the depth of its frame is that of the wall it is in. It starts off, with its own depth.
    #[serde(default, skip_serializing_if = "is_false")]
    pub frame_follows: bool,
    /// Where the leaves stand in the frame. They start at the interior side, as OPO makes them.
    #[serde(default, skip_serializing_if = "LeafPlace::is_interior")]
    pub leaf_place: LeafPlace,
    /// How the leaves move: swung or hung, or slid along tracks. Swing is what older files mean.
    #[serde(default, skip_serializing_if = "OpeningKind::is_swing")]
    pub opening: OpeningKind,
    /// Whether the leaves that have glass have it. A style can leave it out.
    #[serde(default = "yes", skip_serializing_if = "is_true")]
    pub glass: bool,
    /// Whether the glass has a frame of its own: the edge of the leaf. A style can leave it out.
    #[serde(default = "yes", skip_serializing_if = "is_true")]
    pub glass_frame: bool,
    /// What the handle and the plate under it look like.
    #[serde(flatten)]
    pub look: HandleLook,
}

fn is_default_goes(g: &GoesInto) -> bool {
    *g == GoesInto::default()
}

fn is_false(b: &bool) -> bool {
    !*b
}

fn is_zero(v: &f64) -> bool {
    *v == 0.0
}

fn is_true(b: &bool) -> bool {
    *b
}

fn yes() -> bool {
    true
}

/// What a new file starts with: frame 50 x 100 mm, leaf 50 mm, glass 4 mm, a lever in the middle.
fn starting(name: &str, leaves: &[Leaf]) -> WindowStyle {
    WindowStyle {
        name: name.into(),
        sash_angle: 0.0,
        width: 1.2,
        height: 1.35,
        leaves: leaves.to_vec(),
        opening: OpeningKind::Swing,
        frame_width: 0.05,
        frame_depth: 0.1,
        frame_material: "painted_timber".into(),
        leaf_width: 0.05,
        leaf_depth: 0.05,
        glass_thickness: 0.004,
        bar_rows: 0,
        bar_columns: 0,
        bar_width: 0.025,
        bars_on_leaf: false,
        interior_sill: true,
        exterior_sill: true,
        sill_projection: 0.04,
        blocks: BlockSource::default(),
        // A lever in the middle of the leaf, on a narrow upright plate. A fixed pane has none.
        handle: leaves.iter().any(|l| !matches!(l, Leaf::Fixed)),
        handle_height: 0.0,
        handle_from: HandleFrom::Floor,
        leaf_place: LeafPlace::Interior,
        frame: true,
        frame_follows: false,
        glass: true,
        glass_frame: true,
        sizes: Vec::new(),
        goes_into: GoesInto::default(),
        shape: None,
        look: HandleLook {
            plate: if leaves.iter().any(|l| !matches!(l, Leaf::Fixed)) {
                crate::window_handle::Plate::Rectangle
            } else {
                crate::window_handle::Plate::None
            },
            ..HandleLook::default()
        },
        grasshopper: None,
        attributes: StyleAttributes::default(),
    }
}

/// What every file started with before: a window in an old file that names one of these without keeping its own
/// values looks as it did.
pub fn legacy_window_style(name: &str) -> Option<WindowStyle> {
    let mut style = starting_window_styles()
        .iter()
        .find(|s| s.name == name)?
        .clone();
    (style.frame_width, style.frame_depth) = (0.07, 0.08);
    (style.leaf_width, style.leaf_depth, style.glass_thickness) = (0.06, 0.07, 0.024);
    style.handle = false;
    style.look = HandleLook::default();
    Some(style)
}

static STARTING: LazyLock<[WindowStyle; 3]> = LazyLock::new(|| {
    [
        starting(WINDOW_STYLE, &[Leaf::SideStart]),
        starting("Two leaves", &[Leaf::SideStart, Leaf::SideEnd]),
        starting("Fixed pane", &[Leaf::Fixed]),
    ]
});

/// The window styles that a new file has.
pub fn starting_window_styles() -> &'static [WindowStyle] {
    &*STARTING
}

impl WindowStyle {
    /// Whether the window is made from the newer casement: only a swing window has a sash that opens by an angle.
    pub fn uses_casement_sash(&self) -> bool {
        self.sash_angle != 0.0 && self.opening.is_swing()
    }
}

impl Style for WindowStyle {
    const VERSION: u32 = 2;
    const LATEST: u32 = 3;
    const PLAIN: u32 = 1;
    const PART: &'static str = "sizes and leaves";

    fn needs_newest(&self) -> bool {
        let new_leaf = |l: &Leaf| matches!(l, Leaf::Awning | Leaf::SlidingStart | Leaf::SlidingEnd);
        !self.sizes.is_empty()
            || self.goes_into != GoesInto::default()
            || self.handle
            || self.shape.is_some()
            || self.look.is_new()
            || self.leaves.iter().any(new_leaf)
    }

    fn needs_015(&self) -> bool {
        !self.opening.is_swing()
    }

    fn needs_016(&self) -> bool {
        self.bars_on_leaf || self.uses_casement_sash()
    }

    fn needs_latest(&self) -> bool {
        self.look.is_round() || !self.handle_from.is_floor() || !self.sizes.is_empty()
    }

    fn needs_next(&self) -> bool {
        self.goes_into != GoesInto::default()
            || !self.leaf_place.is_interior()
            || !self.glass
            || !self.glass_frame
            || !self.frame
            || self.frame_follows
    }

    fn of(&self) -> &'static str {
        "window"
    }

    fn starting_like(&self) -> &'static [WindowStyle] {
        starting_window_styles()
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

    /// OPO says whether the sizes fit together. That needs its objects, so it is asked later.
    fn check(&self) -> Result<()> {
        crate::removed::refuse_removed(self.grasshopper.as_ref())?;
        check_name(&self.name)?;
        attributes::check(self)?;
        check_size("The window's width", Some(self.width))?;
        check_size("The window's height", Some(self.height))?;
        if !(1..=MOST_LEAVES).contains(&self.leaves.len()) {
            return Err(Error::new("A window has one to three leaves."));
        }
        self.blocks.check()?;
        if let Some(shape) = &self.shape {
            hole::check(shape)?;
        }
        if !self.sizes.is_empty() {
            check_sizes(&self.all_sizes())?;
        }
        if self.handle_from == HandleFrom::Middle && self.handle_height.is_finite() {
            return Ok(());
        }
        if !self.handle_height.is_finite() || self.handle_height < 0.0 {
            return Err(Error::new("The height of the handle cannot be negative."));
        }
        Ok(())
    }
}

impl Styled for Door {
    type Style = WindowStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&WindowStyle> {
        self.style
            .as_ref()
            .ok_or_else(|| Error::new("The window has no style."))
    }

    fn set_style(&mut self, style: &WindowStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = Some(style.clone());
    }
}

impl Door {
    pub(crate) fn is_window(&self) -> bool {
        self.kind == DoorKind::Window
    }

    /// Its width and height: its own, or those of its style.
    pub fn size(&self) -> (f64, f64) {
        let of_style = self.style.as_ref().map(|s| (s.width, s.height));
        size_of(&self.settings, of_style.unwrap_or_default(), self.scale)
    }

    /// The corners of its shape when that is not a rectangle, at the size it has now.
    pub(crate) fn outline(&self) -> Option<Shape> {
        let size = self.size();
        if let Some(own) = &self.shape {
            return Some(hole::scaled(own, hole::size_of(own), size));
        }
        if self.kind == DoorKind::Opening {
            let shape = self.opening_style().ok()?.shape.as_ref()?;
            return Some(hole::scaled(shape, hole::size_of(shape), size));
        }
        let style = self.style.as_ref()?;
        let shape = style.shape.as_ref()?;
        Some(hole::scaled(shape, (style.width, style.height), size))
    }

    /// Give it another width and height. A size that comes from the style of a window and stays
    /// the same is still that of the style.
    pub(crate) fn set_size(&mut self, size: (f64, f64)) {
        let old = self.size();
        if let Some(shape) = &mut self.shape {
            *shape = hole::scaled(shape, hole::size_of(shape), size);
        }
        self.made_for(size);
        let s = &mut self.settings;
        for (own, new, old) in [
            (&mut s.width, size.0, old.0),
            (&mut s.height, size.1, old.1),
        ] {
            if own.is_some() || !is_same(new, old) {
                *own = Some(new);
            }
        }
    }

    /// Get ready for a size that the user gives. It must be one that OPO allows, so a door is then
    /// made by OPO's own sizes again. The frame of a window has the sizes of its style, so that one
    /// stays as many times larger as it was.
    pub(crate) fn made_for(&mut self, size: (f64, f64)) {
        let old = self.size();
        if !self.is_window() && !(is_same(size.0, old.0) && is_same(size.1, old.1)) {
            self.scale = 1.0;
        }
    }
}

fn is_same(a: f64, b: f64) -> bool {
    (a - b).abs() <= 1e-9 * a.abs().max(b.abs())
}

fn size_of(s: &DoorSettings, (width, height): (f64, f64), scale: f64) -> (f64, f64) {
    let width = s.width.unwrap_or(width * scale);
    (width, s.height.unwrap_or(height * scale))
}

impl Model {
    /// The width and height that something with these settings gets when it is placed.
    pub(crate) fn size_for(&self, settings: &DoorSettings) -> (f64, f64) {
        let style = styles::find(&self.window_styles, &settings.style).ok();
        let of_style = style.map(|s| (s.width, s.height)).unwrap_or_default();
        size_of(settings, of_style, 1.0)
    }
}

/// Apply an edit of the window styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let Model {
        doors,
        window_styles: styles,
        ..
    } = model;
    match edit {
        Edit::AddWindowStyle { style } => styles::add(styles, &fitted(style)),
        Edit::ChangeWindowStyle { name, style } => {
            let windows = doors.values_mut().filter(|d| d.is_window());
            let style = fitted(style);
            styles::change(styles, windows, name, &style)?;
            let sizes = style.all_sizes();
            for window in doors
                .values_mut()
                .filter(|d| d.is_window() && d.settings.style == style.name)
            {
                window.follow_sizes(&sizes);
            }
            Ok(())
        }
        Edit::DeleteWindowStyle { name } => {
            let windows = doors.values().filter(|d| d.is_window());
            styles::delete(styles, windows, name)
        }
        _ => Ok(()),
    }
}

/// Give a window that was placed by a curve its shape and its height. In a wall the height is measured from
/// the bottom of that wall, and a shape that faces the other way than the wall is turned round.
pub(crate) fn stand_by_curve(model: &Model, door: &mut Door, curve: &hole::FromCurve) {
    let mut shape = curve.shape.clone();
    let wall = door.host.as_ref().and_then(|h| model.walls.get(&h.wall));
    match wall {
        Some(wall) => {
            if crate::plan::dot(curve.direction, door.direction) < 0.0 {
                shape = hole::mirrored(&shape);
            }
            door.settings.elevation = curve.at[2] - wall.settings.elevation;
        }
        None => {
            door.point[2] = curve.at[2];
            door.settings.elevation = 0.0;
        }
    }
    // A door is only a rectangle yet, so it needs no shape of its own.
    door.shape = (door.kind != DoorKind::Door).then_some(shape);
}

/// A style with a shape is as large as its shape.
fn fitted(style: &WindowStyle) -> WindowStyle {
    let mut style = style.clone();
    style.bars_on_leaf = crate::casement_bars::has_bars(&style);
    if let Some(shape) = &style.shape
        && shape.len() >= 3
        && let Ok(shape) = hole::normalised(shape)
    {
        (style.width, style.height) = hole::size_of(&shape);
        style.shape = Some(shape);
    }
    style
}

impl Door {
    /// Whether an older version would get this window wrong.
    pub(crate) fn has_new_window_features(&self) -> bool {
        let Some(style) = self.style.as_ref().filter(|_| self.is_window()) else {
            return false;
        };
        let new_leaf = |l: &Leaf| matches!(l, Leaf::Awning | Leaf::SlidingStart | Leaf::SlidingEnd);
        self.settings.profile.is_some()
            || !style.sizes.is_empty()
            || self.shape.is_some()
            || self.settings.cut_depth.is_some()
            || style.handle
            || style.look.is_new()
            || style.shape.is_some()
            || style.leaves.iter().any(new_leaf)
    }

    /// Whether Curva Lite 0.1.2 would get this door, window or opening wrong: it knows neither the round plate, the height of
    /// a handle from the middle or the top, nor a leaf that opens the other way.
    pub(crate) fn has_newer_features(&self) -> bool {
        let window = self.style.as_ref().filter(|_| self.is_window());
        window.is_some_and(Style::needs_latest)
            || self.door_style.as_ref().is_some_and(Style::needs_latest)
    }

    /// Whether a window has apertures other than the starting ones, which 0.1.3 does not know.
    pub(crate) fn has_next_settings(&self) -> bool {
        self.is_window() && self.settings.has_own_apertures()
    }
}

impl WindowStyle {
    /// Its sizes by name: the one of its own width and height, which is `Default`, and then the others.
    pub fn all_sizes(&self) -> Vec<NamedSize> {
        let own = NamedSize::new(DEFAULT_SIZE, self.width, self.height);
        std::iter::once(own)
            .chain(self.sizes.iter().cloned())
            .collect()
    }
}
