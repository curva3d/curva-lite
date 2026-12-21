//! The heights and places that a view shows, from what is hidden: offsets, sub-levels and boundaries.

use serde::Serialize;

use crate::level_view::{Band, LevelView};
use crate::levels::{Building, LevelList, sum};

/// The most buildings with a boundary that are told apart.
const MOST_BOUNDARIES: usize = 4;

/// A set of heights, as separate stretches from low to high.
#[derive(Debug, Clone, Default)]
struct Heights(Vec<(f64, f64)>);

impl Heights {
    fn all() -> Heights {
        Heights(vec![(f64::NEG_INFINITY, f64::INFINITY)])
    }

    fn add(&mut self, low: f64, high: f64) {
        if high > low {
            self.0.push((low, high));
            self.merge();
        }
    }

    fn merge(&mut self) {
        self.0.sort_by(|a, b| a.0.total_cmp(&b.0));
        let mut merged: Vec<(f64, f64)> = Vec::new();
        for (low, high) in self.0.drain(..) {
            match merged.last_mut() {
                Some(last) if low <= last.1 => last.1 = last.1.max(high),
                _ => merged.push((low, high)),
            }
        }
        self.0 = merged;
    }

    fn union(&mut self, other: &Heights) {
        self.0.extend(other.0.iter().copied());
        self.merge();
    }

    fn minus(&mut self, other: &Heights) {
        for (cut_low, cut_high) in &other.0 {
            let mut rest = Vec::new();
            for (low, high) in self.0.drain(..) {
                if *cut_high <= low || *cut_low >= high {
                    rest.push((low, high));
                    continue;
                }
                if *cut_low > low {
                    rest.push((low, *cut_low));
                }
                if *cut_high < high {
                    rest.push((*cut_high, high));
                }
            }
            self.0 = rest;
        }
    }

    /// What is left of everything.
    fn rest(&self) -> Vec<Band> {
        let mut bands = Vec::new();
        let mut from = f64::NEG_INFINITY;
        let limit = |v: f64| v.is_finite().then_some(v);
        for (low, high) in self.0.iter().chain([&(f64::INFINITY, f64::INFINITY)]) {
            if *low > from {
                bands.push(Band {
                    low: limit(from),
                    high: limit(*low),
                });
            }
            from = from.max(*high);
        }
        bands
    }
}

/// A side of the plan that a piece keeps: the points where `(p - point) · keeps >= 0`.
#[derive(Debug, Clone, Copy, PartialEq, Serialize)]
pub struct Side {
    /// A point on the edge.
    pub point: [f64; 2],
    /// Which way is kept.
    pub keeps: [f64; 2],
}

/// Something that a view shows: heights, within some sides of the plan. A piece without sides is
/// everywhere.
#[derive(Debug, Clone, PartialEq, Serialize)]
pub struct Piece {
    /// The heights.
    #[serde(flatten)]
    pub band: Band,
    /// All of these sides must be kept.
    pub sides: Vec<Side>,
}

/// The heights that a building hides. With `offsets` off, each level ends where the next one begins.
fn hidden_in(building: &Building, view: &LevelView, offsets: bool) -> Heights {
    let places = building.places();
    let z = |i: usize| places[i].z;
    let mains: Vec<usize> = (0..building.levels.len())
        .filter(|i| building.levels[*i].parent.is_none())
        .collect();
    let (mut hidden, mut shown) = (Heights::default(), Heights::default());
    let offset = |on: bool, v: f64| if offsets && on { v } else { 0.0 };
    for (n, &i) in mains.iter().enumerate() {
        let level = &building.levels[i];
        let low = match n {
            0 => f64::NEG_INFINITY,
            _ => sum(z(i), offset(true, level.bottom_offset)),
        };
        let high = mains.get(n + 1).map_or(f64::INFINITY, |&up| {
            sum(z(up), offset(true, level.top_offset))
        });
        let set = if view.hidden.contains(&level.id) {
            &mut hidden
        } else {
            &mut shown
        };
        set.add(low, high);
        // The gap before the next level goes with either of the two.
        if let Some(&up) = mains.get(n + 1) {
            let next = &building.levels[up];
            let next_low = sum(z(up), offset(true, next.bottom_offset));
            if high < next_low
                && (view.hidden.contains(&level.id) || view.hidden.contains(&next.id))
            {
                hidden.add(high, next_low);
            }
        }
    }
    hidden.minus(&shown);
    let (mut sub_hidden, mut sub_shown) = (Heights::default(), Heights::default());
    for i in (0..building.levels.len()).filter(|i| building.levels[*i].parent.is_some()) {
        let high = building.next_above(i).map_or(f64::INFINITY, z);
        let set = if view.hidden.contains(&building.levels[i].id) {
            &mut sub_hidden
        } else {
            &mut sub_shown
        };
        set.add(z(i), high);
    }
    hidden.minus(&sub_shown);
    hidden.union(&sub_hidden);
    hidden
}

fn has_visible(building: &Building, view: &LevelView) -> bool {
    building.levels.iter().any(|l| !view.hidden.contains(&l.id))
}

/// What the view hides in a building: all of it when no level is left, as far as it is known where.
fn hidden_of(building: &Building, view: &LevelView) -> Heights {
    if has_visible(building, view) {
        hidden_in(building, view, view.cut.is_none())
    } else {
        Heights::all()
    }
}

/// The heights that a view shows, without looking at boundaries.
pub(crate) fn bands(view: &LevelView, list: &LevelList) -> Vec<Band> {
    if !list.buildings.iter().any(|b| has_visible(b, view)) {
        return Vec::new();
    }
    let mut hidden = Heights::default();
    for building in list.buildings.iter().filter(|b| has_visible(b, view)) {
        hidden.union(&hidden_of(building, view));
    }
    cut_off(&mut hidden, view, list);
    hidden.rest()
}

fn cut_off(hidden: &mut Heights, view: &LevelView, list: &LevelList) {
    let places = list.places();
    if let Some(cut) = view.cut.and_then(|c| places.iter().find(|p| p.id == c)) {
        if view.ceiling {
            // From below the cut to the floor of the next level, only what is between stays.
            hidden.add(f64::NEG_INFINITY, cut.cut_z);
            if let Some(height) = cut.height {
                hidden.add(cut.z + height, f64::INFINITY);
            }
        } else {
            hidden.add(cut.cut_z, f64::INFINITY);
        }
    }
}

/// The sides of a boundary that a piece inside it keeps.
fn inside(boundary: &[[f64; 2]]) -> Vec<Side> {
    edges(boundary, 1.0)
}

fn edges(boundary: &[[f64; 2]], sign: f64) -> Vec<Side> {
    (0..boundary.len())
        .map(|i| {
            let (a, b) = (boundary[i], boundary[(i + 1) % boundary.len()]);
            Side {
                point: a,
                keeps: [-(b[1] - a[1]) * sign, (b[0] - a[0]) * sign],
            }
        })
        .collect()
}

/// What a view shows, place by place. Without a boundary it is the bands, everywhere. A level that is
/// hidden in a building with a boundary is hidden inside the boundary only.
pub fn pieces(view: &LevelView, list: &LevelList) -> Vec<Piece> {
    let with: Vec<&Building> = list
        .buildings
        .iter()
        .filter(|b| b.boundary.is_some())
        .take(MOST_BOUNDARIES)
        .collect();
    let plain = |b: &&Building| !with.iter().any(|w| w.id == b.id);
    if !list.buildings.iter().any(|b| has_visible(b, view)) {
        return Vec::new();
    }
    let mut global = Heights::default();
    for building in list
        .buildings
        .iter()
        .filter(plain)
        .filter(|b| has_visible(b, view))
    {
        global.union(&hidden_of(building, view));
    }
    cut_off(&mut global, view, list);
    let mut found = Vec::new();
    for subset in 0..1usize << with.len() {
        let mut hidden = global.clone();
        let mut ways: Vec<Vec<Side>> = vec![Vec::new()];
        for (n, building) in with.iter().enumerate() {
            let boundary = building.boundary.as_deref().unwrap_or_default();
            if subset >> n & 1 == 1 {
                hidden.union(&hidden_of(building, view));
                let sides = inside(boundary);
                ways.iter_mut()
                    .for_each(|w| w.extend(sides.iter().copied()));
            } else {
                let out = edges(boundary, -1.0);
                ways = ways
                    .iter()
                    .flat_map(|w| {
                        out.iter().map(move |side| {
                            let mut next = w.clone();
                            next.push(*side);
                            next
                        })
                    })
                    .collect();
            }
        }
        if subset == 0 && !with.is_empty() && view.environment_hidden {
            continue;
        }
        for band in hidden.rest() {
            for sides in &ways {
                found.push(Piece {
                    band,
                    sides: sides.clone(),
                });
            }
        }
    }
    found
}
