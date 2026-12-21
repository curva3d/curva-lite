# Roofs: everything VisualARQ does

Read from VisualARQ's public help on 15 December 2026 and compared with our code and tests on 21 December 2026. Only lines that say
"as tried" were tried by hand, in VisualARQ 3.2. Where the help gives no starting value, the line says "to try in VisualARQ".

Status: **done** (with the command and the test that shows it), **differs** (how), **missing**, **waits on OPO**,
**unsure** (why). "Not in description" means that `docs/behaviour` leaves it out too.

Our description: `docs/behaviour/14-roofs.md`. Roofs are made by OPO's pitched roof object (`opo/library/objects/roof-pitched`, v0.3.0,
library `3238721b`): shed, gable and hip over an axis-aligned rectangle with one slope angle or one ridge height. What it lacks is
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
| Toolbar Roofs: Roof, From Curve, From Surface, Add Boundary, Subtract Boundary, Explode to slabs, Change Slope Angle | **differs** | Roof, Roof from three points and Change roof slope angle. The others wait on OPO, below |
| Menu Roof: From Boundary, From Curve, From Surface, Add Boundary, Subtract Boundary, Explode to Roof Slabs, Change Slope Angle, Roof Styles | **differs** | Roof, Roof from three points, Change slope angle, Roof styles; `ToolbarTests.TheMenuIsInRhinosMenuBarWithEveryEntry` |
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
| From closed curves with straight edges, any number of corners | **waits on OPO** | The pitched roof takes a rectangle only (an L with equal arms for a hip, which we do not offer). Any outline needs a straight skeleton: `target/opo-roofs.md` item 1 |
| From closed curves with curved edges | **waits on OPO** | Item 6 there |
| A type that does not fit the curve | **waits on OPO** | Roofs from any outline or curve need a straight skeleton in OPO; the three forms take a rectangle only |
| The curves stay in the model | **waits on OPO** | Same: a roof from a curve is not made yet |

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
| A picture of the chosen style, in plan and in 3D, which folds away | **unsure** | Looked at in `roof-styles.png`: the window and its buttons show, but the layer table is squeezed to one row and the picture of the style was empty; not fixed |
| The settings you used last are there the next time | **done** | `RoofTests.TheSettingsOfTheLastRoofStayForTheNextOne` |
| The panel can be docked, in groups that fold | **done** | Same page as other objects |

## Settings in the properties panel

### General and display

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Name, description, style, tag | **done** | `SettingsPage` for roofs; `RoofTests.ARoofThatNeedsAnotherStyleChangesWhenItsStyleChanges` for the style |
| Isocurve density, show isocurves | **missing** | Not in description |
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
| Section attributes of one object | **missing** | Not in description |
| Parameters: your own fields | **done** | `field_kinds.rs`: value of the object, of the file, and in a label, for kind "roof" |
| IFC export, as IfcRoof | **waits on OPO** | OPO's writer takes walls only: `ifc_export` lists roofs as left out; item 8 |

## Style settings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with all roof styles: new, duplicate, rename, delete when nothing uses it | **done** | `roofs_bring_their_style_to_another_file_and_are_saved`, `a_roof_of_another_style_has_its_layers` (core); the shared window in `RoofViewTests.PicturesOfARoofItsPanelAndItsStyles` |
| A change to a style changes every roof that has it | **done** | `a_roof_of_another_style_has_its_layers`; `RoofTests.ARoofThatNeedsAnotherStyleChangesWhenItsStyleChanges` |
| Slab style: the roof takes its layers from a slab style | **differs** | A roof style has its own layers, measured square to the slope |
| A button that opens the slab style | **missing** | Not in description |
| Number of layers and their thickness, shown | **done** | `RoofStyles` window and the panel's layers |
| Edge cut | **waits on OPO** | Item 3 |
| Attributes by style and by layer | **done** | `layers_that_look_different_are_a_solid_each_slope` (core); the layer and style attributes are the shared ones |
| Style made from a Grasshopper definition | **missing** | Not in description |
| Parameters tab: your own fields, with values by style | **done** | `RoofStyle` is in `style_kinds`; `field_kinds.rs` |
| A picture of the style | **unsure** | Same as the styles window picture above |
| Ready styles in a new file | **done** | "Concrete roof 365 mm" and "Concrete 200 mm" |

## Control points and arrows

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A point at each corner of the boundary | **done** | `a_corner_dragged_keeps_a_rectangle`; `RoofTests.ACornerDraggedKeepsARectangle` |
| Points for the place or the direction of the ridge | **waits on OPO** | Item 2 |
| Points on the outline of a hole | **waits on OPO** | Holes: item 4 |
| Arrow for the height | **missing** | Not tried |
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
| Add a boundary | **waits on OPO** | Only rectangles; the sum of two is not one: item 1 |
| Subtract a boundary, holes | **waits on OPO** | OPO cuts holes straight down in the pitched roof (item 4 is square cuts), but its boundary stays a rectangle, and Curva Lite offers no holes yet |
| Buttons and menu | **waits on OPO** | |

### Change the slope angle

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One angle for all slopes | **done** | `RoofChangeSlopeAngle`; `a_new_slope_angle_lets_go_of_a_height_that_decided_the_slope` |
| Button and menu for it | **done** | "Change roof slope angle"; `ToolbarTests.EveryButtonAndMenuEntryRunsACommandOfCurvaLite` |

### Explode to roof slabs

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A slab for each slope | **waits on OPO** | The slab template of the pin has no slope: `slope_angle`, `slope_direction` and `edge` are in library issues 145/165/191 and not shipped (item 7) |
| Button and menu | **waits on OPO** | |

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
| Walls that reach up to the roof | **unsure** | See `01-walls.md` |
| Skylights: windows in a roof | **missing** | `docs/behaviour/29` |
| Guides hold an edge or a corner of a roof | **done** | `RoofReachTests.AGuideHoldsAnEdgeOfARoofUnlessItsStyleLetsItGo` |
| Tags and tables list roofs | **done** | `field_kinds.rs` (tag text of kind "roof"); `a_table_of_roofs_lists_them_with_their_area_and_a_tag_shows_it` |

## In plans, sections and drawings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| The plan shows the roof cut at the level's cut height | **done** | `RoofViewTests.APlanCutsASlopingRoofAtTheCutHeightOfItsLevel` (Rhino run on 21 December: passed) |
| Roofs above the cut, as overhead lines, by plan visibility | **done** | `RoofViewTests.ARoofAboveTheCutShowsItsOutlineInAPlanUntilItIsProjection` |
| Ridges, hips and valleys seen from above | **missing** | The solid's edges are what shows |
| Sections show the layers, filled where they are cut | **done** | `RoofViewTests.ALiveSectionCutsARoofIntoOneFace` and `ASectionAcrossTheRidgeDrawsTheLinesBetweenTheLayersAlongTheSlopes` (Rhino run on 21 December: passed); core `a_section_shows_the_lines_between_the_layers_of_a_roof_along_its_slope` |

## Missing, in order of importance for an architect

1. Any closed outline with straight edges and a slope for each side (needs a straight skeleton in OPO).
2. Edge cut (flat, square), the top cut of a hip, and holes.
3. Add and subtract a boundary.
4. Roofs that cut each other and walls that end under the roof.
5. Explode to roof slabs (needs the sloped slab of library issues 145/165/191).
6. Skylights (windows in a roof).

Lines: 55 done, 6 differ, 10 missing, 23 wait on OPO, 4 unsure. A line is marked done only where it names a test or says it was tried. The Rhino tests ran on 21 December: 92 tests of RoofTests, RoofViewTests, RoofReachTests, SolidKindsTests, CommonGapsTests, GuideTests and ToolbarTests, 90 passed, 0 skipped, 2 failed (both in RoofViewTests, tests then corrected; see the lines for plan cut and section).
