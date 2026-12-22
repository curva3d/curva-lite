//! The kinds of handles of a window: OPO makes a lever; the knob, the embedded handle and the plates
//! under them are straight solids that are put where OPO's handle is.

use opo_engine::{Body, Loop, Part};
use serde::{Deserialize, Serialize};

use crate::opo::HIDDEN_PART;
use crate::preview::bounds;

/// What the handle looks like.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum HandleKind {
    /// A bar that sticks out of the leaf. What OPO makes.
    #[default]
    Lever,
    /// A small block that sticks out of the leaf.
    Knob,
    /// A flat grip set into the leaf, with its face level with the leaf.
    Embedded,
}

/// The plate under a handle. A round plate needs curves, so it waits.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Plate {
    /// No plate.
    #[default]
    None,
    /// Narrow, with its long side up or across.
    Rectangle,
    /// As wide as it is high.
    Square,
    /// Round. OPO has no curves for a plate, so it is a block of many sides.
    Round,
}

/// Which way the long side of a rectangular plate runs.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum PlateDirection {
    /// Upright.
    #[default]
    Upright,
    /// Level.
    Level,
}

/// How a handle is made, apart from its height.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize, Deserialize)]
pub struct HandleLook {
    /// What the handle looks like.
    #[serde(default, rename = "handle_kind", skip_serializing_if = "is_default")]
    pub kind: HandleKind,
    /// The plate under it.
    #[serde(default, rename = "handle_plate", skip_serializing_if = "is_default")]
    pub plate: Plate,
    /// Which way a rectangular plate runs.
    #[serde(
        default,
        rename = "handle_plate_direction",
        skip_serializing_if = "is_default"
    )]
    pub plate_direction: PlateDirection,
}

fn is_default<T: Default + PartialEq>(v: &T) -> bool {
    *v == T::default()
}

impl HandleLook {
    /// Whether an older version would draw something else.
    pub(crate) fn is_new(&self) -> bool {
        *self != HandleLook::default()
    }

    /// Whether the plate is round, which Curva Lite 0.1.2 does not know.
    pub(crate) fn is_round(&self) -> bool {
        self.plate == Plate::Round
    }
}

/// How far a knob sticks out, and how wide it is.
const KNOB: (f64, f64) = (0.04, 0.02);
/// The embedded grip: half its length, half its width, and how deep it is set.
const GRIP: (f64, f64, f64) = (0.06, 0.015, 0.01);
/// Half the sides of a rectangular plate, and of a square one, and how thick they are.
const RECTANGLE: (f64, f64) = (0.02, 0.09);
const SQUARE: f64 = 0.045;
/// The radius of a round plate, and how many sides stand for the circle.
const ROUND: (f64, usize) = (0.045, 32);
const PLATE_THICKNESS: f64 = 0.004;

/// A block from its range along each axis.
fn block([x0, x1]: [f64; 2], [y0, y1]: [f64; 2], [z0, z1]: [f64; 2]) -> Body {
    let corners = [[x0, y0, z0], [x0, y0, z1], [x1, y0, z1], [x1, y0, z0]];
    Body::Extrusion {
        outer: Loop::polygon(&corners),
        holes: Vec::new(),
        direction: [0.0, y1 - y0, 0.0],
    }
}

/// A round block with many sides, from its middle, its radius and its range along y.
fn disc(x: f64, z: f64, radius: f64, [y0, y1]: [f64; 2]) -> Body {
    let corners: Vec<[f64; 3]> = (0..ROUND.1)
        .map(|i| {
            let a = -std::f64::consts::TAU * i as f64 / ROUND.1 as f64;
            [x + radius * a.cos(), y0, z + radius * a.sin()]
        })
        .collect();
    Body::Extrusion {
        outer: Loop::polygon(&corners),
        holes: Vec::new(),
        direction: [0.0, y1 - y0, 0.0],
    }
}

fn range(a: f64, b: f64) -> [f64; 2] {
    [a.min(b), a.max(b)]
}

/// The parts of a window with its handles made as the style says.
pub(crate) fn made(parts: Vec<Part>, look: &HandleLook) -> Vec<Part> {
    made_at(parts, look, None, None)
}

/// The same, where the middle of the handle (along the leaf and up) and the middle of the leaf (through the wall) are
/// known and do not have to be found from the parts.
pub(crate) fn made_at(
    parts: Vec<Part>,
    look: &HandleLook,
    centre: Option<(f64, f64)>,
    middle: Option<f64>,
) -> Vec<Part> {
    if *look == HandleLook::default() {
        return parts;
    }
    let is_handle = |p: &Part| p.part.as_deref() == Some(HIDDEN_PART);
    let others = parts
        .iter()
        .filter(|p| !is_handle(p))
        .filter_map(|p| bounds(&p.body));
    let found = others
        .map(|b| (b[0][1] + b[1][1]) / 2.0)
        .fold(None, |sum: Option<(f64, f64)>, y| {
            Some(sum.map_or((y, 1.0), |(s, n)| (s + y, n + 1.0)))
        })
        .map_or(0.0, |(s, n)| s / n);
    let middle = middle.unwrap_or(found);
    parts
        .into_iter()
        .flat_map(|part| {
            if !is_handle(&part) {
                return vec![part];
            }
            let Some(b) = bounds(&part.body) else {
                return vec![part];
            };
            let (x, z) = centre.unwrap_or(((b[0][0] + b[1][0]) / 2.0, (b[0][2] + b[1][2]) / 2.0));
            // The side it is on: away from the middle of the window.
            let out = if (b[0][1] + b[1][1]) / 2.0 >= middle {
                1.0
            } else {
                -1.0
            };
            let face = if out > 0.0 { b[0][1] } else { b[1][1] };
            let at = |depth: f64| range(face, face + out * depth);
            let own = |body: Body| Part {
                body,
                ..part.clone()
            };
            let handle = match look.kind {
                HandleKind::Lever => part.clone(),
                HandleKind::Knob => own(block(
                    range(x - KNOB.1, x + KNOB.1),
                    at(KNOB.0),
                    range(z - KNOB.1, z + KNOB.1),
                )),
                HandleKind::Embedded => own(block(
                    range(x - GRIP.1, x + GRIP.1),
                    at(-GRIP.2),
                    range(z - GRIP.0, z + GRIP.0),
                )),
            };
            if look.plate == Plate::Round {
                return vec![own(disc(x, z, ROUND.0, at(PLATE_THICKNESS))), handle];
            }
            let (across, up) = match (look.plate, look.plate_direction) {
                (Plate::None | Plate::Round, _) => return vec![handle],
                (Plate::Square, _) => (SQUARE, SQUARE),
                (Plate::Rectangle, PlateDirection::Upright) => RECTANGLE,
                (Plate::Rectangle, PlateDirection::Level) => (RECTANGLE.1, RECTANGLE.0),
            };
            let plate = own(block(
                range(x - across, x + across),
                at(PLATE_THICKNESS),
                range(z - up, z + up),
            ));
            vec![plate, handle]
        })
        .collect()
}
