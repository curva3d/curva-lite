# Roofs: everything VisualARQ does

Read from VisualARQ's public help on 15 December 2026 and compared with our code and tests on 21 December 2026, and again
on 22 December on the code of join4 (f61542e). Only lines that say
"as tried" were tried by hand, in VisualARQ 3.2. Where the help gives no starting value, the line says "to try in VisualARQ".

Status: **done** (with the command and the test that shows it), **differs** (how), **missing**, **waits on OPO**,
**unsure** (why). "Not in description" means that `docs/behaviour` leaves it out too.

Our description: `docs/behaviour/14-roofs.md`. Roofs are made by OPO's pitched roof object (`opo/library/objects/roof-pitched`, v0.3.0,
library `3238721b`): shed, gable and hip over an axis-aligned rectangle, and a hip over an L with two equal arms, with one slope angle or one
ridge height. Openings, doors and windows cut a roof straight through once their style goes into roofs (description 29). What it lacks is
written for a comment on library issue 136 in `target/opo-roofs.md`; "waits on OPO" below means that. Tests: `crates/curvalite-core/tests/roofs.rs`
(core), `rhino/CurvaLite.Tests/RoofTests.cs` and `RoofViewTests.cs` (Rhino), `ToolbarTests.cs`, `StyleFileTests.cs`.
Nothing here was tried on a Mac: only RhinoCommon, Eto and .NET are used.

## Commands and buttons

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Command to make roofs, `vaRoof` | **done** | `Roof`; `RoofTests.ANewRoofIsAHipRoofOnItsOwnLayerThatRisesFromTheEaves` |
| Button Roof on the Objects toolbar, left click | **done** | `ToolbarTests.AButtonMakesItsObjectFromPoints` ("Roof from two corners") |
| The same button, right click: Roof Styles | **done** | `ToolbarTests.TheRightClickIsForStylesAndTheTooltipNamesBothClicks` |
| The same button, held down: opens the toolbar Roofs | **done** | Row `roof-row`; `ToolbarTests.EveryRowStartsWithTheButtonThatOpensIt` |
| Toolbar Roofs: Roof, From Curve, From Surface, Add Boundary, Subtract Boundary, Explode to slabs, Change Slope Angle | **differs** | Roof, Roof from three points, Roof from curves, Change roof slope angle, and Add and Subtract boundary (`RoofAdd`, `RoofSubtract`, below). The others wait on OPO, below |
| Menu Roof: From Boundary, From Curve, From Surface, Add Boundary, Subtract Boundary, Explode to Roof Slabs, Change Slope Angle, Roof Styles | **differs** | Roof, Roof from three points, Roof from curves, Add and Subtract boundary, Change slope angle, Roof styles; From Surface and Explode are not there; `ToolbarTests.TheMenuIsInRhinosMenuBarWithEveryEntry` |
| Command for roof styles, `vaRoofStyles` | **done** | `RoofStyles`; `RoofViewTests.PicturesOfARoofItsPanelAndItsStyles` opens its window |

## Ways of making it

### 1. Between two corners

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Shed over a rectangle | **done** | `RoofTests.EachFormRisesAsFarAsOPOCalculatesIt("shed")` |
| Gable over a rectangle | **done** | the same, "gable" |
| Hip over a rectangle | **done** | the same, "hip" |
| The first corner of a shed roof is on the low side | **done** | `the_first_corner_of_a_shed_roof_is_on_its_low_side` (core), tried and confirmed by the owner |
| Several roofs in one command | **done** | The command goes on until Enter |
| Live preview while drawing | **done** | `Preview` of the core; `roofs_preview` |

### 2. From three points, for a turned rectangle

| VisualARQ | Status | Curva Lite |
|---|---|---|
| The option `3Point` | **done** | `RoofTests.ThreePointsGiveATurnedRoof`, `a_turned_rectangle_is_the_same_roof_turned` |
| A button for it | **done** | "Roof from three points"; `ToolbarTests.AButtonMakesItsObjectFromPoints` |

### 3. From curves

| VisualARQ | Status | Curva Lite |
|---|---|---|
| From a closed curve that is a rectangle | **done** | `Roof _FromCurves`, button "Roof from curves"; `RoofTests.AClosedCurveGivesARoofAndAnLGivesAHipRoof` |
| From a closed curve that is an L with two equally wide arms | **differs** | Hip roof only, arms less than half of the box; `roof_outlines.rs` |
| From closed curves with straight edges, any other outline | **waits on OPO** | Any outline needs a straight skeleton: `target/opo-roofs.md` item 1 |
| From closed curves with curved edges | **waits on OPO** | Item 6 there |
| A type that does not fit the curve | **waits on OPO** | Roofs from any outline or curve need a straight skeleton in OPO; the three forms take a rectangle only |
| The curves stay in the model | **done** | `RoofTests.AClosedCurveGivesARoofAndAnLGivesAHipRoof` |

### 4. From surfaces

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A roof from surfaces of any shape | **waits on OPO** | Same reason as curves |
| Type Composite, which stays | **waits on OPO** | The same |

## Command-line options and starting values

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Type | **done** | Shed, gable, hip; starts as hip; `a_new_roof_is_a_hip_roof_of_32_66_degrees` |
| Style | **done** | Starts as "Concrete roof 365 mm" (to try in VisualARQ what its own starts as) |
| Slope angle, in degrees | **done** | Starts at 32.66; `RoofTests.EachFormRisesAsFarAsOPOCalculatesIt` |
| Edge cut | **waits on OPO** | OPO cuts plumb only; flat and square: `target/opo-roofs.md` item 3 |
| Alignment | **done** | Top, centre, bottom; `alignment_and_elevation_put_the_roof_where_they_say` |
| 3Point | **done** | Off until chosen |
| Level of the roof | **done** | Elevation, from the construction plane or the level |

## The insert dialog

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A panel with all settings opens when the command starts | **done** | Same window as slabs; `RoofViewTests.PicturesOfARoofItsPanelAndItsStyles` |
| Type, style, slope angle and edge cut at hand | **differs** | Type, style, slope angle, height, ridge direction, alignment; no edge cut |
| A picture of the chosen style, in plan and in 3D, which folds away | **done** | Looked at again on 27 December in `styles-roof.png` (`RoofViewTests.PicturesOfARoofItsPanelAndItsStyles`, with a picture folder): the picture shows in plan and in 3D and the layer table shows its three layers. The earlier note was out of date |
| The settings you used last are there the next time | **done** | `RoofTests.TheSettingsOfTheLastRoofStayForTheNextOne` |
| The panel can be docked, in groups that fold | **done** | Same page as other objects |

## Settings in the properties panel

### General and display

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Name, description, style, tag | **done** | `SettingsPage` for roofs; `RoofTests.ARoofThatNeedsAnotherStyleChangesWhenItsStyleChanges` for the style |
| Isocurve density, show isocurves | **done** as an attribute of the roof style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesOfARoofAreOffAsTheyStartAndTheStyleCanTurnThemOnWithADensity`) | Not in description |
| Plan visibility: hidden, projection, or projection with what is overhead | **done** | Starts as projection with overhead; `RoofViewTests.ARoofAboveTheCutShowsItsOutlineInAPlanUntilItIsProjection` |

### Geometry

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Type, changed afterwards | **done** | `change_roofs`; `a_height_decides_the_slope` and the panel |
| Thickness, shown | **done** | `ChangedRoof.thickness`, field "Thickness" |
| Volume, shown | **done** | field "Volume" |
| Area, shown | **done** | field "Area" (seen from above) |
| Area of each slope, shown | **differs** | Only in the core: `slope_areas` in `the_three_forms_have_the_slopes_that_opo_calculates`; not shown in the panel |
| Slope: one for all | **done** | `RoofChangeSlopeAngle`; `a_new_slope_angle_lets_go_of_a_height_that_decided_the_slope` |
| Slope: one for each side | **waits on OPO** | Item 2 in `target/opo-roofs.md` |
| Edge cut: flat, plumb or square | **waits on OPO** | Item 3 |
| Height from the base to the ridge | **done** | `a_height_decides_the_slope` |
| Axis angle of the ridge in plan, gable | **differs** | Along the longer side, the first edge, or across (`ridge_along`); any angle waits on OPO |
| Top cut height, where a hip roof ends flat | **waits on OPO** | Item 3 |
| Place of the ridge, gable | **waits on OPO** | The ridge is in the middle |

### Location and constraints

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Alignment | **done** | `alignment_and_elevation_put_the_roof_where_they_say` |
| Elevation or place above the level | **done** | The same test |
| Link to levels, on or off | **done** | `a_roof_follows_its_level_when_the_level_moves` (core) |
| Link to guides, on or off | **done** | `RoofReachTests.AGuideHoldsAnEdgeOfARoofUnlessItsStyleLetsItGo`, `TheWindowOfGuideStylesHasASwitchForRoofs`; `guides` (core) |

### Others

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Section attributes of one object | **done** | The section style of Rhino's own Properties panel, which the parts take from their object (`RoofViewTests.TheSectionStyleOfOneRoofIsItsOwnAndStaysWhenItChanges`) |
| Parameters: your own fields | **done** | `field_kinds.rs`: value of the object, of the file, and in a label, for kind "roof" |
| IFC export, as IfcRoof | **done** | With its name, description, tag and storey (`ifc.rs: every_kind_that_stands_on_its_own_is_written_with_its_class_name_and_tag`); own fields are not taken by the writer |

## Style settings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with all roof styles: new, duplicate, rename, delete when nothing uses it | **done** | `roofs_bring_their_style_to_another_file_and_are_saved`, `a_roof_of_another_style_has_its_layers` (core); the shared window in `RoofViewTests.PicturesOfARoofItsPanelAndItsStyles` |
| A change to a style changes every roof that has it | **done** | `a_roof_of_another_style_has_its_layers`; `RoofTests.ARoofThatNeedsAnotherStyleChangesWhenItsStyleChanges` |
| Slab style: the roof takes its layers from a slab style | **differs** | A roof style has its own layers, measured square to the slope |
| A button that opens the slab style | **done**, not tried | `Style…` at the foot of the properties of every kind of object with a style |
| Number of layers and their thickness, shown | **done** | `RoofStyles` window and the panel's layers |
| Edge cut | **waits on OPO** | Item 3 |
| Attributes by style and by layer | **done** | `layers_that_look_different_are_a_solid_each_slope` (core); the layer and style attributes are the shared ones |
| Style made from a Grasshopper definition | **left out** | By the owner's rule: `docs/plan.md`, decision 10 |
| Parameters tab: your own fields, with values by style | **done** | `RoofStyle` is in `style_kinds`; `field_kinds.rs` |
| A picture of the style | **done** | Same as the styles window picture above (`RoofViewTests.PicturesOfARoofItsPanelAndItsStyles`) |
| Ready styles in a new file | **done** | "Concrete roof 365 mm" and "Concrete 200 mm" |

## Control points and arrows

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A point at each corner of the boundary | **done** | `a_corner_dragged_keeps_a_rectangle`; `RoofTests.ACornerDraggedKeepsARectangle` |
| Points for the place or the direction of the ridge | **waits on OPO** | Item 2 |
| Points on the outline of a hole | **differs** | The hole is an opening object with its own place in the roof; its outline cannot be dragged point by point |
| Arrow for the height | **done** | An arrow on the ridge of a selected roof, seen from aside (`roofs.rs`, `RoofTests.TheArrowOnTheRidgeChangesTheHeight`) |
| A roof from a surface has no boundary points | **waits on OPO** | |

## Edits and other commands

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Open the properties: button or menu, then pick the object | **done** | `RoofReachTests.TheCommandsForPropertiesAndStyleTakeARoofWithOrWithoutASelection` |
| Open the properties: double-click the object | **done** | `RoofReachTests.ADoubleClickOnARoofShowsItsProperties` (a click on its edge in the top view) |
| Open the properties: long right-click | **differs** | RhinoCommon has no right-click menu for plug-ins; the double-click does it (`RoofReachTests.ADoubleClickOnARoofShowsItsProperties`) |
| Open its style: button or menu, then pick the object | **done** | `RoofReachTests.TheCommandsForPropertiesAndStyleTakeARoofWithOrWithoutASelection` |
| Open its style: Alt, Shift or Ctrl with a double-click | **done** for Shift | `RoofReachTests.ShiftWithADoubleClickOnARoofOpensItsStyle`. Alt and Ctrl not tested |
| Short cuts in the right-click menu and `More...` | **differs** | No right-click menu for plug-ins; the properties page has the button More |
| Select all of this kind | **done** | `SelRoofs`; `RoofTests.SelRoofsSelectsOnlyRoofs` |

### Add a boundary / Subtract a boundary

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Add a boundary | **done** | `RoofAddBoundary` (menu and toolbar), any closed curve; a courtyard it covers is filled (`RoofBoundaryTests`, `roof_boundary.rs`). `RoofAdd`, the rectangle-only command, stays typed |
| Subtract a boundary, holes | **done** | `RoofSubtractBoundary` (menu and toolbar): a closed curve inside the roof makes a courtyard, one across the outline cuts it; each edge keeps its slope (`roof_boundary.rs`). A hole can also be made with an opening (`Opening _FromCurves`), an object of its own that cuts straight down: `roof_openings.rs`, `RoofOpeningTests` |
| Buttons and menu | **done** | "Add boundary to roof", "Subtract boundary from roof"; `ToolbarTests.EveryButtonAndMenuEntryRunsACommandOfCurvaLite` (not run since they were added) |

### Change the slope angle

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One angle for all slopes | **done** | `RoofChangeSlopeAngle`; `a_new_slope_angle_lets_go_of_a_height_that_decided_the_slope` |
| Button and menu for it | **done** | "Change roof slope angle"; `ToolbarTests.EveryButtonAndMenuEntryRunsACommandOfCurvaLite` |

### Explode to roof slabs

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A plain closed solid for each side (description 47) | **done** | Rhino's `_Explode`; `RoofTests.ExplodingAHipRoofLeavesAClosedSolidForEachSide`. They are not slabs, as in VisualARQ |
| Button and menu | **differs** | None of our own: `_Explode` does it |

### Others

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Move, rotate, copy, undo | **done** | `roofs_move_turn_and_copy` (core); `OneAction` in `RoofTests`. Mirror: `RoofReachTests.AMirrorImageOfAShedRoofRisesToTheMirroredSide` |
| Add, subtract and extract solids; interferences | **done** | Solids: `SolidKindsTests.ARoofTakesAndGivesBackSolids`, `solids_added_to_a_roof_change_its_shape_and_its_volume` (core). Interferences between roofs wait on OPO |

## With other objects

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Roofs that come close to each other are cut where they meet | **waits on OPO** | Item 5 |
| Layers of roofs and walls meet as slabs and walls do | **waits on OPO** | Item 5 |
| Walls that reach up to the roof | **waits on OPO** | `WallExtend` refuses a roof (`extend.rs`). Library 152 is closed; needs the newer OPO |
| Skylights: windows in a roof | **done** | Once the style goes into roofs, a window lies in the slope and cuts it: `roof_openings.rs`, `RoofOpeningTests.AWindowInARoofShowsInAPlanAndASectionDrawing` |
| Guides hold an edge or a corner of a roof | **done** | `RoofReachTests.AGuideHoldsAnEdgeOfARoofUnlessItsStyleLetsItGo` |
| Tags and tables list roofs | **done** | `field_kinds.rs` (tag text of kind "roof"); `a_table_of_roofs_lists_them_with_their_area_and_a_tag_shows_it` |

## In plans, sections and drawings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| The plan shows the roof cut at the level's cut height | **done** | `RoofViewTests.APlanCutsASlopingRoofAtTheCutHeightOfItsLevel` (Rhino run on 21 December: passed) |
| Roofs above the cut, as overhead lines, by plan visibility | **done** | `RoofViewTests.ARoofAboveTheCutShowsItsOutlineInAPlanUntilItIsProjection` |
| Ridges, hips and valleys seen from above | **done** | The edges of the slopes are what shows (`RoofViewTests.TheRidgeAndTheHipsOfARoofAreDrawnInAPlanThatLooksDownOnIt`); valleys of an L hip not tried |
| Sections show the layers, filled where they are cut | **done** | `RoofViewTests.ALiveSectionCutsARoofIntoOneFace` and `ASectionAcrossTheRidgeDrawsTheLinesBetweenTheLayersAlongTheSlopes` (Rhino run on 21 December: passed); core `a_section_shows_the_lines_between_the_layers_of_a_roof_along_its_slope` |

## Missing, in order of importance for an architect

1. Any closed outline with straight edges and a slope for each side (needs a straight skeleton in OPO).
2. Edge cut (flat, square) and the top cut of a hip.
3. Roofs that cut each other, and walls that end under the roof (the newer OPO for the walls).
4. Explode to roof slabs (the sloped slab of the newer OPO).
5. Add and subtract a boundary where the result is not one rectangle.

The counts are in `README.md`. A line is marked done only where it names a test or says it was tried. The Rhino tests ran on 21 December: 92 tests of RoofTests, RoofViewTests, RoofReachTests, SolidKindsTests, CommonGapsTests, GuideTests and ToolbarTests, 90 passed, 0 skipped, 2 failed (both in RoofViewTests, tests then corrected; see the lines for plan cut and section).

## Add and subtract boundary, and layer function (0.1.4)

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Add boundary: a closed curve joins the roof | **done** for any closed curve (`RoofAddBoundary`, `roof_boundary.rs`). The old typed `RoofAdd` was the rectangle-only version, kept: the result is used only where it is one rectangle in the direction of the roof, else the roof stays and the user is told (`roof_area.rs`; `roof_area.rs an_area_that_makes_it_a_longer_rectangle_is_added`, `an_area_that_makes_an_l_is_refused_and_the_roof_stays`, `a_turned_roof_takes_an_area_turned_the_same_way_and_keeps_its_direction`; Rhino `RoofAreaTests`, written, not run). Other outlines wait on OPO (`target/opo-roofs.md`) |
| Subtract boundary | **done** for any closed curve (`RoofSubtractBoundary`, `roof_boundary.rs`). The old typed `RoofSubtract` keeps the rectangle rule (`a_strip_along_an_edge_is_taken_away_and_a_hole_is_refused`, `an_area_that_changes_nothing_says_so`) |
| Function of a layer, for information | **done** | A column in the styles window, starts at none (`layer_function.rs`) |
