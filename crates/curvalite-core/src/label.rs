//! Texts that objects show: the labels of spaces, tags and the names of section lines.

use serde::Serialize;

use crate::plan::Point;
use crate::preview::Line;

/// From one line to the next, in heights of its letters.
pub(crate) const LINE: f64 = 1.6;

/// About how wide a letter is, in its heights. Only Rhino knows the font.
const LETTER: f64 = 0.8;

/// A text in the frame of its object, level and centred on its place.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Text {
    /// What it says.
    pub text: String,
    /// The middle.
    pub at: [f64; 3],
    /// The height of its letters.
    pub height: f64,
    /// Whether it reads against the x axis, so that it is not upside down in plan.
    pub turned: bool,
}

/// Lines of text below each other, with their middle at a point.
pub(crate) fn lines(texts: Vec<String>, middle: Point, height: f64) -> Vec<Text> {
    let first = (texts.len().max(1) - 1) as f64 / 2.0;
    let line = |(i, text): (usize, String)| Text {
        text,
        at: [
            middle[0],
            middle[1] + (first - i as f64) * LINE * height,
            0.0,
        ],
        height,
        turned: false,
    };
    texts.into_iter().enumerate().map(line).collect()
}

/// About how wide a text is, in heights of its letters.
pub(crate) fn width(text: &str) -> f64 {
    text.chars().count() as f64 * LETTER
}

/// About the edge of texts that stand below each other, for a preview.
pub(crate) fn about(texts: &[Text]) -> Option<Line> {
    let (first, last) = (texts.first()?, texts.last()?);
    let widest = texts.iter().map(|t| width(&t.text)).reduce(f64::max)?;
    let height = first.height;
    let half = widest * height / 2.0;
    let [x, top, z] = first.at;
    let (top, bottom) = (top + height, last.at[1] - height);
    let corners = [
        [x - half, bottom],
        [x + half, bottom],
        [x + half, top],
        [x - half, top],
        [x - half, bottom],
    ];
    Some(corners.map(|[x, y]| [x, y, z]).to_vec())
}
