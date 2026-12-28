//! Walls and slabs cut each other (docs/behaviour/27): where two share space, one keeps it and
//! the other loses it, layer by layer. OPO works it out when the walls and the slabs that touch
//! are given to it together; this gives them and takes the layers back.

use std::any::Any;
use std::collections::{BTreeMap, BTreeSet};
use std::hash::{DefaultHasher, Hash, Hasher};
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::sync::atomic::{AtomicBool, AtomicU8, AtomicU64, AtomicUsize, Ordering};
use std::sync::{Arc, Mutex, MutexGuard, PoisonError, mpsc};
use std::time::Duration;

use opo_engine::{Body, Context, Loop, Part, Scene};
use opo_model::Lod;
use opo_recipe::cuts::{CutLayer, Element, Kind, Layer, cut};
use opo_recipe::exact::Profile;
use opo_recipe::{Area as _, BooleanOps, LineString, MultiPolygon, Plane, Polygon};
use rayon::ThreadPoolBuilder;

use crate::area::Area;
use crate::attributes::layer_part;
use crate::join::sets_between;
use crate::layer_solids::together;
use crate::meetings::{Arranged, arrange};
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

/// Walls joined as the cuts take them, and where the wall that was asked for is among them.
pub(crate) type Joined = (Vec<WallPlan>, usize, Scene);

/// What is left of an object after the cuts: its solid, and a solid for each layer.
pub struct Cut {
    /// The solid.
    pub solid: Body,
    /// The layers, in the order of the style. A layer of which nothing is left has none.
    pub parts: Vec<Part>,
}

impl Engine {
    /// These walls joined as the cuts of one of them take them. It needs nothing of the shape of the wall, so
    /// the two can be worked out at the same time: each takes long for a large storey.
    pub(crate) fn joined_for_cut(&self, walls: &[WallPlan], which: usize) -> Result<Joined> {
        caught(|| self.join_arranged(arrange(walls, which)))
    }

    fn join_arranged(&self, mut meet: Arranged) -> Result<Joined> {
        // What a slab takes from a layer does not depend on how the layer wraps round an end.
        meet.walls.iter_mut().for_each(|w| w.wraps.clear());
        let scene = self.join(&meet.walls, &meet.overrides, &Context::default())?;
        Ok((meet.walls, meet.which, scene))
    }

    /// The layers of one piece of a slab: what each takes up, and its solid as OPO makes it.
    fn slab_piece(&self, slab: &SlabCut, piece: &Area) -> Result<(Element, Vec<Part>)> {
        let made = self.evaluate_slab_piece(slab.alignment, &slab.layers, slab.elevation, piece)?;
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
    pub(crate) fn wall_cut(&self, joined: Joined, slabs: &[SlabCut]) -> Result<Option<Cut>> {
        caught(|| {
            let (walls, which, scene) = joined;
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
                parts.push(
                    Part::new(tidy(body))
                        .with_material(wall_material(kind))
                        .with_part(layer_part(count - 1 - i)),
                );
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
            let mut pieces = Vec::new();
            let mut originals = Vec::new();
            for (k, slab) in slabs.iter().enumerate() {
                for piece in &slab.pieces {
                    let (element, parts) = self.slab_piece(slab, piece)?;
                    pieces.push(element);
                    if k == own {
                        originals.push(parts);
                    }
                }
            }
            let before: usize = slabs[..own].iter().map(|s| s.pieces.len()).sum();
            // Only walls at the heights of this slab can take space from it, so the sets of walls that do
            // not stand there are not joined: in a building of many storeys that is most of the walls.
            let own_layers = pieces[before..before + originals.len()]
                .iter()
                .flat_map(|e| &e.layers);
            let [low, high] = own_layers
                .fold([f64::INFINITY, f64::NEG_INFINITY], |[low, high], l| {
                    [low.min(l.bottom), high.max(l.top)]
                });
            let mut meet = arrange(walls, 0);
            meet.keep(&sets_between(&meet.walls, low, high));
            // Only the core of a wall takes space from a slab.
            let mut all: Vec<Element> = Vec::new();
            if !meet.walls.is_empty() {
                let (walls, _, scene) = self.join_arranged(meet)?;
                all.extend(scene.walls.iter().zip(&walls).map(|(made, plan)| {
                    let mut wall = wall_element(&made.layers, plan);
                    wall.layers.retain(|l| l.core);
                    wall
                }));
            }
            let standing = all.len();
            let first = standing + before;
            all.append(&mut pieces);
            let whole = whole_slabs(standing, slabs);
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
                    parts.push(
                        Part::new(tidy(body))
                            .with_material(slab_material(kind))
                            .with_part(layer_part(i)),
                    );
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
const DEADLINE: Duration = seconds(2);

/// That many seconds. Tests also run without optimisation and on small machines, where the same work takes many
/// times longer.
pub(crate) const fn seconds(count: u64) -> Duration {
    Duration::from_secs(if cfg!(debug_assertions) {
        10 * count
    } else {
        count
    })
}
/// While this many threads that were left behind still run, only what is known to end is started.
const GIVE_UP: usize = 3;

pub(crate) const TOO_LONG: &str = "Working it out took too long.";
pub(crate) const FAILED: &str = "It could not be worked out.";

/// The cuts that run, each in a thread of its own, so that one that never ends can be left behind.
pub(crate) struct Watch {
    /// What was asked for in the threads that did not end in time. It is not tried again until a file is opened.
    tried: Mutex<BTreeSet<u64>>,
    /// What has ended in time at least once.
    good: Mutex<BTreeSet<u64>>,
    /// What the threads that were left behind made once they ended, by exactly what was asked.
    made: Mutex<BTreeMap<u64, Box<dyn Any + Send>>>,
    /// How many threads that were left behind still run.
    left: AtomicUsize,
    /// How many of those there may be.
    limit: usize,
}

pub(crate) static WATCH: Watch = Watch::new(GIVE_UP);

/// How many threads that were left behind have ended with a result, since the program started.
static LATE: AtomicU64 = AtomicU64::new(0);

/// Another number each time a join or cut that had run out of time has ended after all, so that what was shown
/// without it can be made again.
pub fn late_results() -> u64 {
    LATE.load(Ordering::SeqCst)
}

static HURRY: AtomicBool = AtomicBool::new(false);

/// While this is on, every join and cut that has a limit is given up at once, as on a very slow computer. For
/// tests of what follows from that.
pub fn hurry(on: bool) {
    HURRY.store(on, Ordering::SeqCst);
}

/// As many late results as are kept. Dragging can leave many that nothing asks for again.
const KEPT: usize = 32;

/// Where a thread stands: running, at its end, or left behind.
const RUNNING: u8 = 0;
const ENDED: u8 = 1;
const LEFT: u8 = 2;

/// Held by a thread, so that one that was left behind is no longer counted once it ends, however it ends.
struct Ending {
    state: Arc<AtomicU8>,
    left: &'static AtomicUsize,
}

impl Drop for Ending {
    fn drop(&mut self) {
        if self.state.swap(ENDED, Ordering::SeqCst) == LEFT {
            self.left.fetch_sub(1, Ordering::SeqCst);
        }
    }
}

fn locked(set: &Mutex<BTreeSet<u64>>) -> MutexGuard<'_, BTreeSet<u64>> {
    set.lock().unwrap_or_else(PoisonError::into_inner)
}

impl Watch {
    pub(crate) const fn new(limit: usize) -> Watch {
        Watch {
            tried: Mutex::new(BTreeSet::new()),
            good: Mutex::new(BTreeSet::new()),
            made: Mutex::new(BTreeMap::new()),
            left: AtomicUsize::new(0),
            limit,
        }
    }

    /// Whether no thread that was left behind still runs.
    pub(crate) fn none_left(&self) -> bool {
        self.left.load(Ordering::SeqCst) == 0
    }

    /// Try again what did not end before, as for a file that is opened.
    pub(crate) fn forget(&self) {
        locked(&self.tried).clear();
        self.results().clear();
    }

    fn results(&self) -> MutexGuard<'_, BTreeMap<u64, Box<dyn Any + Send>>> {
        self.made.lock().unwrap_or_else(PoisonError::into_inner)
    }

    /// `key` says what is known not to end, `exact` what a late result answers: the same for both where the
    /// result depends on nothing but the key.
    pub(crate) fn run<T: Clone + Send + 'static>(
        &'static self,
        key: u64,
        exact: u64,
        deadline: Duration,
        work: impl FnOnce() -> T + Send + 'static,
    ) -> Result<T> {
        let hurried = HURRY.load(Ordering::SeqCst);
        let late = self
            .results()
            .get(&exact)
            .and_then(|made| made.downcast_ref::<T>().cloned())
            .filter(|_| !hurried);
        if let Some(made) = late {
            return Ok(made);
        }
        let full =
            self.left.load(Ordering::SeqCst) >= self.limit && !locked(&self.good).contains(&key);
        if full || locked(&self.tried).contains(&key) {
            return Err(Error::new(TOO_LONG));
        }
        let (send, receive) = mpsc::channel();
        let state = Arc::new(AtomicU8::new(RUNNING));
        let ending = Ending {
            state: Arc::clone(&state),
            left: &self.left,
        };
        // The work also shares its parts out over threads. In the common pool it would wait for threads that wait
        // for it, on a computer with few of them, so it has a pool of its own.
        let own = ThreadPoolBuilder::new()
            .num_threads(1)
            .thread_name(|_| "curvalite-cut".into())
            // The join of walls goes deep.
            .stack_size(8 << 20)
            .build()
            .map_err(|_| Error::new(FAILED))?;
        own.spawn(move || {
            // A panic only drops the sender.
            let _ = catch_unwind(AssertUnwindSafe(move || {
                let ending = ending;
                let made = work();
                let state = &ending.state;
                if state
                    .compare_exchange(RUNNING, ENDED, Ordering::SeqCst, Ordering::SeqCst)
                    .is_ok()
                {
                    let _ = send.send(made);
                    return;
                }
                // Nobody waits for it any more: it is kept for the next time it is asked.
                let mut results = self.results();
                if results.len() >= KEPT {
                    results.clear();
                }
                results.insert(exact, Box::new(made));
                drop(results);
                locked(&self.tried).remove(&key);
                locked(&self.good).insert(key);
                LATE.fetch_add(1, Ordering::SeqCst);
            }));
        });
        let deadline = if hurried { Duration::ZERO } else { deadline };
        match receive.recv_timeout(deadline) {
            Ok(made) => {
                locked(&self.good).insert(key);
                Ok(made)
            }
            Err(mpsc::RecvTimeoutError::Timeout) => {
                // Counted and written down before it is left, as the thread takes both back when it ends.
                locked(&self.tried).insert(key);
                self.left.fetch_add(1, Ordering::SeqCst);
                if state
                    .compare_exchange(RUNNING, LEFT, Ordering::SeqCst, Ordering::SeqCst)
                    .is_ok()
                {
                    return Err(Error::new(TOO_LONG));
                }
                // It ended just now.
                self.left.fetch_sub(1, Ordering::SeqCst);
                locked(&self.tried).remove(&key);
                receive.recv().map_err(|_| Error::new(FAILED))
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
    let known = key(&all, &whole);
    // A wall and a slab ask different things of the same pieces.
    WATCH.run(known, known ^ then as usize as u64, DEADLINE, move || {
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

/// A number for something that is written out, to know it again.
pub(crate) fn key_of(written: &str) -> u64 {
    let mut hash = DefaultHasher::new();
    written.hash(&mut hash);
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
        // Where an outline was moved by a rounding error, a strip without width is left over.
        let mut gone = gone;
        gone.0
            .retain(|area| area.unsigned_area() * (z[1] - z[0]) > TOLERANCE);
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
    /// The sloped slabs that touch it, and for a sloped one also the level slabs, each as it sees it.
    pub(crate) slopes: Vec<crate::slope_cuts::SlopeNear>,
    /// When it was made: of two slabs that share a kind of layer, the one made first keeps the space.
    pub(crate) order: u64,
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
    use std::sync::atomic::AtomicBool;
    use std::thread;

    use super::*;

    #[test]
    fn a_cut_that_does_not_end_is_left_behind() {
        static WATCHED: Watch = Watch::new(GIVE_UP);
        let watch = &WATCHED;
        let soon = Duration::from_millis(20);
        let never = || thread::sleep(Duration::from_secs(60));
        assert_eq!(watch.run(1, 1, DEADLINE, || 7).unwrap(), 7);
        assert_eq!(watch.run(2, 2, soon, never).unwrap_err().0, TOO_LONG);
        // It is not tried again, while others still are.
        assert_eq!(watch.run(2, 2, DEADLINE, || ()).unwrap_err().0, TOO_LONG);
        assert_eq!(watch.run(1, 1, DEADLINE, || 8).unwrap(), 8);
        for key in 3..5 {
            assert!(watch.run(key, key, soon, never).is_err());
        }
        // What has ended before still runs; what is new does not.
        assert_eq!(watch.run(1, 1, DEADLINE, || 9).unwrap(), 9);
        assert_eq!(watch.run(9, 9, DEADLINE, || 9).unwrap_err().0, TOO_LONG);
        // A thread that ends late gives its place back, and a file that is opened tries again.
        static SLOW: Watch = Watch::new(2);
        static MAY_END: AtomicBool = AtomicBool::new(false);
        let slow = || {
            while !MAY_END.load(Ordering::SeqCst) {
                thread::sleep(Duration::from_millis(5));
            }
        };
        for key in 0..2 {
            assert!(SLOW.run(key, key, soon, slow).is_err());
        }
        assert!(SLOW.run(5, 5, DEADLINE, slow).is_err());
        MAY_END.store(true, Ordering::SeqCst);
        while SLOW.left.load(Ordering::SeqCst) > 0 {
            thread::sleep(Duration::from_millis(5));
        }
        assert!(SLOW.run(5, 5, DEADLINE, slow).is_ok());
        // What ended late answers at once, and another file asks afresh.
        MAY_END.store(false, Ordering::SeqCst);
        assert!(SLOW.run(0, 0, soon, slow).is_ok());
        assert!(late_results() >= 2);
        SLOW.forget();
        assert!(SLOW.run(0, 0, soon, slow).is_err());
        MAY_END.store(true, Ordering::SeqCst);
    }
}
