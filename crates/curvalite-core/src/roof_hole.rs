//! A door, window or opening that lies in a roof and cuts it. It uses what a hole in a slab does (`slab_hole`): the roof is not
//! changed, the holes of the objects in it are taken off when it is built, and the object follows its roof.
//!
//! The object lies in the slope: its width runs along its direction, which is level, and its height up the slope, to the left of
//! the direction. A hole is a vertical prism, so what is cut is the footprint of the hole in plan, only on the plane of the roof
//! that the object lies on.

use std::sync::Arc;

use crate::area::{self, Area, Ring};
use crate::door::{Horizontal, RoofHost, Vertical};
use crate::hole::{self, FromCurve};
use crate::hosting::middle_along;
use crate::model::{Door, DoorKind, Id, Model};
use crate::opo::DoorShape;
use crate::plan::{Point, add, dot, left_of, scale as times, sub, unit};
use crate::preview::Line;
use crate::rebuild::Frame;
use crate::roof::{RidgeAlong, Roof, RoofForm};
use crate::slab::SlabAlignment;
use crate::styles;

/// How far from the surface of a roof a curve or a click may be to lie in it: a millimetre.
const NEAR: f64 = 1e-3;

/// A plane of a roof: where it is, which way it rises, and where it is the plane that a point is on.
#[derive(Debug, Clone)]
pub(crate) struct Slope {
    /// The height of the top of the roof at the point.
    pub z: f64,
    /// The level direction in which it rises, as a unit vector in plan.
    pub up: Point,
    /// How steep it is: the rise over the run.
    pub tan: f64,
    /// The part of the roof that this plane covers, in the frame of the roof: every `n · p <= k`.
    region: Vec<([f64; 2], f64)>,
}

impl Slope {
    /// The cosine of its angle: how much shorter a length up the slope is in plan.
    pub(crate) fn cos(&self) -> f64 {
        1.0 / self.tan.hypot(1.0)
    }

    /// The sine of its angle.
    pub(crate) fn sin(&self) -> f64 {
        self.tan * self.cos()
    }
}

/// The planes of one roof, in its frame: its first corner is the origin and x runs along its first edge.
struct Planes {
    origin: Point,
    x: Point,
    y: Point,
    low: [f64; 2],
    high: [f64; 2],
    faces: Vec<Face>,
    /// Whether a point is on the face whose outline holds it (a roof with a slope for each edge), rather than on the nearest plane.
    contained: bool,
    /// The courtyards of the roof, in the same frame: no roof lies in them.
    courtyards: Vec<Ring>,
}

/// One plane of a roof: the direction it rises in, where its eave is along that direction, how steep it is, the height of its eave,
/// and the part of the roof that it covers.
struct Face {
    up: [f64; 2],
    eave: f64,
    tan: f64,
    base: f64,
    region: Vec<([f64; 2], f64)>,
}

impl Planes {
    fn new(roof: &Roof) -> Option<Planes> {
        // A flat cut-off has a top that is not one of these planes, so nothing is placed on it yet.
        if roof.settings.cut_height > 0.0 || roof.settings.ridge_offset != 0.0 {
            return None;
        }
        if roof.settings.form == RoofForm::ByEdge {
            return Planes::by_edge(roof);
        }
        // Nothing lies in a roof over an L yet: its slopes are worked out here for a rectangle only.
        if roof.is_composite() || roof.area.boundary.len() != 4 {
            return None;
        }
        let (x, y) = (roof.direction(), left_of(roof.direction()));
        let origin = *roof.area.boundary.first()?;
        let local = roof.local_ring();
        let ends = |i: usize| {
            let v = local.iter().map(|p| p[i]);
            (
                v.clone().fold(f64::INFINITY, f64::min),
                v.fold(f64::NEG_INFINITY, f64::max),
            )
        };
        let ((x0, x1), (y0, y1)) = (ends(0), ends(1));
        let (width, depth) = (x1 - x0, y1 - y0);
        let s = &roof.settings;
        let (list, run) = match s.form {
            RoofForm::Shed => {
                let turn = s.rise_direction.to_radians();
                let up = [turn.cos(), turn.sin()];
                let at = |p: [f64; 2]| up[0] * p[0] + up[1] * p[1];
                let low = local.iter().map(|p| at(*p)).fold(f64::INFINITY, f64::min);
                let high = local
                    .iter()
                    .map(|p| at(*p))
                    .fold(f64::NEG_INFINITY, f64::max);
                (vec![(up, low)], high - low)
            }
            RoofForm::Gable => {
                let along_x = match s.ridge_along {
                    RidgeAlong::Longer => width >= depth,
                    RidgeAlong::FirstEdge => true,
                    RidgeAlong::Across => false,
                };
                if along_x {
                    (vec![([0.0, 1.0], y0), ([0.0, -1.0], -y1)], depth / 2.0)
                } else {
                    (vec![([1.0, 0.0], x0), ([-1.0, 0.0], -x1)], width / 2.0)
                }
            }
            RoofForm::Hip => (
                vec![
                    ([0.0, 1.0], y0),
                    ([0.0, -1.0], -y1),
                    ([1.0, 0.0], x0),
                    ([-1.0, 0.0], -x1),
                ],
                width.min(depth) / 2.0,
            ),
            // The slopes of a roof with a slope for each edge are not the planes of a rectangle, so none are given.
            RoofForm::ByEdge => return None,
        };
        let tan = match s.height {
            Some(h) if run > 0.0 => h / run,
            _ => s.slope.to_radians().tan(),
        };
        // The top of the roof is above the reference by what the alignment leaves under it.
        let up = roof.thickness() * tan.hypot(1.0);
        let base = s.elevation
            + match s.alignment {
                SlabAlignment::Top => 0.0,
                SlabAlignment::Centre => up / 2.0,
                SlabAlignment::Bottom => up,
            };
        let (low, high) = ([x0, y0], [x1, y1]);
        let faces = (0..list.len())
            .map(|i| {
                let (up, eave) = list[i];
                let mut region = vec![
                    ([-1.0, 0.0], -low[0]),
                    ([1.0, 0.0], high[0]),
                    ([0.0, -1.0], -low[1]),
                    ([0.0, 1.0], high[1]),
                ];
                for (_, (other, other_eave)) in list.iter().enumerate().filter(|(j, _)| *j != i) {
                    region.push(([up[0] - other[0], up[1] - other[1]], eave - *other_eave));
                }
                Face {
                    up,
                    eave,
                    tan,
                    base,
                    region,
                }
            })
            .collect();
        Some(Planes {
            origin,
            x,
            y,
            low,
            high,
            faces,
            contained: false,
            courtyards: roof.local_holes(),
        })
    }

    /// The planes of a roof with a slope for each edge: the engine's slopes, each over its own outline. A point is on the
    /// slope whose outline holds it, so a window near a hip stays on the slope it was put on.
    fn by_edge(roof: &Roof) -> Option<Planes> {
        // The engine's slopes are for the outline alone, so a courtyard is left out of them here: `at` and `footprint` leave it out.
        let slopes = crate::roof_faces::of(roof).ok()?;
        let (x, y) = (roof.direction(), left_of(roof.direction()));
        let origin = *roof.area.boundary.first()?;
        let local = roof.local_ring();
        let ends = |i: usize| {
            let v = local.iter().map(|p| p[i]);
            (
                v.clone().fold(f64::INFINITY, f64::min),
                v.fold(f64::NEG_INFINITY, f64::max),
            )
        };
        let ((x0, x1), (y0, y1)) = (ends(0), ends(1));
        let mut planes = Planes {
            origin,
            x,
            y,
            low: [x0, y0],
            high: [x1, y1],
            faces: Vec::new(),
            contained: true,
            courtyards: roof.local_holes(),
        };
        let s = &roof.settings;
        let mut faces = Vec::new();
        for slope in &slopes {
            let n = slope.normal;
            // The engine's plane rises up its normal's level part, and its eave is the edge that the slope comes from.
            let uphill = unit([-n[0], -n[1]])?;
            let up = [dot(uphill, x), dot(uphill, y)];
            let eave_corner = planes.local(*roof.area.boundary.get(slope.edge - 1)?);
            let eave = up[0] * eave_corner[0] + up[1] * eave_corner[1];
            let tan = n[0].hypot(n[1]) / n[2];
            let thick = roof.thickness() * tan.hypot(1.0);
            let base = s.elevation
                + match s.alignment {
                    SlabAlignment::Top => 0.0,
                    SlabAlignment::Centre => thick / 2.0,
                    SlabAlignment::Bottom => thick,
                };
            let outline: Vec<[f64; 2]> = slope.outline.iter().map(|p| planes.local(*p)).collect();
            let mut region = Vec::new();
            for i in 0..outline.len() {
                let (a, b) = (outline[i], outline[(i + 1) % outline.len()]);
                // Outside of a counter-clockwise outline lies to the right of each of its sides.
                let Some(out) = unit([b[1] - a[1], a[0] - b[0]]) else {
                    continue;
                };
                region.push((out, out[0] * a[0] + out[1] * a[1]));
            }
            faces.push(Face {
                up,
                eave,
                tan,
                base,
                region,
            });
        }
        planes.faces = faces;
        Some(planes)
    }

    fn local(&self, p: Point) -> [f64; 2] {
        let d = sub(p, self.origin);
        [dot(d, self.x), dot(d, self.y)]
    }

    fn world(&self, l: [f64; 2]) -> Point {
        add(self.origin, add(times(self.x, l[0]), times(self.y, l[1])))
    }

    /// The plane that a point of the plan is on, with a margin for the edges.
    fn at(&self, p: Point, margin: f64) -> Option<Slope> {
        let l = self.local(p);
        if (0..2).any(|i| l[i] < self.low[i] - margin || l[i] > self.high[i] + margin) {
            return None;
        }
        // A courtyard is cut through the roof, so there is no roof in it to put anything on.
        if self.courtyards.iter().any(|c| area::contains(c, l)) {
            return None;
        }
        let distance = |f: &Face| f.up[0] * l[0] + f.up[1] * l[1] - f.eave;
        // How far a point is outside a face: the most that it breaks one of the sides of its outline.
        let outside = |f: &Face| {
            f.region
                .iter()
                .map(|(n, k)| n[0] * l[0] + n[1] * l[1] - k)
                .fold(f64::NEG_INFINITY, f64::max)
        };
        let face = if self.contained {
            self.faces
                .iter()
                .min_by(|a, b| outside(a).total_cmp(&outside(b)))?
        } else {
            self.faces
                .iter()
                .min_by(|a, b| distance(a).total_cmp(&distance(b)))?
        };
        let direction = add(times(self.x, face.up[0]), times(self.y, face.up[1]));
        Some(Slope {
            z: face.base + face.tan * distance(face).max(0.0),
            up: unit(direction)?,
            tan: face.tan,
            region: face.region.clone(),
        })
    }
}

/// The plane of a roof that a point of the plan is on.
pub(crate) fn slope_at(roof: &Roof, p: Point) -> Option<Slope> {
    Planes::new(roof)?.at(p, 1e-9 * roof.scale)
}

/// The top surface of a roof, to put outlines of its openings on it.
pub(crate) struct Top {
    planes: Planes,
    margin: f64,
}

/// The top surface of a roof, or `None` for a roof that has no planes to read.
pub(crate) fn top_of(roof: &Roof) -> Option<Top> {
    Some(Top {
        planes: Planes::new(roof)?,
        margin: 1e-9 * roof.scale,
    })
}

impl Top {
    fn slope(&self, p: Point) -> Option<Slope> {
        self.planes.at(p, self.margin)
    }
}

/// The same outline, lifted onto the top of the roof at each point of the plan, and cut into pieces where the outline crosses a
/// ridge or a hip, so that it bends there. `None` when a point of it is not on the roof.
pub(crate) fn lift_onto(top: &Top, line: &[[f64; 3]]) -> Option<Vec<[f64; 3]>> {
    lift_with(line, &|p| top.slope(p))
}

/// The lift of `lift_onto`, for any surface that gives the slope under a point of the plan.
pub(crate) fn lift_with(
    line: &[[f64; 3]],
    surface: &dyn Fn(Point) -> Option<Slope>,
) -> Option<Vec<[f64; 3]>> {
    const STEPS: usize = 16;
    const SAME: f64 = 1e-9;
    let same = |a: &Slope, b: &Slope| {
        (a.tan - b.tan).abs() <= SAME
            && (a.up[0] - b.up[0]).abs() <= SAME
            && (a.up[1] - b.up[1]).abs() <= SAME
    };
    let at =
        |a: [f64; 3], b: [f64; 3], t: f64| [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t];
    let mut out = Vec::new();
    let n = line.len();
    for i in 0..n {
        let (a, b) = (line[i], line[(i + 1) % n]);
        let first = surface(at(a, b, 0.0))?;
        out.push([a[0], a[1], first.z]);
        // Along the piece, a fold is where the plane under the outline changes: find it by bisection between samples.
        let mut lo = 0.0;
        let mut plane = first;
        for k in 1..=STEPS {
            let t = k as f64 / STEPS as f64;
            let here = surface(at(a, b, t))?;
            if !same(&plane, &here) {
                let (mut low, mut high) = (lo, t);
                for _ in 0..60 {
                    let mid = (low + high) / 2.0;
                    if same(&plane, &surface(at(a, b, mid))?) {
                        low = mid;
                    } else {
                        high = mid;
                    }
                }
                let fold = surface(at(a, b, high))?;
                out.push([at(a, b, high)[0], at(a, b, high)[1], fold.z]);
                plane = fold;
                lo = high;
            }
            if k == STEPS {
                break;
            }
        }
    }
    Some(out)
}

/// The surface that carries an object: the plane of its roof at its base, or its slab, which is a slope that does not rise, with
/// the height of the object running to the left of its direction.
pub(crate) fn slope_of(model: &Model, door: &Door) -> Option<Slope> {
    if door.slab.is_some() {
        return Some(Slope {
            z: door.point[2],
            up: left_of(door.direction),
            tan: 0.0,
            region: Vec::new(),
        });
    }
    let roof = model.roofs.get(&door.roof.as_ref()?.roof)?;
    slope_at(roof, door.place())
}

/// How a length up the slope is in plan, for the roof of an object: 1 when it has none.
pub(crate) fn plan_factor(model: &Model, door: &Door) -> f64 {
    slope_of(model, door).map_or(1.0, |s| s.cos())
}

/// The corners of the holes of an object in the plan, cut to the plane that it lies on and to the courtyards of its roof. A hole is a
/// vertical prism through each. Pieces come out apart when a courtyard cuts the object in two.
fn footprint(model: &Model, door: &Door) -> Vec<Vec<Point>> {
    let Some(roof) = door.roof.as_ref().and_then(|h| model.roofs.get(&h.roof)) else {
        return Vec::new();
    };
    let Some(planes) = Planes::new(roof) else {
        return Vec::new();
    };
    let Some(slope) = planes.at(door.place(), 1e-9 * roof.scale) else {
        return Vec::new();
    };
    let (width, height) = door.size();
    let shape = door.outline().unwrap_or_else(|| {
        vec![
            [-width / 2.0, 0.0],
            [width / 2.0, 0.0],
            [width / 2.0, height],
            [-width / 2.0, height],
        ]
    });
    let (along, up) = (door.direction, left_of(door.direction));
    let raw = shape.iter().map(|p| {
        let at = add(
            door.place(),
            add(times(along, p[0]), times(up, p[1] * slope.cos())),
        );
        planes.local(at)
    });
    let mut polygon: Vec<[f64; 2]> = raw.collect();
    for (n, k) in &slope.region {
        polygon = clip(&polygon, *n, *k);
    }
    if polygon.len() < 3 {
        return Vec::new();
    }
    // The courtyards are taken out of what is left. A courtyard lying wholly inside the object would leave a hole in it, which is
    // not kept: only the outer boundaries of the pieces are cut.
    let whole = vec![Area {
        boundary: polygon,
        holes: Vec::new(),
    }];
    let courtyards: Vec<Area> = planes
        .courtyards
        .iter()
        .map(|c| Area {
            boundary: c.clone(),
            holes: Vec::new(),
        })
        .collect();
    area::minus(&whole, &courtyards, roof.scale)
        .pieces
        .into_iter()
        .filter(|piece| piece.boundary.len() >= 3)
        .map(|piece| {
            piece
                .boundary
                .into_iter()
                .map(|l| planes.world(l))
                .collect()
        })
        .collect()
}

/// What is left of a polygon on the side `n · p <= k`.
fn clip(polygon: &[[f64; 2]], n: [f64; 2], k: f64) -> Vec<[f64; 2]> {
    let side = |p: [f64; 2]| n[0] * p[0] + n[1] * p[1] - k;
    let mut out = Vec::new();
    for (i, a) in polygon.iter().enumerate() {
        let b = polygon[(i + 1) % polygon.len()];
        let (sa, sb) = (side(*a), side(b));
        if sa <= 0.0 {
            out.push(*a);
        }
        if (sa < 0.0 && sb > 0.0) || (sa > 0.0 && sb < 0.0) {
            let t = sa / (sa - sb);
            out.push([a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]);
        }
    }
    out
}

/// The area in plan of the hole of an object in a roof, and how much of it is on the plane that the object lies on.
pub(crate) fn areas(model: &Model, door: &Door) -> (f64, f64) {
    let (width, height) = door.size();
    let cos = slope_of(model, door).map_or(1.0, |s| s.cos());
    let whole = door
        .outline()
        .map_or(width * height, |ring| area::ring_area(&ring).abs());
    let cut: f64 = footprint(model, door)
        .iter()
        .map(|ring| area::ring_area(ring).abs())
        .sum();
    (whole * cos, cut)
}

/// The holes of the objects in a roof, in the frame of the roof, in the units of the model.
pub(crate) fn holes_in(model: &Model, roof: &Roof) -> Vec<Ring> {
    let Some(planes) = Planes::new(roof) else {
        return Vec::new();
    };
    let hosted = model
        .doors
        .values()
        .filter(|d| d.roof.as_ref().is_some_and(|h| h.roof == roof.id));
    let rings = hosted.flat_map(|d| footprint(model, d));
    let local = rings.map(|ring| ring.into_iter().map(|p| planes.local(p)).collect());
    area::merged(local.collect())
}

/// Whether the style of this kind goes into roofs.
fn style_goes_into_roofs(model: &Model, kind: DoorKind, style: &str) -> bool {
    match kind {
        DoorKind::Door => styles::find(&model.door_styles, style).is_ok_and(|s| s.goes_into.roofs),
        DoorKind::Opening => {
            styles::find(&model.opening_styles, style).is_ok_and(|s| s.goes_into.roofs)
        }
        DoorKind::Window => {
            styles::find(&model.window_styles, style).is_ok_and(|s| s.goes_into.roofs)
        }
    }
}

/// A closed curve that lies in the slope of a roof, as a window, door or opening of a style that goes into roofs makes it: its width
/// is level, and its height is measured up the slope. `None` when the curve is not in a roof.
pub(crate) fn from_curve(
    model: &Model,
    kind: DoorKind,
    style: &str,
    corners: &[[f64; 3]],
) -> Option<(FromCurve, Id)> {
    if !style_goes_into_roofs(model, kind, style) || corners.len() < 3 {
        return None;
    }
    let flat: Vec<Point> = corners.iter().map(|c| [c[0], c[1]]).collect();
    let middle = [
        flat.iter().map(|p| p[0]).sum::<f64>() / flat.len() as f64,
        flat.iter().map(|p| p[1]).sum::<f64>() / flat.len() as f64,
    ];
    for roof in model.roofs.values() {
        let Some(planes) = Planes::new(roof) else {
            continue;
        };
        let near = NEAR * roof.scale;
        let on_surface = corners.iter().all(|c| {
            planes
                .at([c[0], c[1]], near)
                .is_some_and(|s| (s.z - c[2]).abs() <= near)
        });
        let Some(slope) = planes.at(middle, near).filter(|_| on_surface) else {
            continue;
        };
        let way = [slope.up[1], -slope.up[0]];
        let slope_point = |p: &Point| [dot(*p, way), dot(*p, slope.up) / slope.cos()];
        let points: Vec<Point> = flat.iter().map(slope_point).collect();
        let shape = hole::normalised(&points).ok()?;
        let (low, high) =
            points
                .iter()
                .fold(([f64::INFINITY; 2], [f64::NEG_INFINITY; 2]), |(l, h), p| {
                    (
                        [l[0].min(p[0]), l[1].min(p[1])],
                        [h[0].max(p[0]), h[1].max(p[1])],
                    )
                });
        let at = add(
            times(way, (low[0] + high[0]) / 2.0),
            times(slope.up, low[1] * slope.cos()),
        );
        let z = planes.at(at, near).map_or(slope.z, |s| s.z);
        return Some((
            FromCurve {
                at: [at[0], at[1], z],
                direction: way,
                shape,
                upright: false,
            },
            roof.id,
        ));
    }
    None
}

/// Put something that was just made into the roof that it is on, when its style goes into roofs and no wall has it. The point is its
/// base in the slope, as a click gives it; it is turned so that its height runs up the slope.
pub(crate) fn lay(model: &Model, door: &mut Door) {
    if door.host.is_some() || door.slab.is_some() || door.roof.is_some() || !door.goes_into_roofs()
    {
        return;
    }
    for roof in model.roofs.values() {
        let Some(slope) = slope_at(roof, door.place()) else {
            continue;
        };
        if (slope.z - door.point[2]).abs() > NEAR * roof.scale {
            continue;
        }
        centred(door);
        stand(door, &slope);
        door.roof = Some(RoofHost { roof: roof.id });
        return;
    }
}

/// Move the point of an object to the middle of its width, where its alignment has it elsewhere.
pub(crate) fn centred(door: &mut Door) {
    let at = add(door.place(), times(door.direction, middle_along(door)));
    door.point = [at[0], at[1], door.point[2]];
    door.settings.horizontal_alignment = Horizontal::Centre;
}

/// Make a door lie in a slope: its height runs up the slope, and it stands on the roof.
pub(crate) fn stand(door: &mut Door, slope: &Slope) {
    let way = [slope.up[1], -slope.up[0]];
    door.direction = way;
    door.point[2] = slope.z;
    door.settings.elevation = 0.0;
    // The point is the base on the roof, whatever the style says about measuring the height from the top.
    door.settings.vertical_alignment = Vertical::Bottom;
    door.settings.horizontal_alignment = Horizontal::Centre;
}

/// Keep the objects in roofs right after an edit: one follows its roof, one that was moved onto another roof is in that one, and one
/// that is on none stands free where it is.
pub(crate) fn settle(model: &mut Model) {
    let hosted: Vec<Id> = model
        .doors
        .values()
        .filter(|d| d.roof.is_some())
        .map(|d| d.id)
        .collect();
    for id in hosted {
        let door = &model.doors[&id];
        let now = door
            .roof
            .as_ref()
            .and_then(|h| model.roofs.get(&h.roof))
            .and_then(|r| slope_at(r, door.place()).map(|s| (r.id, s)))
            .or_else(|| {
                model.roofs.values().find_map(|r| {
                    let s = slope_at(r, door.place())?;
                    ((s.z - door.point[2]).abs() <= NEAR * r.scale).then_some((r.id, s))
                })
            });
        let door = model.doors.get_mut(&id).expect("it was listed");
        match now {
            Some((roof, slope)) => {
                door.roof = Some(RoofHost { roof });
                stand(door, &slope);
            }
            None => door.roof = None,
        }
    }
}

/// The axes of what lies in a slope, in the model: x along its direction, z up the slope, y into the roof.
pub(crate) fn axes(door: &Door, slope: &Slope) -> [[f64; 3]; 2] {
    let x = [door.direction[0], door.direction[1], 0.0];
    let (s, c) = (slope.sin(), slope.cos());
    // y = z × x, where z = (c·left, s)
    let y = [-s * door.direction[1], s * door.direction[0], -c];
    [x, y]
}

/// Where what lies in a slope stands: on the top of the roof at its base, or in the middle of the roof's thickness.
pub(crate) fn frame(
    model: &Model,
    door: &Door,
    thickness: Option<f64>,
    aside: f64,
) -> Option<Frame> {
    let slope = slope_of(model, door)?;
    let axes = axes(door, &slope);
    let (s, c) = (slope.sin(), slope.cos());
    // The outward normal of the roof.
    let normal = [s * door.direction[1], -s * door.direction[0], c];
    let into = thickness.map_or(0.0, |t| t / 2.0);
    let shift = |i: usize| door.point[i] - normal[i] * into + axes[1][i] * aside;
    Some(Frame {
        origin: [shift(0), shift(1), shift(2)],
        x_axis: door.direction,
        axes: Some(axes),
    })
}

/// The shape of an opening in a roof for the lines that are drawn: only its edge, in the slope.
pub(crate) fn built(door: &Door) -> Arc<DoorShape> {
    let size = door.scale;
    let (width, height) = door.size();
    let shape = door.outline().unwrap_or_else(|| {
        vec![
            [-width / 2.0, 0.0],
            [width / 2.0, 0.0],
            [width / 2.0, height],
            [-width / 2.0, height],
        ]
    });
    let mut line: Line = shape
        .iter()
        .map(|p| [p[0] / size, 0.0, p[1] / size])
        .collect();
    if let Some(first) = line.first().copied() {
        line.push(first);
    }
    Arc::new(DoorShape {
        outline: vec![line],
        ..DoorShape::default()
    })
}

/// The `plan_factor` of everything that lies in a roof, taken before the roofs are moved.
pub(crate) fn plan_factors(model: &Model) -> std::collections::BTreeMap<Id, f64> {
    let hosted = model.doors.values().filter(|d| d.roof.is_some());
    hosted.map(|d| (d.id, plan_factor(model, d))).collect()
}

#[cfg(test)]
mod fold_tests {
    use super::*;

    /// A roof of two planes that meet along x = 5: it rises by `t` for each metre from the eave at x = 0, and falls to the eave at x = 10.
    fn ridge_roof(t: f64) -> impl Fn(Point) -> Option<Slope> {
        move |p: Point| {
            let x = p[0];
            if !(0.0..=10.0).contains(&x) {
                return None;
            }
            let rising = x <= 5.0;
            let d = if rising { x } else { 10.0 - x };
            Some(Slope {
                z: d * t,
                up: if rising { [1.0, 0.0] } else { [-1.0, 0.0] },
                tan: t,
                region: Vec::new(),
            })
        }
    }

    /// An outline of a square across the ridge bends where it crosses it, and every point of it lies on the roof.
    #[test]
    fn an_outline_across_a_ridge_bends_on_the_roof() {
        let t = 0.5;
        let square = [
            [4.0, 0.0, -9.0],
            [6.0, 0.0, -9.0],
            [6.0, 1.0, -9.0],
            [4.0, 1.0, -9.0],
        ];
        let lifted = lift_with(&square, &ridge_roof(t)).expect("every point is on the roof");
        for p in &lifted {
            let d = if p[0] <= 5.0 { p[0] } else { 10.0 - p[0] };
            assert!((p[2] - d * t).abs() < 1e-9, "{p:?} is not on the roof");
        }
        assert!(
            lifted
                .iter()
                .any(|p| (p[0] - 5.0).abs() < 1e-6 && (p[2] - 2.5).abs() < 1e-6),
            "the bend at the ridge is missing: {lifted:?}"
        );
    }
}
