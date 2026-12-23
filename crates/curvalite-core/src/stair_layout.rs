//! Where the flights and landings of a stair lie in plan, from the points that the user gives.
//!
//! The points lie on the left side, the middle or the right side of the stair. A landing starts
//! where the inner sides of its two flights meet, so a flight stops short of the point where the
//! stair turns.

use crate::area::{Area, Ring};
use crate::model::Alignment;
use crate::plan::{Point, add, cross, dot, left_of, length, offset, scale, sub, unit};
use crate::stair::StairSettings;
use crate::{Error, Result};

/// The smallest turn that has a landing, in degrees. A landing only fills the corner, so with less
/// it would be shorter than a foot.
const SMALLEST_TURN: f64 = 15.0;

/// The cosine of the largest turn at one landing that OPO makes, 120 degrees.
const LARGEST_TURN: f64 = -0.5;

/// How much of the slab must show under the last step of the first flight.
const THINNEST: f64 = 1e-3;

/// How often a dragged flight is turned again, until it points at the cursor.
const TRIES: usize = 200;

/// The flights of a stair in plan.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct Layout {
    /// The point at the foot.
    pub(crate) start: Point,
    /// The direction of each flight.
    pub(crate) directions: Vec<Point>,
    /// The number of treads of each flight.
    pub(crate) treads: Vec<u32>,
    /// Depth of a tread.
    pub(crate) tread: f64,
    /// Width of the stair.
    pub(crate) width: f64,
    /// How far the middle of the stair is to the left of the points.
    pub(crate) side: f64,
}

impl Layout {
    /// The flights for a number of steps: the last flight takes the treads that are left.
    pub(crate) fn new(
        start: Point,
        directions: &[Point],
        stops: &[u32],
        steps: u32,
        [tread, width]: [f64; 2],
        alignment: Alignment,
    ) -> Result<Layout> {
        if directions.len() != stops.len() + 1 || stops.contains(&0) {
            return Err(Error::new("The flights of the stair cannot be used."));
        }
        // Each landing is a step too, and the last step is the floor at the top.
        let used = stops.iter().map(|s| u64::from(*s) + 1).sum::<u64>() + 1;
        let left = u64::from(steps).saturating_sub(used);
        let Some(last) = u32::try_from(left).ok().filter(|l| *l > 0) else {
            return Err(Error(match stops.len() {
                0 => "A stair needs at least two steps.".into(),
                _ => format!(
                    "The flights and landings of this stair need at least {} steps, and there are \
                     {steps}.",
                    used + 1
                ),
            }));
        };
        Ok(Layout {
            start,
            directions: directions.to_vec(),
            treads: stops.iter().copied().chain([last]).collect(),
            tread,
            width,
            side: match alignment {
                Alignment::Left => -width / 2.0,
                Alignment::Centre => 0.0,
                Alignment::Right => width / 2.0,
            },
        })
    }

    /// Whether the stair can turn this way.
    pub(crate) fn check(&self) -> Result<()> {
        if self.directions.iter().any(|d| unit(*d).is_none()) {
            return Err(Error::new("A flight of the stair has no direction."));
        }
        for pair in self.directions.windows(2) {
            let cos = dot(pair[0], pair[1]);
            if cos > SMALLEST_TURN.to_radians().cos() + 1e-9 {
                return Err(Error(format!(
                    "A stair turns by at least {SMALLEST_TURN}° at a landing."
                )));
            }
            if cos < LARGEST_TURN + 1e-6 {
                return Err(Error::new(
                    "A stair turns by less than 120° at a landing. Turn back with two landings.",
                ));
            }
        }
        Ok(())
    }

    /// How far the flights around a landing stop short of the point where their middle lines meet.
    fn short(&self, landing: usize) -> f64 {
        let cos = dot(self.directions[landing], self.directions[landing + 1]);
        // It can be further round than OPO allows. That is refused, but only after this.
        let cos = cos.clamp(-0.9, 1.0);
        self.width / 2.0 * ((1.0 - cos) / (1.0 + cos)).sqrt()
    }

    /// The same at the start and at the end of a flight.
    fn shorts(&self, flight: usize) -> [f64; 2] {
        let start = flight.checked_sub(1).map_or(0.0, |l| self.short(l));
        let has_landing = flight + 1 < self.directions.len();
        let end = has_landing.then(|| self.short(flight));
        [start, end.unwrap_or(0.0)]
    }

    /// The middle line: its start, the points where it turns, and its end.
    pub(crate) fn middle(&self) -> Vec<Point> {
        let first = self.directions.first().copied().unwrap_or([1.0, 0.0]);
        let mut line = vec![add(self.start, scale(left_of(first), self.side))];
        for (flight, way) in self.directions.iter().enumerate() {
            let [start, end] = self.shorts(flight);
            let run = f64::from(self.treads[flight]) * self.tread;
            line.push(add(line[flight], scale(*way, start + run + end)));
        }
        line
    }

    /// The points on the side that the user chose: the start, each turn and the end.
    pub(crate) fn points(&self) -> Vec<Point> {
        let last = self.directions.len() - 1;
        let middle = self.middle().into_iter().enumerate();
        let point = |(i, p): (usize, Point)| {
            let before = self.directions[i.saturating_sub(1)];
            let after = self.directions[i.min(last)];
            let aside = add(left_of(before), left_of(after));
            sub(p, scale(aside, self.side / (1.0 + dot(before, after))))
        };
        middle.map(point).collect()
    }

    /// Where the steps of a flight begin, on the side that the user chose.
    fn begin(&self, flight: usize) -> Point {
        let [start, _] = self.shorts(flight);
        let way = self.directions[flight];
        offset(self.middle()[flight], way, start, -self.side)
    }

    /// The same stair with the flight that belongs to a point turned, so that its line goes through
    /// `to`. The start belongs to the first flight, and every other point to the flight that ends
    /// there.
    pub(crate) fn turned(&self, point: usize, to: Point) -> Result<Layout> {
        let points = self.points();
        if point >= points.len() {
            return Err(Error::new("The stair has no such point."));
        }
        let no_direction = || Error::new("The point is too close to the other end of the flight.");
        let mut next = self.clone();
        if point == 0 {
            // The other end of the flight stays, and all that comes after it.
            next.directions[0] = unit(sub(points[1], to)).ok_or_else(no_direction)?;
            let moved = sub(points[1], next.points()[1]);
            next.start = add(next.start, moved);
            return Ok(next);
        }
        let flight = point - 1;
        // Turning the flight changes its landing, and that moves the point that it turns around.
        for _ in 0..TRIES {
            let way = unit(sub(to, next.points()[flight])).ok_or_else(no_direction)?;
            let old = next.directions[flight];
            let halfway = unit(add(way, old)).unwrap_or(way);
            next.directions[flight] = if flight == 0 { way } else { halfway };
            if length(sub(way, old)) < 1e-14 {
                break;
            }
        }
        Ok(next)
    }

    /// The landing after a flight: the corner where the inner sides meet, and then around it.
    fn landing(&self, flight: usize) -> Ring {
        let (before, after) = (self.directions[flight], self.directions[flight + 1]);
        let corner = self.middle()[flight + 1];
        let is_left = cross(before, after) > 0.0;
        let inner = self.width / if is_left { 2.0 } else { -2.0 };
        let aside = add(left_of(before), left_of(after));
        let aside = scale(aside, inner / (1.0 + dot(before, after)));
        let short = self.short(flight);
        vec![
            add(corner, aside),
            offset(corner, before, -short, -inner),
            sub(corner, aside),
            offset(corner, after, short, -inner),
        ]
    }

    /// What lies above this many steps, in plan: the rest of a flight, and whole flights and
    /// landings.
    pub(crate) fn area_above(&self, steps: f64) -> Vec<Area> {
        let mut all = Vec::new();
        let mut before = 0.0;
        for (flight, treads) in self.treads.iter().copied().map(f64::from).enumerate() {
            let free = (steps - before).clamp(0.0, treads);
            if free < treads {
                let (begin, way) = (self.begin(flight), self.directions[flight]);
                let at = |along: f64, side: f64| {
                    let left = self.side + side * self.width / 2.0;
                    offset(begin, way, along * self.tread, left)
                };
                all.push(vec![
                    at(free, -1.0),
                    at(treads, -1.0),
                    at(treads, 1.0),
                    at(free, 1.0),
                ]);
            }
            before += treads + 1.0;
            if flight + 1 < self.treads.len() && steps < before {
                all.push(self.landing(flight));
            }
        }
        let area = |boundary: Ring| Area {
            boundary,
            holes: Vec::new(),
        };
        all.into_iter().map(area).collect()
    }
}

/// The fewest treads of the first flight. The slab under it starts at the floor, so a flight that is
/// lower than the slab is thick would have nothing under its last step.
pub(crate) fn first_flight(riser: f64, tread: f64, slab: f64) -> u32 {
    let upright = slab * (riser / tread).hypot(1.0);
    let treads = ((upright + THINNEST) / riser).ceil();
    // Unusable sizes are refused elsewhere.
    if treads.is_finite() {
        treads.clamp(1.0, 1e4) as u32
    } else {
        1
    }
}

/// The flights that the user draws.
#[derive(Debug, Clone, Default, PartialEq)]
pub(crate) struct Drawn {
    pub(crate) directions: Vec<Point>,
    pub(crate) stops: Vec<u32>,
    /// Whether the last click is at the end of the stair or past it.
    pub(crate) is_full: bool,
}

/// The flights for the points that the user clicked. Each click stops a flight at a whole number of
/// treads, and the lines between the clicks are the directions. The last flight goes `towards` the
/// cursor. A click or a cursor straight ahead only makes the flight longer, as OPO has no landing
/// between two flights in one line.
pub(crate) fn draw(
    start: Point,
    turns: &[Point],
    towards: Option<Point>,
    settings: &StairSettings,
    slab: f64,
) -> Result<Drawn> {
    let steps = settings.count(1.0);
    let sizes = [settings.tread, settings.width];
    let riser = settings.height / f64::from(steps.max(1));
    // A spiral stair has one point after its centre: where its first step goes.
    if settings.radius.is_some() {
        let to = turns.first().copied().or(towards);
        let way = to.and_then(|p| unit(sub(p, start)));
        return Ok(Drawn {
            directions: vec![way.unwrap_or([1.0, 0.0])],
            stops: Vec::new(),
            is_full: !turns.is_empty(),
        });
    }
    let mut drawn = Drawn::default();
    let mut last = start;
    for to in turns {
        let Some(way) = unit(sub(*to, last)) else {
            continue;
        };
        drawn.go(way);
        last = *to;
        let (ways, stops) = (&drawn.directions, &drawn.stops);
        let layout = Layout::new(start, ways, stops, steps, sizes, settings.alignment)?;
        let flight = stops.len();
        let fewest = match flight {
            0 => first_flight(riser, settings.tread, slab),
            _ => 1,
        };
        let along = dot(sub(*to, layout.begin(flight)), ways[flight]);
        let treads = (along / settings.tread).round().max(f64::from(fewest));
        // A landing and one more tread have to fit after it.
        if treads > f64::from(layout.treads[flight]) - 2.0 {
            drawn.is_full = true;
            return Ok(drawn);
        }
        drawn.stops.push(treads as u32);
    }
    // So near to the last click, the cursor does not show a direction yet.
    let next = towards.map(|t| sub(t, last));
    let next = next.filter(|t| length(*t) > settings.tread / 2.0);
    match next.and_then(unit) {
        Some(way) => drawn.go(way),
        None if drawn.directions.is_empty() => drawn.go([1.0, 0.0]),
        None => drop(drawn.stops.pop()),
    }
    Ok(drawn)
}

impl Drawn {
    /// Start a flight in this direction, or go on with the last one when it is straight ahead.
    fn go(&mut self, way: Point) {
        let smallest = SMALLEST_TURN.to_radians().cos();
        let last = self.directions.last();
        if last.is_some_and(|d| dot(*d, way) > smallest + 1e-9) {
            self.stops.pop();
        } else {
            self.directions.push(way);
        }
    }
}
