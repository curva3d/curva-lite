//! Finding a room: the area around a point that is closed off on all sides by what stands on that
//! floor.
//!
//! The outlines in plan of everything that can close off a room are made a little larger and joined.
//! What is then left open around the point is the room, and it gets back what it lost. So a gap that is
//! narrower than twice that little counts as closed.

use std::f64::consts::FRAC_PI_4;

use geo::buffer::{BufferStyle, LineCap, LineJoin};
use geo::orient::Direction;
use geo::{BooleanOps, Buffer, Contains, LineString, MultiPolygon, Orient, Polygon, unary_union};
use serde::{Deserialize, Serialize};

use crate::area::{self, Area, Ring, SAME, SMALLEST};
use crate::model::check_place;
use crate::plan::{
    Point, add, crossing, distance, dot, left_of, nearest_on_segment, scale, segment_distance, sub,
    unit,
};
use crate::{Error, Result};

/// Half the widest gap that counts as closed. Two objects that only just touch, or are drawn a few
/// millimetres apart by eye, still make a room.
const REACH: f64 = 0.01;
/// The sharpest corner that keeps its point, in radians. A sharper one is cut off.
const SHARPEST: f64 = 0.05;
/// How far behind the edge of a room something is looked for.
const BEHIND: f64 = 1e-3;
/// The most objects that can stand behind each other between a room and the outer side around it.
const MOST_BEHIND: usize = 4;

/// What area of a room is measured.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum AreaType {
    /// The floor inside the walls.
    #[default]
    Usable,
    /// Up to the outer side of the walls around it.
    Built,
}

/// An object that the caller says closes off rooms: its edges in plan, and from where to where it goes
/// up.
#[derive(Debug, Clone, Default, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct Barrier {
    /// Its lowest height.
    pub low: f64,
    /// Its highest height.
    pub high: f64,
    /// Closed edges.
    pub rings: Vec<Ring>,
    /// Lines that are not closed.
    pub lines: Vec<Vec<Point>>,
}

/// Something that can close off a room.
#[derive(Debug, Clone, Default, PartialEq)]
pub(crate) struct Obstacle {
    /// Its edges in plan. Those inside another one are holes.
    pub(crate) rings: Vec<Ring>,
    /// The direction in which a wall runs. Nothing else has one.
    pub(crate) runs: Option<Point>,
}

/// Everything on one floor that can close off a room.
#[derive(Debug, Clone, Default)]
pub(crate) struct Floor {
    pub(crate) obstacles: Vec<Obstacle>,
    pub(crate) lines: Vec<Vec<Point>>,
}

/// A floor on which rooms can be looked for.
pub(crate) struct Rooms {
    floor: Floor,
    /// What everything below is measured from.
    origin: Point,
    /// Everything that closes off rooms, a little larger and joined.
    closed: MultiPolygon,
}

/// What is around a point.
#[derive(Debug, Clone, PartialEq)]
pub(crate) enum Found {
    /// A room.
    Room(Area),
    /// Nothing closes it off.
    Open,
    /// The point is in a wall or a column.
    Inside,
}

impl Obstacle {
    fn contains(&self, p: Point) -> bool {
        let around = self.rings.iter().filter(|r| area::contains(r, p));
        around.count() % 2 == 1
    }

    fn edges(&self) -> impl Iterator<Item = [Point; 2]> + '_ {
        self.rings.iter().flat_map(|r| area::edges(r))
    }

    /// How far it is from a point in it to its edge, in a direction.
    fn leaves(&self, from: Point, way: Point) -> f64 {
        let hit = |[a, b]: [Point; 2]| {
            let along = unit(sub(b, a))?;
            let (far, at) = crossing(from, way, a, along)?;
            (far > 0.0 && (-1e-9..=distance(a, b) + 1e-9).contains(&at)).then_some(far)
        };
        let hits = self.edges().filter_map(hit);
        hits.min_by(f64::total_cmp).unwrap_or(0.0)
    }
}

impl Barrier {
    /// Whether its values can be used.
    pub(crate) fn check(&self) -> Result<()> {
        let points = self.rings.iter().chain(&self.lines).flatten();
        let all: Vec<f64> = points.flatten().copied().collect();
        check_place(&all)?;
        check_place(&[self.low, self.high])
    }
}

impl Floor {
    /// Add an object that the caller gives.
    pub(crate) fn add(&mut self, barrier: &Barrier) {
        let rings = barrier.rings.iter().filter(|r| r.len() > 2);
        let rings: Vec<Ring> = rings.cloned().collect();
        if !rings.is_empty() {
            self.obstacles.push(Obstacle { rings, runs: None });
        }
        let lines = barrier.lines.iter().filter(|l| l.len() > 1);
        self.lines.extend(lines.cloned());
    }

    /// The same, ready to look for rooms.
    pub(crate) fn closed(self) -> Rooms {
        let first = self.corners();
        let first = first.chain(self.lines.iter().flatten()).next();
        // Near zero, numbers are exact enough in a file far from its origin.
        let origin = first.copied().unwrap_or([0.0, 0.0]);
        Rooms {
            closed: self.joined(origin),
            origin,
            floor: self,
        }
    }

    /// Everything that closes off rooms, a little larger and joined.
    fn joined(&self, origin: Point) -> MultiPolygon {
        let ring =
            |r: &[Point]| -> LineString { r.iter().map(|p| pair(sub(*p, origin))).collect() };
        let outlines = self.obstacles.iter();
        let outlines: Vec<Polygon> = outlines
            .flat_map(|o| {
                let rings = o.rings.iter().map(|r| MultiPolygon::from(filled(ring(r))));
                // A ring in another one is a hole.
                let all = rings.reduce(|all, next| all.xor(&next));
                all.map_or(Vec::new(), |all| all.0)
            })
            .collect();
        let solid = unary_union(&outlines).buffer_with_style(style(REACH));
        let lines = self.lines.iter().map(|l| ring(l));
        let mut all: Vec<MultiPolygon> = lines
            .map(|l| l.buffer_with_style(style(REACH).line_cap(LineCap::Square)))
            .collect();
        if all.is_empty() {
            return solid;
        }
        all.push(solid);
        unary_union(&all)
    }

    /// Every edge of what closes off rooms.
    fn sides(&self) -> impl Iterator<Item = [Point; 2]> + '_ {
        let rings = self.obstacles.iter().flat_map(Obstacle::edges);
        let lines = self.lines.iter().flat_map(|l| l.windows(2));
        rings.chain(lines.map(|w| [w[0], w[1]]))
    }

    fn corners(&self) -> impl Iterator<Item = &Point> {
        self.obstacles.iter().flat_map(|o| &o.rings).flatten()
    }

    fn is_in_something(&self, at: Point) -> bool {
        self.obstacles.iter().any(|o| o.contains(at))
    }
}

impl Rooms {
    /// The room around a point. The margin around something is still part of a room.
    pub(crate) fn room(&self, at: Point, measured: AreaType) -> Found {
        match self.look(at, measured) {
            Found::Inside => {
                let beside = self.beside(at).map(|p| self.look(p, measured));
                beside.unwrap_or(Found::Inside)
            }
            found => found,
        }
    }

    fn look(&self, at: Point, measured: AreaType) -> Found {
        let closed = &self.closed;
        let here = geo::Point::from(pair(sub(at, self.origin)));
        let in_hole = |p: &Polygon| p.interiors().iter().any(|h| ring_contains(h, here));
        let covers = |p: &Polygon| ring_contains(p.exterior(), here) && !in_hole(p);
        if closed.iter().any(covers) {
            return Found::Inside;
        }
        let holes = closed.iter().flat_map(Polygon::interiors);
        let around = holes.filter(|h| ring_contains(h, here));
        let Some(edge) = around.min_by(|a, b| size(a).total_cmp(&size(b))) else {
            return Found::Open;
        };
        match self.restored(edge) {
            Some(room) if measured == AreaType::Usable => Found::Room(room),
            Some(room) => Found::Room(self.floor.built(&room)),
            None => Found::Open,
        }
    }

    /// A place in the open right beside a point, such as a corner of the room that was snapped to.
    fn beside(&self, at: Point) -> Option<Point> {
        let around = (0..8).map(|i| {
            let (sin, cos) = (f64::from(i) * FRAC_PI_4).sin_cos();
            add(at, scale([cos, sin], 2.0 * REACH))
        });
        let is_clear = |p: Point| {
            let far = |[a, b]: [Point; 2]| nearest_on_segment(p, a, b).1 > 1.2 * REACH;
            // Not on the other side of a thin wall or a line.
            let way = [add(at, scale(sub(p, at), 0.01)), p];
            let is_this_side = |side| segment_distance(way, side) > 0.0;
            self.floor.sides().all(|s| far(s) && is_this_side(s))
        };
        let mut open = around.filter(|p| !self.floor.is_in_something(*p) && is_clear(*p));
        open.next()
    }

    /// The room of which this is the edge, with what it lost to the margin.
    fn restored(&self, edge: &LineString) -> Option<Area> {
        let is_in = |p: &&Polygon| {
            let first = p.exterior().0.first();
            first.is_some_and(|c| ring_contains(edge, geo::Point::from(*c)))
        };
        let islands: Vec<Polygon> = self
            .closed
            .iter()
            .filter(is_in)
            .map(|p| Polygon::new(p.exterior().clone(), Vec::new()))
            .collect();
        // One island can stand in the open middle of another.
        let islands = unary_union(&islands);
        let holes = islands.iter().map(|p| p.exterior().clone()).collect();
        let room = Polygon::new(edge.clone(), holes).buffer_with_style(style(REACH));
        let largest = room
            .0
            .into_iter()
            .max_by(|a, b| size(a.exterior()).total_cmp(&size(b.exterior())))?;
        let corners = self.floor.corners();
        let corners = corners.chain(self.floor.lines.iter().flatten());
        let corners: Vec<Point> = corners.map(|p| sub(*p, self.origin)).collect();
        let near = |p: &Point| corners.iter().find(|c| distance(**c, *p) < SAME / 2.0);
        let ring = |l: &LineString| -> Ring {
            let points = l.coords().skip(1).map(|c| [c.x, c.y]);
            let exact = points.map(|p| add(near(&p).copied().unwrap_or(p), self.origin));
            let mut ring = exact.collect();
            area::tidy(&mut ring, 1.0);
            ring
        };
        let room = Area {
            boundary: ring(largest.exterior()),
            holes: largest.interiors().iter().map(ring).collect(),
        };
        (room.size() > SMALLEST).then_some(room)
    }
}

impl Floor {
    /// A room with the walls around it, up to their outer side.
    fn built(&self, room: &Area) -> Area {
        let origin = room.boundary[0];
        let pieces = self.pieces(&room.boundary);
        let near = |p: Point| pair(sub(p, origin));
        let mut parts = vec![filled(room.boundary.iter().map(|p| near(*p)).collect())];
        let mut add_part = |points: &[Point]| {
            parts.push(filled(points.iter().map(|p| near(*p)).collect()));
        };
        for (i, (edge, deep)) in pieces.iter().enumerate() {
            if *deep <= 0.0 {
                continue;
            }
            let out = outwards(*edge);
            let [a, b] = edge.map(|p| add(p, scale(out, *deep)));
            add_part(&[edge[0], edge[1], b, a]);
            let (next, next_deep) = &pieces[(i + 1) % pieces.len()];
            if *next_deep > 0.0
                && let Some(corner) = outer_corner(*edge, b, *next, *next_deep)
            {
                add_part(&[
                    edge[1],
                    b,
                    corner,
                    add(next[0], scale(outwards(*next), *next_deep)),
                ]);
            }
        }
        let all = unary_union(&parts);
        let largest = all
            .iter()
            .max_by(|a, b| size(a.exterior()).total_cmp(&size(b.exterior())));
        let Some(largest) = largest else {
            return room.clone();
        };
        let points = largest.exterior().coords().skip(1);
        let mut boundary: Ring = points.map(|c| add([c.x, c.y], origin)).collect();
        area::tidy(&mut boundary, 1.0);
        Area {
            boundary,
            holes: room.holes.clone(),
        }
    }

    /// The edge of a room in pieces that each have one thing behind them, with how deep that is.
    fn pieces(&self, ring: &Ring) -> Vec<([Point; 2], f64)> {
        // Anticlockwise, so that outside is to the right.
        let mut ring = ring.clone();
        if signed(&ring) < 0.0 {
            ring.reverse();
        }
        let mut pieces = Vec::new();
        for [a, b] in area::edges(&ring) {
            let mut at: Vec<f64> = self
                .corners()
                .map(|c| nearest_on_segment(*c, a, b))
                .filter(|(t, away)| *away < BEHIND && (1e-9..1.0 - 1e-9).contains(t))
                .map(|(t, _)| t)
                .collect();
            at.extend([0.0, 1.0]);
            at.sort_by(f64::total_cmp);
            at.dedup_by(|b, a| *b - *a < 1e-6);
            for ends in at.windows(2) {
                let piece = [ends[0], ends[1]].map(|t| add(a, scale(sub(b, a), t)));
                pieces.push((piece, self.depth(piece)));
            }
        }
        pieces
    }

    /// How far the outer side is behind a piece of the edge of a room. 0 where nothing is there.
    fn depth(&self, piece: [Point; 2]) -> f64 {
        let out = outwards(piece);
        let middle = scale(add(piece[0], piece[1]), 0.5);
        let mut deep = 0.0;
        for _ in 0..MOST_BEHIND {
            let mut near = [BEHIND, 2.0 * REACH].into_iter();
            let found = near.find_map(|gap| self.behind(middle, out, deep + gap));
            let Some((is_wall, next)) = found else {
                break;
            };
            deep = next;
            if is_wall {
                break;
            }
        }
        deep
    }

    /// What is this far from a point in a direction: whether it is a wall, and how far its other side
    /// is. A wall counts before a column in it. One that runs on in that direction does not count.
    fn behind(&self, from: Point, way: Point, far: f64) -> Option<(bool, f64)> {
        let at = add(from, scale(way, far));
        let here = self.obstacles.iter();
        let here = here.filter(|o| o.contains(at));
        let counted = here.filter_map(|o| match o.runs {
            Some(runs) if dot(runs, way).abs() > 0.7 => None,
            runs => Some((runs.is_some(), far + o.leaves(at, way))),
        });
        counted.min_by(|a, b| b.0.cmp(&a.0).then(a.1.total_cmp(&b.1)))
    }
}

impl Area {
    /// Its size, without its holes.
    pub fn size(&self) -> f64 {
        let holes: f64 = self.holes.iter().map(area::ring_area).sum();
        area::ring_area(&self.boundary) - holes
    }

    /// The length of all its edges, also those of its holes.
    pub fn edge_length(&self) -> f64 {
        self.rings().map(area::perimeter).sum()
    }
}

/// A click that has to be in a room.
pub(crate) fn refuse_inside() -> Error {
    Error::new("That point is in a wall or a column. Click inside a room.")
}

fn style(by: f64) -> BufferStyle<f64> {
    BufferStyle::new(by).line_join(LineJoin::Miter(SHARPEST))
}

fn pair(p: Point) -> (f64, f64) {
    (p[0], p[1])
}

/// The area in a ring. Joining areas only works when all of them go round the same way.
fn filled(ring: LineString) -> Polygon {
    Polygon::new(ring, Vec::new()).orient(Direction::Default)
}

fn ring_contains(ring: &LineString, p: geo::Point) -> bool {
    Polygon::new(ring.clone(), Vec::new()).contains(&p)
}

fn size(ring: &LineString) -> f64 {
    use geo::Area as _;
    Polygon::new(ring.clone(), Vec::new()).unsigned_area()
}

/// Twice the area of a ring, positive when it goes round anticlockwise.
fn signed(ring: &Ring) -> f64 {
    let Some(&o) = ring.first() else {
        return 0.0;
    };
    let cross = |[a, b]: [Point; 2]| crate::plan::cross(sub(a, o), sub(b, o));
    area::edges(ring).map(cross).sum()
}

/// To the right of an edge.
fn outwards([a, b]: [Point; 2]) -> Point {
    scale(left_of(unit(sub(b, a)).unwrap_or([0.0, 0.0])), -1.0)
}

/// Where the outer sides of two edges meet around a corner of a room that points outwards.
fn outer_corner(edge: [Point; 2], end: Point, next: [Point; 2], deep: f64) -> Option<Point> {
    let [before, after] = [edge, next].map(|e| unit(sub(e[1], e[0])).unwrap_or([1.0, 0.0]));
    if crate::plan::cross(before, after) < 1e-3 {
        return None;
    }
    let start = add(next[0], scale(outwards(next), deep));
    let (far, _) = crossing(end, before, start, after)?;
    Some(add(end, scale(before, far)))
}
