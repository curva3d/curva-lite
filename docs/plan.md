# Plan

Stage 1 gives Rhino the architecture features VisualARQ users know. Stage 2 opens up OPO files, the
shared object library and Curva's way of working.

## Decisions

Approved by the owner on 13 December 2026.

| # | Decision | Why |
|---|---|---|
| 1 | The core is Rust, with a thin C# layer for Rhino. | Rhino's supported plug-in routes are .NET and C++, so 100% Rust is not practical. |
| 2 | OPO is used under the surface from the first wall. | Otherwise the objects would be built twice. |
| 3 | Rhino 8 on Windows and Mac, Rhino 9 later. | The owner made Mac a rule on 21 December 2026. VisualARQ on Windows is the reference. |
| 4 | Commands have plain names such as `Wall` and `Door`. Where Rhino already has the name, a second word is added, such as `FloorSlab`. | Easy to remember. Rhino 8 and 9 already have `Slab`, `Section`, `Split`, `Fillet`, `Flip` and `Properties`. |
| 5 | VisualARQ objects are not opened as editable objects. They come in as plain geometry or through IFC. | Their saved data is private to VisualARQ. |
| 6 | Without the plug-in, each object opens as a normal Rhino block. | Files can be sent to anyone. VisualARQ works the same way. |
| 7 | GPL-3.0-or-later, with a permission to run inside Rhino. | Matches Curva. The GPL's authors advise the permission for plug-ins to programs that are not free software. |
| 8 | Our own icons, templates and styles, starting from the OPO library. | VisualARQ's are its property. |
| 9 | Installed from Rhino's Package Manager. | No separate installer. |
| 10 | No Grasshopper: no styles made with Grasshopper and no Grasshopper components. | The owner's rule, 21 December 2026: Grasshopper is slow and buggy, and Curva Lite should not depend on it. |

## Steps

1. **First wall and door.** One layered wall, clean corners, one door that cuts its opening. Dragging,
   undo, copy, save and install all work.
2. **Walls and openings.** All wall features, doors, windows, openings, styles, insert dialog.
3. **Levels and drawings.** Level manager, cut planes, live sections, plans and section drawings.
4. **The rest of the building.** Slabs, roofs, stairs, railings, columns, beams, curtain walls.
5. **Documentation.** Spaces, tags, schedules, guides, door and window elevations, furniture.
6. **Exchange and automation.** IFC, DWG layouts, clash checks. (Grasshopper is left out by the owner's rule: decision 10.)

Each step starts with a description of how VisualARQ behaves, and ends with a short list of things for
the owner to try in Rhino. The owner is asked only about what VisualARQ's public help does not settle.

## Open risks

- VisualARQ's licence has not been read yet. Until it has, only its public help is used.
- Dragging and editing may feel less smooth than in VisualARQ. Step 1 tests this first.
- OPO has gaps: flipping a door's hinge side does not change its shape yet, and its library has no
  slab or roof object.
