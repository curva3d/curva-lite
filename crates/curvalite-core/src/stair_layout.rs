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

/// The cosine of a sharp turn at one landing, 120 degrees. From here the stair takes the newer
/// stair walkline, which makes such a corner a landing.
const SHARP_TURN: f64 = -0.5;

/// The cosine of the largest turn at one landing that OPO makes, a turn back of 180 degrees.
const LARGEST_TURN: f64 = -1.0;

/// How much of the slab must show under the last step of the first flight.
const THINNEST: f64 = 1e-3;

/// How often a dragged flight is turned again, until it points at the cursor.
const TRIES: usize = 200;

/// A stretch of stepped flights between flat ones, made as a stair of its own from zero.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct Run {
    /// The walkline OPO takes steps along, from the stretch's first corner to the corner after its last flight.
    pub(crate) walkline: Vec<Point>,
    /// The height its steps rise to, from its own foot.
    pub(crate) rise: f64,
    /// The height of its foot: the level of the flat flight before it, or 0.
    pub(crate) lift: f64,
    /// The number of treads in the stretches before it, so its own treads are numbered after them.
    pub(crate) numbered: u32,
}

/// The flights of a stair in plan.
#[derive(Debug, Clone, PartialEq)]
pub(crate) struct Layout {
    /// The point at the foot.
    pub(crate) start: Point,
    /// The direction of each flight.
    pub(crate) directions: Vec<Point>,
    /// The number of treads of each flight.
    pub(crate) treads: Vec<u32>,
    /// The length of each flat flight in metres, or 0 for a flight with treads.
    pub(crate) flat: Vec<f64>,
    /// Depth of a tread.
    pub(crate) tread: f64,
    /// Width of the stair.
    pub(crate) width: f64,
    /// How far the middle of the stair is to the left of the points.
    pub(crate) side: f64,
}

impl Layout {
    /// The flights for a number of steps: the last flight takes the treads that are left. A flat
    /// flight has no treads and keeps its `flat` length; its steps go to the last flight that is not
    /// flat, which is the flight before it when the flat one is last.
    pub(crate) fn new(
        start: Point,
        directions: &[Point],
        stops: &[u32],
        steps: u32,
        [tread, width]: [f64; 2],
        alignment: Alignment,
        flat: &[f64],
    ) -> Result<Layout> {
        if directions.len() != stops.len() + 1 {
            return Err(Error::new("The flights of the stair cannot be used."));
        }
        let is_flat = |i: usize| flat.get(i).is_some_and(|l| *l > 0.0);
        if stops
            .iter()
            .enumerate()
            .any(|(i, s)| *s == 0 && !is_flat(i))
        {
            return Err(Error::new("The flights of the stair cannot be used."));
        }
        let own: Vec<u32> = stops
            .iter()
            .enumerate()
            .map(|(i, s)| if is_flat(i) { 0 } else { *s })
            .collect();
        // Each landing is a step too, and the last step is the floor at the top.
        // A flat flight is itself the landing at its level, so the stop after it is not a step of its own.
        let used = own
            .iter()
            .enumerate()
            .map(|(i, s)| if is_flat(i) { 0 } else { u64::from(*s) + 1 })
            .sum::<u64>()
            + 1;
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
        let mut treads: Vec<u32> = own.iter().copied().chain([0]).collect();
        let last_flight = directions.len() - 1;
        if !is_flat(last_flight) {
            treads[last_flight] = last;
        } else {
            let Some(k) = (0..last_flight).rev().find(|i| !is_flat(*i)) else {
                return Err(Error::new("A stair needs a flight that is not flat."));
            };
            treads[k] += last;
        }
        Ok(Layout {
            start,
            directions: directions.to_vec(),
            treads,
            flat: (0..directions.len())
                .map(|i| if is_flat(i) { flat[i] } else { 0.0 })
                .collect(),
            tread,
            width,
            side: match alignment {
                Alignment::Left => -width / 2.0,
                Alignment::Centre => 0.0,
                Alignment::Right => width / 2.0,
            },
        })
    }

    /// Each flat flight in plan: its rectangle across the stair on the middle line, and the height of its
    /// top above the foot. TEMPORARY: a flat part is one box until opo-format/library#596 lands; then it
    /// becomes one OPO landing with its own depth.
    ///
    /// The landing at a corner beside a flat flight is a level part too, since OPO's landings need a stepped
    /// flight on each side. It lies as the underside planes say: a landing before a flat flight is one riser
    /// below it, and its slab is measured square to the stepped flight, as a landing's is. Each part is its
    /// outline, the height of its top, and the thickness under that top.
    pub(crate) fn flat_parts(&self, riser: f64, slab: f64) -> Vec<(Vec<Point>, f64, f64)> {
        let middle = self.middle();
        let last = self.directions.len() - 1;
        let is_flat = |f: usize| self.flat.get(f).is_some_and(|l| *l > 0.0);
        let thickness = if slab > 0.0 { slab } else { riser };
        let corrected = thickness * (1.0 + (riser / self.tread).powi(2)).sqrt();
        let mut parts = Vec::new();
        // The steps up to the flight being looked at.
        let mut count = 0u32;
        for flight in 0..=last {
            if is_flat(flight) {
                parts.push((
                    self.flat_outline(flight, &middle),
                    f64::from(count) * riser,
                    thickness,
                ));
            } else {
                count += self.treads[flight] + 1;
            }
            if flight < last && (is_flat(flight) || is_flat(flight + 1)) {
                let landing = if is_flat(flight) {
                    (self.landing(flight), f64::from(count) * riser, thickness)
                } else {
                    // Before a flat flight, the landing is the riser below it.
                    (
                        self.landing(flight),
                        f64::from(count - 1) * riser,
                        corrected,
                    )
                };
                parts.push(landing);
            }
        }
        parts
    }

    /// The plan outline of a flat flight, from its middle line, as wide as the stair.
    fn flat_outline(&self, flight: usize, middle: &[Point]) -> Ring {
        let way = self.directions[flight];
        let [start, _] = self.shorts(flight);
        let a = add(middle[flight], scale(way, start));
        let b = add(a, scale(way, self.flat[flight]));
        let across = scale(left_of(way), self.width / 2.0);
        vec![
            sub(a, across),
            sub(b, across),
            add(b, across),
            add(a, across),
        ]
    }

    /// The length of a flight along its direction: the flat length, or its treads.
    pub(crate) fn run(&self, flight: usize) -> f64 {
        match self.flat.get(flight) {
            Some(l) if *l > 0.0 => *l,
            _ => f64::from(self.treads[flight]) * self.tread,
        }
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
                    "A stair turns back on itself at one landing. Turn back with two landings.",
                ));
            }
        }
        Ok(())
    }

    /// Whether a turn at one of its landings is 120° or more, which needs the newer stair walkline.
    pub(crate) fn is_sharp(&self) -> bool {
        self.directions
            .windows(2)
            .any(|pair| dot(pair[0], pair[1]) <= SHARP_TURN + 1e-9)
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
            let run = self.run(flight);
            line.push(add(line[flight], scale(*way, start + run + end)));
        }
        line
    }

    /// The stretches of stepped flights, each between flat ones. OPO takes the steps of a stretch along its own
    /// walkline from zero, and the stretch is then lifted to the level of the flat flight before it, so that
    /// its steps never run through a flat flight. A stair with no flat flight has one stretch, as before.
    pub(crate) fn runs(&self, height: f64, riser: f64) -> Vec<Run> {
        let middle = self.middle();
        let last = self.directions.len() - 1;
        let is_flat = |f: usize| self.flat.get(f).is_some_and(|l| *l > 0.0);
        let mut runs = Vec::new();
        // The steps and treads of the stretches before the one being made.
        let (mut below, mut numbered) = (0u32, 0u32);
        let mut flight = 0;
        while flight <= last {
            if is_flat(flight) {
                flight += 1;
                continue;
            }
            let first = flight;
            while flight < last && !is_flat(flight + 1) {
                flight += 1;
            }
            let end = flight;
            let steps: u32 = (first..=end).map(|i| self.treads[i] + 1).sum();
            // The last stretch rises to the top of the stair; the others end at a flat flight, after a landing.
            let rise = if end == last {
                height - f64::from(below) * riser
            } else {
                f64::from(steps) * riser
            };
            runs.push(Run {
                walkline: middle[first..=end + 1].to_vec(),
                rise,
                lift: f64::from(below) * riser,
                numbered,
            });
            below += steps;
            numbered += (first..=end).map(|i| self.treads[i]).sum::<u32>();
            flight += 1;
        }
        if runs.is_empty() {
            runs.push(Run {
                walkline: middle,
                rise: height,
                lift: 0.0,
                numbered: 0,
            });
        }
        runs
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
        let middle = self.middle();
        for (flight, treads) in self.treads.iter().copied().map(f64::from).enumerate() {
            // A flat flight has no treads: it is in the area when the cut is below its level.
            if self.flat.get(flight).is_some_and(|l| *l > 0.0) && steps < before {
                all.push(self.flat_outline(flight, &middle));
            }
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
    /// The clicks that lay in line with the flight before them. The steps run through them, so
    /// they are kept, as the user drew them, for a flight that is made flat later.
    pub(crate) in_line: Vec<Point>,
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
            in_line: Vec::new(),
            is_full: !turns.is_empty(),
        });
    }
    let mut drawn = Drawn::default();
    let mut last = start;
    for to in turns {
        let Some(way) = unit(sub(*to, last)) else {
            continue;
        };
        if drawn.go(way) {
            drawn.in_line.push(*to);
        }
        last = *to;
        let (ways, stops) = (&drawn.directions, &drawn.stops);
        let layout = Layout::new(start, ways, stops, steps, sizes, settings.alignment, &[])?;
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
        Some(way) => drop(drawn.go(way)),
        None if drawn.directions.is_empty() => drop(drawn.go([1.0, 0.0])),
        None => drop(drawn.stops.pop()),
    }
    Ok(drawn)
}

impl Drawn {
    /// Start a flight in this direction, or go on with the last one when it is straight ahead.
    /// Whether the way lies in line with the last flight, so that the flight goes on.
    fn go(&mut self, way: Point) -> bool {
        let smallest = SMALLEST_TURN.to_radians().cos();
        let last = self.directions.last();
        if last.is_some_and(|d| dot(*d, way) > smallest + 1e-9) {
            self.stops.pop();
            true
        } else {
            self.directions.push(way);
            false
        }
    }
}

#[cfg(test)]
mod flat_flight_tests {
    use super::{Alignment, Layout};

    /// A flight of 4 treads, then a flat flight of `length` metres, in 40 steps of 0.25 m.
    fn stair(length: f64) -> Layout {
        Layout::new(
            [0.0, 0.0],
            &[[1.0, 0.0], [0.0, 1.0]],
            &[4],
            40,
            [0.25, 1.0],
            Alignment::Centre,
            &[0.0, length],
        )
        .unwrap()
    }

    #[test]
    fn a_flat_flight_is_in_the_area_above_the_cut() {
        // Above the floor, the flat flight (3 m along y) is in the area that a cut takes out.
        let layout = stair(3.0);
        let spans_y = |ring: &[[f64; 2]]| {
            let ys: Vec<f64> = ring.iter().map(|p| p[1]).collect();
            ys.iter().cloned().fold(f64::MIN, f64::max)
                - ys.iter().cloned().fold(f64::MAX, f64::min)
        };
        let areas = layout.area_above(0.0);
        assert!(
            areas.iter().any(|a| spans_y(&a.boundary) >= 2.9),
            "a flat flight of 3 m is missing from the area above the floor"
        );
    }

    #[test]
    fn a_flat_part_is_level_with_the_landing_before_it() {
        // A flight of 38 treads (4 drawn and the 34 that are left), then the flat part: its top is the
        // level after those treads and their landing, 39 risers up.
        let layout = stair(3.0);
        let parts = layout.flat_parts(0.2, 0.15);
        // The landing before the flat flight is the part before it, one riser below it.
        assert_eq!(parts.len(), 2);
        let (landing, landing_top, _) = &parts[0];
        assert!((landing_top - 38.0 * 0.2).abs() < 1e-9);
        assert_eq!(landing.len(), 4);
        let (outline, top, depth) = &parts[1];
        assert!((depth - 0.15).abs() < 1e-9);
        assert!((top - 39.0 * 0.2).abs() < 1e-9);
        // Its outline runs 3 m along the flat flight (up the y axis here) and is as wide as the stair.
        assert!((outline[1][1] - outline[0][1] - 3.0).abs() < 1e-9);
        assert!(((outline[3][0] - outline[0][0]).abs() - 1.0).abs() < 1e-9);
    }

    #[test]
    fn a_flat_flight_keeps_its_length_and_the_steps_all_stay() {
        for length in [2.9, 3.0, 3.1, 7.0] {
            let layout = stair(length);
            // The flat flight has no treads, and its length is the length it was drawn over.
            assert_eq!(layout.treads[1], 0, "length {length}");
            assert!((layout.run(1) - length).abs() < 1e-9, "length {length}");
            // Treads, landings and the floor at the top add up to the steps, as before.
            let treads: u32 = layout.treads.iter().sum();
            let landings = (layout.treads.len() - 1) as u32;
            assert_eq!(treads + landings + 1, 40, "length {length}");
            // The steps of the flat flight went to the flight before it.
            assert_eq!(layout.treads[0], 38, "length {length}");
        }
    }
}

/// A plane that the underside of a stair lies on, cut to its outline in plan. Its height over a point is `at` where
/// the plane starts, `origin`, and rises by `slope` for each metre along `way`.
#[derive(Debug, Clone, PartialEq)]
pub struct Underside {
    /// The outline of the plane in plan.
    pub outline: Area,
    /// Where the plane starts.
    pub origin: Point,
    /// The direction in which it rises.
    pub way: Point,
    /// Its height at the origin.
    pub at: f64,
    /// How much it rises for each metre along the way: the riser over the tread for a flight, none for a landing.
    pub slope: f64,
}

impl Underside {
    /// Its height over a point.
    pub fn height(&self, p: Point) -> f64 {
        self.at + self.slope * dot(sub(p, self.origin), self.way)
    }
}

impl Layout {
    /// The underside of each flight and each landing. A flight's underside starts one slab below the floor it leaves
    /// and rises with its treads; a landing is level, at the height that its flight reaches, so the landing takes no riser of its
    /// own. The slab is measured square to the slope of the flight, as a flight's is. Each step rises `riser`. A flat flight
    /// is level, with its own slab under it.
    pub(crate) fn undersides(&self, riser: f64, slab: f64) -> Vec<Underside> {
        let mut all = Vec::new();
        // The steps up to the floor that a flight leaves.
        let mut before = 0.0;
        let middle = self.middle();
        // The slab is measured square to the slope, so straight down it lies further below by 1 / cos.
        let corrected = slab * (1.0 + (riser / self.tread).powi(2)).sqrt();
        for (flight, treads) in self.treads.iter().copied().map(f64::from).enumerate() {
            let (begin, way) = (self.begin(flight), self.directions[flight]);
            let is_flat = self.flat.get(flight).is_some_and(|l| *l > 0.0);
            let level = before * riser - if slab > 0.0 { slab } else { riser };
            let rect = |along: f64, side: f64| {
                let left = self.side + side * self.width / 2.0;
                offset(begin, way, along * self.tread, left)
            };
            all.push(Underside {
                outline: Area {
                    boundary: if is_flat {
                        self.flat_outline(flight, &middle)
                    } else {
                        vec![
                            rect(0.0, -1.0),
                            rect(treads, -1.0),
                            rect(treads, 1.0),
                            rect(0.0, 1.0),
                        ]
                    },
                    holes: Vec::new(),
                },
                origin: begin,
                way,
                at: if is_flat {
                    level
                } else {
                    before * riser - corrected
                },
                slope: if is_flat { 0.0 } else { riser / self.tread },
            });
            if flight + 1 < self.treads.len() {
                all.push(Underside {
                    outline: Area {
                        boundary: self.landing(flight),
                        holes: Vec::new(),
                    },
                    origin: begin,
                    way,
                    at: if is_flat {
                        level
                    } else {
                        (before + treads) * riser - corrected
                    },
                    slope: 0.0,
                });
            }
            if !is_flat {
                // The landing is a step too.
                before += treads + 1.0;
            }
        }
        all
    }
}

#[cfg(test)]
mod underside_tests {
    use super::*;

    /// Two straight flights of four treads each, turned by a landing.
    fn two_flights() -> Layout {
        Layout {
            start: [0.0, 0.0],
            directions: vec![[1.0, 0.0], [0.0, 1.0]],
            treads: vec![4, 4],
            flat: vec![0.0, 0.0],
            tread: 0.3,
            width: 1.0,
            side: 0.0,
        }
    }

    #[test]
    fn the_underside_of_a_flight_rises_with_its_treads_and_a_landing_is_level() {
        let (riser, slab) = (0.2, 0.15);
        let planes = two_flights().undersides(riser, slab);
        assert_eq!(planes.len(), 3, "a flight, a landing and a flight");

        let flight = &planes[0];
        // At the foot it is one slab under the floor, measured square to the slope, so straight down it is further.
        let down = slab * (1.0 + (riser / 0.3_f64).powi(2)).sqrt();
        assert!((flight.height(flight.origin) + down).abs() < 1e-9);
        // Two treads along (0.6 m) it has risen by two thirds of a riser for each metre: 0.4 m.
        let two_treads = offset(flight.origin, flight.way, 0.6, 0.0);
        assert!((flight.height(two_treads) - (-down + 0.4)).abs() < 1e-9);

        // The landing is where the four treads of the first flight end: four risers, less the slab.
        let landing = &planes[1];
        let at_landing = 4.0 * riser - down;
        assert!((landing.height(landing.outline.boundary[0]) - at_landing).abs() < 1e-9);
        assert!((landing.height(landing.outline.boundary[2]) - at_landing).abs() < 1e-9);

        // The second flight starts where the landing is, so it has the same height at its foot.
        let second = &planes[2];
        assert!((second.height(second.origin) - (5.0 * riser - down)).abs() < 1e-9);
    }
}

/// The underside of a stair with flights, as planes: what extending a column to the stair uses, and what a test
/// compares with the solid that OPO makes. A spiral stair has none yet.
#[doc(hidden)]
pub fn stair_undersides(stair: &crate::stair::Stair) -> Result<Vec<Underside>> {
    match stair.course()? {
        crate::stair_spiral::Course::Flights(layout) => {
            Ok(layout.undersides(stair.riser(), stair.style.slab_thickness))
        }
        crate::stair_spiral::Course::Spiral(_) => {
            Err(Error::new("A spiral stair has no underside planes yet."))
        }
    }
}
