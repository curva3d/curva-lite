# Icons for Curva Lite

Written on 22 December 2026, from the toolbar in `rhino/toolbar/toolbar.json` (154 buttons) and from
`docs/visualarq-capabilities.md`. VisualARQ's icons were not opened, copied or traced. Each icon is drawn
from what the object or command does, in Curva Lite's own style.

## The rules

- Every icon is a 16 × 16 SVG in `rhino/toolbar/icons`, drawn on the same grid.
- Four colours only: `#465a6e` for lines, `#afc3d2` for light fill, `#ffffff` for voids and glass, and
  `#d9581b` (Curva orange) for the one thing that makes each icon ours. `tools/toolbar.ps1` makes the dark
  versions from these four colours.
- An object's icon shows the object. A way of making it, or a command, adds a small mark in the
  bottom-right corner (`mark-*.svg`), drawn on an orange disc. The mark says what is done.
- Every button must look different from every other one, in light and in dark, at 16 pixels
  (`ToolbarTests.TheIconsCanBeToldApartInLightAndDark`).

## 1. Object icons

One per object. Each button for the object, and its styles, uses this icon.

| Icon | Object | Buttons that use it | VisualARQ counterpart | Status |
|---|---|---|---|---|
| `wall` | Wall | Wall, styles, plus marks | Wall | Kept |
| `curtain-wall` | Curtain wall | Curtain wall, styles, plus marks | Curtain wall | Kept |
| `beam` | Beam | Beam, styles, plus marks | Beam | Kept |
| `column` | Column | Column, styles, plus marks | Column | Redrawn as a plan (square with cross) |
| `door` | Door | Door, styles, from curves, select | Door | Kept |
| `window` | Window | Window, styles, shape, from curves | Window | Kept |
| `opening` | Opening | Opening, styles, array, from curves, shape | Opening | Kept |
| `stair` | Stair | Stair, styles, clearance contour, select | Stair | Kept |
| `railing` | Railing | Railing, styles, from curves, set path | Railing | Kept |
| `slab` | Floor slab | Slab, styles, from curves, three points, add and subtract boundary | Slab | Kept |
| `roof` | Roof | Roof, styles, from curve, from surface, add, subtract, slope, explode | Roof | **New** (missing today) |
| `furniture` | Furniture | Furniture, styles, set position | Furniture | Kept |
| `element` | Element | Element, styles, set position | Element | Kept |
| `space` | Space | Space, styles, from curves, from surfaces, outline, set and unset | Space | Kept |
| `tag` | Tag | Tag, styles, at a point | Tag | Kept |
| `annotation` | Annotation | Annotation, styles, set position | Annotation | Kept |
| `table` | Table | Table, styles, export, update | Table | Kept |
| `guide` | Guide | Guide, styles, from curves | Guide | Kept |
| `guide-grid` | Guide grid | Guide grid | Guide grid | Kept |
| `section` | Section line | Section line, styles, add and remove jog, reverse | Section line | Kept |
| `sections` | Section manager | Sections | Section manager | Kept |
| `section-drawing` | Section drawing | Section drawing, styles | Section view | Kept |
| `plan-drawing` | Plan drawing | Plan drawing, styles, update, DWG export | Plan view | Kept |
| `opening-elevation` | Opening elevation | Opening elevation, styles | Opening elevation | Kept |
| `levels` | Levels | Levels | Level manager | Kept |
| `boundary` | Building boundary | Building boundary | Building boundary | Kept |
| `set-level-view` | Set level view | Set level view | Set level view | Kept |
| `solid` | Solid | Add, subtract, extract solids, add and remove interferences | Solids and interferences | Kept |
| `fields` | Own fields | Fields | Custom parameters | Kept |
| `properties` | Properties | Properties, styles, import, export, template, update | Properties panel | Kept |
| `clashes` | Clashes | Clashes | Clashes | Kept |
| `clash-tests` | Clash tests | Clash tests | Clash tests | Kept |
| `select` | Select | Select Curva Lite objects | Select by type | Kept |
| `update` | Update | Update | Update | Kept |
| `about` | About | About Curva Lite | About | Kept |
| `help` | Help | Curva Lite help | Help | Kept |
| `show-toolbar` | Show toolbar | Show the Curva Lite toolbar | Toolbar | Kept |

## 2. Marks

The mark is drawn in the bottom-right corner of the icon on an orange disc. The same mark is used on every
object that has the way of making or the command.

| Mark | Meaning | Used on |
|---|---|---|
| `add` | Add | Column extend, curtain wall extend, wall extend, add boundary, add solids, add interferences, roof add |
| `subtract` | Subtract | Subtract boundary, subtract solids, split objects, remove jog, roof subtract |
| `remove` | Remove | Remove interferences, remove jog, removed parts |
| `unset` | Unset | Unset spatial element, wall unextend, column unextend, curtain wall unextend |
| `set` | Set path or a set value | Set path, set spatial element, tag at a point |
| `point` | A point | Set insertion point, start or end, set position, tag at a point |
| `curves` | From curves | Wall, beam, door, window, opening, slab, space, railing, guide, curtain wall, roof |
| `surfaces` | From surfaces | Slab, space, curtain wall, roof |
| `three-points` | From three points | Slab |
| `outline` | An outline | Profile from curve, set outline of space, clearance contour |
| `list` | A list | Profiles, tables, curtain wall cell materials, select same kind |
| `select` | Select | All the select commands |
| `styles` | Styles | Styles buttons, select same style |
| `export` | Export | Export to IFC, export table, export styles, export to DWG |
| `import` | Import | Import styles |
| `update` | Update | Update tables, update drawings, update spaces, scale styles |
| `template` | A template | Make template |
| `custom` | A custom shape | Set custom solid of wall, IFC export options |
| `shape` | A shape | Window shape, opening shape |
| `solid` | A solid | Wall from solid |
| `interfere` | An interference | Add interferences |
| `reverse` | Reverse | Flip direction, reverse section line |
| `array` | An array | Opening array |
| `grasshopper` | Grasshopper | Grasshopper styles for beams and columns |
| `stair` | A stair | Slab subtract stair clearance |
| `spiral` | A spiral stair | Spiral stair (new) |
| `slope` | A slope | Roof change slope angle (new) |
| `explode` | Explode | Roof explode into slabs (new) |
| `mark-select`, `mark-styles` and the others | Same as above | |

## 3. Buttons with a wrong or unclear icon

These buttons used an icon that said something else. Fixed on branch `agents/icons`: the first three rows now use the new marks and the opening elevation icon.

| Button | Today | Problem | Fix |
|---|---|---|---|
| Fillet objects | `wall` with `three-points` mark | Looks like a slab from three points | New `fillet` mark: a rounded corner |
| Wall joint | `wall` with `interfere` mark | Looks like an interference | New `joint` mark: two walls meeting |
| Export to IFC | `wall` with `export` mark | Looks like exporting one wall | Not changed yet: needs a model-wide icon from the owner's choice |
| IFC export options | `properties` with `custom` mark | Same as IFC export | Keep, with the `custom` mark |
| Opening elevation select | `sections` with `select` mark | Looks like a section | Use `opening-elevation` with `select` |
| Clearance contour of a stair | `stair` with `outline` mark | Fine | Kept |

## 4. Missing

| Button | VisualARQ command | Icon needed |
|---|---|---|
| Roof, roof styles | `vaRoof`, `vaRoofStyles` | `roof`, `roof` with `styles` |
| Roof from curve, from surface | `vaRoof` (from curve or surface) | `roof` with `curves`, `roof` with `surfaces` |
| Roof add boundary, subtract boundary | `vaRoofAdd`, `vaRoofSubtract` | `roof` with `add`, `roof` with `subtract` |
| Roof change slope angle | `vaRoofChangeSlopeAngle` | `roof` with `slope` |
| Roof explode into slabs | `vaRoofExplode` | `roof` with `explode` |
| Spiral stair | (planned in the stair) | `stair` with `spiral` |
| Select roofs | `vaSelRoof` | `roof` with `select` |
