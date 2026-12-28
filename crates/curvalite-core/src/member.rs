//! Columns and beams: straight pieces with a profile. A column stands at a point, and a beam runs
//! between two.

use crate::attached::Attachments;
use serde::{Deserialize, Serialize};
use serde_json::{Map, Value as Json};

use crate::edit::{Edit, changed};
use crate::member_size::name_old;
use crate::model::{
    End, Horizontal, Id, Model, SHORTEST_WALL, check_place, check_place_at, check_scale, check_size,
};
use crate::plan::{Point, flat, left_of, unit};
use crate::plan_visibility::{PlanVisibility, keep_old};
use crate::profile::{BEAM_STYLE, COLUMN_STYLE, MemberKind, ProfileStyle};
use crate::rebuild::Frame;
use crate::rules;
use crate::styles::{self, Style, Styled};
use crate::transform::turn;
use crate::{Error, Result};

/// The newest version of a saved column or beam that can be read.
pub(crate) const VERSION: u32 = 2;
/// The version of a column or beam whose style has no attributes of its own. An older Curva Lite can read it. One that reaches a slab is
/// version 2 as well, as an older one would build it at its old height.
pub(crate) const PLAIN: u32 = 1;

const NO_MEMBER: &str = "The column or beam is not in the model.";

/// Which part of the profile's depth is on the line.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Upright {
    /// Its top.
    Top,
    /// Its middle.
    Middle,
    /// Its bottom.
    Bottom,
}

/// The place in the profile that is on the insertion point or the line. For a beam, left is the
/// left for someone who looks from its start to its end. For a column, it is what is left and at
/// the top in plan.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum ProfileAlignment {
    /// The corner on the left at the top.
    TopLeft,
    /// The middle of the top.
    TopCentre,
    /// The corner on the right at the top.
    TopRight,
    /// The middle of the left side.
    MiddleLeft,
    /// The middle.
    MiddleCentre,
    /// The middle of the right side.
    MiddleRight,
    /// The corner on the left at the bottom.
    BottomLeft,
    /// The middle of the bottom.
    BottomCentre,
    /// The corner on the right at the bottom.
    BottomRight,
}

impl ProfileAlignment {
    const ALL: [(ProfileAlignment, Upright, Horizontal); 9] = {
        use Horizontal::{Centre, Left, Right};
        use Upright::{Bottom, Middle, Top};
        [
            (ProfileAlignment::TopLeft, Top, Left),
            (ProfileAlignment::TopCentre, Top, Centre),
            (ProfileAlignment::TopRight, Top, Right),
            (ProfileAlignment::MiddleLeft, Middle, Left),
            (ProfileAlignment::MiddleCentre, Middle, Centre),
            (ProfileAlignment::MiddleRight, Middle, Right),
            (ProfileAlignment::BottomLeft, Bottom, Left),
            (ProfileAlignment::BottomCentre, Bottom, Centre),
            (ProfileAlignment::BottomRight, Bottom, Right),
        ]
    };

    /// Its two parts.
    pub(crate) fn parts(self) -> (Upright, Horizontal) {
        let found = Self::ALL.iter().find(|a| a.0 == self);
        found.map_or((Upright::Middle, Horizontal::Centre), |a| (a.1, a.2))
    }

    /// The same with left and right the other way round.
    pub(crate) fn mirrored(self) -> ProfileAlignment {
        let (up, side) = self.parts();
        let other = other_side(side);
        let found = Self::ALL.iter().find(|a| (a.1, a.2) == (up, other));
        found.map_or(self, |a| a.0)
    }
}

/// The other side of the middle.
pub(crate) fn other_side(side: Horizontal) -> Horizontal {
    match side {
        Horizontal::Left => Horizontal::Right,
        Horizontal::Centre => Horizontal::Centre,
        Horizontal::Right => Horizontal::Left,
    }
}

/// The settings of a column or a beam.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct MemberSettings {
    /// Name.
    pub name: String,
    /// Description.
    pub description: String,
    /// Tag.
    pub tag: String,
    /// Style name.
    pub style: String,
    /// Whether it carries load.
    pub load_bearing: bool,
    /// Which size of its style it has, or `None` for `Other`: the sizes below, and for those that it does
    /// not have, the first size of the style.
    #[serde(default)]
    pub profile: Option<String>,
    /// Width of the profile, or `None` for that of the style.
    pub width: Option<f64>,
    /// Depth of the profile, or `None` for that of the style.
    pub depth: Option<f64>,
    /// Thickness of the web, or `None` for that of the style.
    #[serde(default)]
    pub web_thickness: Option<f64>,
    /// Thickness of the flanges, or `None` for that of the style.
    #[serde(default)]
    pub flange_thickness: Option<f64>,
    /// Thickness of the wall of a hollow section and of an angle, or `None` for that of the style.
    #[serde(default)]
    pub wall_thickness: Option<f64>,
    /// Height of a column, or `None` for that of the style. A beam has none.
    #[serde(default)]
    pub height: Option<f64>,
    /// Which place of the profile is on the point or the line.
    pub alignment: ProfileAlignment,
    /// Distance from the line to that place: for a beam positive to the left, as for walls, and
    /// for a column positive to the right in plan.
    pub horizontal_offset: f64,
    /// The same upwards, and for a column towards the top in plan.
    pub vertical_offset: f64,
    /// The angle in degrees: of a column around its point, counter-clockwise in plan, and of a beam
    /// around its line. A positive one lifts the left side of a beam.
    pub rotation: f64,
    /// Whether its profile is the mirror image.
    pub mirrored: bool,
    /// Height of the bottom of a column, or of the lower end of a beam's line.
    pub elevation: f64,
    /// Whether it moves along with its level.
    pub link_to_level: bool,
    /// How it shows in a floor plan with its cut on.
    pub plan_visibility: PlanVisibility,
    /// The mark at its insertion point in a floor plan. Only a column shows one.
    #[serde(default)]
    pub insert_mark: InsertMark,
}

/// The mark that a column has at its insertion point in a floor plan.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum InsertMark {
    /// No mark.
    #[default]
    None,
    /// A triangle.
    Triangle,
    /// The two axes of the column.
    Axes,
    /// A circle.
    Circle,
}

impl MemberSettings {
    /// What a new one starts with.
    pub fn starting(kind: MemberKind) -> MemberSettings {
        let (style, alignment, plan_visibility) = match kind {
            MemberKind::Column => {
                let place = ProfileAlignment::MiddleCentre;
                (COLUMN_STYLE, place, PlanVisibility::Projection)
            }
            MemberKind::Beam => {
                let place = ProfileAlignment::TopCentre;
                (BEAM_STYLE, place, PlanVisibility::Overhead)
            }
        };
        MemberSettings {
            name: String::new(),
            description: String::new(),
            tag: String::new(),
            style: style.into(),
            load_bearing: true,
            profile: None,
            web_thickness: None,
            flange_thickness: None,
            wall_thickness: None,
            width: None,
            depth: None,
            height: None,
            alignment,
            horizontal_offset: 0.0,
            vertical_offset: 0.0,
            rotation: 0.0,
            mirrored: false,
            elevation: 0.0,
            link_to_level: true,
            plan_visibility,
            // A new column starts with the triangle; one saved without the setting has none.
            insert_mark: match kind {
                MemberKind::Column => InsertMark::Triangle,
                MemberKind::Beam => InsertMark::None,
            },
        }
    }
}

fn one() -> f64 {
    1.0
}

/// A column or a beam as it is saved.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(remote = "Self")]
pub struct Member {
    /// Own fields and their values. Empty unless the user gave some.
    #[serde(default, skip_serializing_if = "crate::fields::ObjectValues::is_empty")]
    pub fields: crate::fields::ObjectValues,
    /// Version of the saved data.
    pub version: u32,
    /// Id.
    pub id: Id,
    /// What it is.
    pub kind: MemberKind,
    /// The point of a column, or where the line of a beam starts.
    pub start: Point,
    /// Where the line of a beam ends.
    #[serde(default)]
    pub end: Option<Point>,
    /// How much higher the end of a beam is than its start.
    #[serde(default)]
    pub rise: f64,
    /// How many times larger it is than its style says. It is not 1 after the file got another
    /// unit and kept its numbers.
    #[serde(default = "one")]
    pub scale: f64,
    /// Settings.
    pub settings: MemberSettings,
    /// Its style, so that it comes along to another file.
    pub style: ProfileStyle,
    /// What a column was extended to, when it was: see [`crate::extend`].
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub extended: Option<crate::extend::Extension>,
    /// Solids that belong to it besides its own shape.
    #[serde(default, skip_serializing_if = "Attachments::is_empty")]
    pub solids: Attachments,
}

impl Serialize for Member {
    fn serialize<S: serde::Serializer>(&self, to: S) -> std::result::Result<S::Ok, S::Error> {
        Member::serialize(self, to)
    }
}

impl<'de> Deserialize<'de> for Member {
    /// One from before the setting keeps its plans: a beam showed above the cut, and a column did not.
    fn deserialize<D: serde::Deserializer<'de>>(from: D) -> std::result::Result<Self, D::Error> {
        let mut saved = Json::deserialize(from)?;
        let was = match saved["kind"] == "beam" {
            true => PlanVisibility::Overhead,
            false => PlanVisibility::Projection,
        };
        keep_old(&mut saved, was);
        name_old(&mut saved);
        Member::deserialize(saved).map_err(serde::de::Error::custom)
    }
}

impl Member {
    /// The bottom and top of a column's axis, or the ends of a beam's line.
    pub fn ends(&self) -> [[f64; 3]; 2] {
        let low = self.settings.elevation;
        let [x, y] = self.start;
        match self.end {
            Some(end) => {
                let start = low + (-self.rise).max(0.0);
                let top = low + self.rise.max(0.0);
                [[x, y, start], [end[0], end[1], top]]
            }
            None => [[x, y, low], [x, y, low + self.height()]],
        }
    }

    /// Give the line of a beam other ends.
    pub(crate) fn set_ends(&mut self, [a, b]: [[f64; 3]; 2]) {
        (self.start, self.end) = (flat(a), Some(flat(b)));
        self.rise = b[2] - a[2];
        self.settings.elevation = a[2].min(b[2]);
    }

    /// The height of a column, and 0 for a beam.
    pub fn height(&self) -> f64 {
        let of_style = self.style.height.map(|h| h * self.scale);
        self.settings.height.or(of_style).unwrap_or(0.0)
    }

    /// The length of its axis.
    pub fn length(&self) -> f64 {
        let [a, b] = self.ends();
        let d = [0, 1, 2].map(|i| b[i] - a[i]);
        d[0].hypot(d[1]).hypot(d[2])
    }

    /// The level direction of the line of a beam. An upright one has none.
    pub(crate) fn level_direction(&self) -> Option<Point> {
        let end = self.end?;
        let run = [end[0] - self.start[0], end[1] - self.start[1]];
        unit(run).filter(|_| run[0].hypot(run[1]) > 1e-9 * self.length())
    }

    /// The corners of the bounding rectangle of a column's profile, turned with the column, in plan. Its top is cut
    /// by planes over all of them, so that it has no gap on the high side.
    pub fn section(&self) -> Vec<[f64; 2]> {
        let [w, d] = self.profile_size().map(|v| v * self.scale / 2.0);
        let (sin, cos) = turn(self.settings.rotation);
        let (x, y) = ([cos, sin], [-sin, cos]);
        let at = self.start;
        [[-w, -d], [w, -d], [w, d], [-w, d]]
            .map(|[a, b]| [at[0] + x[0] * a + y[0] * b, at[1] + x[1] * a + y[1] * b])
            .to_vec()
    }

    /// Where it stands. The x axis is that of a column in plan, and runs along a beam. The y axis
    /// of a beam goes through its profile to the left, and the z axis through its profile up.
    pub(crate) fn frame(&self) -> Frame {
        let [origin, end] = self.ends();
        let (sin, cos) = turn(self.settings.rotation);
        if self.kind == MemberKind::Column {
            return Frame::upright(origin, [cos, sin]);
        }
        // Looking along an upright beam there is no left, so it gets a fixed one.
        let level = self.level_direction().unwrap_or([1.0, 0.0]);
        if self.rise == 0.0 && sin == 0.0 && cos == 1.0 {
            return Frame::upright(origin, level);
        }
        let length = self.length().max(f64::MIN_POSITIVE);
        let x = [0, 1, 2].map(|i| (end[i] - origin[i]) / length);
        let [lx, ly] = left_of(level);
        let up = [-x[2] * ly, x[2] * lx, x[0] * ly - x[1] * lx];
        let left = [lx, ly, 0.0];
        let mix = |a: f64, b: f64| [0, 1, 2].map(|i| left[i] * a + up[i] * b);
        Frame {
            origin,
            x_axis: level,
            axes: Some([x, mix(cos, sin)]),
        }
    }

    /// Whether its saved values can be used.
    pub fn check(&self) -> Result<()> {
        if crate::attached::too_new(self.version, crate::versions::reads::MEMBER) {
            return Err(Error::new(crate::model::NEWER));
        }
        let (s, name) = (&self.settings, self.kind.name());
        if self.style.name != s.style || self.style.of != self.kind {
            return Err(Error(format!(
                "There is no {name} style named “{}”.",
                s.style
            )));
        }
        self.style.check()?;
        check_scale(self.scale)?;
        let end = self.end.unwrap_or_default();
        let offsets = [s.horizontal_offset, s.vertical_offset];
        check_place_at(
            self.scale,
            [self.start, end, [s.elevation, self.rise], offsets].as_flattened(),
        )?;
        check_place(&[s.rotation])?;
        check_size("The profile's width", s.width)?;
        check_size("The profile's depth", s.depth)?;
        check_size("The thickness of the web", s.web_thickness)?;
        check_size("The thickness of the flanges", s.flange_thickness)?;
        check_size("The thickness of the wall", s.wall_thickness)?;
        self.check_size_name()?;
        check_size("The column's height", s.height)?;
        if self.end.is_some() != (self.kind == MemberKind::Beam) {
            return Err(Error::new("A beam needs two ends, and a column one point."));
        }
        let shortest = SHORTEST_WALL * self.scale;
        if self.length() < shortest {
            return Err(Error(format!(
                "The {name} is too short. It needs to be at least {} mm long.",
                shortest * 1e3
            )));
        }
        Ok(())
    }

    /// Make everything about it this many times larger, as after another unit.
    pub(crate) fn enlarge(&mut self, factor: f64, scale: f64) {
        self.scale = scale;
        self.extended.iter_mut().for_each(|x| x.enlarge(factor));
        let s = &mut self.settings;
        let places = self.start.iter_mut().chain(self.end.iter_mut().flatten());
        for size in s.own_sizes_mut().into_iter().flatten() {
            *size *= factor;
        }
        let others = [
            &mut self.rise,
            &mut s.elevation,
            &mut s.horizontal_offset,
            &mut s.vertical_offset,
        ];
        let all = places.chain(s.height.iter_mut()).chain(others);
        all.for_each(|v| *v *= factor);
    }
}

impl Styled for Member {
    type Style = ProfileStyle;

    fn style_name(&self) -> &str {
        &self.settings.style
    }

    fn own_style(&self) -> Result<&ProfileStyle> {
        Ok(&self.style)
    }

    fn set_style(&mut self, style: &ProfileStyle) {
        self.follow_style(style);
    }
}

impl Model {
    /// The column styles or the beam styles.
    pub fn profile_styles(&self, kind: MemberKind) -> &[ProfileStyle] {
        match kind {
            MemberKind::Column => &self.column_styles,
            MemberKind::Beam => &self.beam_styles,
        }
    }
}

/// Apply an edit that is about columns and beams or their styles.
pub(crate) fn apply(model: &mut Model, edit: &Edit) -> Result<()> {
    let Model {
        members,
        column_styles,
        beam_styles,
        ..
    } = model;
    let styles = match edit {
        Edit::AddProfileStyle { style } | Edit::ChangeProfileStyle { style, .. }
            if style.of == MemberKind::Column =>
        {
            column_styles
        }
        Edit::DeleteProfileStyle { of, .. } if *of == MemberKind::Column => column_styles,
        _ => beam_styles,
    };
    match edit {
        Edit::AddProfileStyle { style } => styles::add(styles, &style.settled())?,
        Edit::ChangeProfileStyle { name, style } => {
            let with_it = members.values_mut().filter(|m| m.kind == style.of);
            styles::change(styles, with_it, name, &style.settled())?;
        }
        Edit::DeleteProfileStyle { of, name } => {
            let with_it = members.values().filter(|m| m.kind == *of);
            styles::delete(styles, with_it, name)?;
        }
        Edit::AddMember {
            id,
            kind,
            start,
            end,
            settings,
        } => add(model, *id, *kind, (*start, *end), settings)?,
        Edit::ChangeMembers { ids, settings } => {
            for id in ids {
                change(model, *id, settings)?;
            }
        }
        Edit::MoveMemberEnd { id, end, to } => move_end(member_mut(model, *id)?, *end, *to)?,
        Edit::StretchMember { id, end, to } => stretch(member_mut(model, *id)?, *end, *to)?,
        _ => {}
    }
    Ok(())
}

fn member_mut(model: &mut Model, id: Id) -> Result<&mut Member> {
    let member = model.members.get_mut(&id);
    member.ok_or_else(|| Error::new(NO_MEMBER))
}

fn add(
    model: &mut Model,
    id: Id,
    kind: MemberKind,
    (start, end): ([f64; 3], Option<[f64; 3]>),
    settings: &Map<String, Json>,
) -> Result<()> {
    let keys = settings;
    let settings = changed(&MemberSettings::starting(kind), keys)?;
    let style = styles::find(model.profile_styles(kind), &settings.style)?.clone();
    let mut member = Member {
        fields: Default::default(),
        version: PLAIN,
        id,
        kind,
        start: flat(start),
        end: None,
        rise: 0.0,
        scale: 1.0,
        settings,
        style,
        extended: None,
        solids: Attachments::default(),
    };
    member.settle_size(keys, None)?;
    // The elevation of the settings is measured from where it is drawn.
    let above = member.settings.elevation;
    match end {
        Some(end) => member.set_ends([start, end]),
        None => member.settings.elevation = start[2],
    }
    member.settings.elevation += above;
    model.members.insert(id, member);
    Ok(())
}

fn change(model: &mut Model, id: Id, settings: &Map<String, Json>) -> Result<()> {
    let member = member_mut(model, id)?;
    let kind = member.kind;
    if kind == MemberKind::Beam && settings.contains_key("height") {
        return Err(Error::new("A beam has no setting named “height”."));
    }
    let scale = member.scale;
    let before = member.profile(|v| v / scale);
    member.settings = changed(&member.settings, settings)?;
    let name = member.settings.style.clone();
    if settings.contains_key("style") {
        let style = styles::find(model.profile_styles(kind), &name)?.clone();
        member_mut(model, id)?.choose_style(&style);
    }
    member_mut(model, id)?.settle_size(settings, Some(&before))
}

/// Drag the point of a column, or an end of a beam.
fn move_end(member: &mut Member, end: End, to: [f64; 3]) -> Result<()> {
    check_place(&to)?;
    if member.kind == MemberKind::Column {
        member.start = flat(to);
        member.settings.elevation = to[2];
        return Ok(());
    }
    let mut ends = member.ends();
    ends[usize::from(end == End::End)] = to;
    member.set_ends(ends);
    Ok(())
}

/// Drag the arrow at the top of a column or at an end of a beam: it only gets longer or shorter.
fn stretch(member: &mut Member, end: End, to: [f64; 3]) -> Result<()> {
    check_place(&to)?;
    if member.kind == MemberKind::Column && end == End::Start {
        return Err(Error::new("The bottom of a column moves with its point."));
    }
    let length = member.length();
    let mut ends = member.ends();
    let way = [0, 1, 2].map(|i| (ends[1][i] - ends[0][i]) / length);
    let along: f64 = (0..3).map(|i| (to[i] - ends[0][i]) * way[i]).sum();
    let shortest = SHORTEST_WALL * member.scale;
    if !rules::keeps_length(end, along, length, shortest) {
        let name = member.kind.name();
        return Err(Error(format!(
            "The {name} cannot be shortened past its other end."
        )));
    }
    if member.kind == MemberKind::Column {
        member.settings.height = Some(along);
        return Ok(());
    }
    // An end that stays level keeps exactly its height.
    let moved = [0, 1, 2].map(|i| ends[0][i] + way[i] * along);
    ends[usize::from(end == End::End)] = moved;
    member.set_ends(ends);
    Ok(())
}
