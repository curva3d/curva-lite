# Verdicts: "waits on OPO" lines in 02-doors, 03-windows, 04-openings

Checked against: library main b0312fa (object YAMLs under `objects/`, all `status: draft`), opo-rs main 50844f8 (proposal 0050, PR #235 merged). Issue states read with `gh` on opo-format/library, opo-format/opo, opo-format/opo-rs on 2026-12-22.

Caveat: the library files are specs. Most engine parameters are not named in opo-rs, so the engine's own rendering of these parameters was not checked. "BUILT" means the OPO spec defines it.

Counts: BUILT 19, PARTLY 6, MISSING 5. Total 30.

file | parity line | short text | verdict | evidence | proposed issue title if MISSING or PARTLY
--- | --- | --- | --- | --- | ---
02-doors.md | 141 | Kind of opening: swing or sliding | BUILT | `objects/door-single-swing`, `door-double-swing`, `door-sliding`, `door-pocket`, `door-folding` exist (draft). Issue 147 still open for glazed and details | - 
02-doors.md | 142 | Sliding leaves in one line | BUILT | `objects/door-sliding/object.yaml` leaves: two bi-parting leaves in the same plane; `door-pocket` same | -
02-doors.md | 143 | Shape: rectangle, circle, quarter arc, pointed, round arch | PARTLY | `top_shape` options flat, arch (round or segmental), pointed, slanted in `door-single-swing`, `door-double-swing`, `door-entrance-assembly`. No circle or quarter arc option. Issues 151, 153 | Doors: circle and quarter-arc heads, besides flat, arch, pointed and slanted
02-doors.md | 144 | Shape from a curve of one's own (doors) | MISSING | No custom or curve outline in any door object. Only `window-casement` has an outline mode `custom` (lines and arcs). Issue 151 | Doors: a shape from a closed upright curve with arcs, as window-casement custom outline
02-doors.md | 162 | One or more leaves | BUILT | `door-double-swing` (two equal, or active plus standing leaf), `door-entrance-assembly` (one or two swing leaves, any fixed), `door-sliding` and `door-pocket` (one or two). Curva's door style still has one leaf | -
02-doors.md | 164 | Fixed leaf, which does not open | BUILT | `door-entrance-assembly` `fixed_leaf` (choice, default none) | -
02-doors.md | 165 | Width: automatic, percentage, fixed | PARTLY | Fixed widths yes: `sidelight_left_width`, `sidelight_right_width`, `standing_leaf_width`. Percentage only in an IFC note (`door-double-swing` line 1584), not a parameter. Automatic is the default | Door leaves: width as a share of the opening, besides fixed widths
02-doors.md | 178 | A glass in a leaf | BUILT | `door-single-swing` `leaf_glazing` solid / full (glass in frame) / vision; `door-entrance-assembly` `panel_fill` glass. Not in sliding, pocket or folding doors (issue 147) | -
02-doors.md | 179 | Frame around glass, with width; can be left out | BUILT | `door-single-swing` `stile_width`, `top_rail`, `bottom_rail` (full); `vision` has no frame | -
02-doors.md | 180 | Muntins: how many, and width | MISSING | No muntin or glazing-bar parameter in any door object (grep of `door-*`) | Glazed doors: glazing bars (muntins), their number and width
03-windows.md | 61 | Maximum aperture 50% (0 to 100) | PARTLY | `window-casement` gives `sash_angle` 0–120° (3D) and `opening_angle` 0–120° (plan), not a 0–100 % setting. `window-sliding` has `sash_N_open` 0–1 for sliding sashes only. Issue 133 open | window-casement: a maximum opening as a 0–100 % setting, besides the angle
03-windows.md | 108 | Maximum aperture | PARTLY | Same as line 61 | window-casement: a maximum opening as a 0–100 % setting, besides the angle
03-windows.md | 109 | Aperture: leaf open in 3D | BUILT | `window-casement` `sash_angle` "How far the opening sashes are turned open in 3D (0: closed)". Issue 133 still open, so the spec may not be accepted | -
03-windows.md | 136 | Sliding leaves in one line | BUILT | `window-sliding`: `sashes` 2–4, `tracks` 1–3, `overlap`, per-sash `sash_N_track`. Issue 158 closed 2026-12-20 | -
03-windows.md | 137 | Hung: sliding up and down | BUILT | `window-hung` (`hung` single or double, `upper_ratio`, `lower_open`, `upper_open`). Issue 148 closed 2026-12-20 | -
03-windows.md | 140 | Shape: circle, arcs and arches | BUILT | `window-casement` `outline_mode` round (`diameter`) and arch (`arch_rise`, `arch_sash`). Issue 153 still open for other objects | -
03-windows.md | 141 | Shape from a curve, with arcs | BUILT | `window-casement` `outline_mode` custom: "a closed curve or a circle", "lines and arcs", as true curves. Issue 153 open | -
03-windows.md | 155 | Stop: width and depth; add or delete | BUILT | `window-casement` `stop_width` (default 0 leaves the stop out) and `stop_depth` (0.015 m) | -
03-windows.md | 159 | One or more leaves, at most three | BUILT | `window-casement` `panels` 1–8 with `panel_1_operation`…`panel_8_operation`. The sheet text says "panels 1–3", which contradicts this; flag to the library owner | -
03-windows.md | 162 | Width of a leaf: automatic, percentage, fixed | BUILT | `window-casement` `panel_width_mode` equal / size; `panel_N_size` is "width or share" | -
03-windows.md | 181 | Sill depth, inside and outside apart | BUILT | `window-casement` `inner_sill_projection` and `outer_sill_projection`, separate | -
03-windows.md | 182 | Sill thickness | BUILT | `window-casement` `inner_sill_thickness` and `outer_sill_thickness`, separate | -
03-windows.md | 183 | Sill extension past sides, inside and outside apart | BUILT | `window-casement` `inner_sill_overhang` (default 0.02) and `outer_sill_overhang` (default 0.03). The parity note "10 and 20 mm" is out of date | -
03-windows.md | 184 | Sill cut out of the wall | BUILT | `window-casement` `void_sill_inside`, `void_sill_outside`. Issue 137 closed 2026-12-20. The parity line still says "it lies in the wall": stale | -
03-windows.md | 211 | Swing at its maximum aperture | BUILT | `window-casement` `opening_angle` ("The angle the open sash and its swing arc are drawn at in plan"), plan swings. Issue 133 open | -
04-openings.md | 45 | Shape from a curve, with arcs | MISSING | `objects/opening-niche`: `not_in_scope` "arched and custom outlines (issue 153)". Only the straight-sided curve case exists | Openings: arched and custom outlines with arcs for opening-niche
04-openings.md | 99 | Frame of the opening style | MISSING | `opening-niche`: "Rectangular void ... with no frame, sash or glass". `not_in_scope` "frame, sash and glass" | Opening-niche: an optional frame part with width and depth
04-openings.md | 103 | Frame: add or delete, width and depth | MISSING | Same as line 99 | Opening-niche: an optional frame part with width and depth (add or delete)
04-openings.md | 104 | Frame depth that follows the wall | PARTLY | Engine side exists: `opo-rs/crates/opo-recipe/src/wrap.rs` wraps layers round a hosted object's frame (proposal 0010); `opo-engine/src/lib.rs` ~1831–1935 takes a hosted frame. No opening object supplies a frame, so it never fires | Opening-niche: a frame part whose depth follows the wall
04-openings.md | 147 | Openings in curtain walls | PARTLY | `objects/curtain-wall-panel` `face_holes`: "Openings strictly inside the outline (proposal 0029 §2)". So openings within a panel exist. A window or door hole of a chosen size and place in a curtain wall is not in the spec. `opo-rs` `cuts.rs` lists CurtainWall only in pairs with Column (line ~690) | Curtain walls: a window or door hole of chosen size and place, cut from a style

## Notes

- Issue 147 (doors) is open. The sliding, pocket and folding doors exist as draft objects, so the open issue covers glazing and details, not the kinds themselves.
- The coordinator's note says the newest library has "folding windows". It does not: there is no folding window object in `objects/`. There is `door-folding` only. Window objects: casement, fixed, hung, roof, sliding, top-bottom-hung.
- Proposal 0050 (holes may touch each other, in a point or along an edge) is merged in opo-rs 50844f8, PR #235 (`opo-recipe/src/holes.rs`, `slot_check.rs`). Overlap and less than 1 mm apart without touching are still refused. I did not verify library #302, the library side.
- The parity line about the frame of an opening (04 line 99) is "waits on library 151". Issue 207 (own outlines as profiles for frames) is also open; it may be the nearer request.
- Status of the library issues: 147, 151, 153, 133 OPEN; 158, 148, 137, 154 CLOSED. The coordinator-listed issue numbers match.
