//! Walls and slabs cut each other, layer by layer (docs/behaviour/27).

mod common;

use common::{contains, id, middle, session, styled};
use curvalite_core::{Edit, Session};
use serde_json::json;

const OUTSIDE: &str = "Outside wall 350 mm";

fn slab(n: u128, elevation: f64) -> Edit {
    let boundary = [[0.0, -1.0], [4.0, -1.0], [4.0, 1.0], [0.0, 1.0]];
    serde_json::from_value(json!({
        "do": "add_slab", "id": id(n),
        "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
        "settings": { "elevation": elevation }
    }))
    .unwrap()
}

/// A wall of 4 m along x at y = 0, with a core of 200 mm between finishes, and a slab of 4 by 2 m
/// round it with its top at 1 m: screed 60 mm, insulation 30 mm and a core of 200 mm below.
fn crossing() -> Session {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab(2, 1.0)])
        .unwrap();
    s
}

#[test]
fn the_core_of_a_slab_cuts_the_finish_layers_of_a_wall_and_the_core_of_a_wall_cuts_the_slab() {
    let s = crossing();
    let wall = common::shape(&s, 1).parts;
    let slab = s.shapes(&[id(2)]).unwrap().slabs.remove(0).parts;
    assert_eq!(wall.len(), 4, "a solid for each layer of the wall");
    assert_eq!(slab.len(), 3, "and of the slab");
    // The layers of the wall from its right: plaster, blocks, insulation, render.
    let (plaster, blocks, insulation, render) =
        (&wall[0].body, &wall[1].body, &wall[2].body, &wall[3].body);
    let y = |b| middle(b);
    let (core_y, ins_y) = (y(blocks), y(insulation));
    let at = |b, y, z| contains(b, [2.0, y, z]);
    // Above and below the slab nothing is cut.
    assert!(at(insulation, ins_y, 2.0) && at(insulation, ins_y, 0.2));
    // Through the core of the slab (0.71 to 0.91 m) only the core of the wall goes on.
    assert!(at(blocks, core_y, 0.8), "core against core: the wall");
    for (b, name) in [
        (plaster, "plaster"),
        (insulation, "insulation"),
        (render, "render"),
    ] {
        assert!(!at(b, y(b), 0.8), "the core of the slab cuts the {name}");
    }
    // Between the screed and the insulation of the slab, two finishes: both stay whole.
    assert!(
        at(insulation, ins_y, 0.92),
        "finish against finish: nobody gives way"
    );
    // The slab: the core of the wall takes its space from every layer of it. Its frame starts at
    // (0, -1) and its top is at 1 m.
    let probe = |b: &opo_engine::Body, y: f64, z: f64| contains(b, [2.0, y + 1.0, z - 1.0]);
    let (screed, insulation_slab, concrete) = (&slab[0].body, &slab[1].body, &slab[2].body);
    assert!(
        probe(concrete, 0.8, 0.8),
        "away from the wall the core is whole"
    );
    assert!(!probe(concrete, core_y, 0.8), "core against core: the wall");
    assert!(!probe(screed, core_y, 0.97) && !probe(insulation_slab, core_y, 0.925));
    assert!(
        probe(screed, 0.8, 0.97),
        "away from the wall the screed is whole"
    );
    assert!(
        probe(screed, y(plaster), 0.97),
        "screed against the plaster of the wall: finish against finish, nobody gives way"
    );
}

#[test]
fn a_slab_and_a_wall_that_do_not_touch_stay_as_they_were() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab(2, 5.0)])
        .unwrap();
    assert!(common::shape(&s, 1).parts.is_empty());
    assert!(s.shapes(&[id(2)]).unwrap().slabs[0].parts.is_empty());
}

#[test]
fn moving_the_slab_away_gives_the_wall_its_layers_back() {
    let mut s = crossing();
    s.apply(&[Edit::Transform {
        ids: vec![id(2)],
        by: curvalite_core::Transform::Move {
            by: [0.0, 0.0, 10.0],
        },
    }])
    .unwrap();
    let whole = common::shape(&s, 1);
    assert!(whole.parts.is_empty(), "the wall is whole again");
}

/// A slab of 4 by 2 m from `x`, with the style of one core layer of 200 mm.
fn plain_slab(n: u128, x: f64) -> Edit {
    let boundary = [[x, 0.0], [x + 4.0, 0.0], [x + 4.0, 2.0], [x, 2.0]];
    serde_json::from_value(json!({
        "do": "add_slab", "id": id(n),
        "outline": { "kind": "area", "area": { "boundary": boundary, "holes": [] } },
        "settings": { "style": "Concrete 200 mm", "elevation": 0.0 }
    }))
    .unwrap()
}

#[test]
fn of_two_slabs_with_a_core_the_one_listed_first_keeps_the_space() {
    let mut s = session();
    s.apply(&[plain_slab(2, 0.0)]).unwrap();
    s.apply(&[plain_slab(3, 2.0)]).unwrap();
    let parts = |s: &Session, n: u128| s.shapes(&[id(n)]).unwrap().slabs.remove(0).parts;
    assert!(parts(&s, 2).is_empty(), "the first slab stays whole");
    let second = parts(&s, 3);
    assert_eq!(second.len(), 1);
    // The second one loses the 2 m that it shares: its frame starts at (2, 0).
    assert!(
        !contains(&second[0].body, [0.5, 1.0, -0.1]),
        "the shared part is gone"
    );
    assert!(
        contains(&second[0].body, [3.0, 1.0, -0.1]),
        "the rest stays"
    );
}

#[test]
fn a_slab_added_later_reports_the_wall_it_cuts_as_changed() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    let c = s.apply(&[slab(2, 1.0)]).unwrap();
    let wall = c
        .walls
        .iter()
        .find(|w| w.record.id == id(1))
        .expect("the wall is reported");
    assert!(wall.shape_changed, "its solid has changed");
    assert!(wall.solid.is_some());
}

fn column(n: u128, at: [f64; 3]) -> Edit {
    serde_json::from_value(
        json!({ "do": "add_member", "id": id(n), "kind": "column", "start": at }),
    )
    .unwrap()
}

#[test]
fn a_column_takes_its_space_from_the_wall_and_gives_it_back() {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0])])
        .unwrap();
    let solid = |s: &Session| common::shape(s, 1).solid.unwrap();
    assert!(contains(&solid(&s), [2.0, 0.0, 1.0]));
    s.apply(&[column(2, [2.0, 0.0, 0.0])]).unwrap();
    assert!(
        !contains(&solid(&s), [2.0, 0.0, 1.0]),
        "the column is in it"
    );
    assert!(contains(&solid(&s), [1.0, 0.0, 1.0]), "the rest stays");
    // Moving it away gives the space back.
    s.apply(&[Edit::Transform {
        ids: vec![id(2)],
        by: curvalite_core::Transform::Move {
            by: [0.0, 10.0, 0.0],
        },
    }])
    .unwrap();
    assert!(contains(&solid(&s), [2.0, 0.0, 1.0]));
}

#[test]
fn a_column_takes_its_space_from_every_layer_of_a_wall() {
    // The slab makes a solid for each layer.
    let mut s = crossing();
    s.apply(&[column(3, [2.0, 0.0, 0.0])]).unwrap();
    let wall = common::shape(&s, 1);
    assert_eq!(wall.parts.len(), 4, "a solid for each layer of the wall");
    let mut inside = 0;
    for part in &wall.parts {
        let y = middle(&part.body);
        let name = part.part.as_deref().unwrap_or("?");
        // The column is about 300 mm deep: the layers at the edges of the wall can stand outside it.
        if y.abs() < 0.1 {
            assert!(!contains(&part.body, [2.0, y, 2.0]), "{name} is cut");
            inside += 1;
        }
        assert!(contains(&part.body, [1.0, y, 2.0]), "{name} stays");
    }
    assert!(inside >= 2, "the layers in the middle: {inside}");
}

#[test]
fn slabs_made_in_one_go_stay_whole() {
    let mut s = session();
    s.apply(&[plain_slab(2, 0.0), plain_slab(3, 2.0)]).unwrap();
    for n in [2, 3] {
        let parts = s.shapes(&[id(n)]).unwrap().slabs.remove(0).parts;
        assert!(parts.is_empty(), "slab {n} is whole");
    }
    let orders: Vec<u64> = s.model().slabs.values().map(|s| s.order).collect();
    assert_eq!(orders, [0, 0], "they need none");
}

/// What a model of 0.1.2 holds: a wall and a slab that cross, with no order of making in the slab.
fn old_model() -> serde_json::Value {
    let mut s = session();
    s.apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab(2, 1.0)])
        .unwrap();
    let mut slab = serde_json::to_value(&s.model().slabs[&id(2)]).unwrap();
    slab.as_object_mut().unwrap().remove("order");
    slab["version"] = json!(1);
    let wall = serde_json::to_value(&s.model().walls[&id(1)]).unwrap();
    json!({ "do": "restore", "walls": [wall], "slabs": [slab] })
}

#[test]
fn a_model_of_0_1_2_is_cut_when_opened_and_nothing_in_its_records_changes() {
    let file = old_model();
    let mut s = session();
    let opened = s
        .load_all(&serde_json::from_value(file.clone()).unwrap())
        .unwrap();
    // It is cut: the wall has a solid for each layer.
    let wall = opened.walls.iter().find(|w| w.record.id == id(1)).unwrap();
    assert_eq!(wall.parts.len(), 4, "the wall is cut by the slab");
    // The records are what they were: no order, the same versions.
    let saved = |s: &Session| {
        (
            serde_json::to_value(&s.model().walls[&id(1)]).unwrap(),
            serde_json::to_value(&s.model().slabs[&id(2)]).unwrap(),
        )
    };
    let (wall_before, slab_before) = saved(&s);
    assert_eq!(slab_before, file["slabs"][0]);
    assert!(slab_before.get("order").is_none());
    // An edit elsewhere leaves them alone too, and so does an edit of a slab that is not new.
    s.apply(&[styled(9, OUTSIDE, [0.0, 20.0], [4.0, 20.0])])
        .unwrap();
    let (wall_after, slab_after) = saved(&s);
    assert_eq!((wall_before, slab_before), (wall_after, slab_after));
}

#[test]
fn only_records_with_an_order_need_the_newer_version() {
    // A slab that lies over nothing has no order, so that an older Curva Lite reads it.
    let mut alone = session();
    alone
        .apply(&[styled(1, OUTSIDE, [0.0, 0.0], [4.0, 0.0]), slab(2, 1.0)])
        .unwrap();
    assert_eq!(alone.model().slabs[&id(2)].order, 0);
    assert!(alone.model().walls[&id(1)].version < 8);
    // One that lies over another has, and so it does not come to an older one.
    alone.apply(&[slab(3, 1.0)]).unwrap();
    let (first, second) = (&alone.model().slabs[&id(2)], &alone.model().slabs[&id(3)]);
    assert_eq!((first.order, first.version < 4), (0, true));
    assert_eq!((second.order, second.version), (1, 4));
    assert!(
        alone.model().walls[&id(1)].version < 8,
        "walls keep their version"
    );
}

#[test]
fn an_edit_of_something_else_gives_no_order_to_slabs_that_already_overlap() {
    let mut s = session();
    s.apply(&[plain_slab(2, 0.0), plain_slab(3, 2.0)]).unwrap();
    // Another slab far away, and a wall: neither is over them.
    s.apply(&[
        plain_slab(4, 50.0),
        styled(1, "Outside wall 350 mm", [50.0, 5.0], [54.0, 5.0]),
    ])
    .unwrap();
    let orders: Vec<u64> = s.model().slabs.values().map(|s| s.order).collect();
    assert_eq!(orders, [0, 0, 0]);
}

#[test]
fn a_slab_that_touches_one_spot_of_a_wall_leaves_the_plan_lines_of_the_rest() {
    let mut s = session();
    let mut wall = styled(1, OUTSIDE, [0.0, 0.0], [4.33, 2.5]);
    let Edit::AddWall { settings, .. } = &mut wall else {
        unreachable!();
    };
    settings.elevation = -0.29;
    // The length of its lines in a plan at 1.2 m.
    let lines = |s: &Session| {
        let cut = s.cut_lines(1.2);
        let all = cut.iter().flat_map(|c| &c.lines);
        all.map(|l| (l[1][0] - l[0][0]).hypot(l[1][1] - l[0][1]))
            .sum::<f64>()
    };
    s.apply(&[wall]).unwrap();
    let whole = lines(&s);
    s.apply(&[serde_json::from_value(json!({
        "do": "add_slab", "id": id(2), "settings": { "elevation": 1.3 },
        "outline": { "kind": "area", "area": { "boundary": [[2.0, 0.0], [3.0, 0.5], [2.6, 1.4]], "holes": [] } }
    }))
    .unwrap()])
        .unwrap();
    assert!(
        lines(&s) > whole - 1.5,
        "{} of {whole} m of lines are left",
        lines(&s)
    );
}

/// With the walls of the storey above, OPO took a gap at this corner below for closed, and the slab over it
/// was cut 0.05 m3 differently.
#[test]
fn walls_of_the_storey_above_a_slab_do_not_change_how_it_is_cut() {
    let volume = |storeys: u32| {
        let mut s = session();
        let mut n = 1;
        for storey in 0..storeys {
            for (end, style) in [
                ([-3.290896534, 1.9], "Generic 300 mm"),
                ([2.61629509, -2.61629509], OUTSIDE),
                ([1.767766953, 1.767766953], "Generic 300 mm"),
            ] {
                let wall = json!({
                    "do": "add_wall", "id": id(n), "start": [0.0, 0.0], "end": end,
                    "settings": { "style": style, "elevation": 3.0 * f64::from(storey), "height": 3.0 }
                });
                s.apply(&[serde_json::from_value(wall).unwrap()]).unwrap();
                n += 1;
            }
        }
        let slab = json!({
            "do": "add_slab", "id": id(90),
            "outline": { "kind": "area", "area": {
                "boundary": [[-6.0, -6.0], [6.0, -6.0], [6.0, 6.0], [-6.0, 6.0]], "holes": []
            } },
            "settings": { "elevation": 3.0 }
        });
        s.apply(&[serde_json::from_value(slab).unwrap()]).unwrap();
        let parts = s.shapes(&[id(90)]).unwrap().slabs.remove(0).parts;
        parts
            .iter()
            .map(|p| curvalite_core::preview::volume(&p.body))
            .sum::<f64>()
    };
    let (alone, under) = (volume(1), volume(2));
    assert!((alone - under).abs() < 1e-6, "{alone} {under}");
}
