//! What is put in a wall: doors, openings and windows, with the starting values of every setting.

use std::collections::BTreeMap;

use crate::attached::Attachments;
use serde::{Deserialize, Deserializer, Serialize, Serializer};
use serde_json::Value as Json;

use crate::door_style::DoorStyle;
use crate::hole::{DEFAULT_SIZE, Shape};
use crate::model::{
    End, FIRST_VERSION, Id, Side, check_door_version, check_not_negative, check_percent,
    check_place_at, check_scale, check_size, is_one, one, version,
};
use crate::opening_style::{OPENING_STYLE, OpeningStyle};
use crate::opo::Mirrored;
use crate::plan::{Point, flat, unit};
use crate::plan_cut::PlanCut;
use crate::plan_visibility::PlanVisibility;
use crate::styles::{DOOR_STYLE, Style, Styled};
use crate::window::{WINDOW_STYLE, WindowStyle, starting_window_styles};
use crate::{Error, Result, rules};

/// Where a door sits in the thickness of its wall.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Depth {
    /// Against the exterior face.
    Exterior,
    /// In the middle.
    #[default]
    Centre,
    /// Against the interior face.
    Interior,
}

/// Which part of a door's width is at its insertion point. Left is towards the wall's start.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Horizontal {
    /// Its left edge.
    Left,
    /// Its middle.
    #[default]
    Centre,
    /// Its right edge.
    Right,
}

/// Which part of a door's height is at its elevation.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Vertical {
    /// Its bottom.
    #[default]
    Bottom,
    /// Its top.
    Top,
}

/// What is put in a wall.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum DoorKind {
    /// A door.
    #[default]
    Door,
    /// A plain hole, with nothing in it.
    Opening,
    /// A window.
    Window,
}

/// The settings that an opening does not have. Its record leaves them out.
const NOT_OPENING: [&str; 4] = ["opens_to", "hinge", "maximum_aperture", "aperture"];

impl DoorKind {
    /// What the user calls it.
    pub fn name(self) -> &'static str {
        match self {
            DoorKind::Door => "door",
            DoorKind::Opening => "opening",
            DoorKind::Window => "window",
        }
    }

    /// One of them, for the user.
    pub fn one(self) -> &'static str {
        match self {
            DoorKind::Door => "a door",
            DoorKind::Opening => "an opening",
            DoorKind::Window => "a window",
        }
    }

    /// The starting settings.
    pub fn starting_settings(self) -> DoorSettings {
        match self {
            DoorKind::Door => DoorSettings {
                profile: Some(DEFAULT_SIZE.into()),
                ..DoorSettings::default()
            },
            DoorKind::Opening => DoorSettings {
                style: OPENING_STYLE.into(),
                profile: Some(DEFAULT_SIZE.into()),
                width: Some(0.9),
                height: Some(1.0),
                ..DoorSettings::default()
            },
            DoorKind::Window => DoorSettings {
                style: WINDOW_STYLE.into(),
                height: Some(1.0),
                elevation: 1.0,
                ..DoorSettings::default()
            },
        }
    }

    /// Whether this kind has the setting with this name.
    pub fn has(self, setting: &str) -> bool {
        match self {
            DoorKind::Door => true,
            DoorKind::Opening => !NOT_OPENING.contains(&setting),
            DoorKind::Window => true,
        }
    }

    /// Take the settings that this kind does not have out of saved ones.
    pub fn strip(self, settings: &mut Json) {
        if let Some(all) = settings.as_object_mut() {
            all.retain(|name, _| self.has(name));
        }
    }

    fn is_door(&self) -> bool {
        *self == DoorKind::Door
    }
}

/// The settings of a door, an opening or a window.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct DoorSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// The name of the size of the style that it has, or `None` for a size of its own: `Other`.
    pub profile: Option<String>,
    /// Width of the opening in the wall, or `None` for the width of a window's style.
    pub width: Option<f64>,
    /// The same for its height.
    pub height: Option<f64>,
    /// Depth of the opening, or `None` for right through the wall.
    pub cut_depth: Option<f64>,
    /// Where it sits in the wall's thickness.
    pub alignment: Depth,
    /// Distance from that place, positive to the left of the wall's direction.
    pub alignment_offset: f64,
    /// Which part of its width is at the insertion point.
    pub horizontal_alignment: Horizontal,
    /// Which part of its height is at its elevation.
    pub vertical_alignment: Vertical,
    /// Height above the bottom of the wall.
    pub elevation: f64,
    /// The side it opens to, looking along the wall.
    pub opens_to: Side,
    /// The end of the wall its hinges are nearest to.
    pub hinge: End,
    /// How far it can open, in percent of a half turn.
    pub maximum_aperture: f64,
    /// How far it is open, in percent of its maximum: 0 is closed.
    pub aperture: f64,
    /// Whether it moves along with its level. One in a wall always moves with that wall.
    pub link_to_level: bool,
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
    /// Where a floor plan cuts it.
    pub plan_cut: PlanCut,
    /// The height in the model where a floor plan cuts it, when `plan_cut` says so. One that does not go through it
    /// counts as that of the level.
    pub plan_cut_height: f64,
}

impl Default for DoorSettings {
    fn default() -> Self {
        DoorSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: DOOR_STYLE.into(),
            profile: None,
            width: Some(0.9),
            height: Some(2.0),
            cut_depth: None,
            alignment: Depth::Centre,
            alignment_offset: 0.0,
            horizontal_alignment: Horizontal::Centre,
            vertical_alignment: Vertical::Bottom,
            elevation: 0.0,
            opens_to: Side::Left,
            hinge: End::Start,
            maximum_aperture: 50.0,
            aperture: 0.0,
            link_to_level: true,
            plan_visibility: PlanVisibility::Projection,
            plan_cut: PlanCut::Level,
            plan_cut_height: 1.2,
        }
    }
}

/// The wall a door is in.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct Host {
    /// The wall.
    pub wall: Id,
    /// Distance of the insertion point from the start of the wall's line.
    pub at: f64,
}

/// The slab that an opening lies in and cuts. It lies flat: its width runs along its direction, its height to the left of it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct SlabHost {
    /// The slab.
    pub slab: Id,
}

/// The roof that a door, a window or an opening lies in and cuts. It lies in the slope: its width runs along its direction, which is
/// level, and its height up the slope to the left of it, measured on the slope.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct RoofHost {
    /// The roof.
    pub roof: Id,
}

/// The curtain wall that a door or a window lies in. Like a wall, it cuts its panels at its outline. Older files have none.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct CurtainHost {
    /// The curtain wall.
    pub curtain_wall: Id,
    /// Distance of the insertion point from the start of the curtain wall's line.
    pub at: f64,
}

/// A door as it is saved, or an opening: that is a door without a frame and a leaf. A window is
/// one too, with a style of its own.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
// Serde makes `Door::serialize` and `Door::deserialize`, for the two traits below to use.
#[serde(remote = "Self")]
pub struct Door {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    #[serde(default = "version")]
    pub version: u32,
    /// Id.
    pub id: Id,
    /// What it is. Records of doors do not say it.
    #[serde(default, skip_serializing_if = "DoorKind::is_door")]
    pub kind: DoorKind,
    /// The insertion point, in the middle of the door's depth. For a door in a wall it follows
    /// the wall, so the door still has a place when the wall is missing from the file.
    pub point: [f64; 3],
    /// The direction the door runs in. For a door in a wall it follows the wall.
    pub direction: Point,
    /// The wall it is in, or `None` when it stands free.
    #[serde(default)]
    pub host: Option<Host>,
    /// The slab it lies in, or `None`. Only an opening has one, and not when it is in a wall.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub slab: Option<SlabHost>,
    /// The roof it lies in, or `None`. Not when it is in a wall or a slab.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub roof: Option<RoofHost>,
    /// The curtain wall it is in, or `None`. Older files say nothing of it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub curtain: Option<CurtainHost>,
    /// How many times larger it is than OPO makes a door of its size divided by this. It is not
    /// 1 after the file got another unit and kept its numbers.
    #[serde(default = "one", skip_serializing_if = "is_one")]
    pub scale: f64,
    /// Settings.
    #[serde(default)]
    pub settings: DoorSettings,
    /// The style of a window, so that it comes along to another file.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub style: Option<WindowStyle>,
    /// The style of a door, when it is not the one every file starts with.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub door_style: Option<DoorStyle>,
    /// The same for an opening.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub opening_style: Option<OpeningStyle>,
    /// The shape of a window or an opening that was made from a curve, as large as it is.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub shape: Option<Shape>,
    /// Solids that belong to it besides its own shape.
    #[serde(default, skip_serializing_if = "Attachments::is_empty")]
    pub solids: Attachments,
    /// Values of its own for the inputs of a Grasshopper style. Empty for any other style.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub values: BTreeMap<String, crate::grasshopper::Value>,
    /// The width and height of the box of the shape that Rhino made from the definition, or of the curve chosen as the hole, in metres.
    /// That is the size of its hole. `None` until Rhino has made the shape.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub hole_box: Option<[f64; 2]>,
    /// The shape of its hole, when the output chosen as the hole is a closed flat curve. `None` for the box.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub hole_shape: Option<Shape>,
}

impl Serialize for Door {
    fn serialize<S: Serializer>(&self, to: S) -> std::result::Result<S::Ok, S::Error> {
        use serde::ser::Error;
        if self.kind == DoorKind::Door {
            return Door::serialize(self, to);
        }
        let mut record =
            Door::serialize(self, serde_json::value::Serializer).map_err(S::Error::custom)?;
        if let Some(settings) = record.get_mut("settings") {
            self.kind.strip(settings);
            // A window keeps its apertures out of the record while they are the starting ones: older versions do not know them.
            if self.kind == DoorKind::Window
                && !self.settings.has_own_apertures()
                && let Some(all) = settings.as_object_mut()
            {
                all.retain(|name, _| name != "aperture" && name != "maximum_aperture");
            }
            // A window has a profile only when it has taken one of the sizes of its style: older versions do not know it.
            if self.kind == DoorKind::Window
                && self.settings.profile.is_none()
                && let Some(all) = settings.as_object_mut()
            {
                all.remove("profile");
            }
            // The first style is not stored: older versions do not know the style of an opening.
            if self.kind == DoorKind::Opening
                && self.opening_style.is_none()
                && let Some(all) = settings.as_object_mut()
            {
                all.retain(|name, _| name != "style");
            }
        }
        record.serialize(to)
    }
}

impl<'de> Deserialize<'de> for Door {
    fn deserialize<D: Deserializer<'de>>(from: D) -> std::result::Result<Door, D::Error> {
        let mut door = Door::deserialize(from)?;
        // Records of openings from before they had styles say nothing about it.
        if door.kind == DoorKind::Opening
            && door.settings.style == DOOR_STYLE
            && door.opening_style.is_none()
        {
            door.settings.style = OPENING_STYLE.into();
        }
        Ok(door)
    }
}

impl Door {
    /// A free one at a point.
    pub fn new(id: Id, kind: DoorKind, point: [f64; 3], direction: Point) -> Door {
        Door {
            fields: Default::default(),
            version: FIRST_VERSION,
            id,
            kind,
            point,
            direction,
            host: None,
            slab: None,
            roof: None,
            curtain: None,
            scale: 1.0,
            settings: kind.starting_settings(),
            style: (kind == DoorKind::Window).then(|| starting_window_styles()[0].clone()),
            door_style: None,
            opening_style: None,
            shape: None,
            solids: Attachments::default(),
            values: BTreeMap::new(),
            hole_box: None,
            hole_shape: None,
        }
    }

    pub(crate) fn is_mirrored(&self) -> bool {
        rules::mirrored(self) != Mirrored::No
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        check_door_version(self.version)?;
        let (s, name) = (&self.settings, self.kind.name());
        match self.kind {
            DoorKind::Door => {
                self.door_style()?.check()?;
            }
            DoorKind::Opening => {
                self.opening_style()?.check()?;
            }
            DoorKind::Window => {}
        }
        if self.is_window() {
            self.own_style()?.check()?;
        }
        crate::grasshopper::check_values(self)?;
        for shape in [&self.shape, &self.hole_shape].into_iter().flatten() {
            crate::hole::check(shape)?;
        }
        check_scale(self.scale)?;
        check_place_at(self.scale, &self.point)?;
        check_place_at(
            self.scale,
            &[s.elevation, s.alignment_offset, s.plan_cut_height],
        )?;
        if let Some(h) = &self.host {
            check_place_at(self.scale, &[h.at])?;
        }
        if unit(self.direction).is_none() {
            return Err(Error(format!("The {name} has no direction.")));
        }
        let (width, height) = self.size();
        check_size(&format!("The {name}'s width"), Some(width))?;
        check_size(&format!("The {name}'s height"), Some(height))?;
        // A depth of nothing is "none": the object cuts no hole.
        check_not_negative("The cut depth", s.cut_depth)?;
        check_percent("The aperture", s.aperture)?;
        check_percent("The maximum aperture", s.maximum_aperture)
    }

    /// Its insertion point in plan.
    pub fn place(&self) -> Point {
        flat(self.point)
    }
}

impl Door {
    /// The Grasshopper definition of its style, when it has one. An opening has none: VisualARQ has no Grasshopper style for openings.
    fn definition_of(&self) -> Option<&crate::grasshopper::GrasshopperStyle> {
        match self.kind {
            DoorKind::Door => self.door_style.as_ref()?.grasshopper.as_ref(),
            DoorKind::Window => self.style.as_ref()?.grasshopper.as_ref(),
            DoorKind::Opening => None,
        }
    }

    /// Whether its style is made from a Grasshopper file.
    pub(crate) fn uses_grasshopper(&self) -> bool {
        self.definition_of().is_some()
    }

    /// How to run its definition, for the wall it stands in, or `None` for a door that Rhino does not make.
    pub fn run(&self, model: &crate::model::Model) -> Option<crate::grasshopper::Run> {
        let wall = self.host.as_ref().and_then(|h| model.walls.get(&h.wall));
        let host = crate::grasshopper::HostValues {
            thickness: wall.and_then(|w| w.thickness().ok()),
            height: wall.and_then(|w| w.height().ok()),
            opening_side: Some(match self.settings.opens_to {
                Side::Left => 0.0,
                Side::Right => 1.0,
            }),
        };
        crate::grasshopper::run_in(self, host)
    }
}

impl crate::grasshopper::Programmed for Door {
    fn definition(&self) -> Option<&crate::grasshopper::GrasshopperStyle> {
        self.definition_of()
    }

    fn own_values(&self) -> &BTreeMap<String, crate::grasshopper::Value> {
        &self.values
    }

    fn own_values_mut(&mut self) -> &mut BTreeMap<String, crate::grasshopper::Value> {
        &mut self.values
    }
}

impl DoorSettings {
    /// Whether the apertures are other than the starting ones, 50% at most and shut. Only then does a window record them,
    /// so that an older Curva Lite does not meet settings it does not know.
    pub(crate) fn has_own_apertures(&self) -> bool {
        self.maximum_aperture != 50.0 || self.aperture != 0.0
    }
}
