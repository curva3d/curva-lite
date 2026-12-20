//! Styles of columns and beams: a profile with its sizes and a material.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::attributes::{self, StyleAttributes};
use crate::block_source::BlockSource;
use crate::grasshopper::GrasshopperStyle;
use crate::model::check_size;
use crate::own_profile::OwnProfile;
use crate::styles::{Style, check_name};
use crate::{Error, Result};

/// The starting column style.
pub const COLUMN_STYLE: &str = "Concrete 300 x 300 mm";
/// The starting beam style.
pub const BEAM_STYLE: &str = "Concrete 250 x 500 mm";

/// What has a profile.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum MemberKind {
    /// It stands at a point.
    Column,
    /// It runs between two points.
    Beam,
}

impl MemberKind {
    /// What the user calls it.
    pub fn name(self) -> &'static str {
        match self {
            MemberKind::Column => "column",
            MemberKind::Beam => "beam",
        }
    }

    /// The styles that a new file has. The first one is in every file.
    pub fn starting_styles(self) -> &'static [ProfileStyle] {
        match self {
            MemberKind::Column => &*STARTING_COLUMNS,
            MemberKind::Beam => &*STARTING_BEAMS,
        }
    }
}

/// A kind of profile, with the names that OPO gives them.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum ProfileKind {
    /// Rectangle.
    #[default]
    Rectangle,
    /// I section.
    ISection,
    /// Circle.
    Circle,
    /// Rectangular hollow section.
    RectHollow,
    /// Circular hollow section.
    CircHollow,
    /// Channel.
    Channel,
    /// Angle.
    Angle,
}

impl ProfileKind {
    /// Whether its left is the mirror image of its right.
    pub(crate) fn is_symmetrical(self) -> bool {
        !matches!(self, ProfileKind::Channel | ProfileKind::Angle)
    }
}

/// A profile with its sizes. A kind does not use all of them; which ones is for OPO to say.
#[derive(Debug, Clone, Copy, PartialEq, Serialize, Deserialize)]
pub struct Profile {
    /// Its kind.
    pub kind: ProfileKind,
    /// Width, or the diameter of a round one.
    pub width: f64,
    /// Depth.
    pub depth: f64,
    /// Thickness of the web.
    pub web_thickness: f64,
    /// Thickness of the flanges.
    pub flange_thickness: f64,
    /// Thickness of the wall of a hollow section, and of an angle.
    pub wall_thickness: f64,
}

/// A column style or a beam style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct ProfileStyle {
    /// What has it.
    pub of: MemberKind,
    /// Name. No other style of the same kind of object in the file has it.
    pub name: String,
    /// The profile.
    pub profile: Profile,
    /// The material, by the key that OPO gives it.
    pub material: String,
    /// Height of a column that has none of its own. A beam has no height.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub height: Option<f64>,
    /// Blocks that draw the column instead of its profile. Only a column can have them.
    #[serde(default, skip_serializing_if = "BlockSource::is_empty")]
    pub blocks: BlockSource,
    /// The name of the steel section that the sizes were taken from, such as `IPE 270`. Kept only so the window can show it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub section: Option<String>,
    /// How its objects look, where that is not as the object itself says.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
    /// The definition that makes the shape, for a style made from a Grasshopper file.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub grasshopper: Option<GrasshopperStyle>,
    /// An outline of the user that is the profile, instead of the kinds of OPO. Its width and depth are in `profile`, so that
    /// everything that shows the size of the profile keeps working.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub own: Option<OwnProfile>,
}

impl ProfileStyle {
    /// Take this outline as the profile. The width and the depth of the profile become those of its outline.
    pub fn use_own(&mut self, own: &OwnProfile) {
        let [width, depth] = own.size();
        self.profile.width = width;
        self.profile.depth = depth;
        self.own = Some(own.clone());
    }
}

/// A concrete rectangle with the thicknesses that OPO starts with.
fn concrete(of: MemberKind, name: &str, size: [f64; 2], wall: f64) -> ProfileStyle {
    ProfileStyle {
        of,
        name: name.into(),
        profile: Profile {
            kind: ProfileKind::Rectangle,
            width: size[0],
            depth: size[1],
            web_thickness: 0.008,
            flange_thickness: 0.012,
            wall_thickness: wall,
        },
        material: "reinforced_concrete".into(),
        height: None,
        blocks: BlockSource::default(),
        section: None,
        attributes: StyleAttributes::default(),
        grasshopper: None,
        own: None,
    }
}

static STARTING_COLUMNS: LazyLock<[ProfileStyle; 1]> = LazyLock::new(|| {
    [ProfileStyle {
        height: Some(3.0),
        ..concrete(MemberKind::Column, COLUMN_STYLE, [0.3, 0.3], 0.008)
    }]
});

static STARTING_BEAMS: LazyLock<[ProfileStyle; 3]> = LazyLock::new(|| {
    let first = concrete(MemberKind::Beam, BEAM_STYLE, [0.25, 0.5], 0.006);
    let other = |name: &str, kind, [width, depth]: [f64; 2], material: &str| ProfileStyle {
        name: name.into(),
        profile: Profile {
            kind,
            width,
            depth,
            ..first.profile
        },
        material: material.into(),
        ..first.clone()
    };
    let mut steel = other("IPE 270", ProfileKind::ISection, [0.135, 0.27], "steel");
    (steel.profile.web_thickness, steel.profile.flange_thickness) = (0.0066, 0.0102);
    let glulam = [0.14, 0.4];
    let timber = other(
        "Glulam 140 x 400 mm",
        ProfileKind::Rectangle,
        glulam,
        "timber",
    );
    [first, steel, timber]
});

impl Style for ProfileStyle {
    const VERSION: u32 = 2;
    const PLAIN: u32 = 1;
    const PART: &'static str = "sizes";

    fn of(&self) -> &'static str {
        self.of.name()
    }

    fn starting_like(&self) -> &'static [ProfileStyle] {
        self.of.starting_styles()
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn needs_newest(&self) -> bool {
        self.grasshopper.is_some() || self.own.is_some()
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
        check_name(&self.name)?;
        attributes::check(self)?;
        if let Some(gh) = &self.grasshopper {
            gh.check()?;
            if self.of == MemberKind::Beam
                && gh
                    .input(crate::grasshopper::BEAM_LENGTH)
                    .is_some_and(|i| i.editable != crate::grasshopper::EditableBy::Definition)
            {
                return Err(Error::new(
                    "The input Length of a beam style gets the length of each beam, so nobody else can change it.",
                ));
            }
        }
        let p = &self.profile;
        check_size("The profile's width", Some(p.width))?;
        check_size("The profile's depth", Some(p.depth))?;
        check_size("The thickness of the web", Some(p.web_thickness))?;
        check_size("The thickness of the flanges", Some(p.flange_thickness))?;
        check_size("The thickness of the wall", Some(p.wall_thickness))?;
        check_size("The style's height", self.height)?;
        if self.height.is_some() != (self.of == MemberKind::Column) {
            return Err(Error::new(
                "A column style needs a height, and a beam style has none.",
            ));
        }
        if let Some(own) = &self.own {
            own.check()?;
        }
        self.blocks.check()?;
        if self.of == MemberKind::Beam && !self.blocks.is_empty() {
            return Err(Error::new("A beam cannot be drawn from blocks yet."));
        }
        Ok(())
    }
}
