# Parity: slabs

Checked on 15 December 2026 against VisualARQ's public help and the code and tests of Curva Lite, as of commit 72ab98f. Curva
Lite itself was not tried by hand. What steps 1 to 3 of `docs/build-order.md` changed was checked again later that day, in the
code and tests of the working tree. Faults found then are named at their lines, and were shown by small tests of the core.
Read again on 22 December on the code of join4 (f61542e). Library issues 145, 165 and 191 (sloped slabs) are closed: what
waits on them now waits on the newer OPO being taken in.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour/09-slabs.md` leaves it out. "Tried" means tried in VisualARQ 3.2 on 15 December
2026, by script in a new file with its first styles. "Needs the mouse" means it could not be tried by script.

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Slab | `FloorSlab` (Rhino has `Slab`), `SlabTests.ARectangleLiesUnderTheConstructionPlaneOnItsOwnLayer` | **done** |
| Slab styles | `SlabStyles`, `SlabTests.StylesAreMadeChangedAndDeletedInTheSameWindowAsThoseOfWalls` | **done** |
| Slab from curves, as a button | its own button, `ToolbarTests.AButtonMakesItsObjectFromWhatIsPicked` | **done** |
| Slab from surface, as a button | its own button, same test | **done** |
| Add boundary | `SlabAdd`, `SlabTests.AreasAreAddedAndSubtracted` | **done** |
| Subtract boundary | `SlabSubtract`, same test | **done** |
| Subtract stair clearance | `SlabSubtractStair`, see below | **done** |
| All toolbar and menu entries | all of them, `ToolbarTests.TheSlabButtonsChangeASlab`, see `00-toolbar-and-menu.md` | **done** |

## Ways of making it

In every way the insert dialog opens first, with the style and the starting options.

### 1. Rectangle from two corners (how the command starts)

1. Choose the style and the options.
2. Pick one corner.
3. Pick the opposite corner. The slab is made.

- The steps — **done** (`FloorSlab`; `SlabTests.ARectangleLiesUnderTheConstructionPlaneOnItsOwnLayer`, `SlabTests.ARectangleFollowsAConstructionPlaneThatIsTurnedAndRaised`)
- The command goes on with the next slab until Enter or Esc, in each way — **done** (`GoingOnTests.Slabs`, `SlabsFromCurvesGoOnToo`). What was made stays after Esc
- Live preview while picking the second corner — **done** (`FloorSlabCommand.DrawRectangle`; the core side is `slabs.rs a_preview_shows_the_slab_and_changes_nothing`)
- The command goes on with the next slab until Enter (tried) — **done** (the line above)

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
- Curves with arcs, circles and free curves — **waits on OPO** (opo 65): skipped with a message (`FlatAreas`). Tried: the edges are true curves
- A curve inside another — tried: two separate slabs that overlap, and no hole — **done**, ours makes two slabs too (`SlabTests.ACurveInsideAnotherGivesTwoSlabsThatOverlapAndNoHole`)
- Flat curves that are not level, for a sloped slab — **done** (`SlabTests.ASlopedSurfaceAndASlopedCurveGiveSlopedSlabs`; core `sloped_slabs.rs`): the curve is the top face, the thickness square to it, the elevation its lowest point. An upright curve is skipped
- Curves selected before the command are used as soon as `FromCurves` is chosen (tried) — **done** (`GoingOnTests.SelectedAreasAreUsedAtOnce`)

### 4. From surfaces

1. Choose the style and the options.
2. Choose `FromSurface`, or start from its button.
3. Pick one or more flat surfaces. Enter.

- Several surfaces at once, with their holes — **done** (`SlabTests.LevelSurfacesGiveSlabsWithTheirHoles`)
- Surfaces selected before the command — **done** (`GoingOnTests.SelectedAreasAreUsedAtOnce`)
- Surfaces with curved edges — **waits on OPO** (opo 65): skipped with a message
- Flat surfaces that slope (tried) — **done** (same tests)

## Command-line options and starting values

| Option | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| `3Point` | off | `3Point` | **done** (`ThreePointsGiveATurnedRectangle`) |
| `FromCurves` | off | `FromCurves` | **done** (`ClosedCurvesGiveSlabs...`) |
| `FromSurface` | off | `FromSurface` | **done** (`LevelSurfacesGiveSlabs...`) |
| Style | 300 mm thick, one normal layer (tried) | first is "Floor 290 mm": screed 60, insulation 30, concrete 200 mm, as OPO starts | **differs**: own styles, which the plan wants |
| Alignment | Top; also Center and Bottom (tried) | Top | **done** (`TypedOptionTests.ASlabReadsItsAlignment`) |
| Elevation | no such field in the insert panel (tried) | 0 above the construction plane | **differs**: ours is extra |
| Edge cut | By style, which is Plumb (tried) | Plumb; square and level are in the record only | **differs**: no row and no style value to choose it. Core `every_edge_cut_and_alignment_makes_a_solid` |
| Load bearing | on (tried) | Yes | **done** (`SlabPieceTests.ASlabStartsAsLoadBearingAndThatCanBeChanged`) |
| Other options of the command | none (tried) | name, description, tag, link to level can be typed too | **differs**: ours are extra |

## The insert dialog

- Opens with the command, shows all settings, closes with it — **done** (`SlabTests.ItWorksWithThePanelOpen`)
- Dockable — **done** (`InsertWindowTests.ThePanelTakesTheSettingsWhenItIsOpen`)
- Groups General, Display, Geometry, Location that fold — **done** (`InsertWindowTests.TheSettingsAreInFourGroupsInTheSameOrder`)
- Preview of the slab in plan and in 3D, not worked out while folded — **done** (`InsertWindowTests.EveryKindHasAPictureThatLeavesTheModelAlone`, `AFoldedPictureIsNotWorkedOut`)
- Values are kept for the next slab — **done** (`InsertWindowTests.TheValuesStayForTheNextObjectOfThatKind`)

## Settings in the properties panel

Tests: `SlabTests.ThePanelChangesSlabsAndShowsTheirSizes`.

### General

- Type, shown — **differs**: the title of the page says it
- Name — **done**
- Description — **done**
- Style — **done**
- Tag — **done**
- Load bearing — **done** (`SlabPieceTests.ASlabStartsAsLoadBearingAndThatCanBeChanged`, `slab_layers.rs a_slab_carries_the_building_unless_the_user_says_no`)

### Display

- Isocurves: density, and show or hide — **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object
- Plan visibility: hidden, projection, projection with what is overhead — **done** (`PlanVisibilityTests.ASlabAboveTheCutShowsItsOutline`). Starts as projection with overhead (tried). Description 31

### Geometry

- Volume, area and thickness, shown — **done**
- Thickness of each layer of this one slab, apart from its style — **done** (`SlabPieceTests.OneSlabCanHaveItsOwnThicknessOfALayer`, `TheLayersHideForSlabsOfDifferentStyles`, `slab_layers.rs one_slab_can_have_another_thickness_of_a_layer`, `an_own_thickness_stays_while_its_layer_is_there`). Where the selected slabs differ, the box is empty already, so emptying it does not give the thickness of the style: type a number first
- Edge cut: by style, plumb, square or flat — **differs**: a sloped slab is cut plumb; the engine takes square and level too (core `every_edge_cut_and_alignment_makes_a_solid`), with no way to choose them yet
- A sloped slab and a wall that meet cut each other: the core of the wall takes its space, and the core of the slab takes the finishes of the wall — **done** (core `slope_cuts.rs`); a wall that goes up to the slab already ends at it

### Location

- Elevation, in world height — **done** (`slabs.rs`, and `SlabSharingTests` for its level)
- Alignment: top, center, bottom — **done** (`SlabTests.TheAlignmentSaysWhichPartLiesOnTheBoundary`)

### Other pages

- Link to levels — **done** (`SlabSharingTests.ASlabGoesAlongWithItsLevelWhenBothAreLinked`)
- Link to guides — **differs**: our switch is the other way round, `Let go from guides` on a page of its own (`GuideTests.WhatWasLetGoStays`, `guides.rs a_slab_with_an_edge_or_a_corner_on_a_guide_is_stretched`)
- Own parameters — **done** (`field_kinds.rs`)
- IFC tag — **done** for name, description and tag: the slab is written with them and its storey (`ifc.rs: every_kind_that_stands_on_its_own_is_written_with_its_class_name_and_tag`). Own fields are not in the file, as the writer takes none; the message says so
- Section style for this one object — **done**: Rhino's own page on the block, and the cut follows it (`CutHatchTests.AHatchLiesTheSameInTheViewAndInThePlanDrawing`)
- Several slabs together in one step — **done** (the shared page; tested for walls in `PanelTests.SeveralWallsChangeTogetherInOneStep`)

## Style settings

Window `SlabStyles`. Tests: `SlabTests.StylesAreMadeChangedAndDeletedInTheSameWindowAsThoseOfWalls`, `slabs.rs slab_styles_change_like_wall_styles`.

### The window

- New, duplicate, rename — **done**
- Delete, only when no slab uses it — **done** (`StyleTests.TheWindowRefusesWhatCannotBe`)
- Changes go to every slab with the style — **done**
- Open it from a slab — **differs**: the button `Style…` in the properties, the command, and a double click with Alt, Shift or Ctrl do it (`PropertiesTests.Styled`). The right-click menu does not
- Preview of the style in plan and 3D — **differs**: the window draws the style on an example (`CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle`; pictures in `RoofViewTests.PicturesOfARoofItsPanelAndItsStyles`), and the change shows on the slabs in the model
- New from a Grasshopper definition — **left out** by the owner's rule (`docs/plan.md`, decision 10)

### The style

- Total thickness, shown — **done**
- Attributes: layer, visible or not, render material, color, linetype and its scale, print color and width, section style; each by object, parent or layer — **done** (`AttributeTests.EveryKindOfObjectFollowsItsStyle`). Not in description
- Own parameters with values for the style — **done** (`AttributeTests.AStyleOfEveryKindHasOwnFieldsAndItsObjectsShowTheValueAndCanHaveAnotherOne`)

### Each layer

- Add, delete, move up and down, at least one — **done**
- Name — **done**
- Thickness — **done** (`slabs.rs the_first_style_is_the_one_of_opo` for the limits)
- Type: core or normal — **differs**: ours are called Core and Finish, and the type has no effect on what a slab meets
- Attributes of each layer, with its own hatch in a section — **done** (`CutHatchTests.EachLayerOfASlabHasItsOwnHatchInASection`). Not in description

## Control points and arrows

- One for each corner of the boundary — **done** (`SlabTests.EachCornerCanBeDragged`, `SlabTests.ACornerCanBeDraggedWithTheMouse`)
- One for each corner that a hole or an added area brought — **done** (same test; `slabs.rs corners_of_the_boundary_and_of_holes_can_be_dragged`)
- The points of a curved boundary — **waits on OPO** (opo 65), as there are no curved boundaries
- They come on when one slab is selected — **done** (`SlabViewTests.AClickOnItsEdgeSelectsASlabAndShowsItsCorners`)
- Rhino's own commands and keys for control points, for one or several slabs — **done** for `PointsOn` and `PointsOff` (`ReachTests.TheControlPointsOfSeveralObjectsShowWithPointsOnAndMoveTogether`, walls)

## Edits and other commands

### Add a boundary

1. Select one or more slabs. Enter.
2. Select the boundary: flat and closed, at any height. Enter.

- The area is added in plan — **done** (`SlabAdd`; `SlabTests.AreasAreAddedAndSubtracted`)
- Several slabs and several curves at once, at any height (tried) — **done** (`SlabPieceTests.SeveralSlabsTakeSeveralCurvesAtAnyHeight`, `slabs.rs several_slabs_change_each_on_its_own`). Fault: a small part is left out without a word when many large curves are added with it, such as 300 x 300 mm with 60 curves of 5 x 5 m
- Slabs and curves selected before the command — **done** (`SlabPieceTests.SlabsAndCurvesThatAreSelectedAlreadyAreUsedAtOnce`)
- Curves with arcs — **waits on OPO** (opo 65): skipped
- Flat curves that slope: their outline from above counts — **done** (`SlabPieceTests.SeveralSlabsTakeSeveralCurvesAtAnyHeight`)
- A loose curve changes nothing (tried) — **done**, and the command line says so (`SlabPieceTests.ACurveThatTouchesNoSlabChangesNothingAndIsNamed`)
- One curve that cannot be used, such as one that crosses itself — **done**: it is skipped, the rest goes on, and the message names how many and why (`slabs.rs a_curve_that_cannot_be_used_is_skipped_and_the_rest_goes_on`)

### Subtract boundaries

1. Select one or more slabs. Enter.
2. Select one or more boundaries: flat and closed, at any height. Enter.

- The areas are cut away straight down, as a hole or at the edge — **done** (`SlabSubtract`; same tests)
- Several slabs at once — **done** (`SlabPieceTests.SeveralSlabsTakeSeveralCurvesAtAnyHeight`)
- A slab cut in two stays one slab with two pieces (tried) — **done** (`SlabPieceTests.ASlabInTwoPiecesStaysOneObject`, `ItStaysInTwoPiecesAfterSavingAndOpening`, `slabs.rs a_slab_that_is_cut_in_two_stays_one_slab`)
- A slab of which nothing is left is gone (tried) — **done**, and the command line says so (`SlabPieceTests.ASlabWithNothingLeftIsRemovedWithItsTagAndAMessage`, `slabs.rs a_slab_that_loses_everything_is_removed`)
- A hole that touches the edge or another hole in one point — **done**: ours takes it, with the hole a hair smaller where two edges would meet (`slabs.rs shapes_that_meet_in_a_point_are_a_slab`)
- Curves with arcs: round holes — **waits on OPO** (opo 65)
- Flat curves that slope — **done** (same test as for several slabs)
- In a sloped slab the hole is cut upright — **done** for openings (`a_sloped_slab_refuses_a_window_and_takes_an_opening`). Doors and windows are refused in a sloped slab (**differs**)

### Subtract the free height of a stair

1. Select the slab.
2. Select the stair.
3. Give the free height. It has no starting value, and Enter ends the command (tried).

- The steps — **done** (`SlabSubtractStair`; `StairStyleTests.ASlabGetsAHoleWithTwoMetresFree`, `ASlabGetsAHoleWithTheFreeHeightThatIsTyped`)
- The hole does not follow the stair (tried) — **done**, as in ours
- No starting height, and Enter ends the command — **done** (`StairStyleTests.TheFreeHeightHasToBeTyped`). So there is no preview: nothing is known to show before the height is typed
- A slab that the stair takes away wholly — **done**: it goes, and the message says so (`StairStyleTests.ASlabThatTheHoleTakesAwayIsNamed`)

### Shared edits

- Move, rotate, copy, scale — **done** (`SlabTests.Moved`, `SlabTests.ACopyHasItsOwnHole`, `SlabTests.ScalingChangesTheBoundaryAndNotTheThickness`)
- Tilt a slab — **waits on OPO** (library 145, closed; needs the newer OPO): it is put back (`SlabTests.TiltingIsPutBackAndExplodingLeavesASolid`). Tried: `Rotate3D` works in VisualARQ, and so does `3Point` with points at different heights
- Add, subtract and extract solids — **done** (`SolidKindsTests.ASlabTakesAndGivesBackSolids`)
- Split — **done** for a polyline (core `edit_tools.rs`, `ReachTests`). A true curve is refused with a message. Tried: a curve across its outline divides it. Description 22
- Interferences — **done** in the core and the same code as walls (`SolidsTests`); not tried on a slab in Rhino
- Select all slabs, same style — **done** (`SelSameStyle`, `SelectionTests.SameStyleSelectsTheSlabsOfThatStyleOnly`)

## With other objects

### Other slabs

- Layers that are cut the same way have no line between them — **missing**: described for walls, slabs and beams, but there are no joints between slabs
- Between layers of the same type the older slab cuts the newer one (tried) — **done** (`cuts.rs of_two_slabs_with_a_core_the_one_listed_first_keeps_the_space`): each slab has an `order` of making, written to the file only when it has one; slabs made together and old slabs have none, and stay whole against each other (`slabs_made_in_one_go_stay_whole`). A copy counts as newer
- Core layers win from normal layers, also when made later (tried) — **done** (OPO decides; tried with a core and finish layers of a wall: `cuts.rs`). Not tried for two slabs with finish layers only

### Walls

- No line between layers that are cut the same way — **code written for 0.1.4, Rhino tests `CleanCutTests` and `CutHatchTests.NoLineIsBetweenEqualHatches` not run yet**
- Core layers of the slab win from normal layers of the wall (tried) — **done** (`cuts.rs`, `CutTests`)
- Normal layers of both stay whole (tried in both orders) — **done** (same test)
- Core layers of the wall win from every layer of the slab, also from its core (tried in both orders; the help says the slab's core wins) — **done** (`cuts.rs`, `CutTests`)

### Roofs, stairs and beams

- Roof: a normal roof wins from a normal slab (tried); core wins from normal; no line where cut the same — **done** for the cuts (`roof_cuts.rs`, `roof_slab_cuts.rs`; a core also wins from a normal layer, and between cores the roof); the lines are left out as between slabs (`SameHatch`), not tried in Rhino with a roof. The IFC file keeps the roof whole. Objects with a size of their own do not cut
- Stair: both stay whole, as ours do — **done**, without a test. Tried once each for a normal and a core slab, with a stair that has a slab; the help says that they cut each other
- Column: both stay whole, as ours do (tried) — **done**, without a test
- Beam that touches the slab: no line where cut the same — **code written for 0.1.4, Rhino tests `CleanCutTests` and `CutHatchTests.NoLineIsBetweenEqualHatches` not run yet**. Tried: both stay whole in 3D

The rules are in `docs/behaviour/27-how-objects-cut-each-other.md`.

## In plans, sections and drawings

- Cut in a floor plan, with its holes open — **done** (`SlabViewTests.AFloorPlanFillsASlabAndLeavesItsHoleOpen`)
- Layers as lines in a live section — **done** (`SlabViewTests.ALiveSectionShowsTheLayersOfASlab`)
- Layers as lines in a section drawing — **done** (`SlabViewTests.ASectionDrawingShowsTheLayersAsLines`)
- In a plan drawing — **done** (`SlabViewTests.APlanDrawingShowsSlabs`)
- A hatch and color for each layer — **done** (`CutHatchTests.EachLayerOfASlabHasItsOwnHatchInASection`)
- Hidden with its level — **done** (`SlabViewTests.AHiddenLevelTakesItsSlabsAway`)

## Missing, in order of importance for an architect

1. Sloped slabs: cuts with other slabs, roofs, columns and beams; a way to choose the edge cut; doors and windows in them (docs/behaviour/47, "Plan").
2. Curved boundaries: arcs, circles and free curves, also for round holes (opo 65).
3. (A style from a Grasshopper definition is left out by the owner's rule.)
