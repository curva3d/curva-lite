//! Slabs: flat plates with a boundary, a style with layers, and holes.

use crate::attached::Attachments;
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::apply::delete;
use crate::area::{self, Area, Combined, Ring, rectangle};
use crate::edit::{Edit, changed};
use crate::model::{Id, Model, check_place_at, check_scale};
use crate::plan::{Point, dot, left_of, scale, sub, unit};
use crate::plan_visibility::{PlanVisibility, keep_old};
use crate::styles::{self, LayerKind, Layered, SLAB_STYLE, SlabStyle, Style, Styled};
use crate::{Error, Result, attributes};

/// The newest version of a saved slab that can be read. Versions of Curva Lite without slabs do not
/// see them, and nothing else depends on them, so walls and doors need no other version.
pub(crate) const VERSION: u32 = 4;
/// The version of a slab in one piece, as its style says, that carries the building. An older Curva
/// Lite can read it. It would drop the rest without a word, so anything else is version 2.
const PLAIN: u32 = 1;
const WITH_PIECES: u32 = 2;
/// The version of a slab whose style has attributes of its own. Version 2 would drop those.
const WITH_LOOKS: u32 = 3;
/// The version of a slab that has an order of making, which cuts it against other slabs. Version 3 would drop it.
const WITH_ORDER: u32 = 4;

/// Corners of a picked boundary may be this far out of one plane, in metres.
const FLAT: f64 = 0.01;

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
    /// Whether it carries the building.
    pub load_bearing: bool,
    /// Which part of it lies on the boundary.
    pub alignment: SlabAlignment,
    /// Height of the boundary.
    pub elevation: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
    /// Its slope. Not saved for a level slab, so that the record stays as before.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub slope: Option<crate::slab_slope::SlabSlope>,
    /// Whether a sloped slab takes how its edges are cut from its style, not from its slope. Not saved when not.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub edge_by_style: bool,
    /// How the edges of a new sloped slab are cut, as the user chose it before drawing. Only read when a slab is made: a slab
    /// keeps the choice in its slope, or takes that of its style.
    #[serde(default, skip_serializing)]
    pub slope_edge: Option<String>,
}

impl Default for SlabSettings {
    fn default() -> Self {
        SlabSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: SLAB_STYLE.into(),
            load_bearing: true,
            alignment: SlabAlignment::Top,
            elevation: 0.0,
            link_to_level: true,
            plan_visibility: PlanVisibility::Overhead,
            slope: None,
            edge_by_style: false,
            slope_edge: None,
        }
    }
}

fn version() -> u32 {
    PLAIN
}

fn one() -> f64 {
    1.0
}

/// A slab as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(remote = "Self")]
pub struct Slab {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// Its boundary and holes: those of its first piece.
    pub area: Area,
    /// Its other pieces, when it was cut.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub more: Vec<Area>,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    #[serde(default)]
    pub settings: SlabSettings,
    /// Its style, so that it comes along to another file.
    pub style: SlabStyle,
    /// The thickness of each layer that is not the one of the style, from top to bottom. Empty when
    /// all are.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub own_thickness: Vec<Option<f64>>,
    /// Solids that belong to it besides its own shape.
    #[serde(default, skip_serializing_if = "Attachments::is_empty")]
    pub solids: Attachments,
    /// When it was made, counted up in the model from 1: of two slabs, the one made first keeps the space that both share
    /// (docs/behaviour/27). Slabs made in one go share a number and stay whole against each other, and so do old ones, which
    /// have none (0): a file is not cut by what it was not made with.
    #[serde(default, skip_serializing_if = "is_unordered")]
    pub order: u64,
}

fn is_unordered(order: &u64) -> bool {
    *order == 0
}

impl Serialize for Slab {
    fn serialize<S: serde::Serializer>(&self, to: S) -> std::result::Result<S::Ok, S::Error> {
        Slab::serialize(self, to)
    }
}

impl<'de> Deserialize<'de> for Slab {
    /// One from before the setting keeps its plans: it did not show above the cut.
    fn deserialize<D: serde::Deserializer<'de>>(from: D) -> std::result::Result<Self, D::Error> {
        let mut saved = Json::deserialize(from)?;
        keep_old(&mut saved, PlanVisibility::Projection);
        Slab::deserialize(saved).map_err(serde::de::Error::custom)
    }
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
    /// A flat boundary in space, which may slope: the boundary and then its holes. The slab gets its slope and its
    /// elevation from it.
    Sloped {
        /// The corners of each ring.
        rings: Vec<Vec<[f64; 3]>>,
    },
}

impl Outline {
    pub(crate) fn area(&self) -> Result<Area> {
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
            Outline::Sloped { rings } => {
                let seen = |ring: &Vec<[f64; 3]>| ring.iter().map(|p| [p[0], p[1]]).collect();
                let mut rings = rings.iter().map(seen);
                let boundary = rings.next().ok_or_else(no_direction)?;
                return Ok(Area {
                    boundary,
                    holes: rings.collect(),
                });
            }
        };
        Ok(Area {
            boundary,
            holes: Vec::new(),
        })
    }
}

impl Slab {
    /// The slope that the shape is cut with: its own, with the edge of its style where it takes that from the style.
    pub(crate) fn cut_slope(&self) -> Option<crate::slab_slope::SlabSlope> {
        self.settings.slope.map(|s| {
            if self.settings.edge_by_style {
                crate::slab_slope::SlabSlope {
                    edge: self.style.edge,
                    ..s
                }
            } else {
                s
            }
        })
    }

    /// Its pieces.
    pub fn pieces(&self) -> impl Iterator<Item = &Area> {
        std::iter::once(&self.area).chain(&self.more)
    }

    /// The same, to change them.
    pub(crate) fn pieces_mut(&mut self) -> impl Iterator<Item = &mut Area> {
        std::iter::once(&mut self.area).chain(&mut self.more)
    }

    /// The boundary and the holes of each piece, in their order.
    pub fn rings(&self) -> impl Iterator<Item = &Ring> {
        self.pieces().flat_map(Area::rings)
    }

    /// Its area, without its holes.
    pub(crate) fn size(&self) -> f64 {
        self.pieces().map(Area::size).sum()
    }

    /// The thickness and the kind of each layer as its style has them, from top to bottom, with
    /// its own thickness where it has one.
    pub(crate) fn layers(&self) -> impl Iterator<Item = (f64, LayerKind)> {
        let own = self.own_thickness.iter().copied();
        let own = own.chain(std::iter::repeat(None));
        let layers = self.style.layers.iter().zip(own);
        layers.map(|(l, own)| (own.unwrap_or(l.thickness), l.kind))
    }

    /// Total thickness.
    pub fn thickness(&self) -> f64 {
        self.layers().map(|l| l.0).sum::<f64>() * self.scale
    }

    /// Give a layer its own thickness, or that of the style again.
    fn set_layer(&mut self, layer: usize, thickness: Option<f64>) -> Result<()> {
        let count = self.style.layers.len();
        if layer >= count {
            return Err(Error::new("The slab has no such layer."));
        }
        self.own_thickness.resize(count, None);
        self.own_thickness[layer] = thickness.map(|t| t / self.scale);
        self.forget_empty();
        Ok(())
    }

    fn forget_empty(&mut self) {
        if self.own_thickness.iter().all(Option::is_none) {
            self.own_thickness.clear();
        }
    }

    /// Say which version of Curva Lite can read it.
    pub(crate) fn set_version(&mut self) {
        // What comes from a newer version stays as it is, so that it is refused.
        if self.version <= VERSION {
            let is_plain =
                self.more.is_empty() && self.own_thickness.is_empty() && self.settings.load_bearing;
            let has_more = !self.fields.is_empty() || !self.solids.is_empty();
            self.version = if self.order > 0 {
                WITH_ORDER
            } else if has_more || !attributes::is_plain(&self.style) {
                WITH_LOOKS
            } else if is_plain {
                PLAIN
            } else {
                WITH_PIECES
            };
        }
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
        if crate::attached::too_new(self.version, crate::versions::reads::SLAB) {
            return Err(Error::new(crate::model::NEWER));
        }
        if self.style.name != self.settings.style {
            return Err(Error(format!(
                "There is no slab style named “{}”.",
                self.settings.style
            )));
        }
        self.style.check()?;
        self.check_own_thickness()?;
        check_scale(self.scale)?;
        check_place_at(self.scale, &[self.settings.elevation])?;
        for piece in self.pieces() {
            piece.check("boundary", self.scale)?;
        }
        let pieces: Vec<Area> = self.pieces().cloned().collect();
        if area::any_overlap(&pieces, self.scale) {
            return Err(Error::new("Two pieces of the slab cross each other."));
        }
        if let Some(slope) = &self.settings.slope {
            slope.check()?;
        }
        Ok(())
    }

    fn check_own_thickness(&self) -> Result<()> {
        let own = &self.own_thickness;
        if !own.is_empty() && own.len() != self.style.layers.len() {
            return Err(Error::new(
                "The slab has more or fewer layers than its style.",
            ));
        }
        SlabStyle::check_thickness(own.iter().copied().flatten())
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        self.settings.elevation *= factor;
        let points = self.pieces_mut().flat_map(Area::rings_mut);
        let points = points.flatten().flatten();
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
        self.own_thickness = kept_thickness(&self.style, &self.own_thickness, style);
        self.forget_empty();
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
    }
}

/// The own thickness of each layer of a style, from those for the layers of another one. A layer is
/// the same when it has the same name. One that only got another name is the same too.
fn kept_thickness(old: &SlabStyle, own: &[Option<f64>], new: &SlabStyle) -> Vec<Option<f64>> {
    // Two layers can have one name, so the first is the first again.
    let names = |style: &SlabStyle| -> Vec<(String, usize)> {
        let all: Vec<&String> = style.layers.iter().map(|l| &l.name).collect();
        let earlier = |i: usize| all[..i].iter().filter(|n| **n == all[i]).count();
        (0..all.len())
            .map(|i| (all[i].clone(), earlier(i)))
            .collect()
    };
    let (before, after) = (names(old), names(new));
    let is_renamed = |i: usize| {
        old.name == new.name
            && before.len() == after.len()
            && !before.contains(&after[i])
            && !after.contains(&before[i])
    };
    let from = |i: usize| {
        let same = before.iter().position(|b| *b == after[i]);
        same.or_else(|| is_renamed(i).then_some(i))
    };
    let value = |i: usize| own.get(from(i)?).copied().flatten();
    (0..after.len()).map(value).collect()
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
        Edit::SetSlabLayer {
            ids,
            layer,
            thickness,
        } => {
            for id in ids {
                slab_mut(model, *id)?.set_layer(*layer, *thickness)?;
            }
        }
        Edit::MoveSlabCorner {
            id,
            ring,
            corner,
            to,
        } => {
            let slab = slab_mut(model, *id)?;
            let point = slab.pieces_mut().flat_map(Area::rings_mut).nth(*ring);
            let point = point.and_then(|r| r.get_mut(*corner));
            *point.ok_or_else(|| Error::new("The slab has no such corner."))? = *to;
            let size = slab.scale;
            slab.pieces_mut().for_each(|p| *p = p.tidied(size));
        }
        Edit::AddToSlabs { .. } | Edit::SubtractFromSlabs { .. } => {
            for (id, pieces) in with_areas(model, edit)?.slabs {
                put(model, id, pieces)?;
            }
        }
        _ => {}
    }
    Ok(())
}

fn slab_mut(model: &mut Model, id: Id) -> Result<&mut Slab> {
    model.slabs.get_mut(&id).ok_or_else(|| Error::new(NO_SLAB))
}

pub(crate) fn add(
    model: &mut Model,
    id: Id,
    outline: &Outline,
    settings: &SlabSettings,
) -> Result<()> {
    let mut settings = settings.clone();
    if let Outline::Sloped { rings } = outline {
        let ring = rings.first().map_or(&[][..], Vec::as_slice);
        let (slope, low) = crate::slab_slope::of_ring(ring, FLAT)?;
        (settings.slope, settings.elevation) = (slope, low);
    }
    let edge = settings.slope_edge.take();
    let mut slab = Slab {
        fields: Default::default(),
        version: PLAIN,
        id,
        area: outline.area()?.tidied(1.0),
        more: Vec::new(),
        scale: 1.0,
        solids: Attachments::default(),
        order: 0,
        own_thickness: Vec::new(),
        style: styles::find(&model.slab_styles, &settings.style)?.clone(),
        settings,
    };
    if let Some(edge) = edge.filter(|_| slab.settings.slope.is_some()) {
        set_edge(&mut slab, &Json::String(edge))?;
    }
    model.slabs.insert(id, slab);
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let slab = slab_mut(model, id)?;
    let mut rest = settings.clone();
    if let Some(choice) = rest.remove("slope_edge") {
        set_edge(slab, &choice)?;
    }
    slab.settings = changed(&slab.settings, &rest)?;
    let name = slab.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(&model.slab_styles, &name)?.clone();
        slab_mut(model, id)?.set_style(&style);
    }
    Ok(())
}

/// Choose how the edges of a sloped slab are cut: plumb, square or level, or those of its style.
fn set_edge(slab: &mut Slab, choice: &Json) -> Result<()> {
    if slab.settings.slope.is_none() {
        return Err(Error::new(
            "The slab is not sloped, so its edges have no slope to cut to.",
        ));
    }
    if choice.as_str() == Some("style") {
        slab.settings.edge_by_style = true;
        return Ok(());
    }
    let edge: crate::slab_slope::EdgeCut = serde_json::from_value(choice.clone())
        .map_err(|_| Error::new("There is no such edge cut."))?;
    slab.settings.edge_by_style = false;
    if let Some(slope) = slab.settings.slope.as_mut() {
        slope.edge = edge;
    }
    Ok(())
}

/// Adding or taking away areas: pieces, the areas, and how many times larger than ordinary they are.
type Operation = fn(&[Area], &[Area], f64) -> Combined;

/// What an operation with areas would leave of a slab.
fn combined(model: &Model, id: Id, areas: &[Area], with: Operation) -> Result<Combined> {
    let slab = model.slabs.get(&id).ok_or_else(|| Error::new(NO_SLAB))?;
    let areas: Vec<Area> = areas.iter().map(|a| a.tidied(slab.scale)).collect();
    for area in &areas {
        area.check("curve", slab.scale)?;
    }
    let pieces: Vec<Area> = slab.pieces().cloned().collect();
    Ok(with(&pieces, &areas, slab.scale))
}

/// Give a slab these pieces. Without any it is gone.
fn put(model: &mut Model, id: Id, pieces: Vec<Area>) -> Result<()> {
    let mut pieces = pieces.into_iter();
    let Some(first) = pieces.next() else {
        delete(model, &[id]);
        return Ok(());
    };
    let slab = slab_mut(model, id)?;
    (slab.area, slab.more) = (first, pieces.collect());
    Ok(())
}

/// Take areas away from a slab. The answer is whether one of them touched it.
pub(crate) fn subtract(model: &mut Model, id: Id, areas: &[Area]) -> Result<bool> {
    let left = combined(model, id, areas, area::minus)?;
    put(model, id, left.pieces)?;
    Ok(left.touched.contains(&true))
}

/// Whether areas touch nothing of a slab because it has holes there.
pub(crate) fn has_hole(model: &Model, id: Id, areas: &[Area]) -> Result<bool> {
    let touches = |model: &Model| -> Result<bool> {
        Ok(combined(model, id, areas, area::minus)?
            .touched
            .contains(&true))
    };
    if touches(model)? {
        return Ok(false);
    }
    let mut whole = model.clone();
    let slab = slab_mut(&mut whole, id)?;
    slab.area.holes.clear();
    slab.more.iter_mut().for_each(|piece| piece.holes.clear());
    touches(&whole)
}

/// What an edit with areas does to slabs.
#[derive(Default)]
pub(crate) struct WithAreas {
    /// The pieces that slabs get.
    slabs: Vec<(Id, Vec<Area>)>,
    /// How many areas touch none of the slabs. That changes nothing, so the user is told.
    pub(crate) untouched: usize,
    /// What was left out, and why, for the user.
    pub(crate) left_out: Vec<String>,
}

/// Add areas to slabs, or take them away. An area that cannot be used is left out, and so is a slab that
/// could not be made any more: the rest goes on.
pub(crate) fn with_areas(model: &Model, edit: &Edit) -> Result<WithAreas> {
    let (ids, areas, with): (_, _, Operation) = match edit {
        Edit::AddToSlabs { ids, areas } => (ids, areas, area::plus),
        Edit::SubtractFromSlabs { ids, areas } => (ids, areas, area::minus),
        _ => return Ok(WithAreas::default()),
    };
    let mut all = WithAreas::default();
    let mut refused: Vec<Option<String>> = vec![None; areas.len()];
    let mut touched = vec![false; areas.len()];
    let mut bad_slabs = Vec::new();
    for (n, id) in ids.iter().enumerate() {
        if ids[..n].contains(id) {
            continue;
        }
        let slab = model.slabs.get(id).ok_or_else(|| Error::new(NO_SLAB))?;
        let mut usable = Vec::new();
        for (i, area) in areas.iter().enumerate() {
            match area.tidied(slab.scale).check("curve", slab.scale) {
                Ok(()) => usable.push(i),
                Err(why) => refused[i] = Some(why.0),
            }
        }
        let chosen: Vec<Area> = usable.iter().map(|i| areas[*i].clone()).collect();
        let made = combined(model, *id, &chosen, with)?;
        for (i, now) in usable.iter().zip(&made.touched) {
            touched[*i] |= *now;
        }
        if let Some(why) = cannot_be(slab, &made.pieces) {
            bad_slabs.push(Some(why));
        } else {
            all.slabs.push((*id, made.pieces));
        }
    }
    let is_unused = |i: &usize| refused[*i].is_none() && !touched[*i];
    all.untouched = (0..areas.len()).filter(is_unused).count();
    let nothing_left = refused.iter().all(Option::is_some) || all.slabs.is_empty();
    all.left_out = counted(&refused, ["1 curve was skipped.", "curves were skipped."]);
    all.left_out.extend(counted(
        &bad_slabs,
        ["1 slab stays as it was.", "slabs stay as they were."],
    ));
    if nothing_left && !all.left_out.is_empty() {
        return Err(Error(all.left_out.join(" ")));
    }
    Ok(all)
}

/// Why a slab cannot have these pieces, or nothing when it can. It can have none: then it is gone.
fn cannot_be(slab: &Slab, pieces: &[Area]) -> Option<String> {
    let (first, more) = pieces.split_first()?;
    let next = Slab {
        fields: Default::default(),
        area: first.clone(),
        more: more.to_vec(),
        ..slab.clone()
    };
    next.check().err().map(|why| why.0)
}

/// The reasons, each with how many there are of it, as text for one and for several.
fn counted(reasons: &[Option<String>], [one, several]: [&str; 2]) -> Vec<String> {
    let mut all: Vec<(&String, usize)> = Vec::new();
    for reason in reasons.iter().flatten() {
        match all.iter_mut().find(|(r, _)| *r == reason) {
            Some((_, count)) => *count += 1,
            None => all.push((reason, 1)),
        }
    }
    let text = |(reason, count): (&String, usize)| match count {
        1 => format!("{one} {reason}"),
        n => format!("{n} {several} {reason}"),
    };
    all.into_iter().map(text).collect()
}

/// The corners of a ring at a height./// The corners of a ring at a height.
pub(crate) fn at_height(ring: &Ring, z: f64) -> Vec<[f64; 3]> {
    ring.iter().map(|p| [p[0], p[1], z]).collect()
}
