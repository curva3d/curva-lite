# Parity: windows

Checked on 15 December 2026 against VisualARQ's public help, descriptions 01, 11, 20, 22 and 24, and the code and tests of
Curva Lite. Not tried by hand. The help says windows behave like doors, so much here is as in `02-doors.md`.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour` leaves it out. "Tried" means tried in VisualARQ 3.2 on 15 December 2026, by script
in a new file with its first styles. "Needs the mouse" means it could not be tried by script.

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Window | `Window`, `WindowTests.AWindowSnapsIntoAWallAndCutsItsHole` | **done** |
| Window styles | `WindowStyles`, `WindowStyleTests.EveryValueOfAStyleCanBeChangedInItsWindow` | **done** |
| Opening array, for windows too | `OpeningArray`, see `04-openings.md` | **done** |
| Toolbar button and menu entries | those for both commands, `ToolbarTests.AButtonMakesItsObjectFromPoints` | **done** |

## Ways of making it

### 1. By clicking (how the command starts)

1. The insert dialog opens. Choose the style and the options, with the elevation of the window.
2. Click the place. Near the path of a wall or curtain wall, the window snaps into it.
3. Click a second point. Away from a wall it gives the direction of the width, as tried with doors. It is asked for in a wall too.
4. Click the side it opens to. The help says this step is left out when inserting "with the offset option"; no such option was seen (tried).
5. Go on with the next window. Enter or Esc ends.

- In a wall — **done** (`WindowTests.AWindowSnapsIntoAWallAndCutsItsHole`, `TheSecondClickSetsTheSideItOpensTo`)
- Standing free — **done** (`WindowTests.AwayFromWallsItStandsFreeAndCutsNothing`)
- Preview with the hole — **done** (`WindowTests.ThePreviewShowsTheWindowAndItsHole`)
- The second point for a window in a wall — **differs**: ours does not ask for it
- In a curtain wall — **missing**. Listed under "Later"
- In a slab — **done** (`slab_doors.rs`; `SlabDoorTests` written, not run): off at first; once the style goes into slabs, a level curve on a slab or a click on it gives a window that lies flat in the slab and cuts it. It must fit on the slab whole (`hole_cases.rs`). Description 29
- In a roof, as a roof window — **done**: the window lies in the slope with its parts tilted, and cuts the roof (`roof_openings.rs a_window_in_a_roof_has_its_parts_in_the_slope`)

### 2. From curves

1. Start `Window`. Choose the style and the options.
2. Choose `FromCurves` on the command line. It has no button of its own.
3. Select one or more curves: closed and upright. Enter.
4. Each curve gives a window with that shape, at the place of the curve.
5. It goes into a wall, curtain wall, slab or roof that is close enough, and turns to fit.

- Steps 1 to 4 for upright and level closed curves with straight sides — **done**: `an_upright_curve_in_a_wall_gives_a_window_with_its_shape_and_its_hole`, `a_level_curve_gives_a_free_window_that_cuts_nothing`, `a_curve_that_cannot_be_a_window_is_refused`

## Command-line options and starting values

| Setting | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| `FromCurves` | off | `Window _FromCurves`: closed, flat curves with straight sides | **done** (`windows.rs`, `HolesFromCurves`); curves with arcs wait on OPO (library 153) |
| Offset | no such option (tried) | none | **done**: nothing to make |
| Style | its template decides | one leaf with hinges at the side | **differs**: own styles, which the plan wants |
| Size | the first size of the style, 900 x 1000 mm (tried) | 900 x 1000 mm. An emptied box gives the size of the style, 1200 x 1350 mm from OPO | **done** (`GoingOnTests.NewObjectsStartWithTheseSizes`, `model.rs starting_values_match_the_description`) |
| Cut depth | Auto; also None or a depth (tried) | auto, None or a depth | **done** |
| Alignment | Center (tried) | Centre | **done** |
| Alignment offset | 0 (tried) | 0 | **done** |
| Horizontal alignment | Center (tried) | Centre | **done** |
| Vertical alignment | Bottom (tried) | Bottom | **done** |
| Elevation | 1000 mm, from the base of the wall (tried) | 1000 mm | **done** (`WindowTests.TheFirstOneStartsAtOneMetreAndTheNextKeepsTheTypedElevation`, `GoingOnTests.NewObjectsStartWithTheseSizes`) |
| Maximum aperture | 50% (tried) | 50%, 0 to 100 | **done** as a setting (`leaf_place.rs a_window_has_apertures_that_are_not_drawn_yet`); the leaf does not open in 3D or in plan yet: **waits on OPO** (library 133). Panel says "not shown" |
| Aperture | 0% (tried) | 0%, 0 to 100 | **done** as a setting; same as above |
| Plan cut elevation | By level; also at the middle (tried) | in Properties only: By level, Middle, A height | **done** (`PlanCutTests`) |
| Isocurves, plan visibility | not in the insert panel (tried) | none | isocurves **done** as an attribute of the style (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`); plan visibility: see its own lines |
| Last used values come back for the next command | yes | yes, until the file closes | **done** (`InsertWindowTests.TheValuesStayForTheNextObjectOfThatKind`) |

## The insert dialog

- Opens with the command and closes with it — **done** (`WindowTests.ItWorksWithThePanelOpen`)
- Dockable, with groups that fold — **done** (`InsertWindowTests.ThePanelTakesTheSettingsWhenItIsOpen`, `TheSettingsAreInFourGroupsInTheSameOrder`)
- Preview of the style in plan and 3D — **done** (`InsertWindowTests.EveryKindHasAPictureThatLeavesTheModelAlone`)
- Profile: a list of the sizes of the style, with "Other" to type a size — **done**: the style has its own size, `Default`, and named sizes beside it (`window_sizes.rs`, `WindowSizeTests`). A window starts as `Other`, following its style, until it takes one

## Settings in the properties panel

Tests: `WindowTests.ThePanelChangesWindows`.

### General

- Type, shown — **differs**: the title of the page says it
- Name, description, tag — **done**
- Style — **done**

### Display

- Isocurves — **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object
- Plan visibility: hidden, projection, projection with what is overhead — **done**, starts as projection (`PlanVisibilityTests.DoorsHaveItInThePropertiesAndNotInTheInsertWindow`). Description 31
- Plan cut elevation: at the cut of the level, at the middle of the window, or a height. With it a high window shows in plan — **done** (`PlanCutTests.AHighWindowShowsInAFloorPlanAndCanBePicked`)

### Geometry

- Volume and area, shown — **done** (`PanelTests.TheAreaAndTheVolumeOfAHoleAreShownForDoorsWindowsAndOpenings`; the same code for windows)
- Profile: sizes of the style, or "Other" — **done** (`window_sizes.rs a_window_takes_the_size_of_the_profile_that_it_is_given`, `WindowSizeTests.ASizeOfAWindowStyleIsChosenInTheProfileAndATypedWidthMakesItOther`)
- Cut depth: a depth and "None" — **done**: `a_window_can_be_cut_only_part_of_the_way_into_its_wall`, `a_cut_depth_of_none_leaves_the_wall_whole_behind_the_window`, `ACutDepthOfNoneLeavesTheWallWholeBehindTheWindow`

### Location

- Position: a button to pick another point — **done**: `WindowSetPoint`, in the Location button, on the toolbar and in the menu (`SetPointTests`, for doors and openings; the same code)
- Alignment: interior, center, exterior — **done** (`windows.rs the_frame_goes_where_the_alignment_says`)
- Alignment offset — **done**
- Horizontal alignment — **done**
- Vertical alignment — **done**
- Elevation after placing: the world height — **differs**: ours stays the height above the base of the wall

### Opening

- Opening side — **done** (`DoorSideTests`, `windows.rs a_leaf_opens_to_the_side_the_user_chose_with_its_hinges_where_they_are`)
- Maximum aperture — **waits on OPO** (library 133: no value for it in window-casement; request text in target\opo-request-doors.md)
- Aperture — **waits on OPO** (library 133): no leaf that is open in 3D. In plan it could be there without it

### Other pages

- Link to levels — **done** (`WindowSharingTests.AWindowGoesAlongWithItsLevel`)
- Link to guides — **differs**: switched on the other way round (`Let go from guides`)
- Own parameters, IFC tag — **partly** (own parameters: `field_kinds.rs`; the file has name, description and tag, `ifc.rs`, but no own fields, which the writer does not take) (`docs/behaviour/32-own-fields.md`, `33-export.md`). Tables and tags also show `leaf_place`, `frame`, `aperture` and `maximum_aperture` (`door_values.rs`); the IFC file does not, as OPO's writer takes no values of its own

## Style settings

Window `WindowStyles`. Tests: `WindowStyleTests`.

### The window

- List of styles; new, duplicate, rename, delete — **done** (`WindowStyleTests.AStyleInUseCannotBeDeletedAndANewNameGoesToItsWindows`)
- New asks in steps for the parts and sizes — **done**: kind, parts and sizes, with a picture; Edit goes through them again (`StyleWindowTests`)
- New from a Grasshopper definition — **differs**. New, then Grasshopper style (description 46). As tried: inputs named after the host fill themselves and are in no list, the hole is chosen from the outputs, numbers show in Properties, the style window has attributes and values. Which number is which opening side is still to try; aperture and swing are not given to the definition. The Rhino tests of such doors pass; no Rhino test places such a window. `tests/grasshopper_doors.rs`
- Parts are added and deleted in a tree with a right-click menu or buttons — **differs**: a list, not a tree, with the values of the chosen part beside it; Add and Leave out by button and right-click menu for the frame, the glass, the frame of the glass, the glazing bars, the handle and the sills. The parts have a fixed order (`StyleWindowTests`)
- Preview in plan and 3D, where a part can be clicked — **differs**: drawn on an example in plan and in 3D (`CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle`); a part cannot be clicked
- Open it from an object — **differs**: the command and a double click with Alt, Shift or Ctrl do it (`PropertiesTests.Styled`). The right-click menu does not
- Attributes: layer, visible or not, material, color, linetype, print color and width, section style; for the style and each part (frame, sash, glazing, glazing bars, sill, hardware); by object, parent or layer — **done** (`attributes.rs`, `AttributeTests.EachPartOfAStyleHasItsOwnLook`). Description 31
- Own parameters — **done**: own fields of the style, on its Fields tab, shown by tables and tags (`door_values.rs a_field_of_a_window_style_shows_in_a_table`, `field_styles.rs`). Description 32

### The style

- Opens at the side — **done**: each leaf, with its hinges at the start or end (`WindowViewTests.EachWayOfOpeningShowsInAPlanDrawing`)
- Sliding sideways — **done**: `leaves_can_slide_or_hang_at_the_top_or_the_bottom`, `WindowKindTests`
- Sliding leaves in one line — **waits on OPO**. Library issue 158
- Hung: sliding up and down — **waits on OPO** (library 148)
- Awning: hinges level, opening from the bottom up — **done**: `an_awning_and_a_hopper_are_hinged_at_opposite_edges`
- Hopper: hinges level, opening from the top down — **done**: the leaf "Hopper" (the old "Tilts"), same test
- Shape: any outline with straight sides — **done**: `a_style_with_a_shape_gives_every_window_of_it_that_shape_at_its_own_size`. Circle, arcs and arches — **waits on OPO** (library 153)
- Shape from a curve of one's own, with straight sides — **done**: `an_upright_curve_in_a_wall_gives_a_window_with_its_shape_and_its_hole`. Curves with arcs — **waits on OPO**
- Place of the leaves in the frame: interior, center, exterior — **done** (`leaf_place.rs the_leaves_of_a_window_stand_where_the_style_says`). Starts at interior. Description 29 and 30
- List of named sizes: add, delete, rename, edit — **done**: the Size list in the style window; a window takes one by its Profile (`StyleWindowTests.AWindowStyleHasNamedSizesAndItsWindowsFollowThem`). The first size is the style's own, `Default`, and cannot be renamed or deleted. Tried as for doors. Description 29
- Which objects it goes into: walls, curtain walls, slabs, roofs — **partly**: walls, curtain walls, slabs and roofs. Walls and curtain walls start on, the others off (tried). Description 29
- Made from blocks: a 2D block for plans, a 3D block for the model, or one of the two — **done** (`furniture.rs a_window_style_takes_a_block`, `FurnitureTests`)

### Frame

- Width and depth — **done**
- Depth follows the wall — **done**: "Frame depth follows the wall", off at the start with 100 mm, as far as OPO makes a frame (400 mm); delete the frame — **done**, asked first (`leaf_place.rs the_frame_of_a_window_can_follow_the_depth_of_its_wall`, `the_frame_of_a_window_can_be_deleted`, `DoorMoreTests.TheFrameOfAWindowCanFollowTheWall`). Tried 22 December, description 29
- Material — **done**: extra, as VisualARQ has it among the attributes

### Stop

- Width and depth; add or delete — **waits on OPO** (library 151). Not in description

### Leaves

- One or more — **waits on OPO** (library 151): at most three
- Fixed leaf — **done**
- Turn the opening side of one leaf around — **done**: each leaf of the style is "side to the start" or "side to the end" of the wall, which is its opening side (`windows.rs a_leaf_opens_to_the_side_the_user_chose_with_its_hinges_where_they_are`, `WindowKindTests`)
- Width of a leaf: automatic, a percentage, or fixed — **waits on OPO** (library 151): ours are always equal. Not in description
- Thickness — **done**: "Sash depth"
- Width of the edge of the leaf — **done**: "Sash width". VisualARQ has it as the frame of the glass

### Handle

- A simple handle with its height — **done**: `handles_come_when_the_style_has_one_and_sit_at_their_height`
- Lever, knob or set into the leaf; square or rectangular plate, upright or level — **done**: `a_knob_an_embedded_grip_and_a_plate_are_handles_too`, `EveryKindOfHandleIsMade`. Round plate — **done** (`starting_styles.rs`). The height of the handle from the bottom, the middle or the top of the leaf — **done** (`door_more.rs the_handle_of_a_window_can_be_counted_from_its_middle_or_its_top`, `DoorMoreTests`). Own side, across and offsets for windows — **missing**

### Glass

- A glass in each leaf — **done**
- Leave out the glass, or the frame of the glass (the edge of the leaf) — **done** (`leaf_place.rs a_style_can_leave_out_the_glass_or_the_frame_of_the_glass`). Description 30. Leaving out the frame of the window: **done**
- Muntins: how many each way, and their width — **done** (`windows.rs glazing_bars_are_where_the_glass_is`)

### Sill

- Inside and outside, each on or off — **done** (`windows.rs sills_can_be_left_out`)
- Starting size — **differs**: ours stays as it is. VisualARQ 3.2, tried once: the lowest 50 mm of the opening, and 1100 mm wide for a window of 1000 mm
- Depth, inside and outside apart — **waits on OPO** (library 151): ours has one value for both
- Thickness — **waits on OPO** (library 151)
- Extension past the sides, inside and outside apart — **waits on OPO** (library 151): OPO's are 10 and 20 mm. Not in description
- Sill cut out of the wall — **waits on OPO** (library 137): it lies in the wall (`docs/architecture.md`)

## Control points and arrows

- Opening side — **done** (`WindowTests.ItHasTheControlPointsOfItsBaseAndItsOpeningSide`)
- Left, center and right of the base — **done** (same)
- Drag the window itself along its wall or to another — **done** (`WindowTests.EverythingInTheTableOfDoorsIsTrueForWindows`)

## Edits and other commands

- Everything doors do: move, copy, mirror, scale, delete, explode — **done** (`WindowTests.EverythingInTheTableOfDoorsIsTrueForWindows`, `AMirroredWindowIsItsMirrorImage`)
- A free window can be turned any way in 3D — **differs**: ours stays upright
- Flip — **done** (core `edit_tools.rs`)
- Opening array — **done** (`HoleStyleTests.OpeningArrayCopiesAlongTheWallInOneUndoStep`)
- Add, subtract and extract solids — **done** (`SolidKindsTests.AWindowTakesAndGivesBackSolids`). Interferences: **not tried**
- Select all windows, same style — **done** (`SelectionTests.SelWindowsSelectsOnlyWindows`, `SelSameStyle`)

## With other objects

- The hole in a wall — **done**
- The hole in a roof — **done**; in a slab **done**; in a curtain wall **missing**
- Layers of the wall that wrap around the hole — **differs** (`wraps.rs a_layer_that_wraps_at_openings_lines_the_hole`): only for a hole with straight sides; others are cut as before.

## In plans, sections and drawings

- Frame, glass, sills and swing in a plan drawing — **done** (`WindowViewTests.APlanDrawingShowsTheFrameTheGlassTheSillsAndTheWayItOpens`)
- Cut in a floor plan with the swing — **done** (`WindowViewTests.AFloorPlanCutsItAndShowsTheSwing`)
- Swing at its maximum aperture — **waits on OPO** (library 133). Ours has one swing, as nine straight lines (library 137)
- A window above the cut, dashed or cut at its own height — **done**: at its own height with Plan cut elevation, dashed with Plan visibility of projection with overhead (`PlanCutTests.AHoleAboveTheCutIsDashedOnlyWhenItsPlanVisibilityHasTheOverhead`)
- Section and section drawing — **done** (`WindowViewTests.ASectionDrawingShowsTheFrameTheLeafAndTheGlass`)
- Elevation drawing with sizes — **done** (`OpeningElevationTests.ItShowsTheSizesAndHowItOpens`)

## Missing, in order of importance for an architect

1. Sliding and awning windows, then hung ones (library 148).
2. Plan cut elevation and plan visibility, so that high windows show in plan. Done.
3. Named sizes in one style, and the list in the panel.
4. Leaves of unequal width, and more than three (library 151).
5. Windows in curtain walls and roofs.
6. Sill sizes: thickness, extension, inside and outside apart (library 151).
7. Other shapes (library 153), and windows from curves.
8. The stop. Frame that follows the wall: done.
9. Handles, and open leaves in 3D (library 133).
10. Styles from blocks.
