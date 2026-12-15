# Parity: slabs

Checked on 15 December 2026 against VisualARQ's public help and the code and tests of Curva Lite. Not tried by hand.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour/09-slabs.md` leaves it out. "To try in VisualARQ" means its help does not say.

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Slab | `FloorSlab` (Rhino has `Slab`), `SlabTests.ARectangleLiesUnderTheConstructionPlaneOnItsOwnLayer` | **done** |
| Slab styles | `SlabStyles`, `SlabTests.StylesAreMadeChangedAndDeletedInTheSameWindowAsThoseOfWalls` | **done** |
| Slab from curves, as a button | option `FromCurves` only | **differs**: no button |
| Slab from surface, as a button | option `FromSurface` only | **differs**: no button |
| Add boundary | `SlabAdd`, `SlabTests.AreasAreAddedAndSubtracted` | **done** |
| Subtract boundary | `SlabSubtract`, same test | **done** |
| Subtract stair clearance | `SlabSubtractStair`, see below | **done** |
| All toolbar and menu entries | none, see `00-toolbar-and-menu.md` | **missing** |

## Ways of making it

In every way the insert dialog opens first, with the style and the starting options.

### 1. Rectangle from two corners (how the command starts)

1. Choose the style and the options.
2. Pick one corner.
3. Pick the opposite corner. The slab is made.

- The steps — **done** (`FloorSlab`; `SlabTests.ARectangleLiesUnderTheConstructionPlaneOnItsOwnLayer`, `SlabTests.ARectangleFollowsAConstructionPlaneThatIsTurnedAndRaised`)
- Live preview while picking the second corner — **done** (`FloorSlabCommand.DrawRectangle`; the core side is `slabs.rs a_preview_shows_the_slab_and_changes_nothing`)
- Whether the command goes on with a next slab or ends after one: ours ends. The help says a right click or Enter ends it, which suggests it goes on. To try in VisualARQ — **unsure**

### 2. Rectangle from three points

1. Choose the style and the options.
2. Choose `3Point` on the command line.
3. Pick the start of one edge.
4. Pick the end of that edge.
5. Pick the width.

- The steps — **done** (option `3Point`; `SlabTests.ThreePointsGiveATurnedRectangle`)

### 3. From curves

1. Choose the style and the options.
2. Choose `FromCurves`, or start from its button.
3. Pick one or more curves, flat and closed. Enter.
4. Each curve gives a slab.

- Several curves at once, curves stay — **done** (`SlabTests.ClosedCurvesGiveSlabsAndTheRestIsSkippedWithOneMessage`)
- Preview of the slabs while picking — **done** (`SlabTests.ThePreviewShowsTheSlabsOfThePickedCurves`)
- Curves with arcs, circles and free curves — **missing**: skipped with a message (`FlatAreas`). VisualARQ's picture shows slabs from curves as well as polylines
- Flat curves that are not level, for a sloped slab — **missing**: skipped. The help asks only for flat and closed, and speaks of sloped slabs at "subtract". Not in description
- Curves selected before the command — **differs**: they are let go and have to be picked again. To try in VisualARQ

### 4. From surfaces

1. Choose the style and the options.
2. Choose `FromSurface`, or start from its button.
3. Pick one or more flat surfaces. Enter.

- Several surfaces at once, with their holes — **done** (`SlabTests.LevelSurfacesGiveSlabsWithTheirHoles`)
- Surfaces with curved edges — **missing**: skipped with a message
- Flat surfaces that slope — **missing**: skipped. Not in description

## Command-line options and starting values

| Option | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| `3Point` | off | `3Point` | **done** (`ThreePointsGiveATurnedRectangle`) |
| `FromCurves` | off | `FromCurves` | **done** (`ClosedCurvesGiveSlabs...`) |
| `FromSurface` | off | `FromSurface` | **done** (`LevelSurfacesGiveSlabs...`) |
| Style | to try in VisualARQ | first is "Floor 290 mm": screed 60, insulation 30, concrete 200 mm, as OPO starts | **differs**: own styles, which the plan wants |
| Alignment | to try in VisualARQ | Top | **unsure**: our reading, typed in `TypedOptionTests.ASlabReadsItsAlignment` |
| Elevation | to try in VisualARQ | 0 above the construction plane | **unsure** |
| Edge cut | Plumb | no setting | **missing** |
| Other options of the command, if any | to try in VisualARQ | name, description, tag, link to level can be typed too | **unsure** |

## The insert dialog

- Opens with the command, shows all settings, closes with it — **done** (`SlabTests.ItWorksWithThePanelOpen`)
- Dockable — **missing**: ours is a loose window. Not in description 09, but in 25
- Groups General, Display, Geometry, Location that fold — **missing**: ours is one list
- Preview of the slab in plan and in 3D, not worked out while folded — **missing**
- Values are kept for the next slab — **missing**: ours starts from the same values each time (`SettingField.Starting`)

## Settings in the properties panel

Tests: `SlabTests.ThePanelChangesSlabsAndShowsTheirSizes`.

### General

- Type, shown — **differs**: the title of the page says it
- Name — **done**
- Description — **done**
- Style — **done**
- Tag — **done**

### Display

- Isocurves: density, and show or hide — **missing**. Not in description
- Plan visibility: hidden, projection, projection with what is overhead — **missing**. Not in description

### Geometry

- Volume, area and thickness, shown — **done**
- Thickness of each layer of this one slab, apart from its style — **missing**. Listed under "Later"
- Edge cut: flat, plumb (starting value) or square — **missing**. Matters only for a slope. Listed under "Later" as sloped edges

### Location

- Elevation, in world height — **done** (`slabs.rs`, and `SlabSharingTests` for its level)
- Alignment: top, center, bottom — **done** (`SlabTests.TheAlignmentSaysWhichPartLiesOnTheBoundary`)

### Other pages

- Link to levels — **done** (`SlabSharingTests.ASlabGoesAlongWithItsLevelWhenBothAreLinked`)
- Link to guides — **differs**: our switch is the other way round, `Let go from guides` on a page of its own (`GuideTests.WhatWasLetGoStays`, `guides.rs a_slab_with_an_edge_or_a_corner_on_a_guide_is_stretched`)
- Own parameters — **missing**
- IFC tag — **missing**. The kind would be a slab by default
- Section style for this one object — **missing**. Rhino's own setting is on the block: **unsure** whether our cut follows it
- Several slabs together in one step — **done** (the shared page; tested for walls in `PanelTests.SeveralWallsChangeTogetherInOneStep`)

## Style settings

Window `SlabStyles`. Tests: `SlabTests.StylesAreMadeChangedAndDeletedInTheSameWindowAsThoseOfWalls`, `slabs.rs slab_styles_change_like_wall_styles`.

### The window

- New, duplicate, rename — **done**
- Delete, only when no slab uses it — **done** (`StyleTests.TheWindowRefusesWhatCannotBe`)
- Changes go to every slab with the style — **done**
- Open it from a slab: command, right-click menu, or a double click with Alt, Shift or Ctrl — **missing**
- Preview of the style in plan and 3D — **missing** in the window. Ours shows the change on the slabs in the model
- New from a Grasshopper definition — **missing**. Not in description

### The style

- Total thickness, shown — **done**
- Attributes: layer, visible or not, render material, color, linetype and its scale, print color and width, section style; each by object, parent or layer — **missing**. Not in description
- Own parameters with values for the style — **missing**. Not in description

### Each layer

- Add, delete, move up and down, at least one — **done**
- Name — **done**
- Thickness — **done** (`slabs.rs the_first_style_is_the_one_of_opo` for the limits)
- Type: core or normal — **differs**: ours are called Core and Finish, and the type has no effect on what a slab meets
- Attributes of each layer, with its own hatch in a section — **missing**. Not in description

## Control points and arrows

- One for each corner of the boundary — **done** (`SlabTests.EachCornerCanBeDragged`, `SlabTests.ACornerCanBeDraggedWithTheMouse`)
- One for each corner that a hole or an added area brought — **done** (same test; `slabs.rs corners_of_the_boundary_and_of_holes_can_be_dragged`)
- The points of a curved boundary — **missing**, as there are no curved boundaries
- They come on when one slab is selected — **done** (`SlabViewTests.AClickOnItsEdgeSelectsASlabAndShowsItsCorners`)
- Rhino's own commands and keys for control points, for one or several slabs — **missing**. Not in description

## Edits and other commands

### Add a boundary

1. Select one or more slabs. Enter.
2. Select the boundary: flat and closed, at any height. Enter.

- The area is added in plan — **done** (`SlabAdd`; `SlabTests.AreasAreAddedAndSubtracted`)
- Several slabs at once — **missing**: ours takes one. Not in description
- Curves with arcs — **missing**: skipped
- Flat curves that slope — **missing**: skipped, while their outline from above could be used. Not in description
- A change that leaves loose pieces: refused with a message — **unsure**, to try in VisualARQ (`SlabTests.WhatWouldLeaveNothingOrLoosePiecesIsRefused`)

### Subtract boundaries

1. Select one or more slabs. Enter.
2. Select one or more boundaries: flat and closed, at any height. Enter.

- The areas are cut away straight down, as a hole or at the edge — **done** (`SlabSubtract`; same tests)
- Several slabs at once — **missing**. Not in description
- Curves with arcs: round holes — **missing**
- Flat curves that slope — **missing**
- In a sloped slab the hole is cut upright — **missing**, as there are no sloped slabs

### Subtract the free height of a stair

1. Select the slab.
2. Select the stair.
3. Give the free height. Starting value: to try in VisualARQ. Ours is 2 m.

- The steps, with a preview of the hole — **done** (`SlabSubtractStair`; `StairStyleTests.ASlabGetsAHoleWithTwoMetresFree`, `ASlabGetsAHoleWithTheFreeHeightThatIsTyped`)
- The hole does not follow the stair — **unsure**, to try in VisualARQ
- The starting height — **unsure**

### Shared edits

- Move, rotate, copy, scale — **done** (`SlabTests.Moved`, `SlabTests.ACopyHasItsOwnHole`, `SlabTests.ScalingChangesTheBoundaryAndNotTheThickness`)
- Tilt a slab — **differs**: it is put back (`SlabTests.TiltingIsPutBackAndExplodingLeavesASolid`). VisualARQ's help speaks of sloped slabs: to try there how they are made
- Add, subtract and extract solids — **missing**
- Split — **missing**
- Interferences — **missing**
- Select all slabs, same style — **missing**

## With other objects

### Other slabs

- Layers that are cut the same way have no line between them — **missing**: described for walls, slabs and beams, but there are no joints between slabs
- Between layers of the same type the older slab cuts the newer one — **missing**
- Core layers win from normal layers — **missing**

### Walls

- No line between layers that are cut the same way — **missing**
- Core layers of the slab win from every layer of the wall — **missing** (`slabs.rs slabs_and_walls_leave_each_other_whole` shows both stay whole)
- Core layers of the wall win from normal layers of the slab — **missing**

### Roofs, stairs and beams

- Roof: layers of the same type, the roof wins; core wins from normal; no line where cut the same — **missing**, there are no roofs
- Stair: its slab wins from normal layers and loses from core layers; no line where cut the same — **missing**
- Beam that touches the slab: no line where cut the same — **missing**

The description says only that the first version leaves them whole. It does not give these rules: not in description.

## In plans, sections and drawings

- Cut in a floor plan, with its holes open — **done** (`SlabViewTests.AFloorPlanFillsASlabAndLeavesItsHoleOpen`)
- Layers as lines in a live section — **done** (`SlabViewTests.ALiveSectionShowsTheLayersOfASlab`)
- Layers as lines in a section drawing — **done** (`SlabViewTests.ASectionDrawingShowsTheLayersAsLines`)
- In a plan drawing — **done** (`SlabViewTests.APlanDrawingShowsSlabs`)
- A hatch and color for each layer — **missing**: the cut has one fill
- Hidden with its level — **done** (`SlabViewTests.AHiddenLevelTakesItsSlabsAway`)

## Missing, in order of importance for an architect

1. Walls and slabs that cut each other by core and normal layers, so that a section is right without drawing over it.
2. Curved boundaries: arcs, circles and free curves, also for round holes.
3. Buttons for from curves, from surface, add, subtract and subtract stair.
4. A hatch, material and line for each layer.
5. Sloped slabs, with the three edge cuts.
6. A thickness for one layer of one slab.
7. Add and subtract on several slabs at once.
8. The insert dialog with a preview, groups and the last used values.
9. Plan visibility, for a slab above the cut.
