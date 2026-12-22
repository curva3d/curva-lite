//! The OPO objects behind columns and beams. Both have the same profiles.

use crate::coating::coating_of;
use opo_engine::{Body, Evaluated, Object};
use opo_model::{Lod, Options};
use serde::Serialize;
use serde_json::{Map, Value as Json, json};

use crate::member::{ProfileAlignment, Upright, other_side};
use crate::model::Horizontal;
use crate::opo::{Engine, check, check_limits, map};
use crate::profile::{MemberKind, Profile, ProfileStyle};
use crate::{Error, Result};

/// The sizes of a profile, by the names that OPO gives them.
const SIZES: [&str; 5] = [
    "width",
    "depth",
    "web_thickness",
    "flange_thickness",
    "wall_thickness",
];

/// What decides the shape of a column or a beam.
#[derive(Debug, Clone, PartialEq)]
pub struct MemberPlan {
    /// What it is.
    pub kind: MemberKind,
    /// Its profile.
    pub profile: Profile,
    /// Which place of the profile is at the origin, before the offset.
    pub alignment: ProfileAlignment,
    /// How far that place is from the origin, through the width and through the depth.
    pub offset: [f64; 2],
    /// Whether the profile is the mirror image of the one that OPO draws.
    pub mirrored: bool,
    /// The thickness of the coating around it, in the same sizes as the profile. Only a column has one.
    pub coating: Option<f64>,
    /// Its length.
    pub length: f64,
    /// An outline of the user to extrude instead of the profile of OPO. Its width and depth are in `profile`.
    pub own: Option<crate::own_profile::OwnProfile>,
}

/// The shape of a column or a beam. A column stands on the origin, with its width along x and its
/// depth along y. A beam runs along x, with its width along y and its depth along z.
#[derive(Debug, Clone, PartialEq)]
pub struct MemberShape {
    /// The solid.
    pub solid: Body,
    /// The coating around the profile, a solid of its own.
    pub coating: Option<Body>,
    /// The area of its profile.
    pub area: f64,
}

/// A kind of profile or a material that OPO offers.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Choice {
    /// Its key.
    pub key: String,
    /// Its name, for the user.
    pub label: String,
    /// The sizes that this kind of profile uses. A material has none.
    pub sizes: Vec<&'static str>,
}

/// What a style of columns or beams can be made of.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ProfileChoices {
    /// The kinds of profile.
    pub kinds: Vec<Choice>,
    /// The materials.
    pub materials: Vec<Choice>,
}

impl Engine {
    fn object(&self, kind: MemberKind) -> &Object {
        match kind {
            MemberKind::Column => &self.column,
            MemberKind::Beam => &self.beam,
        }
    }

    /// The shape of a column or a beam.
    pub fn member_shape(&self, plan: &MemberPlan) -> Result<MemberShape> {
        let is_column = plan.kind == MemberKind::Column;
        let line = member_line(plan);
        if let Some(own) = &plan.own {
            return own_shape(plan, own, line.offset, line.side);
        }
        let made = self.evaluate_member(plan)?;
        let parts = made.model(Lod::High)?.into_iter();
        let mut bodies: Vec<Body> = parts.map(|p| p.body).collect();
        let solid = match bodies.len() {
            0 => return Err(Error::new("OPO made no solid for the profile.")),
            1 => bodies.remove(0),
            _ => Body::Union { of: bodies },
        };
        let coating = match plan.coating.filter(|_| is_column) {
            Some(thickness) => Some(coating_of(&solid, thickness)?),
            None => None,
        };
        let mirror = |[x, y, z]: [f64; 3]| if is_column { [-x, y, z] } else { [x, -y, z] };
        let place = |b: Body| if plan.mirrored { b.mapped(&mirror) } else { b };
        Ok(MemberShape {
            coating: coating.map(place),
            solid: place(solid),
            area: made.value("area")?.as_f64().unwrap_or(0.0),
        })
    }

    /// A column or beam of an OPO profile as OPO evaluates it, in its own frame. Not one with a profile of its own.
    pub(crate) fn evaluate_member(&self, plan: &MemberPlan) -> Result<Evaluated<'_>> {
        let line = member_line(plan);
        let mut values = profile_values(&plan.profile)?;
        let is_column = plan.kind == MemberKind::Column;
        values.extend(map([
            ("justification_h", json!(horizontal(line.side))),
            ("justification_v", json!(vertical(line.up))),
            // With this, the width of something upright is along x.
            ("roll", json!(if is_column { 90.0 } else { 0.0 })),
        ]));
        self.profiled(self.object(plan.kind), &values, json!(line.path))
    }

    fn profiled<'a>(
        &'a self,
        object: &'a Object,
        values: &Map<String, Json>,
        path: Json,
    ) -> Result<Evaluated<'a>> {
        check_limits(object, values)?;
        let made = object.evaluate(&self.library, values, &map([("path", path)]), None)?;
        check(object, &made)?;
        Ok(made)
    }

    /// Whether OPO can make the profile of a style in this material.
    pub fn check_style(&self, style: &ProfileStyle) -> Result<()> {
        let object = self.object(style.of);
        let values_of = |profile: &Profile| -> Result<Map<String, Json>> {
            let mut values = profile_values(profile)?;
            values.insert("material".into(), json!(style.material));
            Ok(values)
        };
        let values = values_of(&style.profile)?;
        for (name, what) in [("profile_kind", "profile"), ("material", "material")] {
            let wanted = values.get(name).and_then(Json::as_str).unwrap_or_default();
            if !options(object, name).iter().any(|o| o.key == wanted) {
                return Err(Error(format!(
                    "A {} cannot have this {what}: {wanted}.",
                    style.of.name()
                )));
            }
        }
        let path = json!([[0.0, 0.0, 0.0], [1.0, 0.0, 0.0]]);
        for profile in style.profiles() {
            self.profiled(object, &values_of(&profile)?, path.clone())?;
            if let Some(thickness) = style.coating {
                // A profile that cannot take the coating is refused when the style is made.
                self.member_shape(&MemberPlan {
                    kind: MemberKind::Column,
                    profile,
                    alignment: ProfileAlignment::MiddleCentre,
                    offset: [0.0, 0.0],
                    mirrored: false,
                    length: 1.0,
                    coating: Some(thickness),
                    own: style.own.clone(),
                })?;
            }
        }
        Ok(())
    }

    /// The profiles and materials for the styles of columns or beams.
    pub fn profile_choices(&self, kind: MemberKind) -> Result<ProfileChoices> {
        let object = self.object(kind);
        let mut kinds = options(object, "profile_kind");
        for choice in &mut kinds {
            let values = map([("profile_kind", json!(choice.key))]);
            let made = object.evaluate(&self.library, &values, &Map::new(), None)?;
            for size in SIZES {
                let mut all = object.definition().parameters.iter();
                let visible = all
                    .find(|p| p.name == size)
                    .and_then(|p| p.visible.as_ref());
                let is_used = match visible {
                    Some(rule) => made.value(rule)? == json!(true),
                    None => true,
                };
                if is_used {
                    choice.sizes.push(size);
                }
            }
        }
        Ok(ProfileChoices {
            kinds,
            materials: options(object, "material"),
        })
    }
}

/// What a parameter can be.
pub(crate) fn options(object: &Object, name: &str) -> Vec<Choice> {
    let choice = |key: &str, label: Option<&str>| Choice {
        key: key.into(),
        label: label.unwrap_or(key).into(),
        sizes: Vec::new(),
    };
    if name == "material" {
        let all = object.definition().materials.iter().flatten();
        return all.map(|(key, m)| choice(key, Some(&m.label))).collect();
    }
    let mut parameters = object.definition().parameters.iter();
    let parameter = parameters.find(|p| p.name == name);
    let Some(Options::List(keys)) = parameter.and_then(|p| p.options.as_ref()) else {
        return Vec::new();
    };
    let labels = parameter.and_then(|p| p.option_labels.as_ref());
    let label = |key: &str| labels.and_then(|l| l.get(key)).and_then(Json::as_str);
    keys.iter().map(|k| choice(k, label(k))).collect()
}

/// The shape of a column or beam from an outline of the user: the outline, with the place of it that `side` and the plan's
/// vertical alignment name on the axis, pulled along the axis.
fn own_shape(
    plan: &MemberPlan,
    own: &crate::own_profile::OwnProfile,
    [across, through]: [f64; 2],
    side: Horizontal,
) -> Result<MemberShape> {
    let is_column = plan.kind == MemberKind::Column;
    let [low, high] = own.bounds();
    let (up, _) = plan.alignment.parts();
    // OPO's left is where the across axis points to.
    let u = match side {
        Horizontal::Left => high[0],
        Horizontal::Centre => (low[0] + high[0]) / 2.0,
        Horizontal::Right => low[0],
    };
    let v = match up {
        Upright::Top => high[1],
        Upright::Middle => (low[1] + high[1]) / 2.0,
        Upright::Bottom => low[1],
    };
    let across = if plan.mirrored { -across } else { across };
    let (outer, holes) = own.turned();
    let place = |ring: Vec<[f64; 2]>| -> Vec<[f64; 3]> {
        ring.iter()
            .map(|p| {
                let (a, b) = (p[0] - u + across, p[1] - v + through);
                if is_column { [a, b, 0.0] } else { [0.0, a, b] }
            })
            .collect()
    };
    let area = shoelace(&outer) - holes.iter().map(|h| shoelace(h)).sum::<f64>().abs();
    let direction = if is_column {
        [0.0, 0.0, plan.length]
    } else {
        [plan.length, 0.0, 0.0]
    };
    let solid = Body::Extrusion {
        outer: opo_engine::Loop::polygon(&place(outer)),
        holes: holes
            .into_iter()
            .map(|h| opo_engine::Loop::polygon(&place(h)))
            .collect(),
        direction,
    };
    // The outline of the user is pushed out like any other that has straight sides.
    let coating = match plan.coating.filter(|_| is_column) {
        Some(thickness) => Some(coating_of(&solid, thickness)?),
        None => None,
    };
    let mirror = |[x, y, z]: [f64; 3]| if is_column { [-x, y, z] } else { [x, -y, z] };
    let place = |b: Body| if plan.mirrored { b.mapped(&mirror) } else { b };
    Ok(MemberShape {
        coating: coating.map(place),
        solid: place(solid),
        area,
    })
}

fn shoelace(ring: &[[f64; 2]]) -> f64 {
    let next = ring.iter().cycle().skip(1);
    ring.iter()
        .zip(next)
        .map(|(a, b)| a[0] * b[1] - b[0] * a[1])
        .sum::<f64>()
        .abs()
        / 2.0
}

fn profile_values(profile: &Profile) -> Result<Map<String, Json>> {
    let kind = serde_json::to_value(profile.kind)
        .map_err(|e| Error(format!("The profile cannot be used: {e}.")))?;
    let sizes = [
        profile.width,
        profile.depth,
        profile.web_thickness,
        profile.flange_thickness,
        profile.wall_thickness,
    ];
    let mut values = map([("profile_kind", kind)]);
    let sizes = sizes.map(|v| json!(v));
    values.extend(SIZES.map(str::to_owned).into_iter().zip(sizes));
    Ok(values)
}

fn horizontal(side: Horizontal) -> &'static str {
    match side {
        Horizontal::Left => "left",
        Horizontal::Centre => "centre",
        Horizontal::Right => "right",
    }
}

fn vertical(up: Upright) -> &'static str {
    match up {
        Upright::Top => "top",
        Upright::Middle => "centre",
        Upright::Bottom => "bottom",
    }
}

/// Where the path of a column or beam runs in its own frame, and how its profile sits on it.
struct MemberLine {
    path: [[f64; 3]; 2],
    up: Upright,
    side: Horizontal,
    offset: [f64; 2],
}

fn member_line(plan: &MemberPlan) -> MemberLine {
    let is_column = plan.kind == MemberKind::Column;
    let (up, side) = plan.alignment.parts();
    // OPO's left is the +y side of a beam, and the +x side of a column, which is on the right in
    // plan.
    let is_turned = is_column != plan.mirrored;
    let side = if is_turned { other_side(side) } else { side };
    let [across, through] = plan.offset;
    let across = if plan.mirrored { -across } else { across };
    let path = if is_column {
        [[across, through, 0.0], [across, through, plan.length]]
    } else {
        [[0.0, across, through], [plan.length, across, through]]
    };
    MemberLine {
        path,
        up,
        side,
        offset: [across, through],
    }
}
