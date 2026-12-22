# Verdicts: "waits on OPO" / "closed upstream" lines, railings, columns, beams

Checked against: opo-rs main 50844f8 (shallow clone), library main b0312fa (shallow clone).
Pinned engine rev f730a50 is not in the clone, so it was not compared. Objects checked: `library/objects/railing-guard`, `structure-column`, `structure-beam`.
Issues read with `gh`: library#139, #156, #157, #149 closed COMPLETED; library#283, #284, #285 open; opo#65 open; opo#55 closed COMPLETED; opo-rs#118 open. No REJECTED issues in this set.

Verdict counts (54 lines): BUILT 24 · PARTLY 17 · MISSING 13 · REJECTED 0.

| file | parity line number | short text | verdict | evidence | proposed issue title if MISSING or PARTLY |
|---|---|---|---|---|---|
| 12-railings.md | 64 | Arcs and free curves (railing path) | MISSING | `railing-guard` path is `polyline3` only. opo#65 open | none new: covered by opo#65 |
| 12-railings.md | 75 | Rail, post or baluster with own profile | BUILT | `rail_shape`/`post_shape`/`infill_shape` = drawn, with `rail_outline`, `post_outline`, `infill_outline` slots. library#139 closed COMPLETED. Library b0312fa | |
| 12-railings.md | 164 | More rails, middle or bottom | PARTLY | `infill = rails` gives evenly spaced bars only. No own height or offset for an extra rail | none new: covered by library#283 (open) |
| 12-railings.md | 165 | Place across the path: exterior, centre, interior (rail) | BUILT | `rail_place` centre/inside/outside, `rail_distance`. library#156 closed COMPLETED | |
| 12-railings.md | 166 | Distance from the path, sideways (rail) | BUILT | `rail_distance` | |
| 12-railings.md | 167 | Place in height: top, centre, bottom | PARTLY | Only `rail_lift` (offset ±0.5 m from the top). No top/centre/bottom choice. Middle and bottom rails are in library#283 | Top rail: place in height as top, centre or bottom, as a choice |
| 12-railings.md | 168 | Distance up or down from that place | BUILT | `rail_lift` (min -0.5, max 0.5) | |
| 12-railings.md | 169 | Orientation on a slope: Aligned or Vertical | MISSING | No orientation parameter. `rail_turn` is a free angle from level and plumb, for square rails only. `post_turn` is a free angle | Railing: profile Aligned to the slope or Vertical, chosen per part |
| 12-railings.md | 170 | End cut: square or plumb | MISSING | No end-cut parameter in railing-guard (grep for cut, end and plumb found none) | Railing: end cut square or plumb for rails and posts |
| 12-railings.md | 171 | Margin: how far the rail stops before the path ends | BUILT | `rail_stop_start`, `rail_stop_end` (0 to 2 m). library#156 closed COMPLETED | |
| 12-railings.md | 172 | Corner in plan: none, break or mitre | PARTLY | Mitre built: rail is one sweep, mitred at corners (`vn`, mitre planes). No none or break choice | Railing top rail: corner in plan as none or break, besides mitre |
| 12-railings.md | 173 | Corner where the slope changes: none, break, mitre or flat | PARTLY | 3D mitre plane for the top rail (`rail_mitre` note). No none, break or flat choice | Railing: corner where the slope changes as none, break or flat |
| 12-railings.md | 174 | Profile from the list, or own, with sizes (rail) | BUILT | `rail_shape` round/square/drawn, with diameter or size. library#139 closed COMPLETED | |
| 12-railings.md | 175 | Turn of the profile (rail) | BUILT | `rail_turn` (degrees, square rail). library#157 closed COMPLETED | |
| 12-railings.md | 183 | Leave the posts out | BUILT | `with_posts` boolean ("Off: no posts") | |
| 12-railings.md | 184 | Place across the path: exterior, centre, interior (posts) | BUILT | `post_place` centre/inside/outside, `post_distance` | |
| 12-railings.md | 185 | Distance from the path, sideways (posts) | BUILT | `post_distance` | |
| 12-railings.md | 186 | Distance of the end posts from the ends of the path | MISSING | Posts sit at the corners and evenly between them (`post_raw`). No end inset parameter | Railing posts: distance of the end posts from the ends of the path |
| 12-railings.md | 187 | Post profile from the list, or own, with sizes | BUILT | `post_shape` square or drawn, `post_size`, `post_outline`. Round posts not offered | |
| 12-railings.md | 188 | Turn of the profile (posts) | BUILT | `post_turn` (degrees) | |
| 12-railings.md | 189 | Posts stand square to their own stretch | BUILT | `post_e1` and `post_polys` use `pd[post.s]`, the post's own stretch. Read from code, not run | |
| 12-railings.md | 197 | Place across the path: interior, centre, exterior (balusters) | BUILT | `infill_place` | |
| 12-railings.md | 198 | Distance from the path, sideways (balusters) | BUILT | `infill_distance` | |
| 12-railings.md | 200 | Spread: from start, middle or end, or evenly | BUILT | `baluster_spread` even/start/middle/end | |
| 12-railings.md | 201 | Margin between posts and nearest baluster | PARTLY | The margin is the clear gap (`bal_gcl`). No own margin parameter. Balusters no longer stand in a post | Railing balusters: own margin from the posts, apart from the clear gap |
| 12-railings.md | 202 | Gap at the top | BUILT | `baluster_top_gap` | |
| 12-railings.md | 204 | Baluster profile from the list, or own, with sizes | BUILT | `infill_shape` round/square/drawn, `infill_diameter`, `infill_outline` | |
| 12-railings.md | 205 | Turn of the profile (balusters) | BUILT | `infill_turn` (degrees) | |
| 12-railings.md | 221 | Railing from a curve: all control points | MISSING | `path` is `polyline3`. No arcs or curves in the railing path. opo#65 open | none new: covered by opo#65 |
| 12-railings.md | 261 | Next step 1: curved railings | MISSING | As line 221. opo#65 open | none new: covered by opo#65 |
| 12-railings.md | 262 | Next step 2: several rails, top, middle or bottom | PARTLY | As line 164 and 167. library#283 open | none new: covered by library#283 |
| 12-railings.md | 263 | Next step 3: other profiles, own too | BUILT | Round, square and drawn profiles exist for rail, posts and balusters. The list item is out of date | |
| 12-railings.md | 264 | Next step 4: closed corners, mitre or break | PARTLY | Mitre built (line 172). Break not built | Railing top rail: closed corner as break, besides mitre |
| 12-railings.md | 265 | Next step 5: rail beside the path, side and offset for each part | PARTLY | `mount = side`, `side_offset`, `side_drop` move the whole guard. No per-part side or offset | Railing: side and offset for each part of a guard beside a path |
| 09-columns.md | 62 | Column with a profile of your own | BUILT | `structure-column` `profile_kind = drawn` with `outline` and `holes`. library#149 closed COMPLETED | |
| 09-columns.md | 197 | Extend up to what is above, and take its shape | PARTLY | Cut plane exists: `start_cut`/`end_cut` = plane with normal (opo#55 closed COMPLETED; opo-rs `ops.rs` CutPlane/EndCut). The reach to a sloped surface is Curva-side | Column top: take the slope of a stair or roof from a plane cut |
| 09-columns.md | 199 | Only the covered part extends, rest keeps its height | MISSING | No parameter in `structure-column`. No open issue | Column: only the covered part extends, the rest keeps its height |
| 09-columns.md | 225 | Types: tick which kinds get the profile | PARTLY | Drawn outlines now exist in the families named (`door-*`, `window-*`, `curtain-wall-*`, `railing-guard`, `structure-beam`, `structure-column`). The tick list is Curva-side | none for OPO: Curva-side task (drawn outline per kind) |
| 09-columns.md | 268 | Next step 2: extend to a stair or roof, sloped end | PARTLY | As line 197 | Column top: take the slope of a stair or roof from a plane cut |
| 09-columns.md | 269 | Next step 3: only the covered part extends | MISSING | As line 199 | Column: only the covered part extends, the rest keeps its height |
| 10-beams.md | 46 | Two beams with an end at one place are cut to fit each other | PARTLY | Cut plane per end exists (`start_cut`/`end_cut` = plane, `structure-beam`). Nothing joins two beams in one step | Beam ends: cut two beams that meet at one point to fit each other at once |
| 10-beams.md | 62 | An arc or a free curve gives one curved beam | PARTLY | Arcs: `path` is `curve3` and takes arcs, so arcs are built. Free curves are not. opo#65 open | none new: covered by opo#65 |
| 10-beams.md | 73 | Beam with a profile of your own | BUILT | `structure-beam` `profile_kind = drawn`. library#149 closed COMPLETED | |
| 10-beams.md | 90 | Start and end cut plane | BUILT | `start_cut`/`end_cut` square/vertical/horizontal/plane with normals (proposal 0008). opo#55 closed COMPLETED. opo-rs `ops.rs` CutPlane | |
| 10-beams.md | 91 | Maximum extension | PARTLY | `start_extension`/`end_extension` are fixed values (-2 to 2 m). No maximum. An arc path cannot be extended | Beam end: maximum extension (a limit the extension can reach) |
| 10-beams.md | 117 | Cut length, the longest side after cutting, shown | MISSING | No cut-length output. `length` is the path length | Beam: cut length (longest side after the cut) as a derived value |
| 10-beams.md | 120 | Start cut plane: vertical, horizontal, perpendicular or Auto | PARTLY | Vertical, horizontal, perpendicular (square) and plane are built. No Auto | Beam start cut: Auto choice of the cut plane at a joint |
| 10-beams.md | 129 | Maximum extension: how far an end grows to meet another beam | MISSING | No parameter that stops an extension at the next beam | Beam end: maximum extension that stops at the next beam |
| 10-beams.md | 162 | Profile: one of your own, at the end of the list | BUILT | Drawn profile in OPO (line 73). List order is Curva-side and not tested | |
| 10-beams.md | 173 | A beam from a curve has all its control points | MISSING | Free curves not in `curve3`. opo#65 open | none new: covered by opo#65 |
| 10-beams.md | 200 | Two beams with ends at one place are mitred or cut to each other | PARTLY | As line 46: plane cut per end, no joint step | Beam ends: mitre or cut two beams to each other at one point |
| 10-beams.md | 218 | Next step 1: cut to fit where beams meet, cut plane and maximum extension | PARTLY | Cut plane built. Maximum extension missing (line 129) | Beam end: maximum extension that stops at the next beam |
| 10-beams.md | 219 | Next step 2: curved beams from arcs and free curves | MISSING | Arcs built, free curves missing. opo#65 open | none new: covered by opo#65 |
| 10-beams.md | 223 | Next step 6: cut length in the panel and in tables | MISSING | As line 117 | Beam: cut length (longest side after the cut) as a derived value |

## Notes on the evidence

- The railing-guard object is status `draft` in library b0312fa. Its many parameters are in the object, not yet in a release.
- Lines marked `BUILT` are built in OPO's library object and, where stated, the engine. Nothing here was run in Curva or VisualARQ.
- Several parity lines still say "closed upstream, check engine". For the railing rows this is now resolved: the library has the features and library#139, #156, #157 are closed COMPLETED.
- Open OPO issues that cover these lines: library#283 (middle rail, its own height and offset), #284 (mirror input for columns and beams), #285 (solid cut in plan and a dash-dot line above the cut), opo#65 (arcs and curves). Library#284 and #285 cover column and beam lines not in this set.
