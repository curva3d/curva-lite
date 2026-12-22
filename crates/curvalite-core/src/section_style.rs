//! The style of a section line: how it looks, its arrows at both ends and the texts there.
//!
//! A section line keeps the whole style in its record, as walls do, so that it comes along to another
//! file. The list of styles stands alone, like the list of levels: see [`crate::style_list`].

use serde::{Deserialize, Serialize};

use crate::fields::FieldList;
use crate::placeholder::{Format, Value, fill};
use crate::plan::Point;
use crate::preview::Line;
use crate::{Error, Result};

/// The shape of the arrow at an end.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum ArrowKind {
    /// Only the line and the text.
    None,
    /// A triangle that points in the viewing direction. The start.
    #[default]
    Triangle,
    /// An open arrow.
    Arrow,
    /// A band that runs in the viewing direction, with a pointed end.
    RibbonUpright,
    /// A band that lies across the viewing direction, with a point on its viewing side.
    RibbonLevel,
    /// A short line in the viewing direction.
    Line,
    /// A circle at the end, for the text to stand in.
    Circle,
    /// A block from the file.
    Block,
}

/// How a text stands at its place.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Alignment {
    /// The text starts there.
    Left,
    /// The middle is there.
    #[default]
    Centre,
    /// The text ends there.
    Right,
}

/// The attributes of description 31 that fit a section line, and the arrow and the texts.
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(default, deny_unknown_fields)]
pub struct SectionStyle {
    /// Name. No other style has it.
    pub name: String,
    /// The layer, or nothing for the layer of sections.
    pub layer: String,
    /// Whether the line is shown.
    pub visible: bool,
    /// The colour as `#rrggbb`, or nothing for that of the layer.
    pub colour: String,
    /// The line type, or nothing for that of the layer.
    pub line_type: String,
    /// How many times larger the dashes of the line type are.
    pub line_type_scale: f64,
    /// The colour when printed, as `#rrggbb`, or nothing for the colour.
    pub print_colour: String,
    /// The width when printed in millimetres, or nothing for that of the layer.
    pub print_width: Option<f64>,
    /// The annotation style of the texts, or nothing for the first one.
    pub annotation_style: String,
    /// The height of the texts.
    pub text_height: f64,
    /// How the texts stand at their places.
    pub alignment: Alignment,
    /// The shape of the arrow, the same at both ends.
    pub arrow: ArrowKind,
    /// The size of the arrow.
    pub arrow_size: f64,
    /// The distance from the line to the arrow, square to the line.
    pub arrow_offset: f64,
    /// Whether the arrow is filled.
    pub filled: bool,
    /// For a block: the one at the end is the mirror image of the one at the start.
    pub mirrored: bool,
    /// The name of the block of a block arrow.
    pub block: String,
    /// The text at the start. `%<referenceText>%` is the reference.
    pub start_text: String,
    /// The text at the end.
    pub end_text: String,
    /// Half the width of a triangle, or nothing for as much as its size. Section lines of older files keep their
    /// narrow heads with it.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub head_half_width: Option<f64>,
    /// The own fields of the style and the values that its section lines have of them. A line shows the value of its own first.
    #[serde(skip_serializing_if = "FieldList::is_empty")]
    pub fields: FieldList,
}

impl SectionStyle {
    /// Whether it has something that the published 0.1.3 does not know. See `versions`.
    pub(crate) fn needs_next(&self) -> bool {
        !self.fields.is_empty()
    }
}

impl Default for SectionStyle {
    fn default() -> Self {
        SectionStyle {
            name: "Default".into(),
            layer: String::new(),
            visible: true,
            colour: String::new(),
            line_type: String::new(),
            line_type_scale: 1.0,
            print_colour: String::new(),
            print_width: None,
            annotation_style: String::new(),
            text_height: TEXT,
            alignment: Alignment::Centre,
            arrow: ArrowKind::Triangle,
            arrow_size: SIZE,
            arrow_offset: OFFSET,
            filled: false,
            mirrored: false,
            block: String::new(),
            start_text: REFERENCE.into(),
            end_text: format!("{REFERENCE}'"),
            head_half_width: None,
            fields: FieldList::default(),
        }
    }
}

/// The text with the reference in it.
pub const REFERENCE: &str = "%<referenceText>%";
/// The height of the texts.
const TEXT: f64 = 0.25;
/// How large an arrow starts, and how far from the line.
const SIZE: f64 = 0.5;
const OFFSET: f64 = 0.5;
/// How far the middle of a text is behind the line.
const TEXT_AWAY: f64 = 0.3;
/// The most corners that a circle gets.
const CIRCLE: usize = 24;

/// A block that stands at an end of the line.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct BlockMark {
    /// Its name.
    pub name: String,
    /// Its base point, in the frame.
    pub at: [f64; 3],
    /// Where its upward direction turns to, in the frame.
    pub up: [f64; 2],
    /// How many times larger than drawn.
    pub scale: f64,
    /// Whether it is the mirror image.
    pub mirrored: bool,
}

/// What is drawn at an end of a section line, in the frame of the line.
#[derive(Debug, Clone, Default, PartialEq, Serialize)]
pub struct Mark {
    /// Lines.
    pub lines: Vec<Line>,
    /// Closed outlines to fill.
    pub fills: Vec<Line>,
    /// A block, when the arrow is one. `lines` then holds a triangle for when the block is gone.
    pub block: Option<BlockMark>,
    /// Where the text stands, when the arrow decides that.
    pub text_at: Option<[f64; 3]>,
}

impl SectionStyle {
    /// The style that section lines of files from before styles have: the same text at both ends.
    pub fn original() -> SectionStyle {
        SectionStyle {
            name: "Original".into(),
            end_text: REFERENCE.into(),
            arrow_size: 0.25,
            arrow_offset: 0.35,
            head_half_width: Some(0.1),
            ..SectionStyle::default()
        }
    }

    /// Whether its values can be used.
    pub fn check(&self) -> Result<()> {
        if self.name.trim().is_empty() {
            return Err(Error::new("A style needs a name."));
        }
        self.fields.check()?;
        let sizes = [self.arrow_size, self.arrow_offset, self.text_height];
        if sizes.iter().any(|v| !v.is_finite() || *v < 0.0 || *v > 1e4) || self.text_height <= 0.0 {
            return Err(Error::new(
                "The sizes of a section style must be zero or more.",
            ));
        }
        if !self.line_type_scale.is_finite() || self.line_type_scale <= 0.0 {
            return Err(Error::new("The line type scale must be more than zero."));
        }
        if self.print_width.is_some_and(|w| !w.is_finite() || w < 0.0) {
            return Err(Error::new("The print width must be zero or more."));
        }
        let is_colour = |c: &String| {
            c.is_empty()
                || (c.len() == 7
                    && c.starts_with('#')
                    && c[1..].chars().all(|d| d.is_ascii_hexdigit()))
        };
        if !is_colour(&self.colour) || !is_colour(&self.print_colour) {
            return Err(Error::new("A colour is written like #1a2b3c."));
        }
        Ok(())
    }

    /// Whether the arrow has a fill that can be switched.
    pub fn can_fill(&self) -> bool {
        !matches!(
            self.arrow,
            ArrowKind::Line | ArrowKind::None | ArrowKind::Block
        )
    }

    /// The text at an end with the reference in it.
    pub(crate) fn text(&self, end: bool, reference: &str, name: &str) -> String {
        let text = if end {
            &self.end_text
        } else {
            &self.start_text
        };
        let value = |key: &str| match key {
            "referenceText" => Some(Value::text(reference)),
            "name" => Some(Value::text(name)),
            _ => None,
        };
        fill(text, &Format::default(), value).join(" ")
    }

    /// The arrow at the point `p`, which looks to `side` (1 or -1) across the line.
    pub(crate) fn mark(&self, p: Point, side: f64) -> Mark {
        let (size, away) = (self.arrow_size, self.arrow_offset);
        let at = |dx: f64, dy: f64| [p[0] + dx, p[1] + side * dy, 0.0];
        let base = away;
        let tip = away + size;
        let stem = || vec![[p[0], p[1], 0.0], at(0.0, base)];
        let mut mark = Mark::default();
        match self.arrow {
            ArrowKind::None => {}
            ArrowKind::Triangle => {
                if away > 0.0 {
                    mark.lines.push(stem());
                }
                let half = self.head_half_width.unwrap_or(size);
                let outline = vec![
                    at(-half, base),
                    at(0.0, tip),
                    at(half, base),
                    at(-half, base),
                ];
                self.shape(&mut mark, outline);
            }
            ArrowKind::Arrow => {
                mark.lines.push(vec![[p[0], p[1], 0.0], at(0.0, tip)]);
                let barb = size / 2.0;
                let head = vec![at(-barb, tip - barb), at(0.0, tip), at(barb, tip - barb)];
                if self.filled {
                    mark.fills.push([head.clone(), vec![head[0]]].concat());
                }
                mark.lines.push(head);
            }
            ArrowKind::RibbonUpright => {
                if away > 0.0 {
                    mark.lines.push(stem());
                }
                let (w, shoulder) = (size / 6.0, base + size * 0.6);
                let outline = vec![
                    at(-w, base),
                    at(w, base),
                    at(w, shoulder),
                    at(2.0 * w, shoulder),
                    at(0.0, tip),
                    at(-2.0 * w, shoulder),
                    at(-w, shoulder),
                    at(-w, base),
                ];
                self.shape(&mut mark, outline);
            }
            ArrowKind::RibbonLevel => {
                if away > 0.0 {
                    mark.lines.push(stem());
                }
                let (half, thick) = (size / 2.0, size / 3.0);
                let outline = vec![
                    at(-half, base),
                    at(half, base),
                    at(half, base + thick),
                    at(0.0, base + 2.0 * thick),
                    at(-half, base + thick),
                    at(-half, base),
                ];
                self.shape(&mut mark, outline);
            }
            ArrowKind::Line => mark.lines.push(vec![[p[0], p[1], 0.0], at(0.0, size)]),
            ArrowKind::Circle => {
                let r = size / 2.0;
                let centre = at(0.0, r);
                let ring = (0..=CIRCLE)
                    .map(|i| {
                        let a = std::f64::consts::TAU * i as f64 / CIRCLE as f64;
                        [centre[0] + r * a.cos(), centre[1] + r * a.sin(), 0.0]
                    })
                    .collect();
                self.shape(&mut mark, ring);
                // The text stands in it, not behind the line.
                mark.text_at = Some(centre);
            }
            ArrowKind::Block => {
                // A triangle for when the block is not in the file any more.
                mark.lines.push(vec![
                    at(-size, 0.0),
                    at(size, 0.0),
                    at(0.0, size),
                    at(-size, 0.0),
                ]);
                mark.block = Some(BlockMark {
                    name: self.block.clone(),
                    at: [p[0], p[1], 0.0],
                    up: [0.0, side],
                    scale: if SIZE > 0.0 { size / SIZE } else { 1.0 },
                    mirrored: false,
                });
            }
        }
        mark
    }

    fn shape(&self, mark: &mut Mark, outline: Line) {
        if self.filled {
            mark.fills.push(outline.clone());
        }
        mark.lines.push(outline);
    }

    /// Where a text stands when the arrow does not say: behind the line.
    pub(crate) fn text_place(&self, p: Point, side: f64) -> [f64; 3] {
        [p[0], p[1] - side * TEXT_AWAY, 0.0]
    }
}

/// The mark at the end of a line: the same shape, and a block mirrored there when the style says so.
pub(crate) fn end_mark(style: &SectionStyle, p: Point, side: f64) -> Mark {
    let mut mark = style.mark(p, side);
    if let Some(block) = &mut mark.block {
        block.mirrored = style.mirrored;
    }
    mark
}
