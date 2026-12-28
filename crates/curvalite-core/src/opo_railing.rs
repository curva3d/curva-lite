//! The OPO object behind railings.

use opo_engine::{Evaluated, Object, Part};
use opo_model::Lod;
use serde_json::{Value as Json, json};

use crate::opo::{Engine, check, check_between, map};
use crate::plan::{distance, flat};
use crate::preview::volume;
use crate::railing::{Infill, PartKind, RailPart, RailingStyle};
use crate::railing_path::{SAME, Space};
use crate::{Error, Result};

/// What decides the shape of a railing, in its own frame: its first stretch goes along x.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct RailingPlan {
    /// The line that its parts stand on.
    pub(crate) middle: Vec<Space>,
    /// From the path to the top.
    pub(crate) height: f64,
    /// Its style, without what does not change the shape.
    pub(crate) style: RailingStyle,
    /// Values of the object that a part sets by itself, such as the place and lift of a rail.
    pub(crate) overrides: Vec<(String, Json)>,
}

/// The shape of a railing, with the lowest point of its path at height 0.
#[derive(Debug, Clone, PartialEq)]
pub struct RailingShape {
    /// The solids: each post, each piece of the top rail and each baluster or bar. They go through
    /// each other where OPO makes them so.
    pub parts: Vec<Part>,
    /// The volume of all of them together.
    pub volume: f64,
}

impl Engine {
    /// The shape of a railing.
    pub(crate) fn railing_shape(&self, plan: &RailingPlan) -> Result<RailingShape> {
        if plan.style.has_part_list() {
            return self.railing_shape_by_parts(plan);
        }
        let made = self.evaluate_railing(plan)?;
        check_apart(plan, &made, None)?;
        let parts = made.model(Lod::High)?;
        Ok(RailingShape {
            volume: parts.iter().map(|p| volume(&p.body)).sum(),
            parts,
        })
    }

    /// A railing of a style that is a list of parts: each part is made by its own evaluation of the newer object,
    /// with that part's sizes, and only the solids of that part are kept. OPO makes several rails, posts or balusters
    /// in one evaluation only as one size each, so this is how a list of different sizes is built.
    fn railing_shape_by_parts(&self, plan: &RailingPlan) -> Result<RailingShape> {
        let mut parts = Vec::new();
        for part in plan.style.part_list() {
            let solo = part_plan(plan, &part)?;
            let made = self.evaluate_railing(&solo)?;
            check_apart(&solo, &made, Some(part.kind))?;
            let kept = made.model(Lod::High)?;
            parts.extend(kept.into_iter().filter(|p| keeps(&part, p)));
        }
        Ok(RailingShape {
            volume: parts.iter().map(|p| volume(&p.body)).sum(),
            parts,
        })
    }

    /// Whether OPO can make a railing of this style.
    pub(crate) fn check_railing_style(&self, style: &RailingStyle) -> Result<()> {
        let plan = RailingPlan {
            middle: vec![[0.0; 3], [1.0, 0.0, 0.0]],
            height: style.height,
            style: style.clone(),
            overrides: Vec::new(),
        };
        if style.has_part_list() {
            // A style with a list is made of its parts alone, so each part is checked with its own evaluation.
            for part in style.part_list() {
                let solo = part_plan(&plan, &part)?;
                self.evaluate_railing(&solo)?;
            }
            return Ok(());
        }
        self.evaluate_railing(&plan).map(|_| ())
    }

    pub(crate) fn evaluate_railing(&self, plan: &RailingPlan) -> Result<Evaluated<'_>> {
        self.evaluate_railing_in(&self.railing, plan)
    }

    /// The railing that one of the railing objects makes: the old one, or the one for a list of parts.
    pub(crate) fn evaluate_railing_in<'a>(
        &'a self,
        object: &'a Object,
        plan: &RailingPlan,
    ) -> Result<Evaluated<'a>> {
        let s = &plan.style;
        let infill = match &s.infill {
            Infill::Balusters => "balusters",
            Infill::Bars => "rails",
            Infill::Glass => "glass",
            Infill::Mesh => "mesh",
            Infill::Other(_) => {
                return Err(Error::new(
                    "This version of Curva Lite cannot make this infill.",
                ));
            }
        };
        let mut values = map([
            ("infill", json!(infill)),
            ("mount", json!("top")),
            ("baluster_mode", json!("from_gap")),
            ("top_rail", json!("no")),
        ]);
        let mut size = |name: &str, what: &str, v: f64| {
            values.insert(name.to_owned(), json!(v));
            check_between(object, name, what, v, 1.0)
        };
        size("height", "The railing's height", plan.height)?;
        size("post_spacing", "The distance between posts", s.post_spacing)?;
        size("post_size", "The size of a post", s.post_size)?;
        if matches!(s.infill, Infill::Glass | Infill::Mesh) {
            size(
                "panel_thickness",
                "The thickness of the panel",
                s.panel_thickness,
            )?;
        } else {
            size("clear_gap", "The gap", s.clear_gap)?;
            let what = "The diameter of the infill";
            size("infill_diameter", what, s.infill_diameter)?;
        }
        size("bottom_gap", "The gap under the infill", s.bottom_gap)?;
        if let Some(diameter) = s.top_rail {
            let what = "The diameter of the top rail";
            size("top_rail_diameter", what, diameter)?;
            values.insert("top_rail".into(), json!("yes"));
        }
        for (name, value) in &plan.overrides {
            values.insert(name.clone(), value.clone());
        }
        let path = map([("path", json!(plan.middle))]);
        let made = object.evaluate(&self.library, &values, &path, None)?;
        check(object, &made)?;
        Ok(made)
    }
}

/// The lowest and highest height that OPO's railing takes for its own height, and the most that its top rail lifts from
/// there. A rail lower than the lowest is the lowest height with a lift down.
const HEIGHTS: (f64, f64) = (0.6, 2.5);
const LIFT: f64 = 0.5;

/// The posts and infill that a solo evaluation is given when the list has none of that kind. Their solids are dropped,
/// so these values only have to be valid for OPO.
const NO_POST: (f64, f64) = (0.05, 1.2);
const NO_INFILL: (f64, f64, f64) = (0.016, 0.1, 0.05);

/// The plan for one part of a list: the style with that part's sizes, and the infill that the part is.
fn part_plan(plan: &RailingPlan, part: &RailPart) -> Result<RailingPlan> {
    let mut style = plan.style.clone();
    let mut height = plan.height;
    let mut overrides = Vec::new();
    if part.location != 0.0 || part.profile.is_some() || part.turn != 0.0 || part.height.is_some() {
        return Err(Error::new(
            "A part with its own place, profile, turn or height needs the newer railing object, which is not built yet.",
        ));
    }
    // Every solo evaluation takes its rail, posts and infill from the list alone, so that a value that the list
    // replaces, as a fixed top rail or gap, cannot change the railing.
    let list = plan.style.part_list();
    let of = |kinds: &[PartKind]| list.iter().find(|p| kinds.contains(&p.kind)).cloned();
    style.top_rail = of(&[PartKind::Rail]).map(|p| p.size);
    match of(&[PartKind::Post]) {
        Some(post) => {
            style.post_size = post.size;
            style.post_spacing = post.spacing;
        }
        None => {
            (style.post_size, style.post_spacing) = NO_POST;
            overrides.push(("with_posts".to_owned(), json!(false)));
        }
    }
    match of(&[
        PartKind::Baluster,
        PartKind::Bar,
        PartKind::Glass,
        PartKind::Mesh,
    ]) {
        Some(infill) => infill_of(&mut style, &infill),
        None => {
            style.infill = Infill::Balusters;
            (style.infill_diameter, style.clear_gap, style.bottom_gap) = NO_INFILL;
        }
    }
    match part.kind {
        PartKind::Rail => {
            style.top_rail = Some(part.size);
            // Each rail has its own evaluation, so its own height is that evaluation's height, with a lift when it is
            // below the lowest height that OPO takes.
            let top = part.height.unwrap_or(plan.height);
            let base = top.clamp(HEIGHTS.0, HEIGHTS.1);
            let lift = top - base;
            if lift.abs() > LIFT {
                return Err(Error::new(
                    "A rail can only be put between 0.1 m and 2.5 m high.",
                ));
            }
            height = base;
        }
        PartKind::Post => {
            style.post_size = part.size;
            style.post_spacing = part.spacing;
        }
        PartKind::Baluster | PartKind::Bar | PartKind::Glass | PartKind::Mesh => {
            infill_of(&mut style, part)
        }
    }
    Ok(RailingPlan {
        middle: plan.middle.clone(),
        height,
        style,
        overrides,
    })
}

/// The infill of a list part: its kind, its size (a diameter, or a panel's thickness), its gap and its bottom gap.
fn infill_of(style: &mut RailingStyle, part: &RailPart) {
    style.infill = match part.kind {
        PartKind::Bar => Infill::Bars,
        PartKind::Glass => Infill::Glass,
        PartKind::Mesh => Infill::Mesh,
        _ => Infill::Balusters,
    };
    if part.kind.is_panel() {
        style.panel_thickness = part.size;
    } else {
        style.infill_diameter = part.size;
        style.clear_gap = part.spacing;
    }
    style.bottom_gap = part.bottom_gap;
}

/// Whether a solid that one evaluation made is the part that it was made for. OPO names the top rail, the infill
/// and the posts; each evaluation also makes the others, which are dropped here.
fn keeps(part: &RailPart, solid: &Part) -> bool {
    match (part.kind, solid.part.as_deref()) {
        (PartKind::Rail, name) => name == Some("Top rail"),
        (PartKind::Post, name) => matches!(name, None | Some("Posts")),
        (PartKind::Baluster | PartKind::Bar | PartKind::Glass | PartKind::Mesh, name) => {
            name == Some("Infill")
        }
    }
}

/// Refuse a path on which parts that have space between them would go through each other. OPO makes
/// such a railing without a word.
fn check_apart(plan: &RailingPlan, made: &Evaluated<'_>, only: Option<PartKind>) -> Result<()> {
    let posts = matches!(only, None | Some(PartKind::Post));
    let infill = matches!(only, None | Some(PartKind::Baluster | PartKind::Bar));
    let size = plan.style.post_size;
    let post_points = if posts {
        made.value("post_points")?
    } else {
        Json::Array(Vec::new())
    };
    for (a, b) in neighbours(&post_points) {
        let (dx, dy) = ((a[0] - b[0]).abs(), (a[1] - b[1]).abs());
        // Posts are square to the first stretch.
        if dx.max(dy) >= size - SAME {
            continue;
        }
        if steepness(a, b) > 45.0 {
            return Err(too_steep("posts", steepness(a, b)));
        }
        return Err(Error(format!(
            "A stretch of the path is too short: its posts of {:.0} mm would go through each other.",
            size * 1e3
        )));
    }
    let diameter = plan.style.infill_diameter;
    if infill && plan.style.infill == Infill::Balusters {
        let points = made.value("baluster_points")?;
        let touching = |(a, b): &(Space, Space)| distance(flat(*a), flat(*b)) < diameter - SAME;
        if let Some((a, b)) = neighbours(&points).into_iter().find(touching) {
            return Err(too_steep("balusters", steepness(a, b)));
        }
        return Ok(());
    }
    if made.value("count(rail_levels)")?.as_f64().unwrap_or(0.0) < 2.0 {
        return Ok(());
    }
    // Bars are further apart straight up than square to their slope.
    let apart = plan.style.clear_gap + diameter;
    let slopes = plan.middle.windows(2).map(|p| steepness(p[0], p[1]));
    let steepest = slopes.fold(0.0, f64::max);
    if apart * steepest.to_radians().cos() < diameter - SAME {
        return Err(too_steep("bars", steepest));
    }
    Ok(())
}

fn too_steep(parts: &str, angle: f64) -> Error {
    Error(format!(
        "The path is too steep: it rises at {angle:.0}°, where the {parts} would go through each \
         other."
    ))
}

/// The angle of a line with level, in degrees.
fn steepness(a: Space, b: Space) -> f64 {
    let run = distance(flat(a), flat(b));
    (b[2] - a[2]).abs().atan2(run).to_degrees()
}

/// Each point with the next one, of points that OPO gives.
fn neighbours(points: &Json) -> Vec<(Space, Space)> {
    let point = |p: &Json| {
        let at = |name: &str| p.get(name)?.as_f64();
        Some([at("x")?, at("y")?, at("z")?])
    };
    let all: Vec<Space> = points
        .as_array()
        .into_iter()
        .flatten()
        .filter_map(point)
        .collect();
    all.windows(2).map(|p| (p[0], p[1])).collect()
}

#[cfg(test)]
mod part_list_tests {
    use super::*;
    use crate::railing::starting_railing_styles;

    fn shape_of(parts: Vec<RailPart>) -> RailingShape {
        let engine = Engine::open(
            std::path::Path::new(env!("CARGO_MANIFEST_DIR"))
                .join("../../opo")
                .as_path(),
        )
        .unwrap();
        let mut style = starting_railing_styles()[0].clone();
        style.parts = parts;
        let plan = RailingPlan {
            middle: vec![[0.0; 3], [3.0, 0.0, 0.0]],
            height: style.height,
            style,
            overrides: Vec::new(),
        };
        engine.railing_shape(&plan).unwrap()
    }

    fn named(shape: &RailingShape, name: Option<&str>) -> usize {
        shape
            .parts
            .iter()
            .filter(|p| p.part.as_deref() == name)
            .count()
    }

    #[test]
    fn two_rails_of_different_sizes_are_both_made() {
        let rail = |size| RailPart {
            kind: PartKind::Rail,
            size,
            spacing: 0.0,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height: None,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        let post = RailPart {
            kind: PartKind::Post,
            size: 0.05,
            spacing: 1.2,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height: None,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        let one = shape_of(vec![rail(0.04), post.clone()]);
        let two = shape_of(vec![rail(0.04), rail(0.03), post]);
        assert!(named(&one, Some("Top rail")) >= 1);
        assert!(named(&two, Some("Top rail")) > named(&one, Some("Top rail")));
        assert!(two.volume > one.volume);
    }

    #[test]
    fn a_style_with_no_balusters_makes_none() {
        let post = RailPart {
            kind: PartKind::Post,
            size: 0.05,
            spacing: 1.2,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height: None,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        let shape = shape_of(vec![post]);
        assert_eq!(named(&shape, Some("Infill")), 0);
        // The shipped railing-guard object names its posts "Posts"; a list with posts and no infill keeps all of them.
        assert!(
            named(&shape, Some("Posts")) >= 2,
            "{:?}",
            shape
                .parts
                .iter()
                .map(|p| p.part.clone())
                .collect::<Vec<_>>()
        );
    }
}

#[cfg(test)]
mod rail_height_tests {
    use super::*;
    use crate::railing::starting_railing_styles;

    fn top_z(shape: &RailingShape) -> Vec<f64> {
        shape
            .parts
            .iter()
            .filter(|p| p.part.as_deref() == Some("Top rail"))
            .filter_map(|p| crate::preview::bounds(&p.body))
            .map(|b| b[1][2])
            .collect()
    }

    #[test]
    #[ignore = "per-part place, profile, turn or height waits for the newer railing object (0.1.7)"]
    fn each_part_is_made_once_so_plan_and_section_show_it_once() {
        let engine = Engine::open(
            std::path::Path::new(env!("CARGO_MANIFEST_DIR"))
                .join("../../opo")
                .as_path(),
        )
        .unwrap();
        let mut style = starting_railing_styles()[0].clone();
        let rail = |height| RailPart {
            kind: PartKind::Rail,
            size: 0.04,
            spacing: 0.0,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        let post = RailPart {
            kind: PartKind::Post,
            size: 0.05,
            spacing: 1.2,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height: None,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        style.parts = vec![rail(None), rail(Some(0.5)), post];
        let plan = RailingPlan {
            middle: vec![[0.0; 3], [3.0, 0.0, 0.0]],
            height: style.height,
            style,
            overrides: Vec::new(),
        };
        let shape = engine.railing_shape(&plan).unwrap();
        let boxes: Vec<_> = shape
            .parts
            .iter()
            .filter_map(|p| crate::preview::bounds(&p.body))
            .collect();
        assert_eq!(boxes.len(), shape.parts.len());
        for (i, a) in boxes.iter().enumerate() {
            for b in &boxes[i + 1..] {
                assert!(a != b, "two parts are the same solid: {a:?}");
            }
        }
    }

    #[test]
    #[ignore = "per-part place, profile, turn or height waits for the newer railing object (0.1.7)"]
    fn a_square_rail_is_bigger_than_a_round_one_of_the_same_size() {
        let engine = Engine::open(
            std::path::Path::new(env!("CARGO_MANIFEST_DIR"))
                .join("../../opo")
                .as_path(),
        )
        .unwrap();
        let volume = |profile: &str| {
            let mut style = starting_railing_styles()[0].clone();
            style.parts = vec![RailPart {
                kind: PartKind::Rail,
                size: 0.04,
                spacing: 0.0,
                name: String::new(),
                location: 0.0,
                profile: Some(profile.into()),
                attributes: Default::default(),
                height: None,
                turn: 0.0,
                bottom_gap: 0.05,
            }];
            let plan = RailingPlan {
                middle: vec![[0.0; 3], [3.0, 0.0, 0.0]],
                height: style.height,
                style,
                overrides: Vec::new(),
            };
            engine.railing_shape(&plan).unwrap().volume
        };
        assert!(volume("square") > 1.1 * volume("round"));
    }

    #[test]
    #[ignore = "per-part place, profile, turn or height waits for the newer railing object (0.1.7)"]
    fn a_rail_halfway_up_is_lower_than_the_handrail() {
        let engine = Engine::open(
            std::path::Path::new(env!("CARGO_MANIFEST_DIR"))
                .join("../../opo")
                .as_path(),
        )
        .unwrap();
        let mut style = starting_railing_styles()[0].clone();
        let rail = |height| RailPart {
            kind: PartKind::Rail,
            size: 0.04,
            spacing: 0.0,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        style.parts = vec![rail(None), rail(Some(0.5))];
        let plan = RailingPlan {
            middle: vec![[0.0; 3], [3.0, 0.0, 0.0]],
            height: style.height,
            style,
            overrides: Vec::new(),
        };
        let shape = engine.railing_shape(&plan).unwrap();
        let tops = top_z(&shape);
        assert!(
            tops.iter().any(|z| *z > 0.9),
            "the handrail at 1.0 m: {tops:?}"
        );
        assert!(
            tops.iter().any(|z| *z < 0.6 && *z > 0.4),
            "the rail halfway: {tops:?}"
        );
    }
}

#[cfg(test)]
mod own_value_tests {
    use super::*;
    use crate::railing::starting_railing_styles;

    /// Until the newer railing object is wired in (0.1.7), a part with its own place, profile, turn or height is
    /// refused, and the other parts of the list are not affected. The three tests that place such parts are ignored.
    #[test]
    fn a_part_with_its_own_place_profile_turn_or_height_is_refused() {
        let style = starting_railing_styles()[0].clone();
        let base = RailPart {
            kind: PartKind::Rail,
            size: 0.04,
            spacing: 0.0,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height: None,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        let own = [
            RailPart {
                location: 0.2,
                ..base.clone()
            },
            RailPart {
                profile: Some("square".to_owned()),
                ..base.clone()
            },
            RailPart {
                turn: 15.0,
                ..base.clone()
            },
            RailPart {
                height: Some(0.5),
                ..base.clone()
            },
        ];
        for part in own {
            let mut style = style.clone();
            style.parts = vec![part.clone()];
            let plan = RailingPlan {
                middle: vec![[0.0; 3], [3.0, 0.0, 0.0]],
                height: style.height,
                style,
                overrides: Vec::new(),
            };
            match part_plan(&plan, &part) {
                Err(error) => assert!(error.0.contains("newer railing object"), "{error:?}"),
                Ok(_) => panic!("a part with its own value was not refused: {part:?}"),
            }
        }
    }

    #[test]
    fn a_part_with_the_shipped_values_is_not_refused() {
        let mut style = starting_railing_styles()[0].clone();
        let rail = RailPart {
            kind: PartKind::Rail,
            size: 0.04,
            spacing: 0.0,
            name: String::new(),
            location: 0.0,
            profile: None,
            attributes: Default::default(),
            height: None,
            turn: 0.0,
            bottom_gap: 0.05,
        };
        style.parts = vec![rail.clone()];
        let plan = RailingPlan {
            middle: vec![[0.0; 3], [3.0, 0.0, 0.0]],
            height: style.height,
            style,
            overrides: Vec::new(),
        };
        assert!(part_plan(&plan, &rail).is_ok());
    }
}
