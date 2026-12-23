# Help-index recheck, 22 December 2026

Checked the parity verdicts for walls, slabs, roofs, stairs, curtain walls, furniture, elements and edit tools against the VisualARQ public help pages found in the site index (`page-data/sq/d/2676345463.json`, English part). Checklists: `docs/behaviour/checklist-walls-slabs-roofs.md`, `checklist-stairs-curtain-furniture.md`, `checklist-edit-tools.md`.

Rule used: a verdict that said "not in description" or "to try" is only changed when the help states the thing. A missing page on our side, or a guessed address, was not counted as evidence either way.

## Verdicts that change or gain help evidence

| File and line | Earlier verdict | What the help says now | Verdict after recheck |
|---|---|---|---|
| 19-not-started.md:113 Only a plan block: nothing shows in 3D | unsure | A 2D-only block "hides from 3D views"; a 3D-only block takes its section from the cut plane. | **unsure, help answers the rule**: check our code and a plan-only test |
| 11-stairs.md:67 Turning angle, at most 360 degrees | waits on OPO, starting value to try | Spiral: turning angle, radius, clockwise; spiral type cannot change after insert; at most 360 degrees (page note). | **waits on OPO**; the 360-degree limit is now from the help |
| 11-stairs.md:68–69 Radius, Clockwise | waits on OPO | Both options exist in the help. | **waits on OPO** (unchanged) |
| 11-stairs.md:85 Style made by Grasshopper | missing: only column and beam styles | The stair page offers a Grasshopper style option. | **missing** (unchanged; help confirms the feature exists) |
| 11-stairs.md:52 Command ends by itself when steps are used | unsure: help does not say | The stair page is silent. | **unsure** (unchanged) |
| 11-stairs.md:91 Step Starting Number | not in our list | Help: default 1. | **to check** in code |
| 13-curtain.md:156 Parts of a style in a tree | missing: not in description | Help components are Cell, Frame, Mullions, Supports; no tree. | **missing** (unchanged); add **to check**: Supports component (vertical or horizontal; start, end, middle; placement offsets), not in our parity list |
| 13-curtain.md:165 Panels curved or flat | waits on OPO | Help: panel curved or flat. | **waits on OPO** (unchanged) |
| 13-curtain.md:166 Place of panels: interior, centre, exterior | waits on OPO | Help: Location Interior, Center, Exterior. | **waits on OPO** (unchanged) |
| 13-curtain.md:194 Panel thickness 0 | waits on OPO | Help: Panel Thickness, 0 = single surface. | **waits on OPO** (unchanged); the help confirms the setting |
| 07-slabs.md:86 and 120 Edge cut | waits on OPO (library 145) | Help: Edge cut Flat, Plumb, Square; Plumb is the default. | **waits on OPO** (unchanged); default now from help |
| 14-roofs.md:65 Type Composite, which stays | waits on OPO | Help: Composite is made only from a surface and cannot be converted to Gable, Hip or Shed. | **waits on OPO** (unchanged); rule now from the help |
| 14-roofs.md:57 A type that does not fit the curve | waits on OPO | Help: FromCurves takes planar closed curves; FromSurface takes any shape as Composite. | **waits on OPO** (unchanged) |
| 14-roofs.md:206 Walls that reach up to the roof | waits on OPO (library 152, closed) | Help: wall extend stops at a covering surface, which includes a roof. | **waits on OPO** (unchanged); the help confirms the behaviour wanted |
| 14-roofs.md:96 Isocurve density | missing | Help: only "Isocurves and Plan visibility" under Display. | **missing** (unchanged) |
| 14-roofs.md:144 Grasshopper roof style | missing | Help: roof styles use a slab style and have a Grasshopper option. | **missing** (unchanged) |
| 14-roofs (explode, not in our list) | not checked | Help: vaRoofExplode makes a copy of the original roof in the same place, split into roof slabs. | **to check** in code (copy kept or replaced) |
| 01-walls.md:249 Fillet with a radius | waits on OPO | Help: vaFillet has Radius, Join, Trim, ExtendArcsBy; walls, curtain walls, beams, railings made from path curves. | **waits on OPO** (unchanged) |
| 10-beams.md:193 Add and remove interferences | unsure: not tested with a beam | Help: generic for VisualARQ objects and solids; cut the volume, not linked. | **unsure** (unchanged; watch on a beam) |
| 19-not-started.md:116 Styles ready in a new file | waits on OPO (library has no furniture) | Help confirms furniture and element objects exist in VisualARQ. | **waits on OPO** (unchanged); the wait is on OPO's library, not the help |

## Walls, slabs, roofs and edit tools: lines to check against code (not changed here)
- 01-walls: vaWallFromSolid, vaWallSetPath, joint auto (Miter for same style, Butt for different), Wall Joint editing, Function information, vaWallExtend "Unextend". Help confirms each; check our lines.
- 07-slabs: slab add boundary, subtract boundary, stair clearance; Alignment Top, Center, Bottom. Help confirms each; check our lines.
- 14-roofs: roof add and subtract boundary, slope angle command (vaRoofChangeSlopeAngle), gable axis angle, shed height. Help confirms each; check our lines.
- Edit tools (no parity file of its own): Add and Subtract and Extract Solids, Flip (which objects), Split (points for four objects, curves for five), Fillet. Check against the parity lines that name them.

## Pages not found in the index, not used as evidence
- Wall unextend, wall split, wall select, wall extract path, wall set custom solid: named in the index only, not read.
- Curtain wall selection, stair selection, furniture selection, element selection: named in the index only, not read.
- No index page for move, copy, explode, extend, trim, join or update under Edit Tools.
- No index page for straight, L, U or walkline stairs, or for grid or panel objects.
