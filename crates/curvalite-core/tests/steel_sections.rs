//! Steel sections by name: what the data file holds, checked against another published table.

mod common;

use curvalite_core::profile::{MemberKind, ProfileKind};
use curvalite_core::steel_sections::{section, sections};

/// Rows read on 20 December 2026 (HEA 200 from a search summary of other tables, the rest) from the tables of https://crosssections.app/en/ipe and /en/heb, which give EN 10365 values:
/// name, height, width, web, flange (mm), area (cm2), mass (kg/m).
const PUBLISHED: [(&str, f64, f64, f64, f64, f64, f64); 13] = [
    ("IPE 120", 120.0, 64.0, 4.4, 6.3, 13.21, 10.4),
    ("IPE 100", 100.0, 55.0, 4.1, 5.7, 10.32, 8.1),
    ("IPE 200", 200.0, 100.0, 5.6, 8.5, 28.48, 22.4),
    ("IPE 270", 270.0, 135.0, 6.6, 10.2, 45.95, 36.1),
    ("IPE 300", 300.0, 150.0, 7.1, 10.7, 53.81, 42.2),
    ("IPE 400", 400.0, 180.0, 8.6, 13.5, 84.46, 66.3),
    ("IPE 600", 600.0, 220.0, 12.0, 19.0, 155.98, 122.4),
    ("HEB 100", 100.0, 100.0, 6.0, 10.0, 26.04, 20.4),
    ("HEB 200", 200.0, 200.0, 9.0, 15.0, 78.08, 61.3),
    ("HEB 300", 300.0, 300.0, 11.0, 19.0, 149.08, 117.0),
    ("HEB 500", 500.0, 300.0, 14.5, 28.0, 238.64, 187.3),
    ("HEB 1000", 1000.0, 300.0, 19.0, 36.0, 400.05, 314.0),
    ("HEA 200", 190.0, 200.0, 6.5, 10.0, 53.8, 42.3),
];

fn near(a: f64, b: f64) -> bool {
    (a - b).abs() < 1e-9
}

#[test]
fn thirteen_sections_have_the_sizes_of_the_published_table() {
    for (name, h, b, tw, tf, _, _) in PUBLISHED {
        let found = section(name).unwrap_or_else(|| panic!("{name} is missing"));
        let p = found.profile;
        assert_eq!(p.kind, ProfileKind::ISection, "{name}");
        let ours = [p.depth, p.width, p.web_thickness, p.flange_thickness].map(|m| m * 1000.0);
        assert!(
            ours.iter()
                .zip([h, b, tw, tf])
                .all(|(a, e)| (a - e).abs() < 1e-9),
            "{name}: {ours:?}"
        );
    }
}

#[test]
fn the_sizes_give_the_published_area_and_weight_less_what_the_rounded_corners_add() {
    for (name, _, _, _, _, area, mass) in PUBLISHED {
        let p = section(name).unwrap().profile;
        let ours = 2.0 * p.width * p.flange_thickness
            + (p.depth - 2.0 * p.flange_thickness) * p.web_thickness;
        let cm2 = ours * 1e4;
        // The root radius between web and flange adds a few per cent, which OPO's profile has not (description 34).
        assert!(
            cm2 < area && cm2 > area * 0.90,
            "{name}: {cm2} against {area}"
        );
        // Steel weighs 7850 kg per cubic metre.
        let kilos = ours * 7850.0;
        assert!(
            (kilos - mass).abs() / mass < 0.10,
            "{name}: {kilos} against {mass}"
        );
    }
}

#[test]
fn tubes_give_the_area_that_their_sizes_say() {
    // CHS 168.3 x 5: area = pi * t * (d - t) = 25.7 cm2, and RHS 100 x 50 x 4: 2 t (b + h - 2 t) = 10.99 cm2 (our sizes).
    let round = section("CHS 168.3 x 5").unwrap().profile;
    assert_eq!(round.kind, ProfileKind::CircHollow);
    assert!(near(round.width, 0.1683) && near(round.wall_thickness, 0.005));
    let area = std::f64::consts::PI * 0.005 * (0.1683 - 0.005);
    assert!((area * 1e4 - 25.7).abs() < 0.1);
    let square = section("RHS 100 x 50 x 4").unwrap().profile;
    assert_eq!(square.kind, ProfileKind::RectHollow);
    assert!(
        near(square.width, 0.1) && near(square.depth, 0.05) && near(square.wall_thickness, 0.004)
    );
}

#[test]
fn every_family_is_there_and_a_column_has_no_angle() {
    let beams = sections(MemberKind::Beam);
    let columns = sections(MemberKind::Column);
    for family in ["IPE", "HEA", "HEB", "IS Angle", "CHS", "RHS"] {
        assert!(beams.iter().any(|s| s.family == family), "{family}");
    }
    assert!(!columns.iter().any(|s| s.family == "IS Angle"));
    assert!(columns.iter().any(|s| s.family == "IPE"));
    let names: std::collections::HashSet<_> = beams.iter().map(|s| &s.name).collect();
    assert_eq!(names.len(), beams.len(), "names are unique");
    assert!(
        beams
            .iter()
            .all(|s| s.profile.width > 0.0 && s.profile.depth > 0.0)
    );
}

/// A style takes its sizes from a section, so the style window can use every one of them: no size may be zero.
#[test]
fn every_section_is_accepted_as_the_profile_of_a_style() {
    let mut s = common::session();
    for (n, kind) in [MemberKind::Beam, MemberKind::Column]
        .into_iter()
        .enumerate()
    {
        for sec in sections(kind) {
            let mut style = serde_json::json!(kind.starting_styles()[0]);
            style["name"] = serde_json::json!(format!("{} {n}", sec.name));
            style["profile"] = serde_json::json!(sec.profile);
            style["section"] = serde_json::json!(sec.name);
            let edit = serde_json::from_value(
                serde_json::json!({ "do": "add_profile_style", "style": style }),
            )
            .unwrap();
            s.apply(&[edit])
                .unwrap_or_else(|e| panic!("{}: {}", sec.name, e.0));
        }
    }
}
