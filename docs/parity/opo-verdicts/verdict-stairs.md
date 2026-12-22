# Verdicts: "waits on OPO" lines of docs/parity/11-stairs.md

Checked against: opo-rs main 50844f8 (engine), library main b0312fa (objects, rulesets). Read from source and issues only; nothing was built or run.
Library paths below are relative to the library clone (`objects/...`). Issue states from `gh issue list`/`gh issue view`, 2026-12-22.
The file has 31 lines with "waits on OPO" (26 in the tables, 5 in "Still open"). Lines 266 and 270 say "wait on OPO" and were not counted.

| parity line number | short text | verdict | evidence | proposed issue title if MISSING or PARTLY |
|---|---|---|---|---|
| 24 | Button Spiral Stair | BUILT | `objects/stair-spiral/object.yaml` (draft, C-05). Button wiring is Curva Lite's own work. | |
| 49 | Two flights in one line with a landing between them | BUILT | `stair-walkline` `landing_depth` ("Depth of a landing in a straight line"). Library #138 closed COMPLETED (merged in #171). | |
| 50 | A turn of 120 degrees or more at one landing | PARTLY | Corners from 120 to under 180 degrees are always landings (library #197, merged). A 180-degree turn back is still refused; a half landing with `half_landing_gap` covers it (library #179). Library #150 closed COMPLETED. | stair-walkline: a 180-degree turn back at one landing, without a gap |
| 66 | Spiral stair from a button or an option | BUILT | `objects/stair-spiral` | |
| 67 | Turning angle, at most 360 degrees | PARTLY | `stair-spiral` has `tread_angle` and `landing_angle`, no total turning angle. Total follows from tread count (library #146 comment, 2026-12-22). | stair-spiral: a total turning angle as an input |
| 68 | Radius | BUILT | `stair-spiral` `outer_diameter` (0.6 to 6 m) and `column_diameter`. No inner radius and no spiral without a column (library #146 comment). | |
| 69 | Clockwise, yes or no | BUILT | `stair-spiral` `direction`: `ccw` or `cw` | |
| 70 | More than one full turn needs a second spiral on top | PARTLY | Derivation does not limit the angle (`turn = (j-1) * tread_angle`), but no test shows more than 360 degrees. A second spiral on top is stacking, which Curva can do with two objects. | stair-spiral: a test and a limit for more than one full turn in one object |
| 79 | Type Balanced: no landing at a turn, steps turn with it | BUILT | `stair-walkline` `balancing` = `linear`, `balance_steps`, derivation at object lines ~604-613. CONFLICT: library #146 comment (2026-12-22 09:38 and later) says balanced winders are "not started". Exact winder soffit geometry is still open (opo-rs #205). | |
| 91 | Spiral (type) | BUILT | `objects/stair-spiral` | |
| 113 | It changes to other fields for a spiral stair | BUILT | `stair-spiral` has its own parameter set (rise, max riser, diameters, direction, angles, treads, handrail). | |
| 134 | Slab thickness at the top, to meet the floor there | BUILT | `stair-walkline` `top_thickness` ("Slab depth at the top floor"). Library #250 closed COMPLETED. | |
| 135 | Slab thickness at the bottom, to meet the floor there | BUILT | `stair-walkline` `bottom_thickness`. Library #250 closed COMPLETED. | |
| 136 | Landing thickness | BUILT | `stair-walkline` `landing_thickness` (0.15) with `landing_underside` structure or thickness. Library #138 closed COMPLETED. | |
| 153 | A flight can be steps or a flat landing | BUILT | `stair-walkline` `landing_depth`; library #138 COMPLETED. | |
| 154 | A landing can be flat or made of steps | PARTLY | `corners` = `landings` or `winders` both exist. Winder soffits are not exact geometry (opo-rs #205, OPEN). | stair-walkline: exact winder soffits (already opo-rs #205; no new issue needed) |
| 155 | A landing with a straight or a curved inner edge | PARTLY | `landing_edges` = `arc`, `landing_inner_radius`. Arcs are derived only when left and right widths are equal (object line ~610). | stair-walkline: curved landing edges when the left and right widths differ |
| 156 | A landing with a straight or a curved outer edge | PARTLY | Same as 155: outer arcs derived only for equal widths. | stair-walkline: curved landing edges when the left and right widths differ |
| 179 | Slab: leave it out, or add it again | BUILT | `stair-walkline` `structure` = `boards` (no waist slab). Library #138 point 2, COMPLETED. | |
| 180 | Type: Default (landings) or Balanced (winders) | PARTLY | Landings and winders both exist, and `balancing` = `linear` exists. Winder soffit exact geometry still open (opo-rs #205). | opo-rs: exact winder soffits (already #205) |
| 181 | Tread board: on or off, thickness | BUILT | `stair-walkline` `structure` = `boards`, `tread_thickness` (0.04). | |
| 182 | Tread board: nosing, how far it sticks out | PARTLY | `nosing` (0.03) exists, but it is drawn as a plan line only (`nosings` geometry). No projecting nosing in 3D. | stair-walkline: a projecting nosing on tread boards, in 3D |
| 183 | Riser board: on or off, thickness | BUILT | `stair-walkline` `riser_type` closed or open, `riser_thickness` (0.02). | |
| 188 | Material, layer, colours and fill for slab, treads and risers apart | PARTLY | `stair-spiral` has `tread_material` and `column_material`. `stair-walkline` has one `material` for all parts. Boards on a slab finish: library #303 OPEN. | stair-walkline: a material for the slab, the treads and the risers apart |
| 199 | Points of a spiral stair | MISSING | `stair-spiral` is placed at the column centre; no points input for the turn. | stair-spiral: place the stair by points (foot, start and end of the turn) |
| 258 | Treads and risers show in 3D, elevation and section, not in plan | BUILT | `stair-walkline` plan geometries: treads_above (dashed), cut_slash, walk_line, arrow, label, step_numbers, nosings; no tread or riser board lines in plan. Not run. | |
| 265 | Spiral stairs (still open 1) | BUILT | `stair-spiral` (draft). Open parts are rows 67, 68, 70 and 199. | |
| 267 | Stairs without a slab, with tread and riser boards and a nosing (still open 3) | PARTLY | Boards and no slab: BUILT (`structure` = `boards`). Nosing: plan line only (row 182). | stair-walkline: a projecting nosing on tread boards, in 3D |
| 268 | Slab thickness at top and bottom (still open 4) | BUILT | `top_thickness`, `bottom_thickness` (library #250 COMPLETED). | |
| 269 | A landing in a straight flight (still open 5) | BUILT | `landing_depth` (library #138 COMPLETED). | |
| 271 | Material, layer, colour and fill per part (still open 7) | PARTLY | Same as row 188. | stair-walkline: a material for the slab, the treads and the risers apart |

Counts: BUILT 19, PARTLY 11, MISSING 1, REJECTED 0. Total 31.

Closed-as-refused check: every closed stair issue checked (library #138, #146, #150, #209, #250, #289) has stateReason COMPLETED. No REJECTED verdict.
