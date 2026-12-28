//! Roofs: shed, gable and hip roofs over a rectangle, with a style whose layers are measured square to the slopes.

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::area::{Area, Ring};
use crate::edit::changed;
use crate::model::{Id, Model, check_place_at, check_scale};
use crate::plan::{Point, flat, sub, unit};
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
    /// A slope for each edge, each with its own angle; an edge not given has the slope of the roof.
    ByEdge,
}

/// How the layers end at the eaves.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum EdgeCut {
    /// Upright, on the boundary.
    #[default]
    Plumb,
    /// Square to the slope, through the point where the reference face meets the boundary. Needs the newer roof object.
    Square,
}

fn is_plumb(cut: &EdgeCut) -> bool {
    *cut == EdgeCut::Plumb
}

fn is_zero(height: &f64) -> bool {
    *height == 0.0
}

/// The slope of one edge of an outline. Edges are counted from 1, as OPO counts them: edge 1 runs from the first corner
/// to the second, and the last edge runs back to the first corner.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct EdgeSlope {
    /// The edge, from 1.
    pub edge: usize,
    /// The angle in degrees: above 0 up to 90, where 90 is a vertical edge.
    pub angle: f64,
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
    /// The slope of each edge that has its own, for a roof with the form "by_edge".
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub edge_slopes: Vec<EdgeSlope>,
    /// How the layers end at the eaves. Square needs the newer roof object (saved at version 6).
    #[serde(default, skip_serializing_if = "is_plumb")]
    pub edge_cut: EdgeCut,
    /// Height above the eaves at which a hip, slope-for-each-edge or gable roof is cut off flat; 0 is no cut-off. Needs the newer
    /// roof object (saved at version 6).
    #[serde(default, skip_serializing_if = "is_zero")]
    pub cut_height: f64,
    /// How far the ridge of a gable roof is moved from the middle, across the span; 0 is the middle. Needs the newer roof object
    /// (saved at version 6) and the reference Top.
    #[serde(default, skip_serializing_if = "is_zero")]
    pub ridge_offset: f64,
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
            edge_slopes: Vec::new(),
            edge_cut: EdgeCut::Plumb,
            cut_height: 0.0,
            ridge_offset: 0.0,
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
    /// The flat faces of a roof made from surfaces, each as its corners in space. Empty for a roof over a rectangle.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub faces: Vec<Vec<[f64; 3]>>,
}

impl Roof {
    /// Whether it is made from surfaces, one sloped slab for each face, and not over a rectangle.
    pub fn is_composite(&self) -> bool {
        !self.faces.is_empty()
    }

    /// Each face must be a flat ring of corners that does not stand upright.
    fn check_faces(&self) -> Result<()> {
        for face in &self.faces {
            if face.len() < 3 || crate::slab_slope::of_ring(face, 1e-3 * self.scale).is_err() {
                return Err(Error::new(
                    "A roof from surfaces needs flat faces that do not stand upright.",
                ));
            }
        }
        Ok(())
    }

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

    /// Whether it has a square cut at the eaves or a flat cut-off, which only the newer roof object makes.
    pub(crate) fn uses_newer_object(&self) -> bool {
        self.settings.edge_cut != EdgeCut::Plumb
            || self.settings.cut_height > 0.0
            || self.settings.ridge_offset != 0.0
    }

    /// Say which version of Curva Lite can read it.
    pub(crate) fn set_version(&mut self) {
        if self.version <= VERSION {
            self.version = VERSION;
        }
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if crate::attached::too_new(self.version, crate::versions::reads::ROOF) {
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
        self.check_settings()?;
        if self.is_composite() {
            return self.check_faces();
        }
        self.area.check("boundary", self.scale)?;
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

    /// OPO's straight skeleton covers any outline with straight edges, so a shed or hip roof may have any; a gable
    /// roof is over a rectangle. Holes are cut out of the plan, as OPO's roof takes them.
    fn check_outline(&self) -> Result<()> {
        if self.area.holes.iter().any(|h| h.len() < 3) {
            return Err(Error::new("A hole of a roof needs at least three corners."));
        }
        let ring = self.local_ring();
        let n = ring.len();
        let same = |a: f64, b: f64| (a - b).abs() < 1e-4 * self.scale;
        // Every edge runs along the first one or square to it.
        let square = (0..n).all(|i| {
            let (a, b) = (ring[i], ring[(i + 1) % n]);
            same(a[0], b[0]) != same(a[1], b[1])
        });
        if self.settings.cut_height.is_nan() || self.settings.cut_height < 0.0 {
            return Err(Error::new("The flat cut-off of a roof cannot be below 0."));
        }
        if self.settings.ridge_offset != 0.0
            && (self.settings.form != RoofForm::Gable
                || self.settings.alignment != SlabAlignment::Top)
        {
            return Err(Error::new(
                "The ridge is moved only on a gable roof whose reference is the top.",
            ));
        }
        if self.settings.cut_height > 0.0 && self.settings.form == RoofForm::Shed {
            return Err(Error::new(
                "A shed roof is not cut off flat. Use a hip or a slope for each edge.",
            ));
        }
        if self.settings.form == RoofForm::Gable && !(n == 4 && square) {
            return Err(Error::new(
                "A gable roof is over a rectangle for now. Use a hip or a shed roof over other outlines.",
            ));
        }
        if n < 3 {
            return Err(Error::new(
                "A roof needs an outline of at least three corners.",
            ));
        }
        let bad_edge =
            |e: &EdgeSlope| e.edge < 1 || e.edge > n || !(e.angle > 0.0 && e.angle <= 90.0);
        if self.settings.form == RoofForm::ByEdge && self.settings.edge_slopes.iter().any(bad_edge)
        {
            return Err(Error::new(
                "An edge slope needs an edge the outline has and an angle above 0 up to 90 degrees.",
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

    /// The holes of the outline in the frame of the roof, as `local_ring` puts the outline.
    pub(crate) fn local_holes(&self) -> Vec<Ring> {
        let (x, y) = (self.direction(), crate::plan::left_of(self.direction()));
        let origin = self.area.boundary.first().copied().unwrap_or_default();
        self.area
            .holes
            .iter()
            .map(|hole| {
                hole.iter()
                    .map(|p| {
                        let d = sub(*p, origin);
                        [crate::plan::dot(d, x), crate::plan::dot(d, y)]
                    })
                    .collect()
            })
            .collect()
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
        // Only a slab is made from a sloped boundary.
        Outline::Sloped { .. } => return 90.0,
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
        faces: Vec::new(),
    };
    model.roofs.insert(id, roof);
    Ok(())
}

/// Add a roof made from flat surfaces: one sloped slab for each face, with the layers of its style. The surfaces
/// stay where they are; the roof keeps their corners, and its outline seen from above is the hull of them.
pub(crate) fn add_faces(
    model: &mut Model,
    id: Id,
    faces: &[Vec<[f64; 3]>],
    settings: &RoofSettings,
) -> Result<()> {
    let plan: Vec<Point> = faces.iter().flatten().map(|p| flat(*p)).collect();
    let roof = Roof {
        version: VERSION,
        id,
        area: Area {
            boundary: hull(plan),
            holes: Vec::new(),
        },
        scale: 1.0,
        settings: settings.clone(),
        style: styles::find(&model.roof_styles, &settings.style)?.clone(),
        own_thickness: Vec::new(),
        fields: Default::default(),
        solids: Default::default(),
        faces: faces.to_vec(),
    };
    roof.check()?;
    model.roofs.insert(id, roof);
    Ok(())
}

/// The convex hull of some points in plan, counter-clockwise from the lowest corner.
fn hull(mut points: Vec<Point>) -> Ring {
    points.sort_by(|a, b| a[0].total_cmp(&b[0]).then(a[1].total_cmp(&b[1])));
    points.dedup();
    if points.len() < 3 {
        return points;
    }
    let turn = |o: Point, a: Point, b: Point| {
        (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    };
    let mut lower: Vec<Point> = Vec::new();
    for &p in &points {
        while lower.len() >= 2 && turn(lower[lower.len() - 2], lower[lower.len() - 1], p) <= 0.0 {
            lower.pop();
        }
        lower.push(p);
    }
    let mut upper: Vec<Point> = Vec::new();
    for &p in points.iter().rev() {
        while upper.len() >= 2 && turn(upper[upper.len() - 2], upper[upper.len() - 1], p) <= 0.0 {
            upper.pop();
        }
        upper.push(p);
    }
    lower.pop();
    upper.pop();
    lower.extend(upper);
    lower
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
/// Ring 0 is the outline. The others are the holes, where only the corner itself moves.
pub(crate) fn move_corner(
    model: &mut Model,
    id: Id,
    ring: usize,
    corner: usize,
    to: Point,
) -> Result<()> {
    let roof = roof_mut(model, id)?;
    if roof.is_composite() {
        return Err(Error::new(
            "A roof made from surfaces keeps its surfaces, so its corners cannot be moved.",
        ));
    }
    if ring > 0 {
        let hole = roof.area.holes.get_mut(ring - 1);
        let point = hole.and_then(|h| h.get_mut(corner));
        *point.ok_or_else(|| Error::new("The roof has no such corner."))? = to;
        roof.area = roof.area.tidied(roof.scale);
        return Ok(());
    }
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
    roof.area.boundary = ring;
    roof.area = roof.area.tidied(roof.scale);
    Ok(())
}

/// The corners of a roof's outline, in the model. Edge n runs from corner n-1 to corner n, the last edge back to the
/// first, so the numbers are the ones `edge_slopes` counts. The outline is kept in the model, so it follows a move or a turn.
pub(crate) fn outline(model: &Model, id: Id) -> Result<Vec<Point>> {
    model
        .roofs
        .get(&id)
        .map(|roof| roof.area.boundary.clone())
        .ok_or_else(|| Error::new(NO_ROOF))
}

/// The slopes of a roof, as the engine lays them out.
pub(crate) fn faces(model: &Model, id: Id) -> Result<Vec<crate::roof_faces::Face>> {
    let roof = model.roofs.get(&id).ok_or_else(|| Error::new(NO_ROOF))?;
    crate::roof_faces::of(roof).map_err(Error)
}
