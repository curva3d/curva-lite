//! What an opening elevation draws: a door or a window seen from the side that it opens to, with its width and height
//! and its reference under it. Everything lies in the drawing's own plane, in metres, with the bottom middle of the door
//! or window at zero.

use serde::Serialize;

use crate::elevation_style::ElevationStyle;
use crate::label::{self, Text};
use crate::model::{Door, DoorKind, End, Side, Vertical};
use crate::placeholder::{Format, number};
use crate::plan::Point;
use crate::rebuild::{Frame, window_plan};
use crate::styles;
use crate::tag::{TAG_STYLE, TagStyle, starting_tag_styles};
use crate::tag_view::{DrawnTag, PlacedTag};
use crate::window::{Leaf, WindowStyle};

/// The face of the frame of a door, seen from the front. OPO's door has no value of its own that says it.
const DOOR_FRAME: f64 = 0.05;

/// From the door or window to the line of a size.
const DIMENSION_OFFSET: f64 = 0.3;

/// Between the door or window and the lines that lead to the line of a size.
const DIMENSION_GAP: f64 = 0.05;

/// How far those lines reach past the line of the size.
const DIMENSION_PAST: f64 = 0.1;

/// Half the slanted stroke at each end of the line of a size.
const TICK: f64 = 0.05;

/// From the bottom of the door or window to the middle of its reference.
const REFERENCE_BELOW: f64 = 0.4;

/// How high a door handle is, and how long.
const HANDLE: [f64; 2] = [1.0, 0.12];

/// Numbers closer than this are the same.
const SAME: f64 = 1e-6;

/// What a line of an opening elevation is. Rhino draws each as the lines with the same name in plan and section
/// drawings, so that they look alike on paper.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
pub enum LineKind {
    /// The outside of the frame. Nothing is cut, but this is the edge of the hole in the wall.
    Cut,
    /// The edges inside it.
    Beyond,
    /// How a leaf opens, as the swing of a door in plan.
    Symbol,
    /// The lines of the sizes.
    Dimension,
}

/// A line of an opening elevation.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct ElevationLine {
    /// What it is.
    pub kind: LineKind,
    /// Its points, in the drawing.
    pub points: Vec<Point>,
    /// The colour that its style gives it, `#rrggbb`.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub colour: Option<String>,
    /// Its print width in millimetres, when its style gives one.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub width: Option<f64>,
}

/// What an opening elevation shows.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Elevation {
    /// The lines.
    pub lines: Vec<ElevationLine>,
    /// The sizes, written out.
    pub texts: Vec<Text>,
    /// The reference: a tag with the tag of the door or window.
    pub reference: PlacedTag,
    /// Whether the drawing was made from exactly this.
    pub is_current: bool,
}

/// What makes doors and windows the same: those that are share one drawing. Numbers are rounded, so that two that the
/// user made alike are alike.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub(crate) struct Look {
    kind: DoorKind,
    style: String,
    width: f64,
    height: f64,
    /// The height of its bottom above the floor.
    above_floor: f64,
    /// Whether the hinges of a door are on the left.
    hinge_left: bool,
    /// The style of a window as it is seen, its leaves from the left, without its name and size, and as large as the window
    /// has it.
    window: Option<WindowStyle>,
    /// The corners of a window that is not a rectangle, seen from the side it opens to.
    shape: Option<Vec<Point>>,
}

fn round(v: f64) -> f64 {
    (v / SAME).round() * SAME
}

impl Look {
    pub(crate) fn of(door: &Door) -> Look {
        let s = &door.settings;
        let (width, height) = door.size();
        let bottom = match s.vertical_alignment {
            Vertical::Bottom => s.elevation,
            Vertical::Top => s.elevation - height,
        };
        let plan = window_plan(door, None);
        let shape = plan.as_ref().and_then(|p| p.outline.clone()).map(|s| {
            s.iter()
                .map(|p| [round(p[0] * door.scale), round(p[1] * door.scale)])
                .collect()
        });
        let window = window_plan(door, None).map(|plan| {
            let mut style = plan.style;
            for size in [
                &mut style.frame_width,
                &mut style.leaf_width,
                &mut style.bar_width,
            ] {
                *size = round(*size * door.scale);
            }
            style
        });
        Look {
            kind: door.kind,
            style: s.style.clone(),
            width: round(width),
            height: round(height),
            above_floor: round(bottom),
            hinge_left: door.kind == DoorKind::Door
                && (s.opens_to == Side::Right) == (s.hinge == End::Start),
            window,
            shape,
        }
    }

    /// A text that is the same for the same look, to sort and group by.
    pub(crate) fn key(&self) -> String {
        serde_json::to_string(self).unwrap_or_default()
    }

    pub(crate) fn kind(&self) -> DoorKind {
        self.kind
    }
}

/// A rectangle from its lowest to its highest corner, closed.
fn rectangle(low: Point, high: Point) -> Vec<Point> {
    vec![low, [high[0], low[1]], high, [low[0], high[1]], low]
}

fn line(kind: LineKind, points: Vec<Point>) -> ElevationLine {
    ElevationLine {
        kind,
        points,
        colour: None,
        width: None,
    }
}

/// The two lines that meet on the side of the hinges: at the middle of a side, or of the bottom for a leaf that tilts.
fn opens(low: Point, high: Point, leaf: Leaf) -> Option<ElevationLine> {
    let middle = (low[1] + high[1]) / 2.0;
    let points = match leaf {
        Leaf::Fixed => return None,
        Leaf::SideStart => vec![[high[0], low[1]], [low[0], middle], high],
        Leaf::SideEnd => vec![low, [high[0], middle], [low[0], high[1]]],
        Leaf::Tilt => vec![[low[0], high[1]], [(low[0] + high[0]) / 2.0, low[1]], high],
        Leaf::Awning => vec![low, [(low[0] + high[0]) / 2.0, high[1]], [high[0], low[1]]],
        Leaf::SlidingStart => return Some(arrow(low, high, -1.0)),
        Leaf::SlidingEnd => return Some(arrow(low, high, 1.0)),
    };
    Some(line(LineKind::Symbol, points))
}

/// A line across the middle with a head, for a leaf that slides towards `way`: -1 is left, 1 is right.
fn arrow(low: Point, high: Point, way: f64) -> ElevationLine {
    let middle = (low[1] + high[1]) / 2.0;
    let head = ((high[0] - low[0]) / 6.0).min((high[1] - low[1]) / 6.0);
    let (from, to) = if way < 0.0 {
        (high[0], low[0])
    } else {
        (low[0], high[0])
    };
    let back = to - way * head;
    line(
        LineKind::Symbol,
        vec![
            [from, middle],
            [to, middle],
            [back, middle + head / 2.0],
            [to, middle],
            [back, middle - head / 2.0],
        ],
    )
}

fn door_lines(look: &Look, half: f64, height: f64) -> Vec<ElevationLine> {
    let inside = half - DOOR_FRAME;
    let top = height - DOOR_FRAME;
    let mut lines = vec![line(
        LineKind::Beyond,
        vec![[-inside, 0.0], [-inside, top], [inside, top], [inside, 0.0]],
    )];
    let leaf = if look.hinge_left {
        Leaf::SideStart
    } else {
        Leaf::SideEnd
    };
    lines.extend(opens([-inside, 0.0], [inside, top], leaf));
    let [at, long] = HANDLE;
    if top > at && 2.0 * inside > 2.0 * long {
        let side = if look.hinge_left { 1.0 } else { -1.0 };
        let end = side * (inside - long / 2.0);
        lines.push(line(
            LineKind::Beyond,
            vec![[end, at], [end - side * long, at]],
        ));
    }
    lines
}

fn window_lines(style: &WindowStyle, half: f64, height: f64) -> Vec<ElevationLine> {
    let frame = style.frame_width;
    let (low, high) = ([-half + frame, frame], [half - frame, height - frame]);
    let count = style.leaves.len().max(1) as f64;
    let each = (high[0] - low[0] - (count - 1.0) * frame) / count;
    if each <= 0.0 || high[1] <= low[1] {
        return Vec::new();
    }
    let mut lines = Vec::new();
    for (i, leaf) in style.leaves.iter().enumerate() {
        let left = low[0] + i as f64 * (each + frame);
        let (mut a, mut b) = ([left, low[1]], [left + each, high[1]]);
        lines.push(line(LineKind::Beyond, rectangle(a, b)));
        if *leaf != Leaf::Fixed && 2.0 * style.leaf_width < (each.min(b[1] - a[1])) {
            let w = style.leaf_width;
            (a, b) = ([a[0] + w, a[1] + w], [b[0] - w, b[1] - w]);
            lines.push(line(LineKind::Beyond, rectangle(a, b)));
        }
        lines.extend(bars(style, a, b));
        lines.extend(opens(a, b, *leaf));
    }
    lines
}

/// The glazing bars of a pane: two lines each, evenly apart.
fn bars(style: &WindowStyle, low: Point, high: Point) -> Vec<ElevationLine> {
    let half = style.bar_width / 2.0;
    let mut lines = Vec::new();
    for (count, along) in [(style.bar_rows, 1), (style.bar_columns, 0)] {
        let across = 1 - along;
        let step = (high[along] - low[along]) / f64::from(count + 1);
        for n in 1..=count {
            let middle = low[along] + step * f64::from(n);
            for edge in [middle - half, middle + half] {
                let mut from = [0.0; 2];
                let mut to = [0.0; 2];
                (from[along], to[along]) = (edge, edge);
                (from[across], to[across]) = (low[across], high[across]);
                lines.push(line(LineKind::Beyond, vec![from, to]));
            }
        }
    }
    lines
}

/// A size: the lines that lead to it, the line itself with a slanted stroke at each end, and its value beside it. `from`
/// and `to` are its ends on the door or window, and `out` the way to the line.
fn dimension(
    from: Point,
    to: Point,
    out: Point,
    format: &Format,
    height: f64,
) -> (Vec<ElevationLine>, Text) {
    let at = |p: Point, d: f64| [p[0] + out[0] * d, p[1] + out[1] * d];
    let (a, b) = (at(from, DIMENSION_OFFSET), at(to, DIMENSION_OFFSET));
    let mut lines = vec![line(LineKind::Dimension, vec![a, b])];
    for (end, on) in [(a, from), (b, to)] {
        let reach = DIMENSION_OFFSET + DIMENSION_PAST;
        lines.push(line(
            LineKind::Dimension,
            vec![at(on, DIMENSION_GAP), at(on, reach)],
        ));
        lines.push(line(
            LineKind::Dimension,
            vec![
                [end[0] - TICK, end[1] - TICK],
                [end[0] + TICK, end[1] + TICK],
            ],
        ));
    }
    let size = ((to[0] - from[0]).powi(2) + (to[1] - from[1]).powi(2)).sqrt();
    let text = number(size * format.unit, format.decimals);
    // Above a line across, and left of a line up, so that it reads from the left as all other texts.
    let middle = [(a[0] + b[0]) / 2.0, (a[1] + b[1]) / 2.0];
    let wide = label::width(&text) * height;
    let place = if out[1] > 0.0 {
        [middle[0], middle[1] + height]
    } else {
        [middle[0] - height / 2.0 - wide / 2.0, middle[1]]
    };
    let mut written = label::lines(vec![text], place, height);
    (lines, written.remove(0))
}

/// The tag style that references have: that of the tags that the doors and windows get.
fn reference_style(styles: &[TagStyle]) -> &TagStyle {
    let found = styles::find(styles, TAG_STYLE).ok();
    found.unwrap_or(&starting_tag_styles()[0])
}

/// What the drawing of a door or window shows, with this reference.
pub(crate) fn drawn(
    door: &Door,
    reference: &str,
    styles: &[TagStyle],
    format: &Format,
    style_of: &ElevationStyle,
) -> Elevation {
    let look_text = style_of.text_height;
    let look = Look::of(door);
    let (half, height) = (look.width / 2.0, look.height);
    let outside = match &look.shape {
        Some(shape) => {
            let mut ring = shape.clone();
            ring.extend(shape.first().copied());
            ring
        }
        None => rectangle([-half, 0.0], [half, height]),
    };
    let mut lines = vec![line(LineKind::Cut, outside)];
    lines.extend(match &look.window {
        Some(_) if look.shape.is_some() => Vec::new(),
        Some(style) => window_lines(style, half, height),
        None => door_lines(&look, half, height),
    });
    let (across, width) = dimension(
        [-half, height],
        [half, height],
        [0.0, 1.0],
        format,
        look_text,
    );
    let (up, tall) = dimension(
        [-half, 0.0],
        [-half, height],
        [-1.0, 0.0],
        format,
        look_text,
    );
    lines.extend(across.into_iter().chain(up));
    for l in &mut lines {
        (l.colour, l.width) = style_of.of_line(l.kind);
    }
    let style = reference_style(styles);
    let texts = label::lines(
        vec![reference.trim().to_owned()],
        [0.0, 0.0],
        style.text_height,
    );
    let reference = PlacedTag {
        id: door.id,
        frame: Frame::upright([0.0, -REFERENCE_BELOW, 0.0], [1.0, 0.0]),
        drawn: DrawnTag {
            texts: texts.into_iter().filter(|t| !t.text.is_empty()).collect(),
            frame: style.frame,
            block: style.block.clone(),
            font: style.font.clone(),
            annotation_style: None,
            alignment: style.alignment,
            height: style.text_height,
        },
    };
    Elevation {
        lines,
        texts: vec![width, tall],
        reference,
        is_current: false,
    }
}

impl Elevation {
    /// About how far it reaches to the left and to the right of its zero. Only Rhino knows how wide letters are.
    pub(crate) fn reach(&self) -> [f64; 2] {
        let points = self
            .lines
            .iter()
            .flat_map(|l| l.points.iter().map(|p| p[0]));
        let texts = self.texts.iter().chain(&self.reference.drawn.texts);
        let ends = texts.flat_map(|t| {
            let half = label::width(&t.text) * t.height / 2.0 + t.height;
            [t.at[0] - half, t.at[0] + half]
        });
        points
            .chain(ends)
            .fold([0.0, 0.0], |[low, high], x| [low.min(x), high.max(x)])
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_tilting_leaf_meets_at_the_bottom() {
        let lines = opens([0.0, 0.0], [2.0, 1.0], Leaf::Tilt).unwrap();
        assert_eq!(lines.points, vec![[0.0, 1.0], [1.0, 0.0], [2.0, 1.0]]);
        assert!(opens([0.0, 0.0], [2.0, 1.0], Leaf::Fixed).is_none());
    }
}
