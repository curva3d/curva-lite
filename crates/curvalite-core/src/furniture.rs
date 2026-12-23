//! Furniture, elements and annotations. OPO has no object for them, so they are objects of Curva Lite itself. All three
//! share one implementation: an element is furniture with another name, and an annotation is a symbol for plans that
//! has no height. Each is placed from a style whose blocks are in the file.

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::attributes::StyleAttributes;
use crate::block_source::BlockSource;
use crate::edit::{Edit, changed};
use crate::grasshopper::{self, GrasshopperStyle, Value};
use crate::model::{Id, Model, check_place, check_scale, check_size};
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};

/// The newest version of a saved furniture object that can be read.
pub(crate) const VERSION: u32 = 1;

const NO_OBJECT: &str = "The furniture is not in the model.";

/// What kind of object it is. Tables and tags see the kind; the code does not differ otherwise.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum FurnitureKind {
    /// A chair, a table, a bed, a shelf.
    #[default]
    Furniture,
    /// Anything else that has no object of its own: a tree, a person, a car.
    Element,
    /// A 2D symbol in plans, such as a north arrow. It has no scale in height.
    Annotation,
}

impl FurnitureKind {
    /// What the user calls it.
    pub fn name(self) -> &'static str {
        match self {
            FurnitureKind::Furniture => "furniture",
            FurnitureKind::Element => "element",
            FurnitureKind::Annotation => "annotation",
        }
    }

    /// Whether it has a height, and so a height alignment and a scale in height.
    pub fn has_height(self) -> bool {
        self != FurnitureKind::Annotation
    }

    /// The styles that a new file has. None yet: OPO's library waits for OPO.
    fn starting_styles(self) -> &'static [FurnitureStyle] {
        &[]
    }
}

/// Where the chosen point of an object sits on its outline, seen from above. `Base` is the base point of its block.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Alignment {
    /// The base point of the block.
    #[default]
    Base,
    /// The lower left corner of the outline.
    LowerLeft,
    /// The middle of the lower side.
    LowerMiddle,
    /// The lower right corner.
    LowerRight,
    /// The middle of the left side.
    MiddleLeft,
    /// The centre.
    Centre,
    /// The middle of the right side.
    MiddleRight,
    /// The upper left corner.
    UpperLeft,
    /// The middle of the upper side.
    UpperMiddle,
    /// The upper right corner.
    UpperRight,
}

impl Alignment {
    /// Where the point lies, as shares of the width and the depth of the outline from its lower left corner.
    /// `None` for the base point, which is not on the outline.
    fn share(self) -> Option<[f64; 2]> {
        let share = match self {
            Alignment::Base => return None,
            Alignment::LowerLeft => [0.0, 0.0],
            Alignment::LowerMiddle => [0.5, 0.0],
            Alignment::LowerRight => [1.0, 0.0],
            Alignment::MiddleLeft => [0.0, 0.5],
            Alignment::Centre => [0.5, 0.5],
            Alignment::MiddleRight => [1.0, 0.5],
            Alignment::UpperLeft => [0.0, 1.0],
            Alignment::UpperMiddle => [0.5, 1.0],
            Alignment::UpperRight => [1.0, 1.0],
        };
        Some(share)
    }
}

/// Whether the top, the middle or the bottom of the object sits at the height of its position.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Vertical {
    /// The bottom sits on the position.
    #[default]
    Bottom,
    /// The middle sits on the position.
    Middle,
    /// The top sits on the position.
    Top,
}

/// The settings of an object of this kind.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct FurnitureSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Style name.
    pub style: String,
    /// Tag, as for walls.
    pub tag: String,
    /// Turn around its point, in degrees.
    pub rotation: f64,
    /// Scale in X, Y and Z, where 1 is the size of the style. Annotations have no scale in Z.
    pub scale: [f64; 3],
    /// Which point of its outline sits on the position.
    pub alignment: Alignment,
    /// Which height sits on the position.
    pub vertical: Vertical,
    /// Whether it goes along when its level moves.
    pub link_to_level: bool,
}

impl Default for FurnitureSettings {
    fn default() -> Self {
        FurnitureSettings {
            name: String::new(),
            description: String::new(),
            style: String::new(),
            tag: String::new(),
            rotation: 0.0,
            scale: [1.0; 3],
            alignment: Alignment::Base,
            vertical: Vertical::Bottom,
            link_to_level: true,
        }
    }
}

/// A furniture style, element style or annotation style: its size and its blocks.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct FurnitureStyle {
    /// What kind of object it is for.
    pub of: FurnitureKind,
    /// Name. No other style of the same kind in the file has it.
    pub name: String,
    /// The size of the outline, in metres, at scale 1: width, depth and height. Annotations have no height.
    pub size: [f64; 3],
    /// Where the lower left corner of the outline at the bottom lies, from the base point of the block, at scale 1.
    /// The nine alignments and the vertical alignment count from the outline, so they need it.
    #[serde(default)]
    pub origin: [f64; 3],
    /// The blocks: one for the model, one for plans. Furniture and elements need at least one of them, an
    /// annotation has only a plan block.
    pub blocks: BlockSource,
    /// The definition that makes the shape, for a style made from a Grasshopper file. It has no blocks then, and
    /// `size` and `origin` are those of the shape that the definition made with the values of the style.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<GrasshopperStyle>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

impl Style for FurnitureStyle {
    const VERSION: u32 = VERSION;
    const PLAIN: u32 = VERSION;
    const PART: &'static str = "sizes and blocks";

    fn of(&self) -> &'static str {
        self.of.name()
    }

    fn starting_like(&self) -> &'static [FurnitureStyle] {
        self.of.starting_styles()
    }

    fn needs_next(&self) -> bool {
        self.grasshopper.is_some()
    }

    fn attributes(&self) -> &StyleAttributes {
        &self.attributes
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        check_size("The width", Some(self.size[0]))?;
        check_size("The depth", Some(self.size[1]))?;
        if self.of.has_height() {
            check_size("The height", Some(self.size[2]))?;
        }
        self.blocks.check()?;
        if let Some(gh) = &self.grasshopper {
            gh.check()?;
            if !self.blocks.is_empty() {
                return Err(Error::new("A style from a Grasshopper file has no blocks."));
            }
        } else if self.blocks.is_empty() {
            return Err(Error::new(
                "A style needs a block for the model, or one for plans.",
            ));
        }
        if self.of == FurnitureKind::Annotation && self.blocks.model.is_some() {
            return Err(Error::new("An annotation has a block for plans only."));
        }
        Ok(())
    }
}

/// A furniture, element or annotation as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Furniture {
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// What kind of object it is.
    pub kind: FurnitureKind,
    /// The position: the point that the alignment and the vertical alignment refer to.
    pub point: [f64; 3],
    /// A mirror image, as after `Mirror`: the block is flipped across its own x axis.
    #[serde(default, skip_serializing_if = "is_false")]
    pub mirrored: bool,
    /// How many times larger it is than its style says. It is not 1 after the file got another unit and kept its
    /// numbers.
    #[serde(default = "one", skip_serializing_if = "is_one")]
    pub unit_scale: f64,
    /// Settings.
    pub settings: FurnitureSettings,
    /// Its style, so that it comes along to another file.
    pub style: FurnitureStyle,
    /// The values of its own for a style from Grasshopper.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub values: BTreeMap<String, Value>,
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
}

fn is_false(v: &bool) -> bool {
    !*v
}

fn one() -> f64 {
    1.0
}

fn is_one(v: &f64) -> bool {
    *v == 1.0
}

impl Furniture {
    /// The size of the object: that of its style, times its scale.
    pub fn scaled_size(&self) -> [f64; 3] {
        let [w, d, h] = self.style.size;
        let [sx, sy, sz] = self.block_scale();
        [w * sx, d * sy, h * sz]
    }

    /// The three scales of the block: its settings, and the unit of the file.
    pub fn block_scale(&self) -> [f64; 3] {
        self.settings.scale.map(|s| s * self.unit_scale)
    }

    /// The directions of its own x and y axes in plan: turned by its rotation, and flipped across x when mirrored.
    pub(crate) fn directions(&self) -> [[f64; 2]; 2] {
        let (sin, cos) = self.settings.rotation.to_radians().sin_cos();
        let up = if self.mirrored { -1.0 } else { 1.0 };
        [[cos, sin], [-sin * up, cos * up]]
    }

    /// Where the base point of its block stands.
    pub fn base_point(&self) -> [f64; 3] {
        let by = self.base_offset();
        [0, 1, 2].map(|i| self.point[i] + by[i])
    }

    /// The volume, in cubic metres. An annotation has none.
    pub fn volume(&self) -> f64 {
        if !self.kind.has_height() {
            return 0.0;
        }
        self.scaled_size().iter().product()
    }

    /// The vector from the position to the base point of the block, after alignment, vertical alignment and turning.
    /// Turning is about the position, so the outline turns with the block.
    pub fn base_offset(&self) -> [f64; 3] {
        let [w, d, h] = self.scaled_size();
        let scale = self.block_scale();
        let [ox, oy, oz] = std::array::from_fn(|i| self.style.origin[i] * scale[i]);
        let (x, y) = match self.settings.alignment.share() {
            None => (0.0, 0.0),
            Some([ax, ay]) => (-(ox + ax * w), -(oy + ay * d)),
        };
        let z = match self.settings.vertical {
            _ if !self.kind.has_height() => 0.0,
            Vertical::Bottom => -oz,
            Vertical::Middle => -oz - h / 2.0,
            Vertical::Top => -oz - h,
        };
        let [dx, dy] = self.directions();
        [x * dx[0] + y * dy[0], x * dx[1] + y * dy[1], z]
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > crate::versions::FURNITURE {
            return Err(Error::new(crate::model::NEWER));
        }
        if self.style.of != self.kind {
            return Err(Error::new("The style is for another kind of object."));
        }
        if self.style.name != self.settings.style {
            return Err(Error(format!(
                "There is no {} style named “{}”.",
                self.kind.name(),
                self.settings.style
            )));
        }
        self.style.check()?;
        grasshopper::check_values(self)?;
        for scale in self.settings.scale {
            check_scale(scale)?;
        }
        if !self.kind.has_height() && self.settings.scale[2] != 1.0 {
            return Err(Error::new("An annotation has no scale in height."));
        }
        check_place(&self.point)
    }
}

impl grasshopper::Programmed for Furniture {
    fn definition(&self) -> Option<&GrasshopperStyle> {
        self.style.grasshopper.as_ref()
    }

    fn own_values(&self) -> &BTreeMap<String, Value> {
        &self.values
    }

    fn own_values_mut(&mut self) -> &mut BTreeMap<String, Value> {
        &mut self.values
    }
}

impl Styled for Furniture {
    type Style = FurnitureStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&FurnitureStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &FurnitureStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
        grasshopper::keep_values(self);
    }
}

/// The styles of one kind of object, for reading.
fn list_of(model: &Model, kind: FurnitureKind) -> &[FurnitureStyle] {
    match kind {
        FurnitureKind::Furniture => &model.furniture_styles,
        FurnitureKind::Element => &model.element_styles,
        FurnitureKind::Annotation => &model.annotation_styles,
    }
}

/// The style of this kind with this name.
fn style_named<'a>(
    styles: &'a [FurnitureStyle],
    kind: FurnitureKind,
    name: &str,
) -> Result<&'a FurnitureStyle> {
    styles
        .iter()
        .find(|s| s.name == name)
        .ok_or_else(|| Error(format!("There is no {} style named “{name}”.", kind.name())))
}

/// Apply an edit that is about furniture, elements, annotations or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::AddFurnitureStyle { style } => {
            let list = match style.of {
                FurnitureKind::Furniture => &mut model.furniture_styles,
                FurnitureKind::Element => &mut model.element_styles,
                FurnitureKind::Annotation => &mut model.annotation_styles,
            };
            styles::add(list, style)?;
        }
        Edit::ChangeFurnitureStyle { kind, name, style } => {
            let list = match kind {
                FurnitureKind::Furniture => &mut model.furniture_styles,
                FurnitureKind::Element => &mut model.element_styles,
                FurnitureKind::Annotation => &mut model.annotation_styles,
            };
            let objects = model.furniture.values_mut().filter(|o| o.kind == *kind);
            styles::change(list, objects, name, style)?;
        }
        Edit::DeleteFurnitureStyle { kind, name } => {
            let list = match kind {
                FurnitureKind::Furniture => &mut model.furniture_styles,
                FurnitureKind::Element => &mut model.element_styles,
                FurnitureKind::Annotation => &mut model.annotation_styles,
            };
            let objects = model.furniture.values().filter(|o| o.kind == *kind);
            styles::delete(list, objects, name)?;
        }
        Edit::AddFurniture {
            id,
            kind,
            point,
            settings,
        } => {
            add(model, *id, *kind, *point, settings)?;
        }
        Edit::ChangeFurniture { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        Edit::SetFurnitureValues { ids, values } => {
            for id in ids {
                let object = model.furniture.get_mut(id);
                grasshopper::set_values(object.ok_or_else(|| Error::new(NO_OBJECT))?, values)?;
            }
        }
        _ => {}
    }
    Ok(())
}

fn add(
    model: &mut Model,
    id: Id,
    kind: FurnitureKind,
    point: [f64; 3],
    settings: &Map<String, Json>,
) -> Result<()> {
    let settings = changed(&FurnitureSettings::default(), settings)?;
    let style = style_named(list_of(model, kind), kind, &settings.style)?.clone();
    let object = Furniture {
        version: VERSION,
        id,
        kind,
        point,
        mirrored: false,
        unit_scale: 1.0,
        settings,
        style,
        values: BTreeMap::new(),
        fields: Default::default(),
    };
    object.check()?;
    model.furniture.insert(id, object);
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let mut settings = settings.clone();
    let position = settings.remove("position");
    let mut object = model
        .furniture
        .get(&id)
        .ok_or_else(|| Error::new(NO_OBJECT))?
        .clone();
    if let Some(position) = position {
        object.point = serde_json::from_value(position)
            .map_err(|_| Error::new("The position needs an X, a Y and a Z."))?;
    }
    object.settings = changed(&object.settings, &settings)?;
    if settings.contains_key("style") {
        let style = style_named(
            list_of(model, object.kind),
            object.kind,
            &object.settings.style,
        )?
        .clone();
        object.set_style(&style);
    }
    object.check()?;
    model.furniture.insert(id, object);
    Ok(())
}
