# Parity: openings

Checked on 15 December 2026 against VisualARQ's public help, descriptions 02, 22 and 24, and the code and tests of Curva Lite.
Checked again on 21 December 2026 against the code and the tests of branch `agents/openings`. Not tried by hand.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour` leaves it out. "Tried" means tried in VisualARQ 3.2 on 15 December 2026, by script
in a new file with its first styles. "Needs the mouse" means it could not be tried by script.

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Opening | `Opening`, `OpeningTests.AnOpeningCutsItsWallAndShowsItsOutlineOnBothFaces` | **done** |
| Opening styles | `OpeningStyles`, `OpeningStyleFromCurve`; `HoleStyleTests.AFileStartsWithOneDoorStyleAndOneOpeningStyle`; core `hole_styles.rs` | **done**: sizes, shape of straight sides, goes into. The dialog was not tried by hand. Circles and arcs wait on OPO (library 153) |
| Opening array | `OpeningArray`, `HoleStyleTests.OpeningArrayCopiesAlongTheWallInOneUndoStep` | **done** |
| Toolbar button and menu entries | `opening`, `opening-curves`, `opening-styles`, `opening-shape`, `opening-array`, `opening-set-point`, `selopenings` in `toolbar.json`; `ToolbarTests` | **done** |

## Ways of making it

### 1. By clicking (how the command starts)

1. The insert dialog opens. Choose the style and the options.
2. Click the place. Near the path of a wall or curtain wall, the opening snaps into it.
3. Click a second point. Away from a wall it gives the direction of the width, as tried with doors. It is asked for in a wall too.
4. Click the opening side. It is asked for every time, in a wall and free (tried more than 5 times), although nothing shows it.
5. Go on with the next opening. Enter or Esc ends.

- In a wall — **done** (`OpeningTests.SeveralOpeningsCanBePlacedInOneStep`)
- Standing free — **done** (`OpeningTests.AwayFromWallsItAsksForItsDirectionAndCutsNothing`)
- Step 4, and the second point in a wall — **differs**: ours does not ask, as an opening has no leaf
- The offset option — no such option was seen (tried), so there is nothing to make
- In a curtain wall — **waits**: description 15 lists doors, windows and openings in a curtain wall under "Later"
- In a slab — **done** for openings (`slab_openings.rs`, `SlabOpeningTests`): off at first as the style starts (`OpeningStyleWindowTests.AStyleThatGoesIntoSlabsAndCurtainWallsSaysSo`); with it on, a level curve on a slab, or a click on it (the direction is asked as for a free one), gives an opening that lies flat in the slab and cuts it through. The slab takes the hole when it is built, so its record keeps its own holes; the opening moves, rotates and is deleted with the slab, follows its height, and is free again when it is moved off the slab. The click is the middle of the hole and the curve is where the curve is (VisualARQ puts it half its height beside the curve). **Differs**: the hole goes through the whole slab, whatever the cut depth says. Doors and windows do too (`02-doors.md`, `03-windows.md`). An opening that reaches over an edge cuts what is on the slab. Description 29
- In a roof — **done**. With roofs on in the style, a curve in the slope gives an opening that cuts the roof, only on the plane it lies on; a click on the slope does too (`roof_openings.rs`)

### 2. From curves

1. Start `Opening`. Choose the style and the options.
2. Choose `FromCurves` on the command line. It has no button of its own.
3. Select one or more curves: closed and upright. Enter.
4. Each curve gives an opening with that shape, at the place of the curve.
5. It goes into a wall or curtain wall that is close enough, and turns to fit.

- All of it — **done** for upright and level closed curves with straight sides (`HoleStyleTests`, core `hole_styles.rs an_upright_curve_in_a_wall_gives_an_opening_in_that_wall`, `a_curve_that_is_a_triangle_gives_an_opening_of_that_shape_and_no_door`, `a_level_curve_gives_a_free_opening_and_a_leaning_one_is_refused`). The option is `FromCurves` of `Opening`, with the button `opening-curves`. Curves with arcs: **waits on OPO**

## Command-line options and starting values

| Setting | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| `FromCurves` | off | `Opening _FromCurves`, button `opening-curves` | **done** |
| Offset | no such option (tried) | none | **done**: nothing to make |
| Style | its template decides | the Style row of the insert window | **done** (`InsertWindowTests`) |
| Size | first size of the style, 900 x 1000 mm (tried) | 900 x 1000 mm | **done** (`GoingOnTests.NewObjectsStartWithTheseSizes`, `model.rs starting_values_match_the_description`) |
| Cut depth | Auto; also None, which makes no hole (tried with a door) | Automatic | **differs**: no choice None |
| Alignment | Center (seen, description 02) | Centre | **done** |
| Alignment offset | 0 | 0 | **done** |
| Horizontal alignment | Center | Centre | **done** |
| Vertical alignment | Bottom | Bottom | **done** |
| Elevation | 0, from the base of the wall | same | **done** |
| Plan cut elevation | By level; also at the middle (tried) | in Properties only, as in VisualARQ: By level, Middle, A height | **done** (`PlanCutTests.AnOpeningMakesAHoleAtAHeight`) |
| Isocurves, plan visibility | not in the insert panel (tried) | none | isocurves **done** as an attribute of the style (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`); plan visibility: see its own lines |
| Last used values come back | yes | yes, until the file closes | **done** (`InsertWindowTests.TheValuesStayForTheNextObjectOfThatKind`) |

## The insert dialog

- Opens with the command and closes with it — **done** (`PanelTests.TheCommandOpensItsPanelAndClosesItAgain`)
- Dockable, with groups that fold — **done** (`InsertWindowTests.ThePanelTakesTheSettingsWhenItIsOpen`, `TheSettingsAreInFourGroupsInTheSameOrder`)
- Preview of the style in plan and 3D — **done** (`InsertWindowTests.EveryKindHasAPictureThatLeavesTheModelAlone`)
- Profile: a list of the sizes of the style, with "Other" to type a size — **done** (`OpeningStyleWindowTests.ASizeOfTheStyleIsChosenInTheProfileAndATypedWidthMakesItOther`)

## Settings in the properties panel

Tests: `PanelTests.EveryOpeningSettingCanBeChanged`, `PanelTests.AnOpeningHasNoSettingsOfADoorsLeaf`.

- Type, shown — **differs**: the title of the page says it
- Name, description, tag — **done**
- Style — **done** (`StyleTests`, the Style row of the panel)
- Isocurves — **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object
- Plan visibility — **done**: hidden, projection, projection with overhead; starts as projection (`PlanVisibilityTests.DoorsHaveItInThePropertiesAndNotInTheInsertWindow`, `PlanCutTests.AHoleAboveTheCutIsDashedOnlyWhenItsPlanVisibilityHasTheOverhead`). Description 31
- Plan cut elevation: at the cut of the level, at the middle, or a height — **done** (`PlanCutTests.AnOpeningMakesAHoleAtAHeight`)
- Volume and area, shown — **done**: the area of the hole as seen from the front and the volume it takes from its wall, or from as deep as its cut depth; none for a free one (core `openings.rs an_opening_shows_its_area_and_the_volume_it_takes_from_its_wall`, `PanelTests.TheAreaAndTheVolumeOfAHoleAreShownForDoorsWindowsAndOpenings`)
- Profile: sizes of the style, or "Other" — **done**, with width and height as well
- Cut depth — **done** (`OpeningTests.ACutDepthLeavesTheRestOfTheWall`)
- Position: a button to pick another point — **done**: `OpeningSetPoint` in the Location button of the properties, on the toolbar and in the menu (`SetPointTests.ADoorOrAnOpeningSlidesToAPickedPlaceInItsWallInOneStep`)
- Alignment, alignment offset, horizontal and vertical alignment — **done**
- Elevation after placing: the world height — **differs**: ours stays the height above the base of the wall
- Opening side — **missing** on purpose: nothing shows it, also in VisualARQ. The owner has not seen this reason yet
- Link to levels — **done** (`follow.rs doors_and_openings_in_a_wall_move_once_and_free_ones_by_themselves`)
- Link to guides — **differs**: switched on the other way round (`Let go from guides`)
- Own parameters, IFC tag — **partly** (own parameters: `field_kinds.rs`; IFC tag still missing) (`docs/behaviour/32-own-fields.md`, `33-export.md`)

## Style settings

Nothing here exists. Description 02 names only a frame that comes later, so the rest is not in description.

- List of styles; new, duplicate, rename, delete — **done** (`OpeningStyleWindowTests.TheWindowMakesDuplicatesRenamesAndDeletesStylesInOneStep`, `AStyleInUseCannotBeDeleted`)
- New from a Grasshopper definition — VisualARQ has none for openings (tried), so there is nothing to make
- Attributes of the style — **done** (`HoleStyleTests.DoorAndOpeningStylesHaveAnAttributesTab`). Of its frame: **waits on OPO**, an opening has no frame (library 151)
- Shape: rectangle, circle, quarter arc, pointed arch, round arch — **done** as a row of the style window, with straight sides (24 to the quarter), so that the hole is a polygon that follows the curve closely; exact arcs wait on OPO (library 153) (`OpeningStyleWindowTests.AReadyShapeGivesTheHoleItsOutlineAndTheAreaAtItsSize`)
- Shape from a curve of one's own — **done** with straight sides: `OpeningShape` (button `opening-shape`); the row Shape then says Own shape. Curves with arcs wait on OPO
- Several sizes — **done** (`OpeningStyleWindowTests.ASizeIsAddedRenamedChangedAndDeletedAndTheLastOneStays`)
- Frame: add or delete, width and depth — **waits on OPO**: OPO's opening has no frame (library 151)
- Frame depth that follows the wall — **waits on OPO**, with the frame
- Made from blocks: a 2D block for plans, a 3D block for the model, or one of the two — **done** (Rust `an_opening_style_with_a_block_gives_it_to_its_openings`, `DoorBlockTests.TheDialogsOfDoorsAndOpeningsOfferTheBlocksOfTheFile`); the shape in Rhino: **not tested**

## Control points and arrows

- Left, center and right of the base — **differs**: ours has the middles of all four sides, which change the size (`OpeningTests.EachSideCanBeDragged`), and no points of the base. The help says that VisualARQ's points move it. Needs the mouse
- Opening side: does nothing in VisualARQ — left out
- Drag the opening along its wall or to another — **done** (`OpeningTests.TheHoleMovesWithTheOpening`)

## Edits and other commands

### Opening array

1. Select doors, windows or openings, all in one wall. Enter.
2. Type the number along the wall. It has no starting value; Enter ends the command (tried).
3. Type the number upwards. It is asked for every time (tried).
4. Click a base point for the distance along the wall.
5. Click or type that distance.
6. Click a base point for the distance upwards.
7. Click or type that distance.

- All of it — **done** as `OpeningArray` for doors, windows and openings (`HoleStyleTests.OpeningArrayCopiesAlongTheWallInOneUndoStep`, core `hole_styles.rs an_array_of_three_by_two_windows_is_one_step_and_one_undo`, `an_array_needs_one_wall_and_stays_in_it`). Whether the number counts the first one, and whether steps 6 and 7 come in VisualARQ: needs the mouse, not tried

### Shared edits

- Move, mirror, scale, delete, explode — **done** (`OpeningTests`)
- Flip — **differs**: nothing to turn, as the side shows nothing (see Opening side). Solids — **done** (`SolidKindsTests.AnOpeningTakesAndGivesBackSolids`). Interferences: the commands take any object of Curva Lite
- Select all openings — **done**: `SelOpenings` (`SelectionTests.SelOpeningsSelectsOnlyOpenings`); the same style: `SelSameStyle` (`SelectionTests.SameStyleSelectsTheOpeningsOfThatStyleOnly`)

## With other objects

- The hole in a wall; overlapping holes count once — **done** (`OpeningTests.WhereHolesOverlapOrTouchTheWallLosesTheirAreaOnce`)
- The hole in a curtain wall — **waits**: doors, windows and openings in a curtain wall are under "Later" in description 15
- An opening without a frame away from a wall cannot be seen or selected in VisualARQ — **differs**: ours shows its outline (better, and wanted by description 02)
- Layers of the wall that wrap around the hole — **differs** (`wraps.rs a_layer_that_wraps_at_openings_lines_the_hole`): only for a hole with straight sides; others are cut as before.

## In plans, sections and drawings

- The wall is open where the plan cuts the opening — **done** (`cut.rs layers_stop_at_the_openings_that_are_cut_too`)
- An opening above the cut, dashed — **done** when its plan visibility is projection with overhead (`PlanCutTests.AHoleAboveTheCutIsDashedOnlyWhenItsPlanVisibilityHasTheOverhead`); as it starts, projection, it is not shown there

## Missing, in order of importance for an architect

1. Openings in curtain walls: **waits on OPO**, which can give whole cells another object but cannot cut a hole of any size or place (`target/opo-openings.md`).
2. Openings in roofs that are not rectangles: roofs are rectangles for now. An opening over a ridge, a hip or an edge is cut off there, and one that would cut nothing is refused.
3. A frame of an opening style, exact arcs, and shapes from curves with arcs: wait on OPO (library 151 and 153).
4. Whether VisualARQ counts the first one in the opening array; the opening side: needs the mouse.
