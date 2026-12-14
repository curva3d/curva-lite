//! Slabs: flat plates with a boundary, a style with layers, and holes.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::area::{Area, Ring, rectangle};
use crate::edit::{Edit, changed};
use crate::model::{Id, Model, check_place_at, check_scale};
use crate::plan::{Point, dot, left_of, scale, sub, unit};
use crate::styles::{self, Layered, SLAB_STYLE, SlabStyle, Style, Styled};
use crate::{Error, Result};

/// The newest version of a saved slab that can be read. Versions of Curva Lite without slabs do not
/// see them, and nothing else depends on them, so walls and doors need no other version.
pub(crate) const VERSION: u32 = 1;

pub(crate) const NO_SLAB: &str = "The slab is not in the model.";

/// Which part of a slab lies on its boundary.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum SlabAlignment {
    /// Its top.
    #[default]
    Top,
    /// The middle of its thickness.
    Centre,
    /// Its bottom.
    Bottom,
}

/// The settings of a slab.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct SlabSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// Which part of it lies on the boundary.
    pub alignment: SlabAlignment,
    /// Height of the boundary.
    pub elevation: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
}

impl Default for SlabSettings {
    fn default() -> Self {
        SlabSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: SLAB_STYLE.into(),
            alignment: SlabAlignment::Top,
            elevation: 0.0,
            link_to_level: true,
        }
    }
}

fn version() -> u32 {
    VERSION
}

fn one() -> f64 {
    1.0
}

/// A slab as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Slab {
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Its boundary and holes.
    pub area: Area,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    #[serde(default)]
    pub settings: SlabSettings,
    /// Its style, so that it comes along to another file.
    pub style: SlabStyle,
}

/// How the user gives the boundary of a new slab.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "kind", rename_all = "snake_case")]
pub enum Outline {
    /// A rectangle between two opposite corners.
    Rectangle {
        /// A corner.
        from: Point,
        /// The opposite one.
        to: Point,
        /// The direction of one side.
        along: Point,
    },
    /// A rectangle from one edge.
    Edge {
        /// Start of the edge.
        start: Point,
        /// End of the edge.
        end: Point,
        /// A point on the opposite side.
        width: Point,
    },
    /// Any area.
    Area {
        /// The area.
        area: Area,
    },
}

impl Outline {
    fn area(&self) -> Result<Area> {
        let no_direction = || Error::new("The slab has no direction.");
        let boundary = match self {
            Outline::Rectangle { from, to, along } => {
                rectangle(*from, *to, unit(*along).ok_or_else(no_direction)?)
            }
            Outline::Edge { start, end, width } => {
                let along = sub(*end, *start);
                let aside = left_of(unit(along).ok_or_else(no_direction)?);
                let way = scale(aside, dot(sub(*width, *start), aside));
                let opposite = [end[0] + way[0], end[1] + way[1]];
                rectangle(*start, opposite, unit(along).ok_or_else(no_direction)?)
            }
            Outline::Area { area } => return Ok(area.clone()),
        };
        Ok(Area {
            boundary,
            holes: Vec::new(),
        })
    }
}

impl Slab {
    /// Total thickness.
    pub fn thickness(&self) -> f64 {
        self.style.thickness() * self.scale
    }

    /// The direction of its first edge.
    pub(crate) fn direction(&self) -> Point {
        match self.area.boundary[..] {
            [a, b, ..] => unit(sub(b, a)).unwrap_or([1.0, 0.0]),
            _ => [1.0, 0.0],
        }
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > VERSION {
            return Err(Error::new(crate::model::NEWER));
        }
        if self.style.name != self.settings.style {
            return Err(Error(format!(
                "There is no slab style named “{}”.",
                self.settings.style
            )));
        }
        self.style.check()?;
        check_scale(self.scale)?;
        check_place_at(self.scale, &[self.settings.elevation])?;
        self.area.check("boundary", self.scale)
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        self.settings.elevation *= factor;
        let points = self.area.rings_mut().flatten().flatten();
        points.for_each(|v| *v *= factor);
    }
}

impl Styled for Slab {
    type Style = SlabStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&SlabStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &SlabStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
    }
}

/// Apply an edit that is about slabs or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let Model {
        slabs,
        slab_styles: known,
        ..
    } = model;
    match edit {
        Edit::AddSlabStyle { style } => styles::add(known, style)?,
        Edit::ChangeSlabStyle { name, style } => {
            styles::change(known, slabs.values_mut(), name, style)?;
        }
        Edit::DeleteSlabStyle { name } => styles::delete(known, slabs.values(), name)?,
        Edit::AddSlab {
            id,
            outline,
            settings,
        } => add(model, *id, outline, settings)?,
        Edit::ChangeSlabs { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        Edit::MoveSlabCorner {
            id,
            ring,
            corner,
            to,
        } => {
            let slab = slab_mut(model, *id)?;
            let point = slab.area.rings_mut().nth(*ring);
            let point = point.and_then(|r| r.get_mut(*corner));
            *point.ok_or_else(|| Error::new("The slab has no such corner."))? = *to;
            slab.area = slab.area.tidied(slab.scale);
        }
        Edit::AddToSlab { id, areas } => combine(model, *id, areas, Area::plus)?,
        Edit::SubtractFromSlab { id, areas } => subtract(model, *id, areas, "The curve")?,
        _ => {}
    }
    Ok(())
}

fn slab_mut(model: &mut Model, id: Id) -> Result<&mut Slab> {
    model.slabs.get_mut(&id).ok_or_else(|| Error::new(NO_SLAB))
}

fn add(model: &mut Model, id: Id, outline: &Outline, settings: &SlabSettings) -> Result<()> {
    let slab = Slab {
        version: VERSION,
        id,
        area: outline.area()?.tidied(1.0),
        scale: 1.0,
        settings: settings.clone(),
        style: styles::find(&model.slab_styles, &settings.style)?.clone(),
    };
    model.slabs.insert(id, slab);
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let slab = slab_mut(model, id)?;
    slab.settings = changed(&slab.settings, settings)?;
    let name = slab.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(&model.slab_styles, &name)?.clone();
        slab_mut(model, id)?.set_style(&style);
    }
    Ok(())
}

fn combine(
    model: &mut Model,
    id: Id,
    areas: &[Area],
    with: impl Fn(&Area, &[Area], f64) -> Result<Area>,
) -> Result<()> {
    let slab = slab_mut(model, id)?;
    let areas: Vec<Area> = areas.iter().map(|a| a.tidied(slab.scale)).collect();
    for area in &areas {
        area.check("curve", slab.scale)?;
    }
    slab.area = with(&slab.area, &areas, slab.scale)?;
    Ok(())
}

/// Take areas away from a slab. `what` they are is for the user.
pub(crate) fn subtract(model: &mut Model, id: Id, areas: &[Area], what: &str) -> Result<()> {
    combine(model, id, areas, |own, areas, size| {
        own.minus(areas, size, what)
    })
}

/// The corners of a ring at a height.
pub(crate) fn at_height(ring: &Ring, z: f64) -> Vec<[f64; 3]> {
    ring.iter().map(|p| [p[0], p[1], z]).collect()
}
