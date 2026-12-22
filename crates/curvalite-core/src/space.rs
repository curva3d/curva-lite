//! Spaces: rooms and other areas, with a hatch and a label. OPO has nothing for them yet, so they are an
//! outline of Curva Lite itself. How a room is found is in [`crate::room`].

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json, json};

use crate::area::{self, Area};
use crate::attributes::{self, StyleAttributes};
use crate::edit::{Edit, changed};
use crate::label::LINE;
use crate::levels::LevelList;
use crate::model::{Id, Model, check_place, check_place_at, check_scale, check_size};
use crate::placeholder::{Format, Value, fill};
use crate::plan::{Point, add, sub};
use crate::room::{AreaType, Barrier};
use crate::styles::{self, Style, Styled, check_name};
use crate::{Error, Result};

/// The newest version of a saved space that can be read.
pub(crate) const VERSION: u32 = 2;
/// The version of a record that has what the published 0.1.2 does not know, so that 0.1.2 refuses it and drops nothing.
pub(crate) const LATEST: u32 = VERSION + 1;
/// The version of a space whose style has no attributes of its own. An older Curva Lite can read it.
pub(crate) const PLAIN: u32 = 1;

/// The starting space style.
pub const SPACE_STYLE: &str = "Default";

/// The height of a space without a level above it.
const HEIGHT: f64 = 3.0;

const NO_SPACE: &str = "The space is not in the model.";

/// How a floor is filled.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Hatch {
    /// The name of a hatch pattern in Rhino. Empty for no hatch.
    pub pattern: String,
    /// How many times larger the pattern is than it is by itself.
    pub scale: f64,
    /// How far it is turned, in degrees.
    pub rotation: f64,
    /// Its colour as `#rrggbb`, or `None` for that of the object.
    pub colour: Option<String>,
}

/// A space style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct SpaceStyle {
    /// Name. No other space style in the file has it.
    pub name: String,
    /// How the floor is filled.
    pub hatch: Hatch,
    /// Whether a plan shows its outline.
    pub outline_in_plan: bool,
    /// Whether other views show it.
    pub outline_elsewhere: bool,
    /// The text of the label, with values in it.
    pub text: String,
    /// The height of its letters.
    pub text_height: f64,
    /// Whether the label has a border.
    pub border: bool,
    /// Whether the hatch goes on below the label.
    pub hatch_below_label: bool,
    /// The name of a Rhino annotation style whose font and text height the label takes, or none.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub annotation_style: Option<String>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

/// The space style of a file made before 0.1.4: a solid fill, the outline in plans, the name and the area. Files keep it in
/// their own lists, and every space holds a copy, so this is only for a test that wants the old start.
pub fn legacy_space_styles() -> Vec<SpaceStyle> {
    let mut first = starting_space_styles()[0].clone();
    first.name = "Room".into();
    first.hatch = Hatch {
        pattern: "Solid".into(),
        scale: 1.0,
        rotation: 0.0,
        colour: Some("#e6ebf0".into()),
    };
    first.outline_elsewhere = false;
    first.text = "%<name>%\\n%<area>% m²".into();
    first.border = false;
    first.hatch_below_label = true;
    vec![first]
}

static STARTING: LazyLock<[SpaceStyle; 1]> = LazyLock::new(|| {
    let first = SpaceStyle {
        name: SPACE_STYLE.into(),
        hatch: Hatch {
            pattern: "Grid".into(),
            scale: 0.5,
            rotation: 45.0,
            colour: None,
        },
        outline_in_plan: true,
        outline_elsewhere: true,
        text: "%<name>%\\nArea: %<area>% m²\\nPerimeter: %<perimeter>%\\nHeight: %<height>%\\nVolume: %<volume>% m³".into(),
        text_height: 0.2,
        border: true,
        hatch_below_label: false,
        annotation_style: None,
        attributes: StyleAttributes::default(),
    };
    [first]
});

/// The space styles that a new file has.
pub fn starting_space_styles() -> &'static [SpaceStyle] {
    &*STARTING
}

impl Style for SpaceStyle {
    const VERSION: u32 = VERSION;
    const LATEST: u32 = LATEST;
    const PLAIN: u32 = PLAIN;
    const HAS_BODY: bool = false;
    const PART: &'static str = "values";

    fn of(&self) -> &'static str {
        "space"
    }

    fn starting_like(&self) -> &'static [SpaceStyle] {
        starting_space_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn needs_latest(&self) -> bool {
        self.annotation_style.is_some()
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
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
        check_size("The scale of the hatch", Some(self.hatch.scale))?;
        check_size("The text height", Some(self.text_height))?;
        check_place(&[
            self.hatch.scale,
            self.hatch.rotation,
            self.text_height * 100.0,
        ])?;
        if !self
            .hatch
            .colour
            .as_deref()
            .is_none_or(attributes::is_colour)
        {
            return Err(Error::new("The colour of the hatch cannot be read."));
        }
        Ok(())
    }
}

/// The settings of a space.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct SpaceSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// What is measured. It cannot be changed afterwards.
    pub area_type: AreaType,
    /// Height.
    pub height: f64,
    /// Height of its floor.
    pub elevation: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
}

impl Default for SpaceSettings {
    fn default() -> Self {
        SpaceSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: SPACE_STYLE.into(),
            area_type: AreaType::Usable,
            height: HEIGHT,
            elevation: 0.0,
            link_to_level: true,
        }
    }
}

fn one() -> f64 {
    1.0
}

/// A space as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Space {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// The point in the room that it fills, or `None` when the user gave its outline.
    pub point: Option<Point>,
    /// Its outline. `None` when nothing closes off the room.
    pub area: Option<Area>,
    /// The middle of its label.
    pub label: Point,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    pub settings: SpaceSettings,
    /// Its style, so that it comes along to another file.
    pub style: SpaceStyle,
}

/// What a space fills.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(tag = "kind", rename_all = "snake_case")]
pub enum SpacePlace {
    /// The room around a point.
    Room {
        /// The point.
        at: Point,
    },
    /// An outline that the user gives.
    Outline {
        /// The outline.
        area: Area,
    },
}

/// What the caller knows about the surroundings of a room.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct Around {
    /// The levels, to know how far up this floor goes.
    pub levels: Option<LevelList>,
    /// What closes off rooms besides walls, curtain walls and columns.
    pub barriers: Vec<Barrier>,
}

impl Around {
    /// How far up a floor goes from this height.
    pub(crate) fn height(&self, z: f64) -> f64 {
        let up = self.levels.as_ref().and_then(|l| l.distance_up(z));
        up.unwrap_or(HEIGHT)
    }

    fn check(&self) -> Result<()> {
        if self.levels.as_ref().is_some_and(|l| !l.is_usable()) {
            return Err(Error::new("The list of levels cannot be used."));
        }
        self.barriers.iter().try_for_each(Barrier::check)
    }
}

impl Space {
    /// Its area.
    pub fn size(&self) -> f64 {
        self.area.as_ref().map_or(0.0, Area::size)
    }

    /// The length of all its edges.
    pub fn perimeter(&self) -> f64 {
        self.area.as_ref().map_or(0.0, Area::edge_length)
    }

    /// Its volume.
    pub fn volume(&self) -> f64 {
        self.size() * self.settings.height
    }

    /// The value with this name, for a text. `None` when a space has no such value.
    pub(crate) fn value(&self, name: &str) -> Option<Value> {
        let s = &self.settings;
        Some(match name {
            "name" => Value::text(&s.name),
            "description" => Value::text(&s.description),
            "tag" => Value::text(&s.tag),
            "style.name" => Value::text(&s.style),
            "area" => Value::Metres(self.size()),
            "perimeter" => Value::Length(self.perimeter()),
            "height" => Value::Length(s.height),
            "volume" => Value::Metres(self.volume()),
            _ => return None,
        })
    }

    /// The lines of its label.
    pub fn label_lines(
        &self,
        format: &Format,
        document: &crate::fields::FieldList,
        layer: &str,
    ) -> Vec<String> {
        let own = &self.fields;
        let style = Some(&self.style.attributes.fields);
        let parameters = crate::fields::parameters("space", layer, own, style, document);
        fill(&self.style.text, format, |name| {
            crate::placeholder::parameter_value(name, &parameters).or_else(|| self.value(name))
        })
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if self.version > crate::versions::SPACE {
            return Err(Error::new(crate::model::NEWER));
        }
        let s = &self.settings;
        if self.style.name != s.style {
            return Err(Error(format!(
                "There is no space style named “{}”.",
                s.style
            )));
        }
        self.style.check()?;
        check_scale(self.scale)?;
        check_place_at(self.scale, &self.label)?;
        check_place_at(self.scale, self.point.as_slice().as_flattened())?;
        check_place_at(self.scale, &[s.elevation, s.height])?;
        check_size("The space's height", Some(s.height))?;
        match &self.area {
            // What was found around a point can have corners that lie very near an edge.
            Some(area) if self.point.is_some() => check_found(area, self.scale),
            Some(area) => area.check("outline", self.scale),
            None if self.point.is_some() => Ok(()),
            None => Err(Error::new("The space has no outline and no room.")),
        }
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        let s = &mut self.settings;
        let sizes = [&mut s.elevation, &mut s.height].into_iter();
        let area = self.area.iter_mut().flat_map(Area::rings_mut);
        sizes
            .chain(&mut self.label)
            .chain(self.point.iter_mut().flatten())
            .chain(area.flatten().flatten())
            .for_each(|v| *v *= factor);
    }

    /// Give it another room or outline. Its label keeps its place in it.
    fn set_place(&mut self, place: &SpacePlace) -> Result<()> {
        let before = self.anchor();
        self.put(place)?;
        self.label = add(self.label, sub(self.anchor(), before));
        Ok(())
    }

    fn put(&mut self, place: &SpacePlace) -> Result<()> {
        match place {
            SpacePlace::Room { at } => {
                check_place(at)?;
                (self.point, self.area) = (Some(*at), None);
            }
            SpacePlace::Outline { area } => {
                let area = area.tidied(self.scale);
                area.check("outline", self.scale)?;
                (self.point, self.area) = (None, Some(area));
            }
        }
        Ok(())
    }

    /// A point in it that its label goes along with.
    pub(crate) fn anchor(&self) -> Point {
        let inside = || self.area.as_ref().and_then(area::inside);
        self.point.or_else(inside).unwrap_or(self.label)
    }
}

fn check_found(area: &Area, size: f64) -> Result<()> {
    let all: Vec<f64> = area.rings().flatten().flatten().copied().collect();
    check_place_at(size, &all)?;
    if area.rings().any(|r| r.len() < 3) {
        return Err(Error::new("The outline of a space cannot be used."));
    }
    Ok(())
}

impl Styled for Space {
    type Style = SpaceStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&SpaceStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &SpaceStyle) {
        self.settings.style.clone_from(&style.name);
        self.style = style.clone();
        self.version = crate::styles::record_version(style);
    }
}

/// Apply an edit that is about spaces or their styles. The rooms are found afterwards, when the shapes
/// of the walls are known.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let Model {
        spaces,
        space_styles: known,
        ..
    } = model;
    match edit {
        Edit::AddSpaceStyle { style } => styles::add(known, style)?,
        Edit::ChangeSpaceStyle { name, style } => {
            styles::change(known, spaces.values_mut(), name, style)?;
        }
        Edit::DeleteSpaceStyle { name } => styles::delete(known, spaces.values(), name)?,
        Edit::AddSpace { .. } => add_space(model, edit)?,
        Edit::ChangeSpaces {
            ids,
            settings,
            around,
        } => {
            around.check()?;
            for id in ids {
                change(model, *id, settings, around)?;
            }
        }
        Edit::MoveSpacePoint { id, to, around } => {
            around.check()?;
            let space = space_mut(model, *id)?;
            if space.point.is_none() {
                return Err(Error::new("This space has an outline of its own."));
            }
            space.set_place(&SpacePlace::Room { at: *to })?;
        }
        Edit::MoveSpaceLabel { id, to } => {
            check_place(to)?;
            space_mut(model, *id)?.label = *to;
        }
        Edit::MoveSpaceCorner {
            id,
            ring,
            corner,
            to,
        } => move_corner(space_mut(model, *id)?, (*ring, *corner), *to)?,
        Edit::SetSpaceOutline { id, place, around } => {
            around.check()?;
            space_mut(model, *id)?.set_place(place)?;
        }
        Edit::UpdateSpaces { ids, around } => {
            around.check()?;
            for id in ids {
                space_mut(model, *id)?;
            }
        }
        _ => {}
    }
    Ok(())
}

fn space_mut(model: &mut Model, id: Id) -> Result<&mut Space> {
    let space = model.spaces.get_mut(&id);
    space.ok_or_else(|| Error::new(NO_SPACE))
}

fn add_space(model: &mut Model, edit: &Edit) -> Result<()> {
    let Edit::AddSpace {
        id,
        place,
        z,
        around,
        settings: given,
    } = edit
    else {
        return Ok(());
    };
    around.check()?;
    let mut given = given.clone();
    // The elevation of the settings is measured from where it is drawn.
    let above = given.get("elevation").and_then(Json::as_f64);
    let floor = z + above.unwrap_or(0.0);
    if given.get("height").is_none_or(Json::is_null) {
        given.insert("height".into(), json!(around.height(floor)));
    }
    let mut settings = changed(&SpaceSettings::default(), &given)?;
    settings.elevation = floor;
    let style = styles::find(&model.space_styles, &settings.style)?.clone();
    let mut space = Space {
        fields: Default::default(),
        version: crate::styles::record_version(&style),
        id: *id,
        point: None,
        area: None,
        label: [0.0, 0.0],
        scale: 1.0,
        settings,
        style,
    };
    space.put(place)?;
    // The label is just below the point, so that both can be dragged.
    let lines = space
        .label_lines(&Format::default(), &crate::fields::FieldList::default(), "")
        .len()
        .max(1) as f64;
    let down = ((lines - 1.0) * LINE / 2.0 + 1.5) * space.style.text_height;
    space.label = add(space.anchor(), [0.0, -down]);
    if space.point.is_none() {
        space.label = space.anchor();
    }
    model.spaces.insert(*id, space);
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>, around: &Around) -> Result<()> {
    if settings.contains_key("area_type") {
        return Err(Error::new(
            "The area type of a space cannot be changed. Make a new space for that.",
        ));
    }
    let space = space_mut(model, id)?;
    let mut settings = settings.clone();
    if settings.get("height").is_some_and(Json::is_null) {
        // Back to that of its level.
        let floor = settings.get("elevation").and_then(Json::as_f64);
        let height = around.height(floor.unwrap_or(space.settings.elevation));
        settings.insert("height".into(), json!(height));
    }
    space.settings = changed(&space.settings, &settings)?;
    let name = space.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(&model.space_styles, &name)?.clone();
        space_mut(model, id)?.set_style(&style);
    }
    Ok(())
}

fn move_corner(space: &mut Space, (ring, corner): (usize, usize), to: Point) -> Result<()> {
    check_place(&to)?;
    let is_own = space.point.is_none();
    let area = space.area.as_mut().filter(|_| is_own);
    let point = area.and_then(|a| a.rings_mut().nth(ring));
    let point = point.and_then(|r| r.get_mut(corner));
    *point.ok_or_else(|| Error::new("The space has no such corner."))? = to;
    if let Some(area) = &mut space.area {
        *area = area.tidied(space.scale);
    }
    Ok(())
}
