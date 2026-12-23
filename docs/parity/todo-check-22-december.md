# Check of the work list against the code (22 December 2026)

Each line of `docs/parity/todo-complete-door-and-window-options.md` (commit c920bb4 on `claude/parity-recheck`) marked
**done**, **stale** (the note is out of date and the code has it), **missing** (no code), or **waiting** (on an OPO part or
library issue). Checked against the code and tests on `agents/sliding-door`; lines not listed here were not checked again.

Count: 43 lines. Done or stale: 2. Missing: 12. Waiting on OPO: 29.

## Missing (12)

- `02-doors.md:34` In a curtain wall: **missing**, no code.
- `02-doors.md:49` All of it (doors from curves into curtain walls): **missing**.
- `02-doors.md:130` New asks in steps for parts and sizes: **missing**.
- `02-doors.md:132` Parts in a tree with a right-click menu: **missing**.
- `02-doors.md:134` Open a door's styles from the object: **missing** for doors. For windows a double click with Alt, Shift or Ctrl already does it (`PropertiesTests.Styled`); doors not checked yet.
- `02-doors.md:158` Width and depth, add or delete: **missing**.
- `02-doors.md:201` The hole in a curtain wall: **missing**.
- `03-windows.md:33` In a curtain wall: **missing**.
- `03-windows.md:124` New asks in steps for parts and sizes: **missing**.
- `03-windows.md:126` Parts in a tree with a right-click menu: **missing**.
- `03-windows.md:204` The hole in a curtain wall: **missing**. Roof and slab holes are done.
- `04-openings.md:88` Opening side: **missing on purpose**, owner has not seen the reason.

## Stale or done (2)

- `03-windows.md:143` List of named sizes: **stale, now done**. `window_sizes` 5 of 5 and `hole_styles` 14 of 14 pass (commit df81292).
- `02-doors.md:141` Kind of opening, swing or sliding: **done in core** for sliding doors (commits 5f66fab, 2b134cd, cb74291). The Rhino test `SlidingDoorTests.cs` is written and not yet run.

## Waiting on OPO (29)

- `02-doors.md:142` Sliding leaves in one line: waiting on library 147 (the draft `door-sliding` object has a two-leaf bi-parting option; not wired beyond one leaf).
- `02-doors.md:143` Shape of the hole: waiting on library 151.
- `02-doors.md:144` Shape from a curve of one's own: waiting on library 151.
- `02-doors.md:162` One or more leaves: waiting on library 147. The style has no leaf count yet.
- `02-doors.md:164` Fixed leaf: waiting on library 151.
- `02-doors.md:165` Width: automatic is done; a percentage or a fixed width waits on library 151.
- `02-doors.md:178` A glass in a leaf: waiting on library 147.
- `02-doors.md:179` Frame around the glass: waiting on library 147.
- `02-doors.md:180` Muntins: waiting on library 147.
- `03-windows.md:61` Maximum aperture: waiting on library 133 for the value in 3D. The setting itself is done.
- `03-windows.md:108` Maximum aperture: waiting on library 133.
- `03-windows.md:109` Aperture: waiting on library 133.
- `03-windows.md:136` Sliding leaves in one line: waiting on library 158.
- `03-windows.md:137` Hung, sliding up and down: waiting on library 148.
- `03-windows.md:140` Shape with straight sides is done; a circle waits on library 153.
- `03-windows.md:141` Shape from a curve with straight sides is done; curves with arcs wait on OPO.
- `03-windows.md:155` Width and depth, add or delete: waiting on library 151.
- `03-windows.md:159` One or more leaves: waiting on library 151.
- `03-windows.md:162` Width of a leaf, automatic or fixed: waiting on library 151.
- `03-windows.md:181` Depth inside and outside apart: waiting on library 151.
- `03-windows.md:182` Thickness: waiting on library 151.
- `03-windows.md:183` Extension past the sides: waiting on library 151.
- `03-windows.md:184` Sill cut out of the wall: waiting on library 137.
- `03-windows.md:211` Swing at maximum aperture: waiting on libraries 133 and 137.
- `04-openings.md:45` All of it: done for closed curves with straight sides; the rest waits on OPO.
- `04-openings.md:99` Attributes of the frame: waiting on library 151.
- `04-openings.md:103` Frame add or delete, width and depth: waiting on library 151.
- `04-openings.md:104` Frame depth that follows the wall: waiting on OPO with the frame.
- `04-openings.md:147` Openings in curtain walls: waiting on OPO, which cannot cut a hole of any size or place.

## Size lists in the style windows and in Properties (checked 22 December 2026)

Already in the code, so nothing new is built for them:
- Door and opening style windows: a Size list in `HoleStylesDialog.cs`, with `ShowSizes` and `SizesOf`.
- Window style window: `WindowsDialog.cs` `SizesOf` and `WithSizes` give the same list.
- Properties: `SettingField.cs` takes `profile` against the style's named sizes, with `Other` when a size is typed.
