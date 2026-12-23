//! Spiral stairs: steps around a centre, given by their radius, and the angle that follows from
//! their number and their depth (`docs/behaviour/48`). The same points, holes and plan lines as a
//! stair of straight flights.
//!
//! Its own frame has the centre at the origin and the first step along x. It turns counter-clockwise
//! as it climbs, or clockwise.

use std::f64::consts::{PI, TAU};

use serde_json::{Value as Json, json};

use crate::area::{Area, Ring};
use crate::plan::{Point, add, scale, sub, unit};
use crate::stair_layout::Layout;
use crate::{Error, Result};

/// The largest step, in radians, between two points that stand for an arc.
const PIECE: f64 = PI / 36.0;

/// Where a spiral stair lies.
#[derive(Debug, Clone, Copy, PartialEq)]
pub(crate) struct Spiral {
    /// The middle it turns around.
    pub(crate) centre: Point,
    /// The direction of the first step.
    pub(crate) first: Point,
    /// From the centre to the middle of the steps.
    pub(crate) radius: f64,
    /// Width of the stair.
    pub(crate) width: f64,
    /// The number of its steps.
    pub(crate) steps: u32,
    /// Depth of a step, measured at the radius.
    pub(crate) tread: f64,
    /// Whether it turns clockwise as it climbs.
    pub(crate) clockwise: bool,
}

/// The turning angle of a spiral stair, in degrees: the steps times their depth over the radius.
pub(crate) fn turning_angle(steps: u32, tread: f64, radius: f64) -> f64 {
    (f64::from(steps) * tread / radius).to_degrees()
}

impl Spiral {
    /// The angle of one step, in radians.
    fn step(&self) -> f64 {
        self.tread / self.radius
    }

    /// The place at this distance from the centre, this far round from the first step.
    fn at(&self, radius: f64, angle: f64) -> Point {
        let turn = if self.clockwise { -angle } else { angle };
        let (sin, cos) = turn.sin_cos();
        let [x, y] = self.first;
        add(
            self.centre,
            scale([x * cos - y * sin, x * sin + y * cos], radius),
        )
    }

    pub(crate) fn check(&self) -> Result<()> {
        if unit(self.first).is_none() {
            return Err(Error::new("The first step of the stair has no direction."));
        }
        if !self.radius.is_finite() || self.radius <= self.width / 2.0 {
            return Err(Error::new(
                "The radius of a spiral stair has to be larger than half its width.",
            ));
        }
        if f64::from(self.steps) * self.step() > TAU + 1e-9 {
            return Err(Error::new(
                "A spiral stair turns by at most 360°. Make the radius larger, the tread smaller \
                 or the steps fewer. A higher one needs a second stair on top.",
            ));
        }
        Ok(())
    }

    /// The centre, and the place on the first step that gives its direction.
    pub(crate) fn points(&self) -> Vec<Point> {
        vec![self.centre, self.at(self.radius, 0.0)]
    }

    /// The same stair with its centre or its direction moved.
    pub(crate) fn turned(&self, point: usize, to: Point) -> Result<Spiral> {
        match point {
            0 => Ok(Spiral {
                centre: to,
                ..*self
            }),
            1 => {
                let first = unit(sub(to, self.centre))
                    .ok_or_else(|| Error::new("The point is at the centre of the stair."))?;
                Ok(Spiral { first, ..*self })
            }
            _ => Err(Error::new("The stair has no such point.")),
        }
    }

    /// The angles of an arc, close enough to draw it with straight pieces.
    fn angles(from: f64, to: f64) -> impl Iterator<Item = f64> {
        let pieces = ((to - from) / PIECE).ceil().max(1.0) as u32;
        (0..=pieces).map(move |i| from + (to - from) * f64::from(i) / f64::from(pieces))
    }

    /// The outline between two angles, over the whole width.
    pub(crate) fn sector(&self, from: f64, to: f64) -> Ring {
        let [inner, outer] = [-0.5, 0.5].map(|s| self.radius + s * self.width);
        let out = Spiral::angles(from, to).map(|a| self.at(outer, a));
        let back = Spiral::angles(from, to).map(|a| self.at(inner, from + to - a));
        let mut ring: Ring = out.chain(back).collect();
        if self.clockwise {
            ring.reverse();
        }
        ring
    }

    /// What lies above this many steps, in plan.
    pub(crate) fn area_above(&self, steps: f64) -> Vec<Area> {
        let free = steps.max(0.0);
        if free >= f64::from(self.steps) {
            return Vec::new();
        }
        // A whole turn would close on itself, so it is taken in two halves.
        let (from, to) = (free * self.step(), f64::from(self.steps) * self.step());
        let middle = f64::midpoint(from, to);
        let spans = if to - from > PI * 1.5 {
            vec![[from, middle], [middle, to]]
        } else {
            vec![[from, to]]
        };
        let area = |[a, b]: [f64; 2]| Area {
            boundary: self.sector(a, b),
            holes: Vec::new(),
        };
        spans.into_iter().map(area).collect()
    }

    /// The curve along the middle of the steps that OPO gets, from the first riser to the last.
    pub(crate) fn walkline(&self) -> Json {
        let angle = f64::from(self.steps.saturating_sub(1)) * self.step();
        // More than half a turn is two arcs, as one arc cannot close.
        let pieces: u32 = if angle > PI { 2 } else { 1 };
        let segments: Vec<Json> = (0..pieces)
            .map(|i| {
                let part = angle / f64::from(pieces);
                let start = part * f64::from(i);
                let through = self.at(self.radius, start + part / 2.0);
                let to = self.at(self.radius, start + part);
                json!({ "arc": { "through": through, "to": to } })
            })
            .collect();
        json!({ "start": self.at(self.radius, 0.0), "segments": segments })
    }

    /// The line up the middle of the stair with its arrow, as straight pieces.
    pub(crate) fn arrow(&self) -> Vec<Vec<Point>> {
        let end = f64::from(self.steps.saturating_sub(1)) * self.step();
        let line = Spiral::angles(0.0, end)
            .map(|a| self.at(self.radius, a))
            .collect();
        let back = (end - 0.15 / self.radius).max(0.0);
        let head = vec![
            self.at(self.radius + 0.075, back),
            self.at(self.radius, end),
            self.at(self.radius - 0.075, back),
        ];
        vec![line, head]
    }

    /// The radial line of a slash across the step that a plan cuts.
    pub(crate) fn slash(&self, step: u32) -> Vec<Point> {
        let from = f64::from(step) * self.step();
        let [inner, outer] = [-0.5, 0.5].map(|s| self.radius + s * self.width);
        vec![self.at(inner, from), self.at(outer, from + self.step())]
    }

    /// The number of a step and its place: in the middle of the step, outside the arrow.
    pub(crate) fn number(&self, step: u32) -> (u32, Point) {
        let angle = (f64::from(step) - 0.5) * self.step();
        (step, self.at(self.radius + self.width / 4.0, angle))
    }

    /// The outline of one step, from 1.
    pub(crate) fn outline(&self, step: u32) -> Ring {
        let from = f64::from(step - 1) * self.step();
        self.sector(from, from + self.step())
    }
}

/// Where a stair goes in plan.
#[derive(Debug, Clone, PartialEq)]
pub(crate) enum Course {
    Flights(Layout),
    Spiral(Spiral),
}

impl Course {
    pub(crate) fn check(&self) -> Result<()> {
        match self {
            Course::Flights(layout) => layout.check(),
            Course::Spiral(spiral) => spiral.check(),
        }
    }

    /// The points that a user drags.
    pub(crate) fn points(&self) -> Vec<Point> {
        match self {
            Course::Flights(layout) => layout.points(),
            Course::Spiral(spiral) => spiral.points(),
        }
    }

    /// The start of the stair and the directions of its flights, with a point moved.
    pub(crate) fn turned(&self, point: usize, to: Point) -> Result<(Point, Vec<Point>)> {
        Ok(match self {
            Course::Flights(layout) => {
                let turned = layout.turned(point, to)?;
                (turned.start, turned.directions)
            }
            Course::Spiral(spiral) => {
                let turned = spiral.turned(point, to)?;
                (turned.centre, vec![turned.first])
            }
        })
    }

    /// What lies above this many steps, in plan.
    pub(crate) fn area_above(&self, steps: f64) -> Vec<Area> {
        match self {
            Course::Flights(layout) => layout.area_above(steps),
            Course::Spiral(spiral) => spiral.area_above(steps),
        }
    }
}
