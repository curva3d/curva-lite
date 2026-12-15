# Parity: windows

Checked on 15 December 2026 against VisualARQ's public help, descriptions 01, 11, 20, 22 and 24, and the code and tests of
Curva Lite. Not tried by hand. The help says windows behave like doors, so much here is as in `02-doors.md`.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour` leaves it out. "To try in VisualARQ" means its help does not say.

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Window | `Window`, `WindowTests.AWindowSnapsIntoAWallAndCutsItsHole` | **done** |
| Window styles | `WindowStyles`, `WindowStyleTests.EveryValueOfAStyleCanBeChangedInItsWindow` | **done** |
| Opening array, for windows too | none, see `04-openings.md` | **missing** |
| Toolbar button and menu entries | none, see `00-toolbar-and-menu.md` | **missing** |

## Ways of making it

### 1. By clicking (how the command starts)

1. The insert dialog opens. Choose the style and the options, with the elevation of the window.
2. Click the place. Near the path of a wall or curtain wall, the window snaps into it.
3. Only away from a wall: turn it with the cursor and click.
4. Click the side it opens to. The help says this step is left out when inserting "with the offset option": to try in VisualARQ what that is.
5. Go on with the next window. Enter or Esc ends.

- In a wall — **done** (`WindowTests.AWindowSnapsIntoAWallAndCutsItsHole`, `TheSecondClickSetsTheSideItOpensTo`)
- Standing free — **done** (`WindowTests.AwayFromWallsItStandsFreeAndCutsNothing`)
- Preview with the hole — **done** (`WindowTests.ThePreviewShowsTheWindowAndItsHole`)
- The offset option — **unsure**: not explained in the help. Not in description
- In a curtain wall — **missing**. Listed under "Later"
- In a slab — **missing**. Listed under "Later"
- In a roof, as a roof window — **missing**, there are no roofs. Listed under "Later"

### 2. From curves

1. Start `Window`. Choose the style and the options.
2. Choose `FromCurves` on the command line. It has no button of its own.
3. Select one or more curves: closed and upright. Enter.
4. Each curve gives a window with that shape, at the place of the curve.
5. It goes into a wall, curtain wall, slab or roof that is close enough, and turns to fit.

- All of it — **missing**. Listed under "Later", without the steps

## Command-line options and starting values

| Setting | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| `FromCurves` | off | none | **missing** |
| Offset | to try in VisualARQ | none | **unsure** |
| Style | its template decides | one leaf with hinges at the side | **differs**: own styles, which the plan wants |
| Size | the first size of the style; to try in VisualARQ | 1200 x 1350 mm, from OPO | **differs** |
| Cut depth | Auto | no setting | **missing** |
| Alignment | to try in VisualARQ; measured for doors as center | Centre | **unsure** |
| Alignment offset | to try in VisualARQ | 0 | **unsure** |
| Horizontal alignment | to try in VisualARQ | Centre | **unsure** |
| Vertical alignment | to try in VisualARQ | Bottom | **unsure** |
| Elevation | 0, from the base of the wall | 0. The value typed stays for the next window of the same command only | **done** (`WindowTests.TheFirstOneStandsOnTheBottomOfTheWallAndTheNextKeepsTheTypedElevation`) |
| Maximum aperture | to try in VisualARQ | no setting | **missing** |
| Aperture | 50% | no setting | **missing** |
| Isocurves, plan visibility, plan cut elevation | to try in VisualARQ | none | **missing** |
| Last used values come back for the next command | yes | no | **missing** |

## The insert dialog

- Opens with the command and closes with it — **done** (`WindowTests.ItWorksWithThePanelOpen`)
- Dockable, with groups that fold — **missing**
- Preview of the style in plan and 3D — **missing**
- Profile: a list of the sizes of the style, with "Other" to type a size — **missing**: ours has width and height, empty for those of the style. Not in description

## Settings in the properties panel

Tests: `WindowTests.ThePanelChangesWindows`.

### General

- Type, shown — **differs**: the title of the page says it
- Name, description, tag — **done**
- Style — **done**

### Display

- Isocurves — **missing**. Not in description
- Plan visibility: hidden, projection, projection with what is overhead — **missing**. Not in description
- Plan cut elevation: at the cut of the level, at the middle of the window, or a height. With it a high window shows in plan — **missing**. Not in description

### Geometry

- Volume and area, shown — **missing**. Not in description
- Profile: sizes of the style, or "Other" — **missing** as a list. A size for one window works (`windows.rs a_window_takes_the_size_of_its_style_until_it_has_its_own`)
- Cut depth: automatic or a depth — **missing**: ours has no such setting for windows

### Location

- Position: a button to pick another point — **missing**
- Alignment: interior, center, exterior — **done** (`windows.rs the_frame_goes_where_the_alignment_says`)
- Alignment offset — **done**
- Horizontal alignment — **done**
- Vertical alignment — **done**
- Elevation after placing: the world height — **differs**: ours stays the height above the base of the wall

### Opening

- Opening side — **done** (`DoorSideTests`, `windows.rs a_leaf_opens_to_the_side_the_user_chose_with_its_hinges_where_they_are`)
- Maximum aperture — **missing**
- Aperture — **waits on OPO**: no leaf that is open in 3D (`docs/architecture.md`). No issue number. In plan it could be there without it

### Other pages

- Link to levels — **done** (`WindowSharingTests.AWindowGoesAlongWithItsLevel`)
- Link to guides — **differs**: switched on the other way round (`Let go from guides`)
- Own parameters, IFC tag — **missing**

## Style settings

Window `WindowStyles`. Tests: `WindowStyleTests`.

### The window

- List of styles; new, duplicate, rename, delete — **done** (`WindowStyleTests.AStyleInUseCannotBeDeletedAndANewNameGoesToItsWindows`)
- New asks in steps for the parts and sizes — **missing**
- New from a Grasshopper definition — **missing**. Not in description
- Parts are added and deleted in a tree with a right-click menu or buttons — **missing**
- Preview in plan and 3D, where a part can be clicked — **missing**
- Open it from an object: command, right-click menu, or a double click with Alt, Shift or Ctrl — **missing**
- Attributes: layer, visible or not, material, color, linetype, print color and width, section style; for the style and each part; by object, parent or layer — **missing**. Not in description
- Own parameters — **missing**. Not in description

### The style

- Opens at the side — **done**: each leaf, with its hinges at the start or end (`WindowViewTests.EachWayOfOpeningShowsInAPlanDrawing`)
- Sliding sideways — **waits on OPO**: no sliding leaf (`docs/architecture.md`). No issue number
- Sliding leaves in one line — **waits on OPO**, the same
- Hung: sliding up and down — **waits on OPO**, the same
- Awning: hinges level, opening from the bottom up — **missing**. Ours has "Tilts", which is not the same
- Hopper: hinges level, opening from the top down — **differs**: "Tilts" comes nearest. Try next to VisualARQ
- Shape: rectangle only; VisualARQ also has circle, arc, pointed arch and more — **missing**. Listed under "Later"
- Shape from a curve of one's own — **missing**
- Place of the leaves in the frame: interior, center, exterior — **missing**. Not in description
- List of named sizes: add, delete, rename, edit — **missing**: ours has one width and height for each style. Not in description
- Which objects it goes into: walls, curtain walls, slabs, roofs — **missing**. Not in description
- Made from blocks: a 2D block for plans, a 3D block for the model, or one of the two — **missing**. Listed under "Later"

### Frame

- Width and depth — **done**
- Depth follows the wall; 200 mm when standing free — **missing**. Not in description
- Material — **done**: extra, as VisualARQ has it among the attributes

### Stop

- Width and depth; add or delete — **missing**. Not in description

### Leaves

- One or more — **differs**: at most three
- Fixed leaf — **done**
- Turn the opening side of one leaf around — **missing**. Not in description
- Width of a leaf: automatic, a percentage, or fixed — **missing**: ours are always equal. Not in description
- Thickness — **done**: "Sash depth"
- Width of the edge of the leaf — **done**: "Sash width". VisualARQ has it as the frame of the glass

### Handle

- One on each side of a leaf; lever, knob or embedded; plate, its shape and direction; place and offsets — **waits on OPO**: no handle (`windows.rs handles_are_not_drawn_yet`). No issue number

### Glass

- A glass in each leaf — **done**
- Leave out the glass or its frame — **missing**. Not in description
- Muntins: how many each way, and their width — **done** (`windows.rs glazing_bars_are_where_the_glass_is`)

### Sill

- Inside and outside, each on or off — **done** (`windows.rs sills_can_be_left_out`)
- Depth, inside and outside apart — **differs**: ours has one value for both
- Thickness — **missing**
- Extension past the sides, inside and outside apart — **missing**: OPO's are 10 and 20 mm. Not in description
- Sill cut out of the wall — **waits on OPO**: it lies in the wall (`docs/architecture.md`). No issue number

## Control points and arrows

- Opening side — **done** (`WindowTests.ItHasTheControlPointsOfItsBaseAndItsOpeningSide`)
- Left, center and right of the base — **done** (same)
- Drag the window itself along its wall or to another — **done** (`WindowTests.EverythingInTheTableOfDoorsIsTrueForWindows`)

## Edits and other commands

- Everything doors do: move, copy, mirror, scale, delete, explode — **done** (`WindowTests.EverythingInTheTableOfDoorsIsTrueForWindows`, `AMirroredWindowIsItsMirrorImage`)
- A free window can be turned any way in 3D — **differs**: ours stays upright
- Flip — **missing**
- Opening array — **missing**
- Add, subtract and extract solids; interferences — **missing**
- Select all windows, same style — **missing**

## With other objects

- The hole in a wall — **done**
- The hole in a curtain wall, slab or roof — **missing**
- Layers of the wall that wrap around the hole — **waits on OPO** (`layers.rs gap_nothing_wraps_round_an_opening`)

## In plans, sections and drawings

- Frame, glass, sills and swing in a plan drawing — **done** (`WindowViewTests.APlanDrawingShowsTheFrameTheGlassTheSillsAndTheWayItOpens`)
- Cut in a floor plan with the swing — **done** (`WindowViewTests.AFloorPlanCutsItAndShowsTheSwing`)
- Swing at its maximum aperture — **missing**: ours has one swing, as nine straight lines (OPO)
- A window above the cut, dashed or cut at its own height — **missing**: the wall shows whole there (`WindowViewTests.AWindowBelowTheCutLeavesTheWallWhole`)
- Section and section drawing — **done** (`WindowViewTests.ASectionDrawingShowsTheFrameTheLeafAndTheGlass`)
- Elevation drawing with sizes — **done** (`OpeningElevationTests.ItShowsTheSizesAndHowItOpens`)

## Missing, in order of importance for an architect

1. Sliding, hung and awning windows (sliding waits on OPO).
2. Plan cut elevation and plan visibility, so that high windows show in plan.
3. Named sizes in one style, and the list in the panel.
4. Leaves of unequal width, and more than three.
5. Windows in curtain walls and roofs.
6. Sill sizes: thickness, extension, inside and outside apart.
7. Other shapes, and windows from curves.
8. Frame that follows the wall, and the stop.
9. Handles and open leaves in 3D (OPO).
10. Styles from blocks.
