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

/// The name of the only size of a style that has no list of them.
pub const ONLY_SIZE: &str = "Default";

/// A size of a style, which its columns or beams can have.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct ProfileSize {
    /// Name. No other size of the style has it.
    pub name: String,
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
    /// The name of the steel section that it was taken from. Kept only so the window can show it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub section: Option<String>,
}

/// A column style or a beam style.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct ProfileStyle {
    /// What has it.
    pub of: MemberKind,
    /// Name. No other style of the same kind of object in the file has it.
    pub name: String,
    /// The profile, with its first size.
    pub profile: Profile,
    /// All its sizes. Without any it has one, that of the profile. The first one is that of the
    /// profile too, so an older Curva Lite and everything that asks for one size find it there.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub sizes: Vec<ProfileSize>,
    /// The material, by the key that OPO gives it.
    pub material: String,
    /// Height of a column that has none of its own. A beam has no height.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub height: Option<f64>,
    /// Blocks that draw the column instead of its profile. Only a column can have them.
    #[serde(default, skip_serializing_if = "BlockSource::is_empty")]
    pub blocks: BlockSource,
    /// The name of the steel section that the first size was taken from, such as `IPE 270`. Kept only so the window can show it.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub section: Option<String>,
    /// The thickness of the coating around a column, as a part of its own. Only a column can have one. Without it there is none.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub coating: Option<f64>,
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

impl ProfileStyle {
    /// Keep the profile and the list of sizes alike: the first size is that of the profile.
    pub(crate) fn settled(&self) -> ProfileStyle {
        let mut style = self.clone();
        if let Some(first) = self.sizes.first() {
            style.profile = self.with_size(first);
            style.section.clone_from(&first.section);
            if self.sizes.len() == 1 && first.name == ONLY_SIZE {
                style.sizes.clear();
            }
        }
        style
    }

    /// The names of its sizes, in their order.
    pub fn size_names(&self) -> Vec<&str> {
        match self.sizes.is_empty() {
            true => vec![ONLY_SIZE],
            false => self.sizes.iter().map(|s| s.name.as_str()).collect(),
        }
    }

    /// Its profile in the size with this name.
    pub fn sized(&self, name: &str) -> Option<Profile> {
        if self.sizes.is_empty() {
            return (name == ONLY_SIZE).then_some(self.profile);
        }
        let size = self.sizes.iter().find(|s| s.name == name)?;
        Some(self.with_size(size))
    }

    /// Its profile in every size.
    pub(crate) fn profiles(&self) -> Vec<Profile> {
        match self.sizes.is_empty() {
            true => vec![self.profile],
            false => self.sizes.iter().map(|s| self.with_size(s)).collect(),
        }
    }

    fn with_size(&self, size: &ProfileSize) -> Profile {
        Profile {
            kind: self.profile.kind,
            width: size.width,
            depth: size.depth,
            web_thickness: size.web_thickness,
            flange_thickness: size.flange_thickness,
            wall_thickness: size.wall_thickness,
        }
    }

    /// The name that the size `old` of the style `before` has in this one, when it only got another name.
    pub(crate) fn renamed(&self, before: &ProfileStyle, old: &str) -> Option<String> {
        let (was, now) = (before.size_names(), self.size_names());
        let at = was.iter().position(|n| *n == old)?;
        let is_new = was.len() == now.len() && !was.contains(&now[at]);
        is_new.then(|| now[at].to_string())
    }

    fn check_sizes(&self) -> Result<()> {
        for (i, size) in self.sizes.iter().enumerate() {
            let name = size.name.trim().to_lowercase();
            if name.is_empty() {
                return Err(Error::new("A size needs a name."));
            }
            if self.sizes[..i]
                .iter()
                .any(|s| s.name.trim().to_lowercase() == name)
            {
                return Err(Error(format!("There are two sizes named “{}”.", size.name)));
            }
        }
        Ok(())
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
        sizes: Vec::new(),
        material: "reinforced_concrete".into(),
        height: None,
        blocks: BlockSource::default(),
        section: None,
        coating: None,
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

    fn needs_next(&self) -> bool {
        self.grasshopper.as_ref().is_some_and(|g| g.is_newer())
    }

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

    /// An older Curva Lite would drop the definition, and all sizes but the first.
    fn needs_newest(&self) -> bool {
        self.grasshopper.is_some()
            || self.own.is_some()
            || !self.sizes.is_empty()
            || self.coating.is_some()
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
        self.check_sizes()?;
        for p in self.profiles().iter().chain([&self.profile]) {
            check_size("The profile's width", Some(p.width))?;
            check_size("The profile's depth", Some(p.depth))?;
            check_size("The thickness of the web", Some(p.web_thickness))?;
            check_size("The thickness of the flanges", Some(p.flange_thickness))?;
            check_size("The thickness of the wall", Some(p.wall_thickness))?;
        }
        check_size("The style's height", self.height)?;
        check_size("The thickness of the coating", self.coating)?;
        if self.coating.is_some() && self.of != MemberKind::Column {
            return Err(Error::new("Only a column style can have a coating."));
        }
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
