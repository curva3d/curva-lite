# Verdicts: "waits on OPO" lines of docs/parity/14-roofs.md

Checked against opo-rs main 50844f8 and library main b0312fa (both shallow clones), and gh issue lists for opo-format/opo, opo-format/library and opo-format/opo-rs (all states).

Key OPO issue states: opo #155 OPEN (roofs over any outline, curved edges, roofs from surfaces, cutting roofs); opo #136 OPEN (pitched roof: shed, gable, hip); opo #68 OPEN (who cuts whom); opo #65 and #70 OPEN (arcs); library #145 CLOSED (sloped slabs); library #152 CLOSED (walls with sloped or stepped top); library #165 and #191 are not issues but merged PRs. No closed issue refuses a roof feature, so no REJECTED verdicts.

| Parity line | The line's text (short) | Verdict | Evidence (path or issue) | Proposed issue title if MISSING |
|---|---|---|---|---|
| 55 | From closed curves with straight edges, any other outline | BUILT | `opo-rs/crates/opo-feel/src/roof.rs` (`roof_planes`, weighted straight skeleton); `library/objects/roof-pitched/object.yaml` rules `general`, `roof` (hip and "slope for each edge" on any simple straight boundary). Object is status draft; library #136 still open | - |
| 56 | From closed curves with curved edges | PARTLY | Done: rounded corners on a convex hip roof (`roof-pitched` params `corner_radius`, rules `cones`, `strips`). Missing: arcs as boundary edges. `roof_planes` refuses arcs (`opo-feel/src/builtins.rs` test `roof_planes_refuses_a_boundary_with_arcs_for_now`); `opo-feel/src/roof_arcs.rs` is unwired building blocks. Covered by open opo #155 bullet 2 | Roof over a boundary with arc edges (not only rounded corners) |
| 57 | A type that does not fit the curve | PARTLY | Hip and by-edge roofs take any straight outline (see 55). Gable still needs an axis-aligned rectangle (`roof-pitched` rules: "Gable roofs need an axis-aligned rectangular boundary (error)") | Gable roof over any straight outline (opo #136 / #155) |
| 64 | A roof from surfaces of any shape | MISSING | No roof-from-surface input in `roof-pitched` (`slots` only `boundary`, `edge_slopes`, `cut_by`, `holes`); no code in opo-feel roof.rs. Listed as open opo #155 bullet 3 | Roof from one or more sloping flat surfaces, each surface one slope |
| 65 | Type Composite, which stays | MISSING | No composite roof form in `roof-pitched` (`form` options: shed, gable, hip, by_edge). "composite" hits only IFC composite curves in `opo-ifc/src/lib.rs`. Wording of the line is ambiguous; confirm meaning in Curva | Composite roof type made of several parts as one roof |
| 74 | Edge cut | PARTLY | Plumb and square cuts in `roof-pitched` param `edge_cut`. Level/flat cut missing (sheet "level edge cut: not done") | Roof eaves: level (flat) edge cut |
| 109 | Slope: one for each side | BUILT | `roof-pitched` form `by_edge`, `edge_slopes` slot; `opo-feel/src/roof.rs` | - |
| 110 | Edge cut: flat, plumb or square | PARTLY | Plumb and square built; flat missing (as line 74) | Roof eaves: level (flat) edge cut |
| 112 | Axis angle of the ridge in plan, gable | MISSING | `roof-pitched` `ridge_along` takes only auto/x/y; gable needs a rectangle. Covered in part by open opo #136 | Gable roof: ridge at any angle in plan |
| 113 | Top cut height, where a hip roof ends flat | BUILT | `roof-pitched` param `cut_height`; `opo-feel/src/roof.rs` `cut_off` (flat top, roof_planes `cut` option) | - |
| 114 | Place of the ridge, gable | MISSING | Ridge always centred: `pieces_uv` uses `half = span_v / 2`; no offset input | Gable roof: place the ridge off the middle |
| 142 | Edge cut | PARTLY | As line 74 (plumb and square built; flat missing) | Roof eaves: level (flat) edge cut |
| 154 | Points for the place or the direction of the ridge | MISSING | Ridges are derived from slopes only in `roof_planes`; no ridge-point input in `roof-pitched` slots | Roof ridge: place and direction given by points |
| 157 | A roof from a surface has no boundary points | MISSING | As line 64 | Roof from sloping flat surfaces (same as 64; open opo #155) |
| 190 | A slab for each slope | BUILT | `roof-pitched` `pieces` (one layered piece per slope, with `z0` and `cs`); sloped slab layers in `opo-rs/crates/opo-recipe/src/convex.rs`; library #145 closed, PRs library #165 and #191 merged | - |
| 191 | Button and menu | N/A | Curva UI item; no OPO capability involved, so no OPO verdict applies | - |
| 204 | Roofs that come close to each other are cut where they meet | PARTLY | Library mechanism: `roof-pitched` slot `cut_by` (top surface points of another roof). Engine: `opo-recipe/src/cuts.rs` cut table has Roof–Wall and Roof–Slab only, no Roof–Roof pair. Open opo #68 | Roofs cut each other: roof against roof, one ends at the other |
| 205 | Layers of roofs and walls meet as slabs and walls do | BUILT | `opo-rs/crates/opo-recipe/src/cuts.rs` table pair `(Kind::Roof, Kind::Wall)`; sloped layers held as convex solids (`convex.rs`) | - |
| 206 | Walls that reach up to the roof | BUILT (OPO side) | Walls with a sloped top: `opo-rs/crates/opo-recipe/src/top_line.rs` (proposal 0019); library #152 closed. The refusal of `WallExtend` is Curva-side code (extend.rs), not OPO; no `WallExtend` in opo-rs or library | - |

Counts: BUILT 6 (55, 109, 113, 190, 205, 206); PARTLY 6 (56, 57, 74, 110, 142, 204); MISSING 6 (64, 65, 112, 114, 154, 157); REJECTED 0; N/A 1 (191).

Notes:
- Parity file cites "library 145, 165 and 191, closed": 165 and 191 are merged PRs, not closed issues.
- Opo #136 and #155 are still open even though library `roof-pitched` covers much of their scope (its sheet cites #136 test values). Those issues need a status comment, not new issues. Issue creation is for the owner.
