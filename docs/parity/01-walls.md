# Parity: walls

Checked on 15 December 2026 against VisualARQ's public help, descriptions 01, 03, 04, 06, 22 and 23, and the code and tests
of Curva Lite. Not tried by hand.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour` leaves it out. "To try in VisualARQ" means its help does not say.

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Wall | `Wall`, `DrawingTests.ARunOfWallsIsJoinedAndOneUndoTakesAllBack` | **done** |
| Wall styles | `WallStyles`, `StyleTests.TheCommandOpensItsWindowAndOkOrCancelDecides` | **done** |
| From curves, as a button | option `FromCurves` only | **differs**: no button |
| Set path | none (description 23, `WallSetPath`) | **missing** |
| Turn around | none (description 22, `FlipDirection`) | **missing** |
| Extend | none (description 23, `WallExtend`) | **missing** |
| Unextend | none | **missing** |
| From solid | none (description 23, `WallFromSolid`) | **missing** |
| Set custom solid | none (description 23, `WallSetCustomSolid`) | **missing** |
| All toolbar and menu entries | none, see `00-toolbar-and-menu.md` | **missing** |

## Ways of making it

### 1. Point to point (how the command starts)

1. The insert dialog opens. Choose the style and the options.
2. Click the start point.
3. A live dimension shows the length. Click the end point, or type coordinates, a length or an angle.
4. The next wall starts at the end of the last one. Go on clicking.
5. Enter or a right click: the command asks for a new start point, which does not join the last wall.
6. Enter again ends the command.

- A run of walls, each its own object, and a new start after Enter — **done** (`Wall`; `DrawingTests.ARunOfWallsIsJoinedAndOneUndoTakesAllBack`)
- Esc keeps what was drawn — **done** (`DrawingTests.EscKeepsTheWalls`)
- Typed coordinates, lengths and angles — **done** (`DrawingTests.TypedPointsWorkAsInRhinosOwnLine`)
- Live preview of the whole wall with the length beside it — **done** (`PreviewConduit.Measure`). No test looks at the dimension
- Starts on the construction plane — **done** (`DrawingTests.AWallStartsAtTheHeightOfARaisedPlane`)
- Curved walls by clicking — the help has no such way: curved walls come from curves only

### 2. From curves

1. The insert dialog opens.
2. Choose `FromCurves`, or start from its button.
3. Select one or more flat curves of any shape. The options can be set before or after that.
4. Enter. A polyline gives one wall for each piece.

- Lines, polylines and closed polylines — **done** (`CurveTests.APolylineGivesOneWallForEachPieceInItsDirection`, `AClosedPolylineGivesAClosedRoom`, `ALineGivesAWallWithTheSettingsAtItsHeight`)
- Options changed while the curves are selected count, with a preview — **done** (`CurveTests.ThePreviewShowsTheWallsOfThePickedCurves`, `ItWorksWithThePanelOpen`)
- Arcs — **missing**: skipped with a message (`CurveTests.OnlyTheArcsOfAPolycurveAreSkipped`)
- Circles, ellipses and free curves, as one curved wall — **missing**: skipped with a message. Description 04 names arcs only
- Curves selected before the command are let go — **done** (`CurveTests.CurvesSelectedBeforeTheCommandAreNotUsed`), as seen in VisualARQ

### 3. From a solid

1. Draw a flat open base curve first, and have a closed solid.
2. Start the command from its button (right click of it is way 4).
3. Select the closed extrusion or polysurface.
4. Select the base curve. Doors and windows will sit along it.
5. The solid is now a wall.

- All of it — **missing**
- The wall keeps its shape and is stretched by its arrows and by the points of the base curve, but thickness and the like do not change it — **missing**

### 4. A custom solid for a wall that is there

1. Start the command.
2. Select the wall.
3. Select the solid that gives its new shape.
4. The wall takes that shape. It keeps its own base curve, and with it the place of its doors.

- All of it — **missing**

## Command-line options and starting values

The help names only `FromCurves` on the command line. Whether the settings below stand there too: to try in VisualARQ. Ours can all be typed (`TypedOptionTests`).

| Setting | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| Style | Its template decides | "Generic 300 mm", our own | **differs**: own styles, which the plan wants |
| Load bearing | Yes, as measured in description 01 | Yes | **done** (`TypedOptionTests.AWallReadsYesAndNo`) |
| Height | By style, 2.7 m, as measured | 2.7 m | **done** (`DrawingTests.AWallHasItsStartingSize`) |
| Elevation | 0 | 0 above the construction plane | **done** (same) |
| Alignment | Center | Centre | **done** (same) |
| Alignment offset | 0 | 0 | **done** |
| Cleanup radius | Automatic, half the thickness | same | **done** |
| Maximum extension | 1 m | 1 m | **done** |
| Isocurves, plan visibility | to try in VisualARQ | none | **missing** |
| Last used values come back for the next wall | Yes: the help says so | No, the same values each time | **differs**. Description 01 says the opposite and marks it "to confirm" |

## The insert dialog

- Opens with the command, changes what is drawn, closes with it — **done** (`PanelTests.TheSettingsPanelBeforeDrawingChangesWhatIsDrawn`, `TheCommandOpensItsPanelAndClosesItAgain`)
- Follows options typed on the command line — **done** (`ObjectPrompt.Ask`)
- Dockable — **missing**: a loose window
- Foldable groups General, Display, Geometry, Location — **missing**: one list
- Preview of the style in plan and in 3D, not worked out while folded — **missing**
- Last used values — **missing**, see above

## Settings in the properties panel

Tests for what is there: `PanelTests.EveryWallSettingCanBeChanged`, `PanelTests.SeveralWallsChangeTogetherInOneStep`.

### General

- Type, shown — **differs**: the title of the page says it
- Name — **done**
- Description — **done**
- Style — **done** (`StyleTests.ChoosingAStyleInThePanelChangesTheSelectedWallsInOneStep`)
- Tag — **done**
- Load bearing — **done**

### Display

- Isocurves: density, show or hide — **missing**. Not in description
- Plan visibility: hidden, projection, projection with what is overhead — **missing**. Not in description

### Geometry

- Volume, shown — **missing**. Not in description
- Area, shown: upright, along the middle of the wall — **missing**. Not in description
- Length, shown — **missing**. Not in description
- Thickness, shown — **missing**. Not in description
- Height of this wall — **done**
- Thickness of each layer of this one wall — **missing**. Not in description
- Top and bottom offset of each layer of this one wall — **missing**. Not in description
- Sort order, for joints of three or more walls — **missing**. Ours follows the order of drawing (`CrossingTests`) and cannot be changed. Not in description

### Location

- Elevation — **done**
- Path curve: a button to pick another curve — **missing**
- Start and end point, picked or typed — **unsure**: the help names them for railings, and for walls only the curve. Ours can be dragged, not typed
- Alignment: left, center, right — **done**
- Alignment offset — **done**
- Cleanup radius — **done**
- Maximum extension — **done**

### Wall joint button

1. Select all walls that meet.
2. Press the button in the panel.
3. Choose None, Miter or Butt.

- The button and the three types — **missing**. Not in description
- Automatic: miter for the same style, butt for different styles — **differs**: every corner of ours is a miter, also between styles (`behaviour.rs two_walls_meet_with_a_mitre`). Description 03 does not say butt

### Other pages

- Link to levels — **done** (`FollowLevelTests.BothSwitchesMustBeOn`)
- Link to guides — **differs**: our switch is the other way round, `Let go from guides` on a page of its own (`GuideTests.WhatWasLetGoStays`)
- Own parameters — **missing**
- IFC tag — **missing**
- Section style of this one wall — **missing**

## Style settings

Window `WallStyles`. Tests: `StyleTests.TheWindowMakesRenamesChangesAndDeletesStyles`, `TheWindowRefusesWhatCannotBe`.

### The window

- Duplicate, rename — **done**
- Delete, only when no wall uses it — **done** (`TheWindowRefusesWhatCannotBe`)
- New — **differs**: a copy of the first style. VisualARQ asks in steps for the name, number of layers, the layers and the height. Not in description
- New from a Grasshopper definition — **missing**. Not in description
- Open it from a wall: command, right-click menu, or a double click with Alt, Shift or Ctrl — **missing**
- Preview in plan and 3D in the window, where a layer can be clicked — **missing**. Ours previews on the walls in the model (`StyleTests.ThePreviewShowsTheLayers`)
- Changes go to all walls of the style, in one step — **done** (`StyleTests.ChangingAStyleChangesItsWallsInOneStep`)

### The style

- Height — **missing** in the window: the style has a height, but no box to change it (`StylesDialog` against `styles.rs`)
- Total thickness, shown — **done**
- Wrapping at the ends: none, exterior, interior — **waits on OPO**: a layer cannot wrap (`layers.rs gap_nothing_wraps_round_the_end_of_a_wall`). No issue number in our documents
- Wrapping at openings: none, exterior, interior — **waits on OPO** (`layers.rs gap_nothing_wraps_round_an_opening`). No issue number
- Attributes: layer, visible or not, render material, color, linetype and its scale, print color and width, section style; each by object, parent or layer — **missing**. Description 03 puts them off
- Own parameters — **missing**. Not in description

### Each layer

- Add, delete, move up and down — **done**
- Name — **done**
- Thickness — **done**
- The order — **differs**: VisualARQ lists from the inside to the outside. Ours lists from the left of the wall to its right
- Type: core or normal — **differs**: ours are Core and Finish, with no effect on joints yet
- Function, for information: none, structure, isolation, finish, decoration — **missing**. Not in description
- Wrapping of this layer: none, ends, openings, both; not for core — **waits on OPO**. No issue number
- Top offset, so that a layer stops lower or higher — **missing**. Not in description
- Bottom offset — **missing**. Not in description
- Attributes of each layer, with its own hatch — **missing**

## Control points and arrows

- Start and end point: stretch and turn — **done** (`ChangingTests.DraggingAnEndPointStretchesAndTurnsAndUpdatesCornersAndDoors`, `MouseTests.AnEndPointCanBeDraggedWithTheMouse`)
- Side arrows: longer or shorter without turning — **done** (`ChangingTests.DraggingASideArrowStretchesWithoutTurning`)
- Arrow up: height — **done** (`ChangingTests.DraggingTheTopArrowChangesTheHeight`)
- Arrow down: the height of the path — **done** (`ChangingTests.DraggingTheBottomArrowMovesTheWallUp`)
- No up and down arrow in a view from above — **unsure**: no test looks at it
- Points of a curved path — **missing**, as there are no curved walls
- Arrow to unextend, at the middle of the top of an extended wall — **missing**
- They come on when one wall is selected — **done** (`ChangingTests.SelectingAWallOrDoorShowsItsControlPoints`)
- Rhino's own commands and keys for control points, for one or several walls — **missing**. Not in description

## Edits and other commands

### Set path

1. Select the wall.
2. Select the new curve: flat and open, any shape.
3. The wall takes its shape and place, and its doors and windows go along.

- All of it — **missing**

### Extend

1. Select one or more walls. Enter.
2. Choose `Top` or `Bottom`. Starting value: to try in VisualARQ.
3. Select what they reach: surface, polysurface, wall, stair, slab or roof; several are possible. Enter.

- The steps — **missing**
- The edge follows the shape of what is above or below; what is not covered keeps its height — **missing**
- It changes when the other object changes — **missing**
- Deleting the other object gives back the own height — **missing**

### Unextend

1. Choose the `Unextend` option of the extend command, or the button.
2. Select extended walls. Enter.

- The command — **missing**
- The arrow, dragged down — **missing**

### Shared edits

- Move, rotate, mirror, copy with and without doors — **done** (`ChangingTests.ChangingWallsAndDoorsTogetherKeepsEverything`, `ChangingOnlyAWallTakesItsDoorsAlong`, `CopyingOnlyAWallCopiesNoDoors`)
- Scale — **done** (`ChangingTests.ScalingAWallKeepsItsThicknessAndItsDoorSize`)
- Explode — **done** (`ChangingTests.ExplodingMakesOrdinarySolids`)
- Flip — **missing**
- Split, with points or curves — **missing**
- Fillet, also with radius 0 to join two walls at a corner — **missing**
- Add, subtract and extract solids — **missing**
- Interferences — **missing**
- Select all walls, same style — **missing**

## With other objects

### Other walls

- Joined by themselves within the cleanup radius and the maximum extension — **done** (`behaviour.rs a_gap_of_both_radii_together_closes_and_the_lines_stay`)
- Walls that cross share no space — **done** (`CrossingTests.TheWallDrawnFirstRunsThrough`)
- Only where both walls are, in height — **done** (`WallHeightTests`, `heights.rs`)
- Core layers join core layers at a T and at a crossing — **waits on OPO**: an issue about wall joins in opo-rs, named without a number in description 03 (`layers.rs gap_a_t_joint_stops_at_the_face_and_not_at_the_core`, `gap_a_crossing_stops_at_the_faces_and_not_at_the_core`). `docs/architecture.md` says opo-rs #89 does it, but leaves a hole where three walls end
- Normal layers join normal layers after that — **waits on OPO**, the same
- Walls of different thickness make a clean corner — **waits on OPO** (`layers.rs gap_walls_of_two_thicknesses_make_no_clean_corner`). No issue number
- No line between layers with the same hatch — **differs**: ours goes by the same style, not by layer (`JointTests.WallsOfDifferentStylesKeepTheLine`)

### Openings

- Doors, windows and openings near the path cut the wall — **done** (`DrawingTests.ADoorNearAWallGoesIntoItAndCutsIt`)

### Columns, beams, slabs, roofs, stairs

- A column takes its volume out of the wall — **missing**: both stay whole in 3D. In plans the wall's lines inside the column are left out (`ColumnCoverTests`)
- A beam that touches: no line where cut the same — **missing**
- Core layers of a slab or roof win from every layer of the wall — **missing**
- Core layers of the wall win from normal layers of a slab or roof — **missing**
- No line between wall and slab layers that are cut the same — **missing**
- Core layers of the wall win from a stair — **missing**
- A stair wins from normal layers of the wall — **missing**

These rules are in the help, and not in our descriptions.

## In plans, sections and drawings

- Cut in floor plans and live sections, with the lines of the layers — **done** (`JointTests.LayerLinesRunOn`, `LiveSectionTests`)
- Joined walls have one outline in plan and section drawings — **done** (`JointTests.JoinedWallsHaveOneOutline`, `ASectionHasNoLineBetweenJoinedWalls`)
- Layers in the drawing — **done** (`drawings.rs the_layers_of_a_wall_show_in_a_plan_and_in_a_section`)
- A hatch, color and line for each layer — **missing**
- Wall above the cut shown dashed (plan visibility) — **missing**

## Missing, in order of importance for an architect

1. Curved walls, from arcs and free curves.
2. Walls and slabs, columns and stairs that cut each other by core and normal layers.
3. Wall joint: none, miter or butt, and butt by itself between different styles. Then the sort order.
4. A hatch, material and line for each layer, and no line where hatches are the same.
5. Extend to a roof, slab or stair, and unextend.
6. The height in the wall style, and length, area, volume and thickness in the panel.
7. Fillet, split, flip and set path.
8. Wrapping at ends and openings (OPO), and core to core at a T (OPO).
9. Thickness and top and bottom offset for each layer of one wall.
10. Walls from solids.
11. The insert dialog with a preview, groups and the last used values.
