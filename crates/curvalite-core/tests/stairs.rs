//! Stairs: the number and the size of their steps, what the user can change, and what is refused.

mod common;

use common::{id, session};
use curvalite_core::drawing::{DrawingEdit, Source};
use curvalite_core::preview::curve_line;
use curvalite_core::stair::StairSettings;
use curvalite_core::stair_view::ChangedStair;
use curvalite_core::{Edit, LevelEdit, LevelList, Session, Stair};
use opo_engine::{Body, Loop};
use serde_json::{Value as Json, json};

type Flat = [f64; 2];
type Space = [f64; 3];

/// So far inside or outside an edge.
const BIT: f64 = 1e-4;

fn edit(value: Json) -> Edit {
    serde_json::from_value(value).unwrap()
}

/// The settings with the tread that the tests calculate with and the fewest comfortable steps, whatever
/// a new stair starts with.
fn calculated(settings: &Json) -> Json {
    let mut all = json!({ "steps": null, "tread": 0.28 });
    let given = settings.as_object().unwrap().clone();
    all.as_object_mut().unwrap().extend(given);
    all
}

/// A stair from the origin through these clicks.
fn stair(n: u128, turns: &[Flat], towards: Flat, settings: &Json) -> Edit {
    let settings = calculated(settings);
    edit(json!({
        "do": "add_stair", "id": id(n), "start": [0.0, 0.0, 0.0], "turns": turns,
        "towards": towards, "settings": settings
    }))
}

#[test]
fn a_new_stair_starts_with_fifteen_steps() {
    let defaults = StairSettings::default();
    assert_eq!((defaults.height, defaults.width), (3.0, 1.0));
    assert_eq!((defaults.steps, defaults.tread), (None, 0.25));
    // Another height changes the riser and not the number of steps.
    for height in [2.0, 3.0, 4.0] {
        let s = made(&[edit(json!({
            "do": "add_stair", "id": id(1), "start": [0.0, 0.0, 0.0], "turns": [],
            "towards": [1.0, 0.0], "settings": { "height": height }
        }))]);
        assert_eq!(record(&s, 1).steps(), 15);
        assert!(near(record(&s, 1).riser(), height / 15.0));
    }
}

/// Nine treads along x, a landing and four treads along y.
fn two_flights(n: u128, settings: &Json) -> Edit {
    stair(n, &[[2.5, 0.0]], [2.5, 3.0], settings)
}

/// Seven treads along x, four along y and one back.
fn three_flights(n: u128) -> Edit {
    stair(n, &[[2.0, 0.0], [2.0, 1.5]], [0.0, 1.5], &json!({}))
}

fn change(n: u128, settings: &Json) -> Edit {
    edit(json!({ "do": "change_stairs", "ids": [id(n)], "settings": settings }))
}

fn drag(n: u128, point: usize, to: Flat) -> Edit {
    edit(json!({ "do": "move_stair_point", "id": id(n), "point": point, "to": to }))
}

fn style(name: &str, slab: f64) -> Json {
    json!({
        "name": name, "slab_thickness": slab, "shows_arrow": true, "shows_numbers": true,
        "comfort_rule": true
    })
}

fn made(edits: &[Edit]) -> Session {
    let mut s = session();
    s.apply(edits).unwrap();
    s
}

fn record(s: &Session, n: u128) -> &Stair {
    &s.model().stairs[&id(n)]
}

fn shape(s: &Session, n: u128) -> ChangedStair {
    s.shapes(&[id(n)]).unwrap().stairs.remove(0)
}

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-6
}

fn near_points<const N: usize>(a: &[[f64; N]], b: &[[f64; N]]) -> bool {
    let same = |(p, q): (&[f64; N], &[f64; N])| (0..N).all(|i| near(p[i], q[i]));
    a.len() == b.len() && a.iter().zip(b).all(same)
}

fn refused(s: &mut Session, e: &Edit) -> String {
    let before = s.model().clone();
    let message = s.apply(std::slice::from_ref(e)).unwrap_err().0;
    assert_eq!(*s.model(), before);
    message
}

fn minus(a: Space, b: Space) -> Space {
    [0, 1, 2].map(|i| a[i] - b[i])
}

fn cross(a: Space, b: Space) -> Space {
    [
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    ]
}

fn dot(a: Space, b: Space) -> f64 {
    a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
}

fn ring(l: &Loop) -> Vec<Space> {
    l.0.iter().flat_map(curve_line).collect()
}

/// Whether a solid has a point in it. It knows nothing about stairs.
fn contains(body: &Body, p: Space) -> bool {
    match body {
        Body::Union { of } => of.iter().any(|b| contains(b, p)),
        Body::Revolution { .. } | Body::Loft { .. } => false,
        Body::Difference { from, minus } => {
            contains(from, p) && !minus.iter().any(|b| contains(b, p))
        }
        Body::Extrusion {
            outer, direction, ..
        } => {
            let line = ring(outer);
            let pairs = line.windows(2);
            let parts = pairs.map(|e| cross(minus(e[0], line[0]), minus(e[1], line[0])));
            let normal = parts.fold([0.0; 3], |a, b| [0, 1, 2].map(|i| a[i] + b[i]));
            let t = dot(minus(p, line[0]), normal) / dot(*direction, normal);
            if !(0.0..=1.0).contains(&t) {
                return false;
            }
            let on_plane = [0, 1, 2].map(|i| p[i] - t * direction[i]);
            // Seen along the axis where the outline is largest.
            let away = (0..3)
                .max_by(|a, b| normal[*a].abs().total_cmp(&normal[*b].abs()))
                .unwrap();
            let (u, v) = ((away + 1) % 3, (away + 2) % 3);
            let mut is_inside = false;
            for e in line.windows(2) {
                let (a, b) = (e[0], e[1]);
                if (a[v] > on_plane[v]) != (b[v] > on_plane[v]) {
                    let at = a[u] + (on_plane[v] - a[v]) / (b[v] - a[v]) * (b[u] - a[u]);
                    is_inside ^= on_plane[u] < at;
                }
            }
            is_inside
        }
        _ => false,
    }
}

/// Whether the stair has a point of the model in it.
fn has(c: &ChangedStair, p: Space) -> bool {
    let (o, x) = (c.frame.origin, c.frame.x_axis);
    let d = minus(p, o);
    let own = [d[0] * x[0] + d[1] * x[1], d[1] * x[0] - d[0] * x[1], d[2]];
    contains(c.solid.as_ref().unwrap(), own.map(|v| v / c.scale))
}

/// A flight as it should be: the middle of its first edge, its direction, and its treads.
type Flight = (Flat, Flat, u32);

/// Check every step of a stair by asking for the solid around its edges. `landings` are the middles.
fn assert_steps(c: &ChangedStair, flights: &[Flight], landings: &[Flat]) {
    let settings = &c.record.settings;
    let (tread, half, foot) = (settings.tread, settings.width / 2.0, settings.elevation);
    let mut number = 0;
    let top = |p: Flat, n: u32, what: &str| {
        let z = foot + f64::from(n) * c.riser;
        assert!(has(c, [p[0], p[1], z - BIT]), "{what} {n} is too low");
        assert!(!has(c, [p[0], p[1], z + BIT]), "{what} {n} is too high");
    };
    for (i, (begin, way, treads)) in flights.iter().enumerate() {
        let at = |along: f64, left: f64| {
            [
                begin[0] + way[0] * along - way[1] * left,
                begin[1] + way[1] * along + way[0] * left,
            ]
        };
        for tread_number in 0..*treads {
            number += 1;
            let start = f64::from(tread_number) * tread;
            for side in [-1.0, 0.0, 1.0] {
                let left = side * (half - BIT);
                top(at(start + BIT, left), number, "the front of step");
                top(at(start + tread - BIT, left), number, "the back of step");
            }
            let middle = at(start + tread / 2.0, half + BIT);
            let z = foot + f64::from(number) * c.riser - BIT;
            assert!(!has(c, [middle[0], middle[1], z]), "too wide");
        }
        if let Some(landing) = landings.get(i) {
            number += 1;
            for (x, y) in [
                (0.0, 0.0),
                (-1.0, -1.0),
                (-1.0, 1.0),
                (1.0, -1.0),
                (1.0, 1.0),
            ] {
                let reach = half - BIT;
                let p = [landing[0] + x * reach, landing[1] + y * reach];
                top(p, number, "the landing");
            }
        }
    }
    assert_eq!(number + 1, c.steps, "the last step is the floor");
    assert!(near(f64::from(c.steps) * c.riser, settings.height));
}

#[test]
fn one_flight_has_the_fewest_comfortable_steps() {
    let s = made(&[stair(1, &[], [5.0, 0.0], &json!({}))]);
    let c = shape(&s, 1);
    assert_eq!(c.steps, 15);
    assert!(near(c.riser, 0.2), "{}", c.riser);
    assert_eq!(c.note, None);
    assert_steps(&c, &[([0.0, 0.0], [1.0, 0.0], 14)], &[]);
    // The slab is square to the slope: so thick straight down.
    let down = 0.15 * (0.2_f64 * 0.2 + 0.28 * 0.28).sqrt() / 0.28;
    let under = f64::from(7) * 0.2 - down;
    assert!(has(&c, [7.0 * 0.28, 0.0, under + BIT]));
    assert!(!has(&c, [7.0 * 0.28, 0.0, under - BIT]));
    let all: f64 = (1..=14).map(|n| 0.28 * 0.2 * f64::from(n)).sum();
    let empty = (14.0 * 0.28 - down * 0.28 / 0.2) * (14.0 * 0.2 - down) / 2.0;
    assert!(near(c.volume, all - empty), "{}", c.volume);
    assert!(near_points(
        &c.points,
        &[[0.0, 0.0, 0.0], [14.0 * 0.28, 0.0, 0.0]]
    ));
}

#[test]
fn two_flights_meet_at_a_landing() {
    let s = made(&[two_flights(1, &json!({}))]);
    let c = shape(&s, 1);
    assert_eq!(record(&s, 1).stops, [9]);
    let corner = 9.0 * 0.28 + 0.5;
    let flights = [([0.0, 0.0], [1.0, 0.0], 9), ([corner, 0.5], [0.0, 1.0], 4)];
    assert_steps(&c, &flights, &[[corner, 0.0]]);
    let end = [corner, 0.5 + 4.0 * 0.28, 0.0];
    assert!(near_points(&c.points, &[[0.0; 3], [corner, 0.0, 0.0], end]));
}

#[test]
fn a_turn_of_120_degrees_or_more_is_refused_and_a_smaller_one_is_made() {
    let turned = |degrees: f64| {
        let turn = degrees.to_radians();
        let towards = [2.5 + turn.cos(), turn.sin()];
        stair(1, &[[2.5, 0.0]], towards, &json!({}))
    };
    for degrees in [120.0, 130.0, 179.0] {
        let message = refused(&mut session(), &turned(degrees));
        assert!(message.contains("two landings"), "{degrees}: {message}");
    }
    let s = made(&[turned(115.0)]);
    assert_eq!(record(&s, 1).stops.len(), 1, "one landing at the turn");
    let c = shape(&s, 1);
    assert!(c.points.len() >= 2, "the stair has its points");
}

#[test]
fn a_boards_stair_has_solid_treads_and_risers_and_plan_keeps_its_step_lines() {
    // Parity row 258: the boards show in 3D, elevation and section as solid parts; the plan shows
    // the step lines and the dashed part above the cut, not the boards' own outlines.
    let mut boards = style("Boards", 0.15);
    boards["boards"] = json!({ "tread_thickness": 0.025, "nosing": 0.03, "riser_thickness": 0.02 });
    let mut s = made(&[edit(json!({ "do": "add_stair_style", "style": boards }))]);
    s.apply(&[two_flights(1, &json!({ "style": "Boards" }))])
        .unwrap();
    // Thirteen steps, each with a tread and a riser.
    let shape = s.shapes(&[id(1)]).unwrap().stairs.remove(0);
    let Some(Body::Union { of }) = &shape.solid else {
        panic!("{:?}", shape.solid)
    };
    assert!(of.len() >= 26, "{}", of.len());
    // In plan at the cut height: lines at that height only, and the numbers of the steps below it.
    let cut = s.cut_lines(1.1);
    assert!(!cut.is_empty());
    assert!(
        cut.iter()
            .flat_map(|c| c.lines.iter().flatten())
            .all(|p| near(p[2], 1.1))
    );
    assert!(!cut[0].texts.is_empty(), "the step numbers stay in plan");
}

#[test]
fn a_click_in_line_is_kept_and_changes_no_step() {
    // A click that lies in line with the flight before it is kept in the record, and the steps run
    // through it exactly as if it had not been drawn.
    let plain = made(&[stair(1, &[[2.5, 0.0]], [2.5, 3.0], &json!({}))]);
    let inline = made(&[stair(1, &[[1.0, 0.0], [2.5, 0.0]], [2.5, 3.0], &json!({}))]);
    assert_eq!(record(&inline, 1).stops, record(&plain, 1).stops);
    assert_eq!(record(&inline, 1).directions, record(&plain, 1).directions);
    assert_eq!(record(&inline, 1).in_line, vec![[2.5, 0.0]]);
    assert!(record(&plain, 1).in_line.is_empty());
    // It needs the newest version, so 0.1.3 does not lose it.
    assert!(record(&inline, 1).version > record(&plain, 1).version);
}

#[test]
fn a_balanced_style_turns_its_steps_at_the_corner_with_no_landing() {
    let balanced = json!({
        "name": "Balanced", "slab_thickness": 0.15, "shows_arrow": true, "shows_numbers": true,
        "comfort_rule": true, "balanced": true
    });
    let mut s = made(&[edit(json!({ "do": "add_stair_style", "style": balanced }))]);
    s.apply(&[stair(
        1,
        &[[2.5, 0.0]],
        [2.5, 2.5],
        &json!({ "style": "Balanced" }),
    )])
    .unwrap();
    assert_eq!(record(&s, 1).stops.len(), 1, "the turn is kept");
    assert!(shape(&s, 1).points.len() >= 2, "the stair is made");
    let style = s
        .model()
        .stair_styles
        .iter()
        .find(|st| st.name == "Balanced");
    assert!(style.is_some_and(|st| st.balanced));
}

#[test]
fn three_flights_turn_back() {
    let s = made(&[three_flights(1)]);
    let c = shape(&s, 1);
    assert_eq!(record(&s, 1).stops, [7, 4]);
    let x = 7.0 * 0.28 + 0.5;
    let y = 0.5 + 4.0 * 0.28 + 0.5;
    let flights = [
        ([0.0, 0.0], [1.0, 0.0], 7),
        ([x, 0.5], [0.0, 1.0], 4),
        ([x - 0.5, y], [-1.0, 0.0], 1),
    ];
    assert_steps(&c, &flights, &[[x, 0.0], [x, y]]);
}

#[test]
fn the_points_can_be_on_either_side() {
    for (alignment, left) in [("left", -0.5), ("centre", 0.0), ("right", 0.5)] {
        let s = made(&[two_flights(1, &json!({ "alignment": alignment }))]);
        let c = shape(&s, 1);
        // The flight stops at the click, whichever side that is on.
        assert_eq!(record(&s, 1).stops, [9], "{alignment}");
        let corner = [9.0 * 0.28 + 0.5, left];
        let second = [corner[0], left + 0.5];
        let flights = [([0.0, left], [1.0, 0.0], 9), (second, [0.0, 1.0], 4)];
        assert_steps(&c, &flights, &[corner]);
        let points = [
            [0.0, 0.0, 0.0],
            [corner[0] + left, 0.0, 0.0],
            [corner[0] + left, second[1] + 4.0 * 0.28, 0.0],
        ];
        assert!(near_points(&c.points, &points), "{:?}", c.points);
    }
}

#[test]
fn every_setting_does_what_it_says() {
    let mut s = made(&[two_flights(1, &json!({}))]);
    let mut set = |settings: Json| {
        s.apply(&[change(1, &settings)]).unwrap();
        let c = shape(&s, 1);
        (c.steps, c.riser, c)
    };
    // Without a number of steps there are 15, and only the riser changes.
    let (steps, riser, _) = set(json!({ "height": 3.4 }));
    assert_eq!((steps, near(riser, 3.4 / 15.0)), (15, true));
    let (steps, ..) = set(json!({ "tread": 0.3 }));
    assert_eq!(steps, 15);
    let (steps, riser, c) = set(json!({ "steps": 20 }));
    assert_eq!((steps, near(riser, 0.17)), (20, true));
    let corner = 9.0 * 0.3 + 0.5;
    let flights = [([0.0, 0.0], [1.0, 0.0], 9), ([corner, 0.5], [0.0, 1.0], 9)];
    assert_steps(&c, &flights, &[[corner, 0.0]]);
    let (_, _, c) = set(json!({ "width": 1.4, "elevation": 0.5 }));
    let corner = 9.0 * 0.3 + 0.7;
    let flights = [([0.0, 0.0], [1.0, 0.0], 9), ([corner, 0.7], [0.0, 1.0], 9)];
    assert_steps(&c, &flights, &[[corner, 0.0]]);
    let (steps, ..) = set(json!({ "steps": null }));
    assert_eq!(steps, 15);
    let before = shape(&s, 1).frame;
    let words = json!({ "name": "A", "description": "B", "tag": "C", "link_to_level": false });
    let changed = s.apply(&[change(1, &words)]).unwrap();
    assert!(!changed.stairs[0].shape_changed);
    assert_eq!(changed.stairs[0].frame, before);
    assert_eq!(record(&s, 1).settings.tag, "C");
}

#[test]
fn a_new_stair_is_never_refused_for_its_height() {
    // 15 steps make risers of 50 to 300 mm, which is what OPO allows. Otherwise there are as few as can be.
    for (height, steps) in [(0.6, 2), (0.75, 15), (4.5, 15), (4.6, 16), (6.0, 20)] {
        let s = made(&[stair(1, &[], [9.0, 0.0], &json!({ "height": height }))]);
        assert_eq!(shape(&s, 1).steps, steps, "{height} m");
    }
}

#[test]
fn the_panel_hears_about_steps_that_are_not_comfortable() {
    let mut s = made(&[stair(1, &[], [5.0, 0.0], &json!({ "steps": 12 }))]);
    assert_eq!(
        shape(&s, 1).note.unwrap(),
        "Two risers and one tread are 780 mm together. In a comfortable stair that is 540 to \
         700 mm."
    );
    s.apply(&[change(1, &json!({ "steps": 24 }))]).unwrap();
    assert!(shape(&s, 1).note.unwrap().contains("530 mm"));
    // Both limits are still comfortable.
    s.apply(&[change(1, &json!({ "steps": 15, "tread": 0.3 }))])
        .unwrap();
    assert_eq!(shape(&s, 1).note, None);
    s.apply(&[change(1, &json!({ "steps": 20, "tread": 0.24 }))])
        .unwrap();
    assert_eq!(shape(&s, 1).note, None);
    s.apply(&[change(1, &json!({ "steps": 12 }))]).unwrap();
    let mut off = style("Concrete 150 mm", 0.15);
    off["comfort_rule"] = json!(false);
    s.apply(&[edit(
        json!({ "do": "change_stair_style", "name": "Concrete 150 mm", "style": off }),
    )])
    .unwrap();
    assert_eq!(shape(&s, 1).note, None);
    assert_eq!(shape(&s, 1).steps, 12);
}

#[test]
fn dragging_a_point_turns_its_flight_and_stretches_nothing() {
    for alignment in ["left", "centre", "right"] {
        let begin = made(&[
            three_flights(1),
            change(1, &json!({ "alignment": alignment })),
        ]);
        let old = begin.shapes(&[id(1)]).unwrap().stairs.remove(0);
        for (point, to) in [
            (0, [-1.0, 0.8]),
            (1, [3.0, -0.6]),
            (2, [3.1, 3.0]),
            (3, [1.0, 3.4]),
        ] {
            let mut s = made(&[
                three_flights(1),
                change(1, &json!({ "alignment": alignment })),
            ]);
            let what = format!("{alignment} {point}");
            let dragged = s.apply(&[drag(1, point, to)]);
            assert!(dragged.is_ok(), "{what}: {dragged:?}");
            let c = shape(&s, 1);
            assert_eq!((c.steps, c.record.stops.len()), (old.steps, 2), "{what}");
            assert_eq!(c.record.stops, old.record.stops, "{what}");
            // Only its own flight got another direction.
            let turned = point.saturating_sub(1);
            for flight in 0..3 {
                let (new, old) = (c.record.directions[flight], old.record.directions[flight]);
                assert_eq!(near_points(&[new], &[old]), flight != turned, "{what}");
            }
            // The flight points at the cursor, from its other end.
            let other = if point == 0 { 1 } else { point - 1 };
            let (from, now) = (c.points[other], c.points[point]);
            let (a, b) = (
                [now[0] - from[0], now[1] - from[1]],
                [to[0] - from[0], to[1] - from[1]],
            );
            let aside = (a[0] * b[1] - a[1] * b[0]) / a[0].hypot(a[1]) / b[0].hypot(b[1]);
            assert!(aside.abs() < 1e-6, "{what}: {aside}");
            assert!(a[0] * b[0] + a[1] * b[1] > 0.0, "{what}");
            if point < 2 {
                assert!(near_points(&[from], &[old.points[other]]), "{what}");
            }
        }
    }
}

#[test]
fn it_goes_up_to_the_next_level_and_follows_it() {
    let first = LevelList::starting();
    let building = first.buildings[0].id;
    let level = |list: &LevelList, e: Json| {
        let e: LevelEdit = serde_json::from_value(e).unwrap();
        list.apply(&e).unwrap()
    };
    let add = json!({ "do": "add_level", "id": id(50), "building": building });
    let two = level(&first, add);
    let to = |z: f64| json!({ "do": "change_level", "id": id(50), "elevation": z, "linked": true });
    let two = level(&two, to(2.8));
    let two = level(
        &two,
        json!({ "do": "change_level", "id": id(2), "linked": true }),
    );
    let on = |n: u128, z: f64, settings: Json| {
        edit(json!({
            "do": "add_stair", "id": id(n), "start": [0.0, 0.0, z], "towards": [5.0, 0.0],
            "levels": two, "settings": calculated(&settings)
        }))
    };
    let mut s = made(&[
        on(1, 0.0, json!({})),
        on(2, 0.0, json!({ "elevation": 0.4 })),
        on(3, 2.8, json!({ "height": null })),
        on(4, 0.0, json!({ "height": 2.5 })),
        on(5, 0.0, json!({ "link_to_level": false })),
    ]);
    let heights = |s: &Session| [1, 2, 3, 4, 5].map(|n| record(s, n).settings.height);
    let feet = |s: &Session| [1, 2, 3, 4, 5].map(|n| record(s, n).settings.elevation);
    assert!(near_points(&[heights(&s)], &[[2.8, 2.4, 3.0, 2.5, 2.8]]));
    assert!(near_points(&[feet(&s)], &[[0.0, 0.4, 2.8, 0.0, 0.0]]));
    let after = level(&two, to(3.4));
    s.apply(&[Edit::FollowLevels { before: two, after }])
        .unwrap();
    assert!(near(heights(&s)[0], 3.4), "as high as its level");
    assert!(near(heights(&s)[3], 2.5) && near(heights(&s)[4], 2.8));
    assert!(near(feet(&s)[2], 3.4));
    assert_eq!(record(&s, 1).steps(), 15);
}

#[test]
fn drawing_says_what_follows_and_when_the_stair_is_full() {
    let s = session();
    let given = |settings: Json| calculated(&settings).as_object().unwrap().clone();
    let facts = |settings: Json, turns: &[Flat]| {
        let start = [0.0, 0.0, 0.0];
        s.model()
            .stair_facts(&given(settings), start, turns, None)
            .unwrap()
    };
    let f = facts(json!({}), &[]);
    assert_eq!((f.height, f.steps, f.is_full), (3.0, 15, false));
    assert!(near(f.riser, 0.2) && f.note.is_none());
    assert!(facts(json!({ "steps": 10 }), &[]).note.is_some());
    // A landing and one more tread must fit after a stop.
    assert!(!facts(json!({}), &[[12.0 * 0.28, 0.0]]).is_full);
    assert!(facts(json!({}), &[[13.0 * 0.28, 0.0]]).is_full);
    // A click at the end is a normal finish; a click far past the steps says where they ran out.
    assert!(facts(json!({}), &[[13.0 * 0.28, 0.0]]).ends_at.is_none());
    let past = facts(json!({}), &[[30.0, 0.0]]);
    assert!(past.is_full && past.ends_at.is_some());
    let s = made(&[stair(1, &[[20.0, 0.0]], [20.0, 5.0], &json!({}))]);
    assert!(record(&s, 1).stops.is_empty(), "one flight to its end");
    // Straight ahead, or nearly, is the same flight.
    let s = made(&[stair(1, &[[1.0, 0.0], [2.5, 0.2]], [2.5, 4.0], &json!({}))]);
    assert_eq!(record(&s, 1).stops, [9]);
    // The last flight goes straight on without a cursor, or with one on the last click.
    let s = made(&[stair(1, &[[2.5, 0.0]], [2.5, 0.05], &json!({}))]);
    assert_eq!(record(&s, 1).directions, [[1.0, 0.0]]);
}

#[test]
fn what_cannot_be_made_is_refused_with_the_reason() {
    let mut s = made(&[two_flights(1, &json!({}))]);
    let cases = [
        (
            json!({ "width": 0.3 }),
            "width must be between 400 and 4000",
        ),
        (
            json!({ "height": 0.05, "steps": 15 }),
            "height must be between 100",
        ),
        (json!({ "steps": 8 }), "need at least 12 steps"),
        (json!({ "steps": 70 }), "riser must be between 50 and 300"),
        (json!({ "steps": 0 }), "need at least"),
        (json!({ "tread": 0.0 }), "The tread"),
        (json!({ "height": null }), "Type the height"),
        (json!({ "style": "No such" }), "No such"),
    ];
    for (settings, reason) in cases {
        let message = refused(&mut s, &change(1, &settings));
        assert!(message.contains(reason), "{settings}: {message}");
    }
    let thick = edit(json!({ "do": "add_stair_style", "style": style("Thick", 0.6) }));
    let message = refused(&mut s, &thick);
    assert!(message.contains("between 40 and 500 mm"), "{message}");
    // Back on itself at one landing, and hardly a turn at all.
    let message = refused(&mut s, &stair(2, &[[2.5, 0.0]], [0.0, 0.0], &json!({})));
    assert!(message.contains("two landings"), "{message}");
    let message = refused(&mut s, &drag(1, 2, [9.0, 0.5]));
    assert!(message.contains("at least 15°"), "{message}");
    // A slab that is thicker than the first flight is high.
    let thick = edit(json!({ "do": "add_stair_style", "style": style("Thick", 0.4) }));
    s.apply(&[thick]).unwrap();
    let short = json!({ "style": "Thick" });
    s.apply(&[stair(2, &[[0.28, 0.0]], [0.28, 4.0], &short)])
        .unwrap();
    assert_eq!(record(&s, 2).stops, [3], "drawing keeps to the fewest");
    s.apply(&[stair(3, &[[0.28, 0.0]], [0.28, 4.0], &json!({}))])
        .unwrap();
    assert_eq!(record(&s, 3).stops, [1]);
    let message = refused(&mut s, &change(3, &short));
    assert!(message.contains("at least 3 treads"), "{message}");
}

#[test]
fn styles_change_every_stair_that_has_them() {
    let mut s = made(&[
        edit(json!({ "do": "add_stair_style", "style": style("Thin", 0.1) })),
        two_flights(1, &json!({ "style": "Thin" })),
        two_flights(2, &json!({})),
    ]);
    let volume = shape(&s, 1).volume;
    let thicker = json!({
        "do": "change_stair_style", "name": "Thin", "style": style("Thicker", 0.2)
    });
    let changes = s.apply(&[edit(thicker)]).unwrap();
    assert_eq!(changes.stairs.len(), 1);
    assert_eq!(changes.stair_styles.unwrap().styles.len(), 2);
    assert!(shape(&s, 1).volume > volume);
    assert_eq!(record(&s, 1).settings.style, "Thicker");
    let delete = |name: &str| edit(json!({ "do": "delete_stair_style", "name": name }));
    assert!(refused(&mut s, &delete("Thicker")).contains("Thicker"));
    s.apply(&[
        change(1, &json!({ "style": "Concrete 150 mm" })),
        delete("Thicker"),
    ])
    .unwrap();
    assert!(near(shape(&s, 1).volume, shape(&s, 2).volume));
}

#[test]
fn moving_turning_mirroring_and_copying_keep_the_steps() {
    let (sin, cos) = 40.0_f64.to_radians().sin_cos();
    type Map = Box<dyn Fn(Space) -> Space>;
    let ways: [(Json, Map); 3] = [
        (
            json!({ "kind": "move", "by": [1.0, 2.0, 3.0] }),
            Box::new(|p| [p[0] + 1.0, p[1] + 2.0, p[2] + 3.0]),
        ),
        (
            json!({ "kind": "rotate", "centre": [0.0, 0.0], "angle": 40.0 }),
            Box::new(move |p| [p[0] * cos - p[1] * sin, p[0] * sin + p[1] * cos, p[2]]),
        ),
        (
            json!({ "kind": "mirror", "point": [0.0, 0.0], "direction": [1.0, 0.0] }),
            Box::new(|p| [p[0], -p[1], p[2]]),
        ),
    ];
    let mut s = made(&[two_flights(1, &json!({ "alignment": "left", "name": "A" }))]);
    let old = shape(&s, 1);
    for (by, map) in ways {
        let copy = edit(json!({ "do": "copy", "ids": [[id(1), id(2)]], "by": by }));
        s.apply(&[copy]).unwrap();
        let new = shape(&s, 2);
        let expected: Vec<Space> = old.points.iter().map(|p| map(*p)).collect();
        assert!(near_points(&new.points, &expected), "{by}");
        assert!(near(new.volume, old.volume), "{by}");
        assert_eq!(new.record.settings.name, "A");
        let mut solid = 0;
        for i in 0..40 {
            for j in 0..30 {
                let [x, y] = [
                    0.0137 + f64::from(i) * 0.0917,
                    -1.0243 + f64::from(j) * 0.0917,
                ];
                for z in [0.1, 0.9, 1.75, 2.3, 2.7] {
                    let there = has(&old, [x, y, z]);
                    solid += usize::from(there);
                    assert_eq!(there, has(&new, map([x, y, z])), "{by}: {x} {y} {z}");
                }
            }
        }
        assert!(solid > 100);
        s.apply(&[edit(json!({ "do": "delete", "ids": [id(2)] }))])
            .unwrap();
    }
    let up = json!({ "kind": "scale", "centre": [0, 0, 0], "direction": [0, 0, 1], "factor": 2.0 });
    s.apply(&[edit(json!({ "do": "transform", "ids": [id(1)], "by": up }))])
        .unwrap();
    let settings = &record(&s, 1).settings;
    assert!(near(settings.height, 6.0) && near(settings.tread, 0.28));
}

#[test]
fn another_unit_changes_the_size_and_going_back_restores_it() {
    let mut s = made(&[three_flights(1)]);
    let before = s.model().clone();
    let old = shape(&s, 1);
    let unit = |factor: f64| edit(json!({ "do": "change_unit", "ids": [id(1)], "factor": factor }));
    let changes = s.apply(&[unit(1000.0)]).unwrap();
    assert!(changes.problems.is_empty(), "{:?}", changes.problems);
    let new = shape(&s, 1);
    assert_eq!(
        (new.steps, new.scale, &new.note),
        (old.steps, 1000.0, &None)
    );
    assert!((new.volume / old.volume / 1e9 - 1.0).abs() < 1e-9);
    for (a, b) in new.points.iter().zip(&old.points) {
        assert!((0..3).all(|i| (a[i] - b[i] * 1e3).abs() < 1e-3));
    }
    assert!(has(&new, [1000.0, 0.0, 799.0]) && !has(&new, [1000.0, 0.0, 801.0]));
    s.apply(&[unit(0.001)]).unwrap();
    assert!(near_points(&shape(&s, 1).points, &old.points));
    assert_eq!(record(&s, 1).stops, before.stairs[&id(1)].stops);
}

#[test]
fn a_saved_model_and_an_undo_bring_it_back() {
    let mut s = made(&[
        edit(json!({ "do": "add_stair_style", "style": style("Thin", 0.1) })),
        two_flights(1, &json!({ "style": "Thin", "alignment": "right" })),
        three_flights(2),
    ]);
    let stairs: Vec<&Stair> = s.model().stairs.values().collect();
    let styles = json!({ "version": 1, "styles": s.model().stair_styles });
    let file = edit(json!({ "do": "restore", "stairs": stairs, "stair_styles": styles }));
    let mut other = session();
    assert!(other.load_all(&file).unwrap().problems.is_empty());
    assert_eq!(other.model(), s.model());
    // Without the list, the styles come from the objects.
    let mut third = session();
    third
        .load_all(&edit(json!({ "do": "restore", "stairs": stairs })))
        .unwrap();
    assert_eq!(third.model().stair_styles, s.model().stair_styles);
    let mut newer = json!(stairs[0]);
    newer["version"] = json!(curvalite_core::versions::reads::STAIR + 1);
    let file = edit(json!({ "do": "restore", "stairs": [newer] }));
    assert!(other.load_all(&file).unwrap_err().0.contains("newer"));
    // An undo restores the record and removes what was new.
    let before = s.model().clone();
    s.apply(&[drag(1, 2, [4.5, 3.0]), three_flights(3)])
        .unwrap();
    let undo = json!({ "do": "restore", "stairs": [before.stairs[&id(1)]], "removed": [id(3)] });
    s.apply(&[edit(undo)]).unwrap();
    assert_eq!(*s.model(), before);
}

#[test]
fn a_preview_is_the_stair_that_will_be_there() {
    let s = session();
    let preview = s.preview(&[two_flights(1, &json!({}))]).unwrap();
    assert!(s.model().stairs.is_empty());
    let lines = &preview.objects[0].lines;
    let top = lines.iter().flatten().map(|p| p[2]).fold(0.0, f64::max);
    assert!(near(top, 14.0 * 0.2), "{top}");
}

#[test]
fn step_numbers_are_120_mm_high_whatever_the_tread() {
    let mut s = made(&[two_flights(1, &json!({}))]);
    let small = s.cut_lines(1.1)[0]
        .texts
        .iter()
        .map(|t| t.height)
        .collect::<Vec<_>>();
    assert!(
        !small.is_empty() && small.iter().all(|h| near(*h, 0.12)),
        "{small:?}"
    );
    s.apply(&[change(1, &json!({ "tread": 0.4 }))]).unwrap();
    let wide = s.cut_lines(1.1)[0]
        .texts
        .iter()
        .map(|t| t.height)
        .collect::<Vec<_>>();
    assert!(
        !wide.is_empty() && wide.iter().all(|h| near(*h, 0.12)),
        "{wide:?}"
    );
}

#[test]
fn a_plan_shows_the_lower_part_and_the_part_above_apart() {
    let mut s = made(&[two_flights(1, &json!({}))]);
    // At 1.1 m: above step 5, so below the sixth.
    let cut = s.cut_lines(1.1);
    assert_eq!(cut.len(), 1);
    let numbers: Vec<&str> = cut[0].texts.iter().map(|t| t.text.as_str()).collect();
    assert_eq!(numbers, ["1", "2", "3", "4", "5"]);
    let third = &cut[0].texts[2];
    assert!(
        near(third.at[0], 2.5 * 0.28) && near(third.at[1], 0.25),
        "{third:?}"
    );
    assert!(near(third.at[2], 1.1));
    let all = cut[0].lines.iter().flatten();
    assert!(all.clone().all(|p| near(p[2], 1.1)));
    let with_arrow = cut[0].lines.len();
    let above = s.overhead(1.1, None);
    let points: Vec<&Space> = above[0].lines.iter().flatten().collect();
    let first = points.iter().map(|p| p[0]).fold(f64::INFINITY, f64::min);
    assert!(near(first, 5.0 * 0.28), "{first}");
    assert!(points.iter().all(|p| near(p[2], 3.0)));
    // Each side of the first flight is one dashed line, not one for each step.
    let side = above[0]
        .lines
        .iter()
        .filter(|l| near(l[0][1], -0.5) && near(l[1][1], -0.5));
    assert_eq!(side.count(), 1);
    let mut quiet = style("Concrete 150 mm", 0.15);
    quiet["shows_arrow"] = json!(false);
    quiet["shows_numbers"] = json!(false);
    s.apply(&[edit(
        json!({ "do": "change_stair_style", "name": "Concrete 150 mm", "style": quiet }),
    )])
    .unwrap();
    let cut = s.cut_lines(1.1);
    assert!(cut[0].texts.is_empty());
    assert!(!cut[0].lines.is_empty() && cut[0].lines.len() < with_arrow);
    assert!(s.cut_lines(3.2).is_empty() && s.overhead(3.2, None).is_empty());
    // One that starts higher is wholly above, unless it belongs to the next level.
    s.apply(&[change(1, &json!({ "elevation": 2.0 }))]).unwrap();
    assert!(s.cut_lines(1.1).is_empty());
    assert_eq!(s.overhead(1.1, Some(3.0)).len(), 1);
    assert!(s.overhead(1.1, Some(2.0)).is_empty());
}

fn slab(settings: &Json) -> Edit {
    edit(json!({
        "do": "add_slab", "id": id(9),
        "outline": { "kind": "rectangle", "from": [-2.0, -2.0], "to": [6.0, 4.0], "along": [1.0, 0.0] },
        "settings": settings
    }))
}

fn subtract(free_height: f64) -> Edit {
    edit(json!({
        "do": "subtract_stair", "id": id(9), "stair": id(1), "free_height": free_height
    }))
}

#[test]
fn the_slab_gets_the_hole_that_the_stair_needs() {
    let mut s = made(&[
        slab(&json!({ "elevation": 3.0 })),
        two_flights(1, &json!({})),
    ]);
    let whole = s.shapes(&[id(9)]).unwrap().slabs.remove(0);
    let bottom = 3.0 - whole.thickness;
    let before = s.model().clone();
    s.apply(&[subtract(2.0)]).unwrap();
    let cut = s.shapes(&[id(9)]).unwrap().slabs.remove(0);
    // The steps with less than two metres under the slab: the first is the one after these.
    let free = ((bottom - 2.0) / 0.2).floor();
    assert!((1.0..9.0).contains(&free), "{free}");
    let hole = (9.0 - free) * 0.28 + 1.0 + 4.0 * 0.28;
    assert!(
        near(whole.area - cut.area, hole),
        "{} {hole}",
        whole.area - cut.area
    );
    assert_eq!(cut.corners.len(), 2, "one hole");
    let left = cut.corners[1].iter().map(|p| p[0]).fold(9.0, f64::min);
    assert!(near(left, free * 0.28), "{left}");
    // The hole stays where it is when the stair goes.
    s.apply(&[change(1, &json!({ "width": 0.8 }))]).unwrap();
    assert!(near(s.shapes(&[id(9)]).unwrap().slabs[0].area, cut.area));
    let message = refused(&mut s, &subtract(2.0));
    assert_eq!(
        message,
        "The slab has this hole already, so nothing was changed."
    );
    // Less free height is a smaller hole, and none at all is no hole.
    let mut other = session();
    let stairs: Vec<&Stair> = before.stairs.values().collect();
    let slabs: Vec<_> = before.slabs.values().collect();
    other
        .load_all(&edit(
            json!({ "do": "restore", "stairs": stairs, "slabs": slabs }),
        ))
        .unwrap();
    other.apply(&[subtract(1.0)]).unwrap();
    let smaller = other.shapes(&[id(9)]).unwrap().slabs.remove(0);
    assert!(smaller.area > cut.area);
}

#[test]
fn a_hole_that_makes_no_sense_is_refused() {
    let mut s = made(&[
        slab(&json!({ "elevation": 0.0 })),
        two_flights(1, &json!({})),
    ]);
    let message = refused(&mut s, &subtract(2.0));
    assert_eq!(message, "The slab is not above the stair.");
    let up = |z: f64| {
        edit(json!({ "do": "change_slabs", "ids": [id(9)], "settings": { "elevation": z } }))
    };
    s.apply(&[up(8.0)]).unwrap();
    assert!(refused(&mut s, &subtract(2.0)).contains("already"));
    assert!(refused(&mut s, &subtract(-1.0)).contains("less than zero"));
    s.apply(&[up(3.0)]).unwrap();
    s.apply(&[edit(json!({
        "do": "transform", "ids": [id(1)], "by": { "kind": "move", "by": [30.0, 0.0, 0.0] }
    }))])
    .unwrap();
    let message = refused(&mut s, &subtract(2.0));
    assert_eq!(message, "The stair does not overlap the slab.");
}

#[test]
fn a_plan_drawing_has_the_numbers_and_knows_when_they_change() {
    let mut s = made(&[two_flights(1, &json!({}))]);
    let levels = LevelList::starting();
    let source = || Source {
        id: id(1),
        low: [0.0, -0.5, 0.0],
        high: [3.52, 1.62, 2.8],
        shape: "a".into(),
    };
    let new = DrawingEdit::NewPlan {
        level: levels.buildings[0].levels[0].id,
        corners: [[-1.0, -1.0], [5.0, 4.0]],
        outline: None,
        settings: Default::default(),
    };
    let drawn = s.drawing(&levels, None, Some(&new), Some(&[source()]), true);
    let drawn = drawn.unwrap();
    let content = drawn.content.unwrap();
    assert_eq!(content.cut, [id(1)]);
    let up = drawn.view.unwrap().cut.point[2];
    assert_eq!(content.texts.len() as f64, (up / 0.2 + 1e-9).floor());
    assert_eq!((content.lines.len(), content.overhead.len()), (1, 1));
    let is_current = |s: &Session| {
        let now = s.drawing(
            &levels,
            Some(drawn.drawing.clone()),
            None,
            Some(&[source()]),
            false,
        );
        now.unwrap().content.unwrap().is_current
    };
    assert!(is_current(&s));
    let mut quiet = style("Concrete 150 mm", 0.15);
    quiet["shows_numbers"] = json!(false);
    s.apply(&[edit(
        json!({ "do": "change_stair_style", "name": "Concrete 150 mm", "style": quiet }),
    )])
    .unwrap();
    assert!(!is_current(&s));
}

fn rule(on: bool, lowest: f64, highest: f64) -> Edit {
    let mut s = style("Concrete 150 mm", 0.15);
    s["comfort_rule"] = json!(on);
    s["comfort_lowest"] = json!(lowest);
    s["comfort_highest"] = json!(highest);
    edit(json!({ "do": "change_stair_style", "name": "Concrete 150 mm", "style": s }))
}

#[test]
fn the_comfort_rule_starts_on_and_its_limits_can_be_typed_in_the_style() {
    let mut s = made(&[stair(1, &[], [5.0, 0.0], &json!({ "steps": 12 }))]);
    let styles = s.model().stair_styles.clone();
    assert!(styles[0].comfort_rule);
    assert!(near(styles[0].comfort_lowest, 0.54) && near(styles[0].comfort_highest, 0.70));
    // 12 steps of 250 mm are 780 mm together: above 700, but fine under a limit of 800.
    s.apply(&[rule(true, 0.54, 0.80)]).unwrap();
    assert_eq!(shape(&s, 1).note, None);
    s.apply(&[rule(true, 0.54, 0.76)]).unwrap();
    assert!(shape(&s, 1).note.unwrap().contains("540 to 760 mm"));
    // A change of the rule changes no stair that is there.
    assert_eq!(shape(&s, 1).steps, 12);
}

#[test]
fn the_lowest_sum_has_to_be_smaller_than_the_highest() {
    let mut s = made(&[stair(1, &[], [5.0, 0.0], &json!({}))]);
    let message = refused(&mut s, &rule(true, 0.7, 0.54));
    assert_eq!(
        message,
        "The lowest sum has to be smaller than the highest."
    );
    refused(&mut s, &rule(true, 0.6, 0.6));
}

#[test]
fn the_first_step_number_is_one_unless_it_is_set_and_can_be_zero_or_negative() {
    assert_eq!(StairSettings::default().first_step, 1);
    let mut s = made(&[two_flights(1, &json!({}))]);
    let numbers = |s: &Session| -> Vec<String> {
        s.cut_lines(1.1)[0]
            .texts
            .iter()
            .map(|t| t.text.clone())
            .collect()
    };
    assert_eq!(numbers(&s), ["1", "2", "3", "4", "5"]);
    for (first, expected) in [
        (0, ["0", "1", "2", "3", "4"]),
        (-2, ["-2", "-1", "0", "1", "2"]),
        (10, ["10", "11", "12", "13", "14"]),
    ] {
        s.apply(&[change(1, &json!({ "first_step": first }))])
            .unwrap();
        assert_eq!(numbers(&s), expected, "first step {first}");
    }
}

#[test]
fn the_clearance_contour_is_the_hole_that_a_stair_needs() {
    let s = made(&[two_flights(1, &json!({}))]);
    let all = s.model().stair_clearance(id(1), 2.0, 0.2).unwrap();
    assert!(near(all.z, 3.0));
    // The steps that have 2 m free under a slab 0.2 m thick, at 3 m: from the 9th step of 15 up the stair is cleared.
    assert!(!all.outlines.is_empty() && all.outlines.iter().all(|r| r.len() >= 4));
    // With nothing to keep free, no step needs a hole.
    assert!(s.model().stair_clearance(id(1), 0.0, 0.0).is_err());
    // A very tall room needs the whole stair, and it is one outline for flights and landing that touch.
    assert_eq!(
        s.model()
            .stair_clearance(id(1), 10.0, 0.2)
            .unwrap()
            .outlines
            .len(),
        1
    );
    assert!(s.model().stair_clearance(id(1), -1.0, 0.2).is_err());
    assert!(s.model().stair_clearance(id(1), 2.0, f64::NAN).is_err());
}

#[test]
fn a_style_with_a_material_for_a_part_saves_its_stairs_as_version_nine() {
    let mut parts = style("Parts", 0.15);
    parts["part_materials"] = json!({ "Treads": "timber" });
    let mut s = made(&[edit(json!({ "do": "add_stair_style", "style": parts }))]);
    s.apply(&[two_flights(1, &json!({ "style": "Parts" }))])
        .unwrap();
    assert_eq!(
        record(&s, 1).version,
        curvalite_core::versions::STAIR_PART_LOOKS
    );
    // A plain style keeps the number it had before.
    let mut plain = made(&[edit(
        json!({ "do": "add_stair_style", "style": style("Plain", 0.15) }),
    )]);
    plain
        .apply(&[two_flights(1, &json!({ "style": "Plain" }))])
        .unwrap();
    assert!(record(&plain, 1).version < curvalite_core::versions::STAIR_PART_LOOKS);
}

#[test]
fn a_style_material_for_a_part_is_the_material_of_that_part() {
    let mut parts = style("Parts", 0.15);
    // A stair without boards has flights and corner steps, not treads.
    parts["part_materials"] = json!({ "Flights": "timber" });
    let mut s = made(&[edit(json!({ "do": "add_stair_style", "style": parts }))]);
    s.apply(&[two_flights(1, &json!({ "style": "Parts" }))])
        .unwrap();
    let shape = s.shapes(&[id(1)]).unwrap().stairs.remove(0);
    let flights: Vec<_> = shape.parts.iter().filter(|p| p.name == "Flights").collect();
    assert!(!flights.is_empty());
    assert!(
        flights
            .iter()
            .all(|p| p.material.as_deref() == Some("timber"))
    );
}

#[test]
fn a_style_with_curved_landings_saves_as_version_ten_and_still_builds() {
    let mut curved = style("Curved", 0.15);
    curved["curved_landings"] = json!(true);
    let mut s = made(&[edit(json!({ "do": "add_stair_style", "style": curved }))]);
    s.apply(&[two_flights(1, &json!({ "style": "Curved" }))])
        .unwrap();
    assert_eq!(
        record(&s, 1).version,
        curvalite_core::versions::STAIR_CURVED_LANDINGS
    );
    let shape = s.shapes(&[id(1)]).unwrap().stairs.remove(0);
    assert!(shape.solid.is_some(), "the curved landings are made");
}

#[test]
fn a_stair_keeps_its_parts_named_as_opo_gives_them() {
    let plain = made(&[stair(1, &[[2.5, 0.0]], [2.5, 3.0], &json!({}))]);
    let parts = shape(&plain, 1).parts;
    assert!(!parts.is_empty());
    assert!(parts.iter().all(|p| !p.name.is_empty()));
    // A flat flight is a part of its own, named Landings, and so is the landing before it.
    let mut flat = made(&[stair(1, &[[2.5, 0.0]], [2.5, 3.0], &json!({}))]);
    flat.apply(&[change(1, &json!({ "flat_flights": "2" }))])
        .unwrap();
    let flat_parts = shape(&flat, 1).parts;
    assert_eq!(
        flat_parts.iter().filter(|p| p.name == "Landings").count(),
        2
    );
}

#[test]
fn the_panel_names_flat_flights_by_number() {
    let mut s = made(&[stair(1, &[[2.5, 0.0]], [2.5, 3.0], &json!({}))]);
    // Text from the panel, and a list, both make flight 2 flat.
    s.apply(&[change(1, &json!({ "flat_flights": "2" }))])
        .unwrap();
    assert!(record(&s, 1).flat[1] > 0.0 && record(&s, 1).flat[0] == 0.0);
    // The panel shows the flat flights from the stair, and keeps them through another change.
    assert_eq!(record(&s, 1).settings.flat_flights, "2");
    s.apply(&[change(1, &json!({ "name": "Main" }))]).unwrap();
    assert_eq!(record(&s, 1).settings.flat_flights, "2");
    s.apply(&[change(1, &json!({ "flat_flights": [] }))])
        .unwrap();
    assert!(record(&s, 1).flat.iter().all(|l| *l == 0.0));
    assert_eq!(record(&s, 1).settings.flat_flights, "");
    // A flat first flight would lie below the floor by its slab, so it is refused, and nothing changes.
    let error = s
        .apply(&[change(1, &json!({ "flat_flights": "1" }))])
        .unwrap_err();
    assert!(error.0.contains("lower than the slab"), "{}", error.0);
    assert_eq!(record(&s, 1).settings.flat_flights, "");
    // A flight that the stair does not have is refused, and nothing changes.
    let before = record(&s, 1).flat.clone();
    assert!(
        s.apply(&[change(1, &json!({ "flat_flights": "3" }))])
            .is_err()
    );
    assert_eq!(record(&s, 1).flat, before);
}

#[test]
fn a_flat_flight_keeps_its_length_and_its_steps_go_to_the_flight_before() {
    let plain = made(&[stair(1, &[[2.5, 0.0]], [2.5, 3.0], &json!({}))]);
    let mut flat = made(&[stair(1, &[[2.5, 0.0]], [2.5, 3.0], &json!({}))]);
    flat.apply(&[change(1, &json!({ "flat": [false, true] }))])
        .unwrap();
    let p = record(&plain, 1).points().unwrap();
    let f = record(&flat, 1).points().unwrap();
    let dist = |a: [f64; 3], b: [f64; 3]| ((a[0] - b[0]).powi(2) + (a[1] - b[1]).powi(2)).sqrt();
    let length = record(&flat, 1).flat[1];
    assert!(length > 0.0);
    assert_eq!(record(&flat, 1).flat[0], 0.0);
    // The flat flight keeps the length it was drawn over.
    assert!((dist(f[1], f[2]) - dist(p[1], p[2])).abs() < 1e-6);
    // Its steps go to the flight before it, so that flight is longer by exactly that length.
    assert!((dist(f[0], f[1]) - dist(p[0], p[1]) - length).abs() < 1e-6);
    // The rise and the steps are the same: the foot and the top stay level, as before.
    assert_eq!(f[0][2], p[0][2]);
    assert!(record(&flat, 1).version > record(&plain, 1).version);
}

#[test]
fn a_flat_flight_in_the_middle_stays_where_it_was_clicked() {
    // Flight, flat, flight: the steps of the flat flight go to the last flight, at the end of the
    // stair. The flight before the flat one does not grow, so the flat part stays where it was drawn.
    let plain = made(&[three_flights(1)]);
    let mut flat = made(&[three_flights(1)]);
    flat.apply(&[change(1, &json!({ "flat": [false, true, false] }))])
        .unwrap();
    let p = record(&plain, 1).points().unwrap();
    let f = record(&flat, 1).points().unwrap();
    let dist = |a: [f64; 3], b: [f64; 3]| ((a[0] - b[0]).powi(2) + (a[1] - b[1]).powi(2)).sqrt();
    // The first flight and the point where the flat part starts are where they were.
    assert!((dist(f[0], f[1]) - dist(p[0], p[1])).abs() < 1e-6);
    assert!(dist(f[1], p[1]) < 1e-6);
    // The flat part is as long as the flight it was drawn as.
    assert!((dist(f[1], f[2]) - dist(p[1], p[2])).abs() < 1e-6);
    // The last flight takes the flat length and the landing that the flat part replaces: a flat part is
    // the landing at its level, so the stop after it is not a step of its own.
    let length = record(&flat, 1).flat[1];
    let tread = record(&flat, 1).settings.tread;
    assert!((dist(f[2], f[3]) - dist(p[2], p[3]) - length - tread).abs() < 1e-6);
    // The same number of steps, so the same rise.
    assert_eq!(shape(&flat, 1).steps, shape(&plain, 1).steps);
    // The flat part adds volume to the stair.
    assert!(shape(&flat, 1).volume > shape(&plain, 1).volume);
}
