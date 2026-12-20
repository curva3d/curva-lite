//! Own profiles: the outline of a flat closed curve of the user, kept in the file and usable as the profile of columns and beams.
//!
//! OPO's objects for doors, windows and railings take no outline of their own, only its named kinds of profile, so an own
//! profile cannot be the profile of their frames and parts. Columns and beams are made from it by extruding the outline
//! along their axis, with the engine's own body.

use serde::{Deserialize, Serialize};

use crate::attributes::StyleAttributes;
use crate::edit::Edit;
use crate::model::{Model, check_size};
use crate::styles::{self, Style, check_name};
use crate::{Error, Result};

/// The newest version of a saved list of own profiles that can be read.
pub(crate) const VERSION: u32 = 1;

/// The smallest and largest width or depth of an own profile, in metres. They are those of OPO's profiles.
const LIMITS: (f64, f64) = (0.005, 5.0);

/// A closed outline, with holes if it has any. The points are in metres, across and then up, as drawn: the left lower
/// corner of what the outline holds is not at the origin, and the style places it.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct OwnProfile {
    /// Name. No other own profile in the file has it.
    pub name: String,
    /// The corners of the outline, in order.
    pub outer: Vec<[f64; 2]>,
    /// The corners of each hole.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub holes: Vec<Vec<[f64; 2]>>,
    /// Kept for what every style has. An own profile has no looks of its own.
    #[serde(default, skip_serializing_if = "StyleAttributes::is_plain")]
    pub attributes: StyleAttributes,
}

/// Twice the signed area of a ring: positive when it runs anticlockwise.
fn turn(ring: &[[f64; 2]]) -> f64 {
    let next = ring.iter().cycle().skip(1);
    ring.iter()
        .zip(next)
        .map(|(a, b)| a[0] * b[1] - b[0] * a[1])
        .sum()
}

impl OwnProfile {
    /// The lowest and highest place of the outline, across and up: `[[x0, y0], [x1, y1]]`.
    pub fn bounds(&self) -> [[f64; 2]; 2] {
        let all = self.outer.iter();
        let low = all
            .clone()
            .fold([f64::MAX; 2], |m, p| [m[0].min(p[0]), m[1].min(p[1])]);
        let high = all.fold([f64::MIN; 2], |m, p| [m[0].max(p[0]), m[1].max(p[1])]);
        [low, high]
    }

    /// Its width and depth.
    pub fn size(&self) -> [f64; 2] {
        let [low, high] = self.bounds();
        [high[0] - low[0], high[1] - low[1]]
    }

    /// The outline turning anticlockwise and the holes clockwise, as the engine wants them.
    pub fn turned(&self) -> (Vec<[f64; 2]>, Vec<Vec<[f64; 2]>>) {
        let ring = |r: &[[f64; 2]], up: bool| {
            let mut r = r.to_vec();
            if (turn(&r) > 0.0) != up {
                r.reverse();
            }
            r
        };
        let holes = self.holes.iter().map(|h| ring(h, false)).collect();
        (ring(&self.outer, true), holes)
    }

    fn check_ring(what: &str, ring: &[[f64; 2]]) -> Result<()> {
        if ring.len() < 3 || ring.iter().flatten().any(|v| !v.is_finite()) {
            return Err(Error(format!("{what} needs at least three corners.")));
        }
        if turn(ring).abs() < 1e-12 {
            return Err(Error(format!("{what} has no area.")));
        }
        Ok(())
    }
}

impl Style for OwnProfile {
    const VERSION: u32 = VERSION;
    const PLAIN: u32 = VERSION;
    const HAS_BODY: bool = false;
    const PART: &'static str = "outline";

    fn of(&self) -> &'static str {
        "own profile"
    }

    fn starting_like(&self) -> &'static [OwnProfile] {
        &[]
    }

    fn name(&self) -> &str {
        &self.name
    }

    fn set_name(&mut self, name: String) {
        self.name = name;
    }

    fn check(&self) -> Result<()> {
        check_name(&self.name)?;
        Self::check_ring("The outline", &self.outer)?;
        for hole in &self.holes {
            Self::check_ring("A hole", hole)?;
        }
        let [w, d] = self.size();
        check_size("The width of the profile", Some(w))?;
        check_size("The depth of the profile", Some(d))?;
        if [w, d].iter().any(|s| *s < LIMITS.0 || *s > LIMITS.1) {
            return Err(Error::new(
                "An own profile is between 5 mm and 5 m wide and deep.",
            ));
        }
        Ok(())
    }

    fn attributes(&self) -> &StyleAttributes {
        &self.attributes
    }

    fn attributes_mut(&mut self) -> &mut StyleAttributes {
        &mut self.attributes
    }
}

/// Whether a column or beam style uses the own profile with this name.
fn uses(style: &crate::profile::ProfileStyle, name: &str) -> bool {
    style.own.as_ref().is_some_and(|o| o.name == name)
}

/// Apply an edit that is about own profiles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    match edit {
        Edit::AddOwnProfileStyle { style } => styles::add(&mut model.own_profile_styles, style)?,
        Edit::ChangeOwnProfileStyle { name, style } => change(model, name, style)?,
        Edit::DeleteOwnProfileStyle { name } => {
            styles::find(&model.own_profile_styles, name)?;
            let in_style = model
                .column_styles
                .iter()
                .chain(&model.beam_styles)
                .any(|s| uses(s, name));
            let on_object = model.members.values().any(|m| uses(&m.style, name));
            if in_style || on_object {
                return Err(Error(format!(
                    "“{name}” cannot be deleted, because a column or beam style or object uses it."
                )));
            }
            model.own_profile_styles.retain(|p| p.name != *name);
        }
        _ => {}
    }
    Ok(())
}

/// Give an own profile another name or outline, and the styles and objects that use it too.
fn change(model: &mut Model, name: &str, profile: &OwnProfile) -> Result<()> {
    profile.check()?;
    styles::find(&model.own_profile_styles, name)?;
    if profile.name.to_lowercase() != name.to_lowercase()
        && styles::has(&model.own_profile_styles, &profile.name)
    {
        return Err(Error(format!(
            "An own profile named “{}” is in the model already.",
            profile.name
        )));
    }
    if let Some(old) = model.own_profile_styles.iter_mut().find(|p| p.name == name) {
        *old = profile.clone();
    }
    let mut each = model
        .column_styles
        .iter_mut()
        .chain(model.beam_styles.iter_mut())
        .chain(model.members.values_mut().map(|m| &mut m.style));
    for style in each.by_ref().filter(|s| uses(s, name)) {
        style.use_own(profile);
    }
    Ok(())
}
