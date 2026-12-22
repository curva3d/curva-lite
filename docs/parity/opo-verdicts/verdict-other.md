# Verdicts: "waits on OPO" / "closed upstream" lines (parity-recheck)

Checked against opo-rs main 50844f8 (engine) and library main b0312fa. Issue states read with gh on 2026-12-22.

| file | parity line | short text | verdict | evidence | proposed issue title if MISSING or PARTLY |
|---|---|---|---|---|---|
| 15-spaces.md | 111 | IFC export, as IfcSpace (closed upstream) | BUILT | Library issue 141 CLOSED (comment: done in library #180 and opo-rs #120). `library/templates/classes.yaml:6888` has `IfcSpace` (outline with holes, height, IFC type, quantities). opo-rs `crates/opo-source/src/ifc_uml.rs:315,591-625` reads IfcSpace. The class is built; the writer path for it is in the next row. | - |
| 15-spaces.md | 226 | Rooms in IFC (waits on OPO, library 141) | PARTLY | Class template and reader exist (see above). No IfcSpace in `crates/opo-ifc` (grep: zero hits in src or tests), so the IFC writer never emits a room. opo-rs 118 excludes rooms ("covered by library 141"), and 141 is closed, so this writer gap is tracked nowhere. The library object that holds a space (407) is still OPEN and no `space-*` object exists in `library/objects`. | IFC writer: write IfcSpace rooms (outline with holes, height, type, quantities) |
| 17-tables.md | 165 | Value from a Grasshopper style (done; a style from Grasshopper waits on OPO) | MISSING | "Grasshopper" appears in no file of opo-rs or library (grep). OPO has no style made from a Grasshopper definition, and no value source for table columns from styles of that kind. Same gap as 19-not-started line 113 ("Style made from a Grasshopper definition"). | Styles: a style made from a Grasshopper definition, usable as a table value source |
| 18-guides.md | 58 | One guide per curve (line says nothing waits on OPO) | BUILT | The line's own text says no OPO item is needed; the curved guide is Curva's own work. Nothing to request. | - |
| 19-not-started.md | 116 | Styles ready in a new file (waits on OPO) | PARTLY | The parity line says the library has no furniture, tree or person. That is stale: `library/objects` now has 40+ `furniture-*`, plus `site-tree` and `site-person`. Still missing: `library/styles` holds only `hatches.yaml` and `materials.yaml`, so there is no ready-made styles file. | Library: a styles file with ready-made furniture, tree and person styles |
| 19-not-started.md | 199 | Curves written as polylines (opo-rs 118) | MISSING | opo-rs 118 OPEN, "Later" section lists "Curves as polylines". Writer only writes profile curves (`opo-ifc/src/lib.rs:1142`), not plain application curves. | Covered by opo-rs 118 "Later" section; no new issue |
| 19-not-started.md | 200 | Surfaces written as meshes (opo-rs 118) | MISSING | opo-rs 118 "Later": "Plain geometry from the application, solids or meshes". Not in the writer. | Covered by opo-rs 118; no new issue |
| 19-not-started.md | 201 | Objects with their data, or geometry only (opo-rs 118) | MISSING | opo-rs 118 "Later": "geometry without properties". Not in the writer. | Covered by opo-rs 118; no new issue |
| 19-not-started.md | 202 | An IFC type for each layer, and layers left out by a tick | MISSING | Writer takes no plain geometry with a class (`opo-ifc` only handles OPO objects). opo-rs 118 "Later" bullet covers it. | Covered by opo-rs 118 "Later" (plain geometry with an IFC class and a name); no new issue |
| 19-not-started.md | 204 | IFC Tag page for plain Rhino objects (type by layer, not exported, proxy, ~40 types) | MISSING | Same as 202: no plain-geometry path in `opo-ifc`. opo-rs 118 "Later". | Covered by opo-rs 118; no new issue |
| 19-not-started.md | 205 | Its fields name, description and tag | PARTLY | OPO elements already take name, description and tag: `opo-ifc/src/lib.rs:80-125` (`Info`, `Wall`, `Hosted`) and `:1296` (written to the entity). Not yet for plain Rhino geometry (opo-rs 118 "Later"). Note 118 says description and tag are empty today; the code contradicts that for OPO objects, so 118's first-version text may be stale. | Covered by opo-rs 118 for plain geometry; no new issue |
| 19-not-started.md | 244 | Roofs (waits on OPO, library#136) | BUILT | Library 136 "A pitched roof: shed, gable and hip" still OPEN, but `library/objects/roof-pitched` exists (version 0.10.0, status draft, shed/gable/hip/per-edge slopes, template IfcRoof). Engine has `crates/opo-feel/src/roof.rs` and `roof_planes` in `opo-feel/src/builtins.rs`. Caveat: draft status, and no level edge cut. | - |

## Counts
Lines counted: 12.
- BUILT: 3 (15:111, 18:58, 19:244)
- PARTLY: 3 (15:226, 19:116, 19:205)
- MISSING: 6 (17:165, 19:199, 19:200, 19:201, 19:202, 19:204)

## Notes
- Open OPO issues that still gate the parity lines: library 407 (space object, OPEN), library 136 (roof, OPEN though object exists as draft), opo-rs 118 (IFC writer, OPEN; its "Later" list covers 199-205). opo-rs 200 and 233 do not match these lines.
- Closed upstream and actually built: library 141 (IfcSpace class template).
- Stale parity text: 19-not-started line 116 says no furniture/tree/person in the library; that is no longer true. Line 244 says no roof object; `roof-pitched` now exists as draft.
- No GitHub issues were opened (read-only task). Proposed titles above are for the owner to decide.
