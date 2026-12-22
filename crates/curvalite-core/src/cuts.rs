//! Walls and slabs cut each other (docs/behaviour/27): where two share space, one keeps it and
//! the other loses it, layer by layer. OPO works it out when the walls and the slabs that touch
//! are given to it together; this gives them and takes the layers back.

use std::collections::BTreeSet;
use std::hash::{DefaultHasher, Hash, Hasher};
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::sync::atomic::{AtomicUsize, Ordering};
use std::sync::{Mutex, PoisonError, mpsc};
use std::thread;
use std::time::Duration;

use opo_engine::{Body, Loop, Part, Scene, build_scene_with_joins};
use opo_model::Lod;
use opo_recipe::cuts::{CutLayer, Element, Kind, Layer, cut};
use opo_recipe::exact::Profile;
use opo_recipe::{Area as _, BooleanOps, LineString, MultiPolygon, Plane, Polygon};

use crate::area::Area;
use crate::attributes::layer_part;
use crate::layer_solids::together;
use crate::meetings::arrange;
use crate::opo::{Engine, WallPlan, slab_material, wall_material};
use crate::slab::SlabAlignment;
use crate::styles::LayerKind;
use crate::tidy::tidy;
use crate::{Error, Result};

/// A slab as the walls near it see it: in their frame, with its height above that frame.
#[derive(Debug, Clone, PartialEq)]
pub struct SlabCut {
    /// The boundary and holes of each piece.
    pub pieces: Vec<Area>,
    /// Its layers, from top to bottom.
    pub layers: Vec<(f64, LayerKind)>,
    /// Which part of it is at its height.
    pub alignment: SlabAlignment,
    /// How far above the frame that part is.
    pub elevation: f64,
    /// When it was made: slabs with the same number, or none, keep each other whole.
    pub order: u64,
}

/// What is left of an object after the cuts: its solid, and a solid for each layer.
pub struct Cut {
    /// The solid.
    pub solid: Body,
    /// The layers, in the order of the style. A layer of which nothing is left has none.
    pub parts: Vec<Part>,
}

impl Engine {
    /// These walls joined as OPO joins them, and where the wall that was asked for is among them.
    fn joined(&self, walls: &[WallPlan], which: usize) -> Result<(Vec<WallPlan>, usize, Scene)> {
        let mut meet = arrange(walls, which);
        // What a slab takes from a layer does not depend on how the layer wraps round an end.
        meet.walls.iter_mut().for_each(|w| w.wraps.clear());
        let evaluated = meet
            .walls
            .iter()
            .map(|w| self.evaluate_wall(w))
            .collect::<Result<Vec<_>>>()?;
        let scene = build_scene_with_joins(
            &evaluated.iter().collect::<Vec<_>>(),
            &[],
            Lod::High,
            &meet.overrides,
        )?;
        Ok((meet.walls, meet.which, scene))
    }

    /// The layers of one piece of a slab: what each takes up, and its solid as OPO makes it.
    fn slab_piece(&self, slab: &SlabCut, piece: &Area) -> Result<(Element, Vec<Part>)> {
        let made =
            self.evaluate_slab_piece(slab.alignment, &slab.layers, slab.elevation, piece)?;
        let parts = made.model(Lod::Medium).or_else(|_| made.model(Lod::High))?;
        let kinds: Vec<LayerKind> = slab.layers.iter().map(|l| l.1).collect();
        let cores = cores(&kinds);
        let layers = parts
            .iter()
            .enumerate()
            .map(|(i, part)| {
                let (region, bottom, top) =
                    prism(&part.body).ok_or_else(|| Error::new("The slab is not flat."))?;
                Ok(Layer {
                    region,
                    bottom,
                    top,
                    core: parts.len() != cores.len() || cores[i],
                    solid: None,
                })
            })
            .collect::<Result<Vec<_>>>()?;
        let element = Element {
            kind: Kind::Slab,
            layers,
        };
        Ok((element, parts))
    }

    /// One wall after the slabs have taken their space from it, or nothing if they took none.
    ///
    /// OPO can cut a whole scene, but then it also joins the outlines of every part of every layer for a
    /// drawing that nothing here asks for, and its polygon library can go on with that for ever
    /// (target/opo-missing-panic.md). So OPO joins the walls, and only what is asked for is cut.
    pub(crate) fn wall_cut(
        &self,
        walls: &[WallPlan],
        which: usize,
        slabs: &[SlabCut],
    ) -> Result<Option<Cut>> {
        caught(|| {
            let (walls, which, scene) = self.joined(walls, which)?;
            let (Some(made), Some(plan)) = (scene.walls.into_iter().nth(which), walls.get(which))
            else {
                return Ok(None);
            };
            let mut all = vec![wall_element(&made.layers, plan)];
            for slab in slabs {
                for piece in &slab.pieces {
                    all.push(self.slab_piece(slab, piece)?.0);
                }
            }
            let (all, result, minus) = cut_in_time(all, whole_slabs(1, slabs), |all, result| {
                let layers = all[0].layers.iter().zip(&result[0]);
                layers.flat_map(|(layer, c)| lost(layer, c)).collect()
            })?;
            let layers = &all[0].layers;
            let left: f64 = result[0].iter().map(|c| c.volume).sum();
            if layers.is_empty() || left > layers.iter().map(volume).sum::<f64>() - TOLERANCE {
                return Ok(None);
            }
            // OPO's layers go from the left of the wall, and a style's from its right.
            let count = layers.len();
            let mut parts = Vec::new();
            for (i, c) in result[0].iter().enumerate() {
                let body = solid(c);
                if is_nothing(&body) {
                    continue;
                }
                let kind = plan.layers.get(i).map_or(LayerKind::Core, |l| l.1);
                parts.push(Part {
                    body: tidy(body),
                    material: Some(wall_material(kind).into()),
                    part: Some(layer_part(count - 1 - i)),
                    category: None,
                });
            }
            parts.reverse();
            let mut body = made.body;
            if !minus.is_empty() {
                body = Body::Difference {
                    from: Box::new(body),
                    minus,
                };
            }
            Ok(Some(Cut {
                solid: tidy(body),
                parts,
            }))
        })
    }

    /// One slab (the `own` of these) after the walls and the other slabs have taken their space
    /// from it, or nothing if they took none.
    pub(crate) fn slab_cut(
        &self,
        walls: &[WallPlan],
        slabs: &[SlabCut],
        own: usize,
        plain: &Body,
    ) -> Result<Option<Cut>> {
        caught(|| {
            let (walls, _, scene) = self.joined(walls, 0)?;
            // Only the core of a wall takes space from a slab.
            let mut all: Vec<Element> = scene
                .walls
                .iter()
                .zip(&walls)
                .map(|(made, plan)| {
                    let mut wall = wall_element(&made.layers, plan);
                    wall.layers.retain(|l| l.core);
                    wall
                })
                .collect();
            let before: usize = slabs[..own].iter().map(|s| s.pieces.len()).sum();
            let first = all.len() + before;
            let mut originals = Vec::new();
            for (k, slab) in slabs.iter().enumerate() {
                for piece in &slab.pieces {
                    let (element, parts) = self.slab_piece(slab, piece)?;
                    all.push(element);
                    if k == own {
                        originals.push(parts);
                    }
                }
            }
            let whole = whole_slabs(walls.len(), slabs);
            let (all, result, _) = cut_in_time(all, whole, |_, _| Vec::new())?;
            let mine = &result[first..first + originals.len()];
            let left: f64 = mine.iter().flatten().map(|l| l.volume).sum();
            if left > plain.volume() - TOLERANCE {
                return Ok(None);
            }
            let kinds = &slabs[own].layers;
            let mut parts = Vec::new();
            let mut solids = Vec::new();
            for ((element, cuts), original) in all[first..].iter().zip(mine).zip(originals) {
                let mut of = Vec::new();
                let layers = element.layers.iter().zip(cuts).zip(original);
                for (i, ((layer, c), part)) in layers.enumerate() {
                    // A layer that lost nothing keeps its exact solid.
                    let uncut = c.pieces.len() == 1
                        && (c.volume - volume(layer)).abs() <= 1e-12 * c.volume.abs().max(1.0);
                    let body = if uncut { part.body } else { solid(c) };
                    if c.volume > 0.0 {
                        of.push(body.clone());
                    }
                    if is_nothing(&body) {
                        continue;
                    }
                    let kind = kinds.get(i).map_or(LayerKind::Core, |l| l.1);
                    parts.push(Part {
                        body: tidy(body),
                        material: Some(slab_material(kind).into()),
                        part: Some(layer_part(i)),
                        category: None,
                    });
                }
                solids.push(tidy(Body::Union { of }));
            }
            Ok(Some(Cut {
                solid: together(solids),
                parts,
            }))
        })
    }
}

/// How long a cut may take before the object is shown without it.
const DEADLINE: Duration = Duration::from_secs(2);
/// After this many cuts that did not end, no more are tried until Rhino starts again.
const GIVE_UP: usize = 3;

const TOO_LONG: &str = "Working it out took too long.";
const FAILED: &str = "It could not be worked out.";

/// The cuts that run, each in a thread of its own, so that one that never ends can be left behind.
struct Watch {
    /// What was asked for in the cuts that did not end. It is not tried again.
    tried: Mutex<BTreeSet<u64>>,
    /// How many threads were left running.
    left: AtomicUsize,
}

static WATCH: Watch = Watch::new();

impl Watch {
    const fn new() -> Watch {
        Watch {
            tried: Mutex::new(BTreeSet::new()),
            left: AtomicUsize::new(0),
        }
    }

    fn run<T: Send + 'static>(
        &self,
        key: u64,
        deadline: Duration,
        work: impl FnOnce() -> T + Send + 'static,
    ) -> Result<T> {
        let tried = || self.tried.lock().unwrap_or_else(PoisonError::into_inner);
        if self.left.load(Ordering::SeqCst) >= GIVE_UP || tried().contains(&key) {
            return Err(Error::new(TOO_LONG));
        }
        let (send, receive) = mpsc::channel();
        thread::Builder::new()
            .name("curvalite-cut".into())
            .spawn(move || send.send(work()))
            .map_err(|_| Error::new(FAILED))?;
        match receive.recv_timeout(deadline) {
            Ok(made) => Ok(made),
            Err(mpsc::RecvTimeoutError::Timeout) => {
                tried().insert(key);
                self.left.fetch_add(1, Ordering::SeqCst);
                Err(Error::new(TOO_LONG))
            }
            // The thread stopped with a panic.
            Err(mpsc::RecvTimeoutError::Disconnected) => Err(Error::new(FAILED)),
        }
    }
}

type Cutting = (Vec<Element>, Vec<Vec<CutLayer>>, Vec<Body>);

/// Cut these, and work out from that what `then` gives, or give up after [`DEADLINE`].
fn cut_in_time(
    all: Vec<Element>,
    whole: Vec<(usize, usize)>,
    then: fn(&[Element], &[Vec<CutLayer>]) -> Vec<Body>,
) -> Result<Cutting> {
    WATCH.run(key(&all, &whole), DEADLINE, move || {
        let result = cut(&all, &whole);
        let more = then(&all, &result);
        (all, result, more)
    })
}

/// A number for what is asked to be cut.
fn key(all: &[Element], whole: &[(usize, usize)]) -> u64 {
    let mut hash = DefaultHasher::new();
    whole.hash(&mut hash);
    for element in all {
        (element.kind == Kind::Wall, element.layers.len()).hash(&mut hash);
        for layer in &element.layers {
            (layer.bottom.to_bits(), layer.top.to_bits(), layer.core).hash(&mut hash);
            for polygon in &layer.region.0 {
                for ring in std::iter::once(polygon.exterior()).chain(polygon.interiors()) {
                    ring.0.len().hash(&mut hash);
                    for p in &ring.0 {
                        (p.x.to_bits(), p.y.to_bits()).hash(&mut hash);
                    }
                }
            }
        }
    }
    hash.finish()
}

/// The polygon library under OPO can stop with a panic on some outlines. That is one cut that fails,
/// so that the object stays whole, and not a whole edit (target/opo-missing-panic.md).
fn caught<T>(make: impl FnOnce() -> Result<T>) -> Result<T> {
    catch_unwind(AssertUnwindSafe(make)).map_err(|_| Error::new(FAILED))?
}

/// A joined wall as something to cut. Where no layer is said to be core, all are.
fn wall_element(layers: &[(Profile, Option<String>)], plan: &WallPlan) -> Element {
    let none = plan.layers.iter().all(|l| l.1 != LayerKind::Core);
    let layers = layers
        .iter()
        .enumerate()
        .map(|(i, (profile, _))| Layer {
            region: MultiPolygon(areas(profile)),
            bottom: plan.bottom,
            top: plan.bottom + plan.height,
            core: none || plan.layers.get(i).is_none_or(|l| l.1 == LayerKind::Core),
            solid: None,
        })
        .collect();
    Element {
        kind: Kind::Wall,
        layers,
    }
}

/// The areas of a profile that OPO made of an outline. Its own `to_polygons` unions them again, which can
/// take minutes or never end.
fn areas(profile: &Profile) -> Vec<Polygon<f64>> {
    let ring = |l: &Loop| -> LineString<f64> {
        let corners = l.0.iter().filter_map(|c| c.points.first());
        let mut ring: Vec<(f64, f64)> = corners.map(|p| (p[0], p[1])).collect();
        ring.extend(ring.first().copied());
        LineString::from(ring)
    };
    match profile {
        Profile::Area { outer, holes } => {
            vec![Polygon::new(ring(outer), holes.iter().map(ring).collect())]
        }
        Profile::Union { of } => of.iter().flat_map(areas).collect(),
        // Not made of an outline.
        Profile::Difference { .. } => Vec::new(),
    }
}

/// Which layers of a slab are core: all of them where none is said to be.
fn cores(kinds: &[LayerKind]) -> Vec<bool> {
    let none = kinds.iter().all(|k| *k != LayerKind::Core);
    kinds
        .iter()
        .map(|k| none || *k == LayerKind::Core)
        .collect()
}

fn volume(layer: &Layer) -> f64 {
    layer.region.unsigned_area() * (layer.top - layer.bottom)
}

/// The region and the lowest and highest height of an upright prism.
fn prism(body: &Body) -> Option<(MultiPolygon<f64>, f64, f64)> {
    let Body::Extrusion {
        outer,
        holes,
        direction,
    } = body
    else {
        return None;
    };
    if direction[0].abs() > 1e-12 || direction[1].abs() > 1e-12 {
        return None;
    }
    let ring = |l: &Loop| -> Option<(LineString<f64>, f64)> {
        let z = l.0.first()?.points.first()?[2];
        let mut points = Vec::new();
        for c in &l.0 {
            if c.degree != 1 || c.points.iter().any(|p| (p[2] - z).abs() > 1e-9) {
                return None;
            }
            points.push((c.points[0][0], c.points[0][1]));
        }
        points.push(points[0]);
        Some((LineString::from(points), z))
    };
    let (outer, z) = ring(outer)?;
    let holes = holes
        .iter()
        .map(|h| ring(h).map(|(line, _)| line))
        .collect::<Option<Vec<_>>>()?;
    let (a, b) = (z, z + direction[2]);
    let region = MultiPolygon(vec![Polygon::new(outer, holes)]);
    Some((region, a.min(b), a.max(b)))
}

/// A region between two heights.
fn extruded(region: &MultiPolygon<f64>, low: f64, high: f64) -> Option<Body> {
    Profile::polygons(region).extruded(Plane::Xy, low, high)
}

/// What is left of a layer, as a solid.
fn solid(c: &CutLayer) -> Body {
    let of = c
        .pieces
        .iter()
        .filter_map(|(low, high, region)| extruded(region, *low, *high))
        .collect();
    Body::Union { of }
}

/// What a layer lost, as solids.
fn lost(layer: &Layer, c: &CutLayer) -> Vec<Body> {
    let mut heights = vec![layer.bottom, layer.top];
    heights.extend(c.pieces.iter().flat_map(|(low, high, _)| [*low, *high]));
    heights.sort_by(f64::total_cmp);
    heights.dedup_by(|a, b| (*a - *b).abs() < 1e-12);
    let mut out = Vec::new();
    for z in heights.windows(2) {
        let middle = (z[0] + z[1]) / 2.0;
        let here = c
            .pieces
            .iter()
            .find(|(low, high, _)| *low < middle && middle < *high);
        let gone = match here {
            Some((_, _, region)) if *region == layer.region => continue,
            Some((_, _, region)) => layer.region.difference(region),
            None => layer.region.clone(),
        };
        if !gone.0.is_empty() {
            out.extend(extruded(&gone, z[0], z[1]));
        }
    }
    out
}

/// Less than this of a volume is no cut: a cubic millimetre.
const TOLERANCE: f64 = 1e-9;

/// Whether nothing of a solid is left.
fn is_nothing(body: &Body) -> bool {
    match body {
        Body::Union { of } => of.iter().all(is_nothing),
        Body::Difference { from, .. } => is_nothing(from),
        _ => false,
    }
}

/// The walls and slabs that touch a slab, in its frame, as OPO needs them to cut it.
#[derive(Debug, Clone, PartialEq, Default)]
pub struct Near {
    /// The walls that touch it, and the walls that join those.
    pub walls: Vec<WallPlan>,
    /// The slabs that touch it, itself included.
    pub slabs: Vec<SlabCut>,
    /// Which of them it is.
    pub own: usize,
}

impl Near {
    /// Whether nothing touches it, so that nothing is cut.
    pub fn is_empty(&self) -> bool {
        self.walls.is_empty() && self.slabs.len() < 2
    }
}

/// A box in the model: its lowest and highest corners.
pub type Box3 = ([f64; 3], [f64; 3]);

/// Whether two boxes have space in common, or touch.
pub fn overlap(a: &Box3, b: &Box3) -> bool {
    (0..3).all(|i| a.0[i] <= b.1[i] + 1e-6 && b.0[i] <= a.1[i] + 1e-6)
}

/// The pairs of slab pieces that stay whole against each other, as positions among all elements (the walls
/// first): the pieces of slabs that were made in one go, and of old ones that have no order.
fn whole_slabs(walls: usize, slabs: &[SlabCut]) -> Vec<(usize, usize)> {
    let mut which = Vec::new();
    for (k, slab) in slabs.iter().enumerate() {
        which.extend(slab.pieces.iter().map(|_| k));
    }
    let mut whole = Vec::new();
    for (a, &x) in which.iter().enumerate() {
        for (b, &y) in which.iter().enumerate().skip(a + 1) {
            if x != y && slabs[x].order == slabs[y].order {
                whole.push((walls + a, walls + b));
            }
        }
    }
    whole
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_cut_that_does_not_end_is_left_behind() {
        let watch = Watch::new();
        let soon = Duration::from_millis(20);
        let never = || thread::sleep(Duration::from_secs(60));
        assert_eq!(watch.run(1, DEADLINE, || 7).unwrap(), 7);
        assert_eq!(watch.run(2, soon, never).unwrap_err().0, TOO_LONG);
        // It is not tried again, while others still are.
        assert_eq!(watch.run(2, DEADLINE, || ()).unwrap_err().0, TOO_LONG);
        assert_eq!(watch.run(1, DEADLINE, || 8).unwrap(), 8);
        for key in 3..5 {
            assert!(watch.run(key, soon, never).is_err());
        }
        assert_eq!(watch.run(1, DEADLINE, || 9).unwrap_err().0, TOO_LONG);
    }
}
