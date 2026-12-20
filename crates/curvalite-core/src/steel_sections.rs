//! Standard steel sections by name, such as IPE 270. Choosing one fills in the sizes of a profile.
//!
//! The list is in `data/steel_sections.csv`, which says where it comes from and under which licence.

use std::sync::LazyLock;

use serde::Serialize;

use crate::profile::{MemberKind, Profile, ProfileKind};

/// What a size that the kind of section does not use is.
const UNUSED: f64 = 0.01;

/// The text of the data file.
const DATA: &str = include_str!("../data/steel_sections.csv");

/// One steel section.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Section {
    /// The family it belongs to, such as `IPE`.
    pub family: String,
    /// Its name, such as `IPE 270`.
    pub name: String,
    /// Its kind and sizes, in metres.
    pub profile: Profile,
}

static ALL: LazyLock<Vec<Section>> = LazyLock::new(|| DATA.lines().filter_map(parse).collect());

/// Read one line of the data file. Comments and lines that cannot be read give `None`.
fn parse(line: &str) -> Option<Section> {
    if line.starts_with('#') || line.trim().is_empty() {
        return None;
    }
    let fields: Vec<&str> = line.split(',').map(str::trim).collect();
    let sizes: Vec<f64> = fields[3..]
        .iter()
        .filter_map(|s| s.parse::<f64>().ok())
        .map(|mm| mm / 1000.0)
        .collect();
    let mut profile = Profile {
        kind: ProfileKind::Rectangle,
        width: 0.0,
        depth: 0.0,
        // A thickness the kind does not use still has to be more than zero, or a style would be refused.
        web_thickness: UNUSED,
        flange_thickness: UNUSED,
        wall_thickness: UNUSED,
    };
    match (*fields.get(2)?, sizes.as_slice()) {
        ("i", [width, depth, web, flange]) => {
            profile = Profile {
                kind: ProfileKind::ISection,
                width: *width,
                depth: *depth,
                web_thickness: *web,
                flange_thickness: *flange,
                ..profile
            };
        }
        ("r", [width, depth, wall]) => {
            profile = Profile {
                kind: ProfileKind::RectHollow,
                width: *width,
                depth: *depth,
                wall_thickness: *wall,
                ..profile
            };
        }
        ("c", [diameter, wall]) => {
            profile = Profile {
                kind: ProfileKind::CircHollow,
                width: *diameter,
                depth: *diameter,
                wall_thickness: *wall,
                ..profile
            };
        }
        ("a", [width, depth, wall]) => {
            profile = Profile {
                kind: ProfileKind::Angle,
                width: *width,
                depth: *depth,
                wall_thickness: *wall,
                ..profile
            };
        }
        _ => return None,
    }
    Some(Section {
        family: fields[0].to_owned(),
        name: fields[1].to_owned(),
        profile,
    })
}

/// The sections that a column or a beam can have. OPO's column has no angle and no channel.
pub fn sections(of: MemberKind) -> Vec<&'static Section> {
    let can = |s: &&Section| {
        of == MemberKind::Beam
            || !matches!(s.profile.kind, ProfileKind::Angle | ProfileKind::Channel)
    };
    ALL.iter().filter(can).collect()
}

/// The section with this name.
pub fn section(name: &str) -> Option<&'static Section> {
    ALL.iter().find(|s| s.name == name)
}
