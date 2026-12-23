# Lines waiting on OPO, split and matched to issues, 22 December 2026

Follows `opo-split-22-dec.md`. Counts are from the verdict files joined to the waiting lines of `production-list.md`.

## 1. Lines that come with the newest OPO (BUILT, 70 lines)

Each line goes to the thread that builds the Curva side. The OPO part is already in opo-rs main 50844f8 or library main b0312fa.

| Thread that should build it | Lines |
|---|---|
| Finish stairs and curtain walls | 35 |
| Complete door and window options | 19 |
| Build sloped slabs and curved walls | 8 |
| Roofs thread (Build roofs of any shape) | 6 |
| Nobody named (00-toolbar-and-menu, 08-common) | 2 |

## 2. Partly built (PARTLY, 45 lines)

The built part comes with OPO; the rest waits. Owners as above, plus railings, columns and beams.

| Thread that should build the Curva side | Lines |
|---|---|
| Finish stairs and curtain walls | 16 |
| Build sloped slabs and curved walls | 8 |
| Complete door and window options | 6 |
| Roofs thread | 6 |
| Nobody named | 6 |
| Complete railings, columns and beams | 3 |

## 3. Really waiting (33 lines), each with its issue

Open issues cover 26 of the 33 lines. Seven need a decision or a new issue (six lines whose issue is closed, one with no issue).

| File | Line | Need | Issue | State |
|---|---|---|---|---|
| 00-toolbar-and-menu.md | 112 | Roof from a surface | opo #155 | open |
| 01-walls.md | 56 | Circles and free curves as one curved wall | opo #70 | open |
| 01-walls.md | 134, 196, 197 | Top and bottom offsets of a layer | library #154 | closed, not planned (decision 0028) |
| 01-walls.md | 262 | Normal layers joined at the joints | none | **new issue needed** |
| 02-doors.md | 144 | Door outline from a curve | library #151 | open |
| 02-doors.md | 180 | Muntins (glazing bars) | library #490 | open |
| 04-openings.md | 45 | Opening outline with arcs | library #153 | open |
| 04-openings.md | 99, 103 | Frame of an opening niche | library #491 | closed; verdict says not in scope, **decision needed** |
| 08-common.md | 66 | IFC tag page for plain objects | opo-rs #118 | open |
| 09-columns.md | 199 | Only the covered part of a column extends | library #495 | open |
| 10-beams.md | 173 | Control points of a beam from a curve | opo #65 | open |
| 11-stairs.md | 199 | Spiral stair placed by points | library #500 | closed; check against main b0312fa |
| 12-railings.md | 64, 221 | Arcs and free curves in a railing | opo #65 | open |
| 12-railings.md | 169 | Railing orientation on a slope | library #492 | open |
| 12-railings.md | 170 | Railing end cut square or plumb | library #493 | open |
| 13-curtain-walls.md | 65, 242 | Arcs and free curves in curtain walls | opo #65 | open |
| 13-curtain-walls.md | 195 | Gap between curtain wall panels | library #488 | open |
| 13-curtain-walls.md | 262 | Curtain wall cut to the covered part | library #489 | open |
| 14-roofs.md | 64, 157 | Roof from sloping flat surfaces | opo #155 | open |
| 14-roofs.md | 65 | Composite roof type | opo #155 (to check; the old verdict cited #65) | open |
| 14-roofs.md | 114 | Gable ridge off the middle | library #498 | open |
| 14-roofs.md | 154 | Ridge placed by points | library #499 | open |
| 19-not-started.md | 199 | Curves written as polylines in IFC | opo-rs #118 | open |
| 19-not-started.md | 200 | Surfaces written as meshes | opo-rs #118 | open |
| 19-not-started.md | 201 | Objects with data or geometry only | opo-rs #118 | open |
| 19-not-started.md | 202, 204 | IFC type per layer, and the plain-object IFC tag | opo-rs #118 | open |

Still open for a decision or a new issue:
- `01-walls.md` 262: no issue covers normal-layer joints. A new issue is needed.
- `01-walls.md` 134, 196, 197: library #154 was closed as not planned. The owner must decide whether the feature stays out.
- `04-openings.md` 99, 103: library #491 is closed and the verdict says the frame is not in scope. The owner must decide.
- `11-stairs.md` 199 and `19-not-started.md` 199 region: library #500 is closed; check it against main b0312fa before relying on it.
- `14-roofs.md` 65: the composite type is not clearly covered by #155. Check its wording with the roofs thread.

No new OPO issue was opened in this pass.

## Updates (22 Dec, after the coordinator's decisions)

- Library #154 (layer top and bottom offsets): stays out. Listed under "differs from VisualARQ".
- Library #491 (opening-niche frame): closed as built in library commit 16511d97. Moved to "comes with the newest OPO".
- Library #500 (stair-spiral by points): closed as built in #516, merge commit b272ca05. Moved to "comes with the newest OPO".
- Wall normal-layer joints (01-walls 262): searched once more. Library #275 (open) covers "join per wall end and wrap per finish layer". No new issue opened.
- Work lists per thread: docs/parity/todo-*.md, commit c920bb4.
