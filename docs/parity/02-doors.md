# Parity: doors

Checked on 15 December 2026 against VisualARQ's public help, descriptions 01, 20, 22 and 24, and the code and tests of
Curva Lite. Not tried by hand.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour` leaves it out. "To try in VisualARQ" means its help does not say.

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Door | `Door`, `DrawingTests.ADoorNearAWallGoesIntoItAndCutsIt` | **done** |
| Door styles | none: the only style is "Hinged" | **missing** |
| Opening array, for doors too | none, see `04-openings.md` | **missing** |
| Toolbar button and menu entries | none, see `00-toolbar-and-menu.md` | **missing** |

## Ways of making it

### 1. By clicking (how the command starts)

1. The insert dialog opens. Choose the style and the options.
2. Click the place. Near the path of a wall or curtain wall, the door snaps into it.
3. Only away from a wall: turn it with the cursor and click.
4. Click the side it opens to.
5. Go on with the next door. Enter or Esc ends.

- In a wall: steps 2 and 4 — **done** (`Door`; `DrawingTests.ADoorNearAWallGoesIntoItAndCutsIt`)
- Standing free: steps 2, 3 and 4 — **done** (`DrawingTests.ADoorAwayFromWallsStandsFree`)
- The click on the side also chooses the end with the hinges — **unsure**: ours does (`DoorSideTests.PlacingADoorReachesEveryWay`), the help says only the side
- The door follows the cursor and shows its hole — **done** (the preview of `PlaceInWallCommand`; tested for openings in `OpeningTests.ThePreviewShowsTheOpeningAndTheHole`)
- In a curtain wall — **missing**. Listed under "Later" in description 15
- In a slab — **missing**. Not in description for doors
- In a roof — **missing**, there are no roofs. Not in description for doors
- Which of two walls near the cursor is taken — **unsure**, to try in VisualARQ

### 2. From curves

1. Start `Door`. Choose the style and the options.
2. Choose `FromCurves` on the command line. It has no button of its own.
3. Select one or more curves: closed and flat, at any angle in the model. Enter.
4. Each curve gives a door with that shape, at the place of the curve.
5. It goes into a wall, curtain wall, slab or roof that is close enough, and turns to fit. If not, it stands free and snaps in when it is moved near one later.

- All of it — **missing**. Not in description

## Command-line options and starting values

The help names only `FromCurves` on the command line. It also speaks of inserting "with offset", without saying what that is, on the pages of windows and openings: to try in VisualARQ.

| Setting | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| `FromCurves` | off | none | **missing** |
| Style | its template decides | "Hinged" | **differs**: one style only |
| Profile or size | the first size of the style. Measured in description 01: 700 x 2000 mm | 700 x 2000 mm | **differs**: same numbers, but no list of sizes |
| Cut depth | Auto | Automatic | **done** |
| Alignment | Center (measured) | Centre | **done** |
| Alignment offset | 0 (measured) | 0 | **done** |
| Horizontal alignment | Center (measured) | Centre | **done** |
| Vertical alignment | Bottom (measured) | Bottom | **done** |
| Elevation | 0, from the base of the wall | same | **done** (`DrawingTests.ADoorInAWallIsMeasuredFromTheWall`) |
| Maximum aperture | to try in VisualARQ; measured as 50% | 50% | **done** |
| Aperture | 50% | 50% | **done** |
| Isocurves, plan visibility, plan cut elevation | to try in VisualARQ | none | **missing** |
| Last used values come back | yes | no | **missing** |

## The insert dialog

- Opens with the command and closes with it — **done** (`PanelTests.TheCommandOpensItsPanelAndClosesItAgain`)
- Dockable, with groups that fold — **missing**
- Preview of the style in plan and 3D — **missing**
- Profile: a list of the sizes of the style, with "Other" to type a size of one's own — **missing**: ours has boxes for width and height. Not in description

## Settings in the properties panel

Tests: `PanelTests.EveryDoorSettingCanBeChanged`.

### General

- Type, shown — **differs**: the title of the page says it
- Name, description, tag — **done**
- Style — **differs**: a list with one entry

### Display

- Isocurves — **missing**. Not in description
- Plan visibility: hidden, projection, projection with what is overhead — **missing**. Not in description
- Plan cut elevation: at the cut of the level, at the middle of the door, or a height — **missing**. Not in description

### Geometry

- Volume and area, shown — **missing**. Not in description
- Profile: sizes of the style, or "Other" — **missing**. Ours has width and height for each door, which is done (`PanelTests.ADoorsSizeIsTheSizeOfItsOpening`)
- Cut depth: automatic or a depth — **waits on OPO**: it is saved and does nothing (`docs/architecture.md`, "A door has no cut depth"). No issue number

### Location

- Position: a button to pick another point — **missing**
- Alignment: interior, center, exterior — **done**
- Alignment offset — **done**
- Horizontal alignment: left, center, right — **done**
- Vertical alignment: bottom, top — **done**
- Elevation after placing: the world height — **differs**: ours stays the height above the base of the wall

### Opening

- Opening side — **done**
- Hinge at the start or end — extra in Curva Lite, as the help has only the side
- Maximum aperture, 0 to 100% — **done**
- Aperture, 0 to 100% — **done** in plan; see "In plans" for 3D

### Other pages

- Link to levels — **done** (`FollowLevelTests.ADoorThatIsTooHighIsHandledAsByHand`)
- Link to guides — **differs**: switched on the other way round (`Let go from guides`)
- Own parameters, IFC tag — **missing**

## Style settings

There is no window for door styles at all. Description 01 puts them off; no description lists the parts below, so all are not in description.

### The window

- List of styles; new, duplicate, rename, delete — **missing**
- New asks in steps for the parts and sizes — **missing**
- New from a Grasshopper definition — **missing**. Not in description
- Parts are added and deleted in a tree with a right-click menu or buttons — **missing**
- Preview in plan and 3D, where a part can be clicked — **missing**
- Open it from an object: command, right-click menu, or a double click with Alt, Shift or Ctrl — **missing**
- Attributes: layer, visible or not, material, color, linetype, print color and width, section style; for the style and each part; by object, parent or layer — **missing**. Not in description
- Own parameters — **missing**. Not in description
- Delete only when unused, and never the last one — **missing**

### The style

- Kind of opening: swing or sliding — **missing**
- Sliding leaves in one line — **missing**
- Shape of the hole: rectangle, circle, arc, pointed arch and other ready profiles — **missing**
- Shape from a curve of one's own — **missing**
- Place of the leaves in the frame: interior, center, exterior — **missing**
- List of named sizes: add, delete, rename, edit — **missing**
- Which objects it goes into: walls, curtain walls, slabs, roofs — **missing**
- Made from blocks: a 2D block for plans, a 3D block for the model, or one of the two — **missing**

### Frame

- Width and depth — **missing**: fixed
- Depth follows the wall; 200 mm when standing free — **missing**
- Delete the frame — **missing**

### Stop

- Width and depth; add or delete — **missing**

### Leaves

- One or more leaves — **missing**: always one
- Turn the opening side of one leaf around — **missing**
- Fixed leaf, which does not open — **missing**
- Width: automatic, a percentage, or a fixed width — **missing**
- Thickness — **missing**

### Handle

- One on each side of a leaf; lever, knob or embedded — **missing**
- Plate behind it: rectangle, circle or square, upright or level — **missing**
- Height: from the top, middle or bottom, with an offset — **missing**
- Across: from the edge or the middle, with an offset — **missing**

### Glass

- A glass in a leaf (a new leaf has none) — **missing**
- Frame around the glass, with a width; can be left out — **missing**
- Muntins: how many, and their width — **missing**

## Control points and arrows

- Opening side: drag it across the wall — **done** (`ChangingTests.DraggingTheOpeningSideAcrossTheWallTurnsTheDoorRound`, `DoorSideTests.DraggingTheOpeningSideMovesTheLeafAcross`)
- Left, center and right of the base — **done** (`DoorSideTests.ADoorIsDraggedByEachPointOfItsBase`)
- Drag the door itself along its wall or to another — **done** (`ChangingTests.DraggingADoorSlidesItOrPutsItInAnotherWall`)

## Edits and other commands

- Moved away from its wall it comes loose; moved near one it goes in — **done** (`ChangingTests.MovingADoor`, `BringingAFreeDoorToAWallPutsItIn`)
- A free door can be turned any way in 3D — **differs**: ours stays upright. To try in VisualARQ
- Copy, mirror, scale, delete, explode — **done** (`ChangingTests.CopyingADoorAlongItsWallCutsAnotherOpening`, `DoorSideTests.AMirroredDoorIsItsMirrorImage`, `ChangingTests.ScalingADoorChangesItsWidthAndHeight`)
- Flip — **missing**
- Opening array — **missing**
- Add, subtract and extract solids; interferences — **missing**
- Select all doors, same style — **missing**

## With other objects

- The hole in a wall, also through layers — **done** (`SolidTests`, `styles.rs a_door_interrupts_no_lines_and_an_opening_to_the_top_does`)
- The hole in a curtain wall — **missing**
- The hole in a slab or roof — **missing**
- Layers of the wall that wrap around the hole — **waits on OPO** (`layers.rs gap_nothing_wraps_round_an_opening`)

## In plans, sections and drawings

- Swing in plan with a line and an arc for the maximum aperture — **done** (`DoorSideTests.AFloorPlanShowsTheSwingOnTheChosenSide`, `APlanDrawingShowsWhichWayEachDoorOpens`)
- Leaf in plan at its aperture — **differs**: the plan shows the closed leaf as well (`docs/architecture.md`)
- Leaf open in 3D at its aperture — **waits on OPO**: the leaf is always closed. No issue number
- Leaf in a section on the right side — **done** (`DoorSideTests.ASectionShowsTheLeafOnTheSideItOpensTo`)
- Elevation drawing with sizes — **done** (`OpeningElevation`; `OpeningElevationTests.ItShowsTheSizesAndHowItOpens`)

## Missing, in order of importance for an architect

1. Door styles: more than one, with a window to edit them.
2. Double doors, side lights and fixed leaves.
3. Sliding doors.
4. Named sizes in the style, and the list in the panel.
5. Frame that follows the wall, stop, leaf thickness.
6. Glass with muntins, and handles.
7. An open leaf in 3D (OPO).
8. Doors in curtain walls.
9. Plan cut elevation and plan visibility.
10. Doors from curves and in other shapes, and from blocks.
11. Cut depth that works (OPO).
