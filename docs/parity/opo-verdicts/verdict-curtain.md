# Verdicts: "waits on OPO" lines in docs/parity/13-curtain-walls.md

Checked against opo-rs main 50844f8 and library main b0312fa (curtain-wall-stick is version 0.9.0). Read-only; no repo files or issues changed.

Verdict key: BUILT = in the newest OPO code and the library object exposes it. PARTLY = some of it is there. MISSING = not there; the issue column says whether an open issue already covers it. REJECTED = none.

| parity line number | short text | verdict | evidence | proposed issue title if MISSING or PARTLY |
|---|---|---|---|---|
| 65 | Arcs and free curves, flat | MISSING | Baseline is points with straight lines only (opo-rs `grid.rs` `baseline must be a list of points`). Tracked by opo-format/opo#65, OPEN | none (covered by opo#65) |
| 83 | A leaning one, or with an outline that is not a rectangle | BUILT | Lean: `surface.lean` in library `objects/curtain-wall-stick/object.yaml` (around lines 629, 643); engine `grid.rs` 319–369 (lean limits, leaning tilt). Flat convex face: `surface.face` (object line 641); engine `grid.rs` 376–437. opo#67 is still OPEN although this is implemented, so it may be closable | none |
| 165 | Panels curved or flat on a curved path | PARTLY | Flat: `glass_thickness` 0 gives one flat face per panel (library description; issue library#210 CLOSED). Curved path: missing, see opo#65 | curtain-wall-stick: panels on a curved path |
| 166 | Place of panels in the frame: interior, centre, exterior | BUILT | `panel_place` with front, inside, centre, outside (object line ~477–502); issue library#157 CLOSED | none |
| 172 | Type 1, a fixed number of columns and rows | BUILT | `columns_mode` count and `rows_mode` count (object lines 27–35, 85–93); engine `distribution: "count"` (object line 837–838) | none (library#140 still OPEN for other grid points) |
| 173 | Type 1: keep the number when the wall is extended | BUILT | Count mode keeps `columns_count` and `rows_count` when the wall changes size (object lines 837–838) | none |
| 176 | Type 2: switch width or height off for one cell | BUILT | Per-wall overrides remove a mullion or transom to merge cells (object line 633, "remove a transom or mullion to merge cells"); edit by id | none |
| 177 | Type 2: last cell stretched to fit, or cut | PARTLY | Cut: `infill` defaults to "partial" in size mode (object line 837; engine `opo-feel/src/layout.rs` 153, 337). A stretch-to-fit option is not shown in the object or engine | curtain-wall-stick: stretch the last cell of a row to fit (cut is built) |
| 179 | Type 2: grid counted from start, middle or end | BUILT | `columns_anchor` and `rows_anchor` with start, center, end (object lines 71–82, 121–132) | none |
| 184 | Type 5, one panel without division | BUILT | Count mode with a count of 1 (object line 837). Minimum of `columns_count` not checked | none |
| 191 | Empty cell | BUILT | Overrides `component: null` or class `empty` (object line 633; object line 865 skips empty cells); engine `grid.rs` tests `an_empty_cell_stays_in_the_grid_and_gets_no_panel` (grid.rs tests, grid.rs ~184) | none |
| 192 | Another curtain wall style inside a cell | PARTLY | Sub-grid of bars in one cell: overrides `grid` (object line 633; proposal 0031; engine `tests/subgrid.rs`). Bars take the frame members' object of the wall, not another wall style. Overrides change a cell's panel only (object line 633) | curtain-wall-stick: another frame style for the cells of one sub-grid |
| 194 | Panel thickness 0, drawn as one surface | BUILT | `glass_thickness` min 0.0 (object line 441); glass 0 gives one flat face (proposal 0033, object line 24); issue library#210 CLOSED | none |
| 195 | Gap between panels | MISSING | No input for a gap between panels. Off on the vertical or horizontal members means cells meet with no gap (object lines 249, 255). Tracked by library#140 (OPEN) | curtain-wall-stick: a gap between panels, with its width |
| 202 | Own frame: one profile for top and bottom, another for sides | BUILT | Edge frame with `jamb_kind`, `head_kind`, `edge_w_v` and `edge_w_h` (object lines 269–297, 881) | none |
| 203 | Leave the frame out | BUILT | `has_edge_frame` (object, edge frame group) | none |
| 204 | Profile from the list, or your own, with its sizes | BUILT | Boxes plus drawn outlines `mullion_profile_kind` drawn, `mullion_outline` and `mullion_holes` (object lines 184–201, 585–595) | none |
| 205 | Turn of the profile | BUILT | `mullion_turn` and `transom_turn` (object lines 320–336); issue library#157 CLOSED | none |
| 212 | Leave the mullions out | BUILT | `has_mullions` (object line ~245–250) | none |
| 213 | Profile of your own | BUILT | Drawn outline, `mullion_profile_kind` drawn (object lines 184–201) | none |
| 214 | Turn of the profile | BUILT | `mullion_turn` and `transom_turn` (object lines 320–336) | none |
| 220 | Supports, any number, upright or level | PARTLY | Upright only in the library object (object line 842, `direction: "upright"`). Engine accepts `direction: "level"` (opo-rs `grid.rs` ~910, `rule_supports`). Not exposed in the object | curtain-wall-stick: level supports |
| 221 | Where they stand: start, end, in between | BUILT | `support_ends` plus `max_spacing` layout (object lines 354–360, 842) | none |
| 222 | Distance from panels, along and across | PARTLY | Across: `support_offset`, "Support gap behind the frame" (object lines 361–370). Along: engine `offset_along` (opo-rs `grid.rs` ~919), not exposed in the object | curtain-wall-stick: support offset along the wall |
| 223 | Support profile, sizes and turn | BUILT | `support_width`, `support_depth`, `support_turn` (object lines 384–396) | none |
| 241 | Top point: lean the curtain wall to one side | BUILT | `surface.lean` (object lines 643–646); engine `grid.rs` 319–369; tests `tests/joins.rs` and `tests/cuts_drawings.rs` mention lean | none |
| 242 | Curve curtain wall from a curve has the points of that curve | MISSING | Baseline is straight segments (engine `grid.rs` baseline check). Tracked by opo#65 (OPEN) | none (covered by opo#65) |
| 260 | Extend up to what is above, and take its shape | PARTLY | A flat convex face can follow a sloping top (`surface.face`, object line 641; engine `grid.rs` 376–437). Nothing in OPO extends the wall to the surface above; the application would have to build the face. opo#67 is OPEN | curtain-wall-stick: take the outline of the surface above as its face |
| 262 | Only the covered part extends (tried) | MISSING | No OPO input cuts a wall to a covered part of a surface or steps it. No open issue | curtain-wall-stick: cut to the covered part of a surface |
| 291 | Transoms run into the post at an inner corner | PARTLY | Inner corner shape and reach are built (`corner_inside`, `reach_inside`, object lines 733–736, 824). Overlap volumes reported in library#140 point 1 were measured on an older engine and not re-measured here. library#140 OPEN | none (library#140 covers it) |
| 305 | Type 1: fixed number of columns and rows, exact cells with a chosen starting side | BUILT | `columns_mode` count and size, `columns_anchor` start, center, end (object lines 27–82) | none |
| 306 | Curved curtain walls | MISSING | Same as line 242. opo#65 (OPEN) | none (covered by opo#65) |
| 307 | Another curtain wall style inside a cell | PARTLY | Same as line 192: sub-grid built, other frame style per cell not | curtain-wall-stick: another frame style for the cells of one sub-grid |
| 312 | Only the covered part extends, and a sloped top | PARTLY | Sloped top: face built (see line 260). Covered part extends: missing (see line 262) | curtain-wall-stick: cut to the covered part of a surface |

Totals: BUILT 20, PARTLY 9, MISSING 5, REJECTED 0 (34 lines).

Issue state notes (from gh, read-only):
- opo-format/library#249 "openings of any size, empty cells, supports, and a grid inside a cell" is OPEN, but all four are implemented (holes proposal 0029, empty cells 0028, supports 0030, sub-grids 0031).
- opo-format/library#140 OPEN: grid choices are built now; the overlap points (inner corners, corners over 90°, short legs) and the gap between panels are not confirmed closed.
- opo-format/library#304 OPEN: the engine's grid output lists cells with ids (opo-rs `grid.rs` ~2256). Whether an application can read it through the object is not verified.
- opo-format/opo#67 OPEN: lean and face polygon are implemented; panels with any number of corners exist in `curtain-wall-panel` (object description and `corners` value).
- opo-format/opo#65 OPEN: curves are still missing.
