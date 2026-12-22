//! Roofs: shed, gable and hip roofs over a rectangle, with a style whose layers are measured square to the slopes.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::area::{Area, Ring};
use crate::edit::changed;
use crate::model::{Id, Model, check_place_at, check_scale};
use crate::plan::{Point, sub, unit};
use crate::plan_visibility::PlanVisibility;
use crate::roof_style::{ROOF_STYLE, RoofStyle};
use crate::slab::{Outline, SlabAlignment};
use crate::styles::{self, Layered, Style, Styled};
use crate::{Error, Result};

/// The newest version of a saved roof that can be read.
pub(crate) const VERSION: u32 = 1;

pub(crate) const NO_ROOF: &str = "The roof is not in the model.";

/// Which form a roof has.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum RoofForm {
    /// One slope.
    Shed,
    /// Two slopes with a ridge between them.
    Gable,
    /// A slope on every side.
    #[default]
    Hip,
}

/// Along which side of the rectangle the ridge of a gable roof runs.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum RidgeAlong {
    /// Along the longer side.
    #[default]
    Longer,
    /// Along the first edge that was drawn.
    FirstEdge,
    /// Across it.
    Across,
}

/// The settings of a roof.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct RoofSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// Shed, gable or hip.
    pub form: RoofForm,
    /// The slope, in degrees.
    pub slope: f64,
    /// The height from the boundary to the ridge, or for a shed roof to its high side. When it is given, the slope follows it.
    pub height: Option<f64>,
    /// Which side the ridge of a gable roof runs along.
    pub ridge_along: RidgeAlong,
    /// The direction in which a shed roof rises, in degrees, counter-clockwise from its first edge.
    pub rise_direction: f64,
    /// Which part of the roof lies on its boundary.
    pub alignment: SlabAlignment,
    /// Height of the boundary.
    pub elevation: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
}

impl Default for RoofSettings {
    fn default() -> Self {
        RoofSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: ROOF_STYLE.into(),
            form: RoofForm::Hip,
            slope: 32.66,
            height: None,
            ridge_along: RidgeAlong::Longer,
            rise_direction: 90.0,
            alignment: SlabAlignment::Top,
            elevation: 0.0,
            link_to_level: true,
            plan_visibility: PlanVisibility::Overhead,
        }
    }
}

fn version() -> u32 {
    VERSION
}

fn one() -> f64 {
    1.0
}

/// A roof as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Roof {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Solids added to it and cut from it.
    #[serde(
        default,
        skip_serializing_if = "crate::attached::Attachments::is_empty"
    )]
    pub solids: crate::attached::Attachments,
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Its boundary, as seen from above.
    pub area: Area,
    /// How many times larger it is than its style says. It is not 1 after the file got another unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    #[serde(default)]
    pub settings: RoofSettings,
    /// Its style, so that it comes along to another file.
    pub style: RoofStyle,
    /// The thickness of each layer that is not the one of the style, from top to bottom. Empty when all are.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub own_thickness: Vec<Option<f64>>,
}

impl Roof {
    /// Its boundary.
    pub fn rings(&self) -> impl Iterator<Item = &Ring> {
        self.area.rings()
    }

    /// The direction of its first edge.
    pub(crate) fn direction(&self) -> Point {
        match self.area.boundary[..] {
            [a, b, ..] => unit(sub(b, a)).unwrap_or([1.0, 0.0]),
            _ => [1.0, 0.0],
        }
    }

    /// The thickness and the kind of each layer as its style has them, from top to bottom, with its own thickness where it has one.
    pub(crate) fn layers(&self) -> impl Iterator<Item = (f64, crate::styles::LayerKind)> {
        let own = self.own_thickness.iter().copied();
        let own = own.chain(std::iter::repeat(None));
        let layers = self.style.layers.iter().zip(own);
        layers.map(|(l, own)| (own.unwrap_or(l.thickness), l.kind))
    }

    /// Total thickness, measured square to a slope.
    pub fn thickness(&self) -> f64 {
        self.layers().map(|l| l.0).sum::<f64>() * self.scale
    }

    /// Say which version of Curva Lite can read it.
    pub(crate) fn set_version(&mut self) {
        if self.version <= VERSION {
            self.version = VERSION;
        }
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if crate::attached::too_new(self.version, crate::versions::ROOF_OUTLINE) {
            return Err(Error::new(crate::model::NEWER));
        }
        if self.style.name != self.settings.style {
            return Err(Error(format!(
                "There is no roof style named “{}”.",
                self.settings.style
            )));
        }
        self.style.check()?;
        let thick = &self.own_thickness;
        if !thick.is_empty() && thick.len() != self.style.layers.len() {
            return Err(Error::new(
                "The roof has more or fewer layers than its style.",
            ));
        }
        RoofStyle::check_thickness(thick.iter().copied().flatten())?;
        check_scale(self.scale)?;
        check_place_at(self.scale, &[self.settings.elevation])?;
        self.area.check("boundary", self.scale)?;
        self.check_settings()?;
        self.check_outline()
    }

    fn check_settings(&self) -> Result<()> {
        let s = &self.settings;
        if !(1.0..=80.0).contains(&s.slope) {
            return Err(Error::new(
                "The slope of a roof must be between 1° and 80°.",
            ));
        }
        if let Some(h) = s.height
            && !(0.05 * self.scale..=20.0 * self.scale).contains(&h)
        {
            return Err(Error::new(
                "The height of a roof must be between 5 cm and 20 m.",
            ));
        }
        if !s.rise_direction.is_finite() {
            return Err(Error::new("The direction of the roof has no usable value."));
        }
        Ok(())
    }

    /// OPO makes roofs over a rectangle, and a hip roof over an L with two equally wide, narrow arms.
    fn check_outline(&self) -> Result<()> {
        let ring = self.local_ring();
        let n = ring.len();
        let same = |a: f64, b: f64| (a - b).abs() < 1e-4 * self.scale;
        // Every edge runs along the first one or square to it.
        let square = (0..n).all(|i| {
            let (a, b) = (ring[i], ring[(i + 1) % n]);
            same(a[0], b[0]) != same(a[1], b[1])
        });
        let ell = n == 6 && self.settings.form == RoofForm::Hip && equal_arms(&ring, same);
        if !square || !(n == 4 || ell) || !self.area.holes.is_empty() {
            return Err(Error::new(
                "OPO makes roofs over rectangles for now, and hip roofs over an L with two arms of the same width, less than half of its length and depth. Neither may have holes.",
            ));
        }
        Ok(())
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        self.settings.elevation *= factor;
        if let Some(h) = &mut self.settings.height {
            *h *= factor;
        }
        let points = self.area.rings_mut().flatten().flatten();
        points.for_each(|v| *v *= factor);
    }

    /// The rectangle in its own frame: its first corner is the origin and x runs along its first edge.
    pub(crate) fn local_ring(&self) -> Ring {
        let (x, y) = (self.direction(), crate::plan::left_of(self.direction()));
        let origin = self.area.boundary.first().copied().unwrap_or_default();
        let at = |p: Point| {
            let d = sub(p, origin);
            [crate::plan::dot(d, x), crate::plan::dot(d, y)]
        };
        self.area.boundary.iter().map(|p| at(*p)).collect()
    }
}

impl Styled for Roof {
    type Style = RoofStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&RoofStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &RoofStyle) {
        self.own_thickness = kept_thickness(&self.own_thickness, &self.style, style);
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
    }
}

/// The own thickness of layers that stay when the style changes: those at the same place with the same name.
fn kept_thickness(own: &[Option<f64>], old: &RoofStyle, new: &RoofStyle) -> Vec<Option<f64>> {
    let same = |i: usize| {
        old.layers
            .get(i)
            .zip(new.layers.get(i))
            .is_some_and(|(a, b)| a.name == b.name)
    };
    let kept: Vec<Option<f64>> = (0..new.layers.len())
        .map(|i| own.get(i).copied().flatten().filter(|_| same(i)))
        .collect();
    if kept.iter().all(Option::is_none) {
        Vec::new()
    } else {
        kept
    }
}

/// Whether the two arms of an L, six corners with square turns, are equally wide.
fn equal_arms(ring: &[Point], same: impl Fn(f64, f64) -> bool) -> bool {
    let low = |i: usize| ring.iter().map(|p| p[i]).fold(f64::INFINITY, f64::min);
    let high = |i: usize| ring.iter().map(|p| p[i]).fold(f64::NEG_INFINITY, f64::max);
    let inside = |p: &&Point| (0..2).all(|i| !same(p[i], low(i)) && !same(p[i], high(i)));
    // The corner of the box around it that the L leaves out, and the corner that turns inwards.
    let corners = [low(0), high(0)].map(|x| [[x, low(1)], [x, high(1)]]);
    let taken = |c: &Point| ring.iter().any(|p| same(p[0], c[0]) && same(p[1], c[1]));
    let missing = corners.as_flattened().iter().find(|c| !taken(c));
    let (Some(r), Some(missing)) = (ring.iter().find(inside), missing) else {
        return false;
    };
    let arm = |i: usize| high(i) - low(i) - (missing[i] - r[i]).abs();
    // OPO finds the corner that is left out by which sides the inner corner is nearer to: with an arm of half the box or
    // wider it takes the wrong one.
    let narrow =
        |i: usize| 2.0 * arm(i) < high(i) - low(i) && !same(2.0 * arm(i), high(i) - low(i));
    same(arm(0), arm(1)) && narrow(0) && narrow(1)
}

/// Where a roof rises, for a roof between two corners: away from the first corner along its shorter side, which keeps the roof low.
pub(crate) fn rise_from(outline: &Outline) -> f64 {
    let local = match outline {
        Outline::Rectangle { from, to, along } => {
            let along = unit(*along).unwrap_or([1.0, 0.0]);
            let d = sub(*to, *from);
            let across = crate::plan::left_of(along);
            [crate::plan::dot(d, along), crate::plan::dot(d, across)]
        }
        Outline::Edge { start, end, width } => {
            let along = unit(sub(*end, *start)).unwrap_or([1.0, 0.0]);
            let across = crate::plan::left_of(along);
            [
                crate::plan::dot(sub(*end, *start), along),
                crate::plan::dot(sub(*width, *start), across),
            ]
        }
        // A closed curve goes round either way: a shed roof is low along its first edge in both.
        Outline::Area { area } => {
            let ring = &area.boundary;
            let turned: f64 = (0..ring.len())
                .map(|i| {
                    let (a, b) = (
                        sub(ring[i], ring[0]),
                        sub(ring[(i + 1) % ring.len()], ring[0]),
                    );
                    a[0] * b[1] - a[1] * b[0]
                })
                .sum();
            return if turned < 0.0 { 270.0 } else { 90.0 };
        }
    };
    // The first edge of the boundary runs along x, whichever way the opposite corner lies from it: it
    // turns the frame when the corner is behind the direction that was given.
    let local = if local[0] < 0.0 {
        [-local[0], -local[1]]
    } else {
        local
    };
    if local[0] <= local[1].abs() {
        0.0
    } else if local[1] >= 0.0 {
        90.0
    } else {
        270.0
    }
}

/// Add a roof to the model.
pub(crate) fn add(
    model: &mut Model,
    id: Id,
    outline: &Outline,
    settings: &RoofSettings,
) -> Result<()> {
    let mut settings = settings.clone();
    // The settings that came with the drawing say nothing about where it rises: the corners do.
    settings.rise_direction = rise_from(outline);
    let area = outline.area()?;
    let roof = Roof {
        version: VERSION,
        id,
        area: area.tidied(1.0),
        scale: 1.0,
        settings: settings.clone(),
        style: styles::find(&model.roof_styles, &settings.style)?.clone(),
        own_thickness: Vec::new(),
        fields: Default::default(),
        solids: Default::default(),
    };
    model.roofs.insert(id, roof);
    Ok(())
}

fn roof_mut(model: &mut Model, id: Id) -> Result<&mut Roof> {
    model.roofs.get_mut(&id).ok_or_else(|| Error::new(NO_ROOF))
}

/// Change settings of a roof; the settings that are not named stay.
pub(crate) fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let roof = roof_mut(model, id)?;
    roof.settings = changed(&roof.settings, settings)?;
    let name = roof.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(&model.roof_styles, &name)?.clone();
        roof_mut(model, id)?.set_style(&style);
    }
    Ok(())
}

/// Give a layer of a roof its own thickness, or that of the style again.
pub(crate) fn set_layer(
    model: &mut Model,
    id: Id,
    layer: usize,
    thickness: Option<f64>,
) -> Result<()> {
    let roof = roof_mut(model, id)?;
    let count = roof.style.layers.len();
    if layer >= count {
        return Err(Error::new("The roof has no such layer."));
    }
    roof.own_thickness.resize(count, None);
    roof.own_thickness[layer] = thickness.map(|t| t / roof.scale);
    if roof.own_thickness.iter().all(Option::is_none) {
        roof.own_thickness.clear();
    }
    Ok(())
}

/// Drag a corner of the boundary: the corners not next to it stay, and the sides stay along the same directions.
pub(crate) fn move_corner(model: &mut Model, id: Id, corner: usize, to: Point) -> Result<()> {
    let roof = roof_mut(model, id)?;
    if corner >= roof.area.boundary.len() {
        return Err(Error::new("The roof has no such corner."));
    }
    let (x, y) = (roof.direction(), crate::plan::left_of(roof.direction()));
    let local = |p: Point| [crate::plan::dot(p, x), crate::plan::dot(p, y)];
    let mut ring = roof.area.boundary.clone();
    let count = ring.len();
    let old = local(ring[corner]);
    let by = sub(local(to), old);
    // The neighbour on an edge along x moves with the corner in y, and the other one in x.
    for near in [(corner + 1) % count, (corner + count - 1) % count] {
        let there = local(ring[near]);
        let along_x = (there[1] - old[1]).abs() < (there[0] - old[0]).abs();
        let (dx, dy) = if along_x { (0.0, by[1]) } else { (by[0], 0.0) };
        ring[near] = [
            ring[near][0] + x[0] * dx + y[0] * dy,
            ring[near][1] + x[1] * dx + y[1] * dy,
        ];
    }
    ring[corner] = to;
    roof.area = Area {
        boundary: ring,
        holes: Vec::new(),
    }
    .tidied(roof.scale);
    Ok(())
}
