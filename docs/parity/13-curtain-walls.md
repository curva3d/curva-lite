# Curtain walls: everything VisualARQ does

Read from VisualARQ's public help on 15 December 2026 and compared with our code and tests. Only lines that say
"as tried" were tried by hand, in VisualARQ 3.2. Where the help gives no starting value, the line says "to try in VisualARQ".

Status: **done** (with the command and the test that shows it), **differs** (how), **missing**, **waits on OPO**,
**unsure** (why). "Not in description" means that `docs/behaviour` leaves it out too.

Our description: `docs/behaviour/15-curtain-walls.md`. Core: `curtain_wall.rs`, `curtain_wall_corner.rs`, `opo_curtain_wall.rs`. Tests:
`curtain_walls.rs`, `curtain_wall_corners.rs`, `CurtainWallTests.cs`, `CurtainWallStyleTests.cs`, `CurtainWallJoiningTests.cs`,
`CurtainWallViewTests.cs`, `CurtainWallSharingTests.cs`. Gaps in OPO's curtain wall are in library issue 140. Where a line
says "No setting in OPO", no issue asks for it yet.

## Commands and buttons

Curva Lite has toolbars and a menu since commit f07e087. Buttons and entries exist for what Curva Lite has.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Command to draw curtain walls | **done** | `CurtainWall`. `ItFillsTheLengthBetweenTwoPoints` |
| Button Curtain Wall on the Objects toolbar, left click | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| The same button, right click: Curtain Wall Styles | **done** | `ToolbarTests.TheRightClickIsForStylesAndTheTooltipNamesBothClicks` |
| Toolbar Curtain Walls of its own: Curtain Wall, Styles, From Curves, From Surfaces, Extend (left click) and Unextend (right click) | **differs** | With our Material of cells besides. `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Menu Curtain Wall: Curtain Wall, From Curves, From Surfaces, Extend, Unextend, Curtain Wall Styles | **differs** | With our Material of cells besides. `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Command for curtain wall styles | **done** | `CurtainWallStyles`. `EveryValueOfAStyleCanBeChangedInItsWindow` |
| Command and button Extend | **done** (`CurtainWallExtend`, `ReachTests.ACurtainWallReachesASlabAndLetsGo`) | In the description under Later |
| Command option and button Unextend | **done** (`CurtainWallUnextend`, `ReachTests`) | Not in description |

## Ways of making it

### 1. Between two points

Steps in VisualARQ:

1. Start the command. The insert panel opens. Pick the style and the other settings. The options `FromCurves` and `FromSurfaces` are on the command line.
2. Click the start point.
3. A dimension shows the length while you move. Give the end point: click it, type coordinates, or type a length or an angle.
4. The command asks for the start of the next one. It is a new point, not the end of the last. Enter, Esc or right click ends.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Pick style and settings first, and change them between walls | **done** | `CurtainWall` opens the panel. `ItWorksWithThePanelOpen` |
| Click start and end | **done** | Prompts "Start of curtain wall", "End of curtain wall". `ItFillsTheLengthBetweenTwoPoints` |
| Type coordinates, a length or an angle | **done** | A normal Rhino point prompt. `ItFillsTheLengthBetweenTwoPoints` types coordinates; no test of length and angle |
| A dimension shows the length while drawing | **done** | `ThePanelTheWindowOfStylesAndThePreviewLookRight` |
| Each one starts at a new point | **done** | `OneCommandDrawsSeveralAndEscKeepsWhatWasMade` |
| Enter, Esc or right click ends | **done** | The same test |
| Live preview while drawing | **done** | `ThePanelTheWindowOfStylesAndThePreviewLookRight` |

### 2. From curves

Steps in VisualARQ:

1. Start the command, or the button From Curves, which starts at step 2.
2. Choose `FromCurves` on the command line.
3. Pick one or more flat curves of any shape. Enter.
4. Choose the settings in the insert panel, before or after picking.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| The button From Curves | **done** | `ToolbarTests.AButtonMakesItsObjectFromWhatIsPicked` |
| The option `FromCurves` | **done** | With its own button. `EachStraightPieceOfACurveGivesOneAndTheRestIsSkipped` |
| Several curves at once | **done** | The same test |
| One curtain wall for each straight piece of a polyline | **done** | The same test |
| Arcs and free curves, flat | **waits on OPO** | Ours skips them with a message. OPO issue 65. `docs/behaviour/34` |
| Change the settings after picking the curves | **differs** | Ours: the preview follows the panel while you pick, and Enter makes them. `CurveTests.cs` has it for walls |

### 3. From surfaces

Steps in VisualARQ:

1. Start the command, or the button From Surfaces, which starts at step 2.
2. Choose `FromSurfaces` on the command line.
3. Pick one or more surfaces. Not level ones; curved ones can come out inexact.
4. Choose the settings in the insert panel, before or after picking.

The curtain wall takes the outline and the lean of the surface.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| The button From Surfaces | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| The option `FromSurfaces`: upright rectangular surfaces, also selected before; the surface stays and the height is that of the surface | **done** | `CurtainWallSurfaceTests.AnUprightSurfaceMakesOneCurtainWallOfItsOwnHeight`, `an_upright_rectangle_gives_its_bottom_edge_and_height`. A trimmed, leaning or level surface is skipped with a message |
| A leaning one | **done** | The wall leans as the surface does, its height along it. `leaning_curtain_walls.rs`, `CurtainWallSurfaceTests.ALeaningSurfaceMakesACurtainWallThatLeansAsItDoes`. It meets no neighbour at a mitre, and cannot be extended |
| With an outline that is not a rectangle | **waits** | OPO's curtain wall now takes a flat face of any convex outline; not used yet |

### 4. From a Grasshopper definition

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A style made by Grasshopper, along the path and with the height | built | For straight curtain walls: the line and the height go to inputs that the style links (`docs/behaviour/42`, section 11; our choice, to try). |

## Command-line options and starting values

| VisualARQ | Status | Curva Lite |
|---|---|---|
| FromCurves | **done** | With its own button. |
| FromSurfaces | **done** | See way 3 |
| Extend, option Direction: Top or Bottom | **done** (core `extend.rs`) | Enter gives Top |
| Extend, option Unextend, and in it the option All | **done** (`ReachTests`) |  |
| Start style | **differs** | Ours: glass, cells of about 1.5 m, storeys of 3 m, and stays so. VisualARQ 3.2, tried once: cells of exactly 1000 x 1000 mm, the last ones cut, one flat panel in each, frame 20 x 50 mm |
| Start height: from the style | **done** | Ours: 3 m by style. VisualARQ 3.2, as tried: 2700 mm by style |
| Start alignment and offset | **done** | Centre, 0, as tried in VisualARQ 3.2 |

## The insert dialog

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A panel opens when the command starts and closes when it ends | **done** | `CurtainWall`. `ItWorksWithThePanelOpen`, `TheSettingsOnTheCommandLineAreThoseOfTheCurtainWall` |
| It shows every setting of the object | **differs** | Only the settings marked done below. Sizes of the finished object are empty in it |
| Each setting is also an option on the command line, such as `Height=3` | **done** | `SeveralOptionsWorkTogetherAndBetweenPoints`, `AnOptionWithoutAValueStillAsks` |
| The panel can be docked | **done** | `InsertWindowTests.ThePanelTakesTheSettingsWhenItIsOpen` |
| Groups that fold open and shut: General, Display, Geometry, Location | **done** | `InsertWindowTests.TheSettingsAreInFourGroupsInTheSameOrder`, `AFoldedGroupStaysFoldedInTheNextWindow` |
| A picture of the chosen style, in plan and in 3D, which folds away | **done** | `InsertWindowTests.EveryKindHasAPictureThatLeavesTheModelAlone`, `AFoldedPictureIsNotWorkedOut` |
| The settings you used last are there the next time | **done** | Until the file closes. `InsertWindowTests.TheValuesStayForTheNextObjectOfThatKind` |

## Settings in the properties panel

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One page for curtain walls in Rhino's Properties panel, for one or several at once | **done** | `ThePanelChangesThemAndShowsTheirSizes` |
| Name | **done** | `Name`. `EveryWallSettingCanBeChanged` shows the shared text field |
| Description | **done** | `Description`, the same field |
| Style, from the list of the file | **done** | `Style`. `styles_change_every_curtain_wall_that_has_them` |
| Tag | **done** | `Tag` |
| Volume, area, length and thickness, shown | **done** | `ThePanelChangesThemAndShowsTheirSizes` |
| Area is that of the middle face, whatever the alignment | **done** | Length times height. `ThePanelChangesThemAndShowsTheirSizes` |
| Height: of the style, or its own | **done** | `Height`. `ThePanelChangesThemAndShowsTheirSizes` |
| Elevation, at the lowest point of the path | **done** | `Elevation` |
| Path curve: pick another curve with the Curve icon | **done** | Button Location… in the panel runs `SetPath`. `EditToolTests.AWallTakesThePathOfACurve` is the same command for walls; a closed curve is refused. `SetPointTests.TheLocationButtonOffersWhatTheKindCanDo` |
| Start and end point: pick a new one with the Point icon | **done** | Button Location… and the command `SetPoint` of the kind, with option Start or End. `SetPointTests` |
| Alignment: left, centre, right | **done** | `TheAlignmentSaysWhichSideLiesOnTheLine` |
| Alignment offset | **done** | `its_front_is_to_the_right_and_alignment_moves_it_sideways` |
| Isocurve density | **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object | Not in description |
| Show isocurves, on or off | **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object | Not in description |
| Plan visibility: hidden, projection, or projection with what is overhead | **done** | Hidden: `PlanVisibilityTests.AHiddenCurtainWallRailingOrStairIsNotSeenWhereTheFloorPlanCuts`. The three choices on a beam and a slab: `PlanVisibilityTests` |
| Link to guides, on or off | **differs** | A Guides page has it the other way round: `Let go from guides`. `a_curtain_wall_moves_or_is_stretched` |
| Link to levels, on or off. The level must allow it as well | **done** | `Link to level`. `ACurtainWallGoesAlongWithItsLevel` |
| Section attributes of one object: fill and outline where it is cut | **unsure** | Rhino's own page can be there for our blocks; no test sets it |
| Parameters: your own fields, by object, by style or for the whole file, shown in tags, spaces and tables | **partly** (`field_kinds.rs`; style tab tried only for wall styles) | Not in description |
| IFC export, as the right IFC type by itself | **differs** | A curtain wall of one grid is written with its class, name, description, tag and storey (`ifc.rs: every_kind_that_stands_on_its_own_is_written_with_its_class_name_and_tag`). One with parts, a shared corner or cells of its own is left out and the message says so: the writer takes OPO's shape as it stands (opo-rs#118). |

## Style settings

In VisualARQ a style is made of parts: cells, one frame, one set of mullions, and any number of supports. Frame, mullions and
supports can be added and deleted.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with all styles of this kind | **done** | `CurtainWallStyles`. `AFileStartsWithTwoStyles`, `EveryValueOfAStyleCanBeChangedInItsWindow` |
| New style | **differs** | New copies the first style. VisualARQ also adds a ready style without a wizard; its values: to try in VisualARQ |
| Duplicate a style | **done** | Button Duplicate. `TheWindowMakesRenamesChangesAndDeletesStyles` |
| Delete a style, only when nothing uses it | **done** | Button Delete, which says why not. `StylesAreMadeRenamedAndDeleted` in `CurtainWallStyleTests.cs` |
| Rename a style | **done** | Type in Name. `TheWindowMakesRenamesChangesAndDeletesStyles` |
| A change to a style changes every object that has it | **done** | OK makes one undo step. `ChangingAStyleChangesItsWallsInOneStep` |
| New, duplicate, rename and delete also from a right-click menu and from tool buttons at the top | **done** | Right-click menu: `StyleTests.TheListOfEveryStylesWindowHasARightClickMenuWithNewDuplicateRenameAndDelete`. The buttons are at the top, above the list, in the one window that every kind uses: `CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle` |
| A picture of the style in plan or 3D, which you can turn, zoom and click parts in | **differs** | The window draws the style on an example, in plan and in 3D, from the shape that the core makes, as the insert window does: `CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle`. It does not turn, zoom or let parts be clicked |
| Parts of a style in a tree, with arrows to move them up and down | **missing** | One page of values. Not in description |
| Style made from a Grasshopper definition, with a wizard of 4 steps, and editing it again | built | As for columns, with **Path curve** and **Height** in step 2. |
| Parameters tab: your own fields, with values by style | **done** | `AttributeTests.AStyleOfEveryKindHasOwnFieldsAndItsObjectsShowTheValueAndCanHaveAnotherOne` (style value, then the value of one object goes first) |
| Attributes by style and by part: layer and visibility | **done** | `AttributeTests.EachPartOfAStyleHasItsOwnLook`, `EveryChoiceInTheWindowCanBeMade`, `EveryKindOfObjectFollowsItsStyle` (layer and visibility, by style and by part) |
| Attributes: render material | **done** | `AttributeTests.EachPartOfAStyleHasItsOwnLook`, `EveryChoiceInTheWindowCanBeMade`, `EveryKindOfObjectFollowsItsStyle` (render material) |
| Attributes: display colour, line type and scale, print colour, print width | **done** | `AttributeTests.EachPartOfAStyleHasItsOwnLook`, `EveryChoiceInTheWindowCanBeMade`, `EveryKindOfObjectFollowsItsStyle` |
| Attributes: section style, the fill and outline where it is cut | **done** | `AttributeTests.EachPartOfAStyleHasItsOwnLook`, `EveryChoiceInTheWindowCanBeMade`, `EveryKindOfObjectFollowsItsStyle` (section style) |
| Each attribute can come from the object, its parent, the layer or the projection | **done** | `AttributeTests.EachPartOfAStyleHasItsOwnLook`, `EveryChoiceInTheWindowCanBeMade`, `EveryKindOfObjectFollowsItsStyle` (by object, parent, layer, display) |
| Height by style | **done** | `Height`. `EveryValueOfAStyleCanBeChangedInItsWindow` |
| Panels curved or flat on a curved path | **waits on OPO** | OPO issue 65 asks for flat panels first. Not in description |
| Place of the panels in the frame: interior, centre, exterior | **waits on OPO** | `Gap behind glass` only. OPO's `glass_plane` moves the frame along with the glass. Library issue 157 |

### Cells: how the wall is divided

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Type 1, a fixed number of columns and rows | **waits on OPO** | Library issue 140 |
| Type 1: keep the number when the wall is extended to a surface | **waits on OPO** | Type 1 itself waits (library issue 140). Ours keeps the size of the cells and gets more of them when a wall is made longer or higher: `a_wall_made_longer_or_higher_keeps_the_size_of_its_cells_and_gets_more_of_them` |
| Type 2, a fixed width of the cells | **differs** | `Width of cells, about`: ours makes equal cells near the width. Exact cells: library issue 140. `the_cells_are_as_near_to_their_width_as_they_can_be` |
| Type 2, a fixed height of the cells | **differs** | `Storey height`. Exact, and what is left is a lower storey at the top. `what_is_left_over_is_a_lower_storey_at_the_top` |
| Type 2: switch the width or the height off, for one cell in that direction | **waits on OPO** | Library issue 140 |
| Type 2: last cell of a row stretched to fit, or cut | **waits on OPO** | Library issue 140 |
| Type 2: last cell of a column stretched to fit, or cut | **differs** | Always a smaller one. Library issue 140 |
| Type 2: grid counted from the start, the middle or the end | **waits on OPO** | Library issue 140 |
| Type 3, split into parts one above the other | **done** | Style row `Split into parts`, `Parts one above the other`. Each part is at least 2400 mm high, the storey that OPO makes. `a_split_wall_has_a_grid_in_each_part`, `a_part_one_above_the_other_is_at_least_a_storey_high`, `CurtainWallStyleTests.ASplitStyleGivesEachPartCellsOfItsOwn` |
| Type 4, split into parts side by side | **done** | `Parts side by side`. `a_split_wall_has_a_grid_in_each_part` |
| Types 3 and 4: add parts, each with its own division, again and again | **done** | Row `Parts`, typed as `size, cell; size, cell; rest, cell`, as many as you type. `a_split_wall_has_a_grid_in_each_part` |
| Types 3 and 4: size of a part as a percentage or as a length | **done** | `40%` or `1.5 m`. The last part is what is left. `parts_that_do_not_fit_or_are_not_two_are_refused` |
| Type 5, one panel without division | **waits on OPO** | Library issue 140 |

### Infill: what is in a cell

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One panel | **done** | Glass. `it_fills_its_length_and_height_with_equal_cells` |
| Empty cell | **done** | `CurtainWallCellMaterial`, option `Empty`, per curtain wall and not in the style. `a_cell_can_be_open_or_divided_and_one_panel_again` |
| Another curtain wall style inside a cell | **differs** | A grid of equal panes with bars in one cell (option `Grid`, 1 to 10 across and up), not a style of its own. The same test |
| Panel thickness | **done** | `Glass thickness`. `EveryValueOfAStyleCanBeChangedInItsWindow` |
| Panel thickness 0, drawn as one surface | **waits on OPO** | The panel thickness is `glass_thickness`, at least 6 mm in OPO, and OPO has no panel as a surface. Request: `target/opo-request-panel.md`. Ours refuses with the limits |
| Gap between panels | **waits on OPO** | Library issue 140 |
| Panel of another material, for one cell, our addition: command `CurtainWallCellMaterial`, kept by column and row, also after saving and when cells are lost | **done** | `CurtainWallCellTests.OneCellGetsAnotherMaterialAndItStaysAfterSaving`, `AsStyleAndAllAsStyleTakeTheChoiceAway`, `a_lost_cell_keeps_its_choice_and_it_comes_back`. The materials are those of OPO, not Rhino's own list; the cell is chosen by a click on the wall, and does not light up. One material for all cells: library issue 140 |

### Frame around the edge

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A frame of its own, with one profile for top and bottom and another for the sides | **waits on OPO** | Ours uses the mullions and transoms. Library issue 140 |
| Leave the frame out | **waits on OPO** | Library issue 140 |
| Profile from the list, or your own, with its sizes | **waits on OPO** | Boxes only. Library issue 140 |
| Turn of the profile | **waits on OPO** | Library issue 157 |

### Mullions between the cells

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One profile for upright ones and another for level ones | **differs** | Ours: boxes with width and depth, `Mullion width`, `Transom width` and so on. Other profiles: library issue 140 |
| Leave the mullions out | **waits on OPO** | Library issue 140 |
| Profile of your own | **waits on OPO** | Library issue 140 |
| Turn of the profile | **waits on OPO** | Library issue 157 |

### Supports behind the panels

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Supports, any number, upright or level | **differs** | One set of upright supports in the style, at most a spacing apart. No level ones. `supports_stand_behind_the_panels_and_do_not_move_the_wall` |
| Where they stand: at the start, at the end, in between | **differs** | In between, and at both ends when `Supports at the ends` is on |
| Distance from the panels, along and across | **differs** | The distance behind the line only |
| Profile, its sizes and its turn | **differs** | A box: width, depth and turn |

### Ours only

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Run through: mullions or transoms | **done** | `caps_and_through_members_are_of_the_kind_that_was_chosen` |
| Caps on the outside, and their depth | **done** | `TheDepthOfCapsIsOnlyShownWhenThereAreCaps` |

## Control points and arrows

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Start and end point: change length and direction | **done** | `EachPointAndArrowChangesIt` |
| Arrows at both ends: longer or shorter only | **done** | `its_points_and_arrows_change_it` |
| Arrow up: the height | **done** | `its_points_and_arrows_change_it` |
| Arrow down: the elevation of the path | **done** | `its_points_and_arrows_change_it` |
| Up and down arrows cannot be used in the Top view | **done** | An arrow seen end on is not drawn. No test for curtain walls |
| Top point: lean the curtain wall to one side | **differs** | A curtain wall can lean (from a surface); no point to drag yet |
| A curtain wall from a curve has the points of that curve | **waits on OPO** | Needs curved ones: OPO issue 65 |
| They show as Rhino's control points do, with F10 | **differs** | Ours show for one selected object, and for several with `PointsOn`; F10 does nothing. Not in description |

## Edits and other commands

### Extend

Steps in VisualARQ:

1. Run Curtain Wall: Extend. Select the curtain walls, Enter.
2. Choose Top (upwards) or Bottom (downwards) on the command line.
3. Select the objects to reach: a surface, polysurface, wall, stair, slab or roof. Enter.

To undo it: run it again, choose Unextend, select the curtain walls, then the objects to let go or All, Enter. Deleting the other
object also ends the link.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Extend up to what is above, and take its shape | **waits on OPO** | A level top reaches a slab or surface. A sloped one needs an outline in OPO that is not a rectangle: opo issue 67 |
| Extend down to what is below | **done** | `CurtainWallExtend`, option Bottom. `ReachTests.ACurtainWallReachesASlabAndLetsGo` |
| Only the covered part extends (tried) | **waits on OPO** | Needs a step in OPO. No open issue: in `opo-missing-2.md` |
| The edge follows by itself when the other object changes | **done** | The same follow as for walls: core `extend.rs`; `ReachTests.ACurtainWallReachesASlabAndLetsGo` |
| Unextend, with chosen objects or All | **done** | `CurtainWallUnextend`; core test `unextend_lets_go_of_all_or_of_the_ones_named` |

### Others

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Open the properties: button or menu, then pick the object | **done** | `ObjectProperties` opens Rhino's Properties panel. `PropertiesTests.WithoutASelectionTheCommandsAskForAnObject` |
| Open the properties: double-click the object | **done** | Opens Rhino's Properties panel. `PropertiesTests.ADoubleClickShowsTheProperties` |
| Open the properties: long right-click, Curtain Wall > Properties | **differs** | Rhino gives a plug-in no entry in its own right-click menu of objects, as far as we found. `Properties` and `StyleProperties` are on the toolbar and the menu |
| Open its style: button or menu, then pick the object | **done** | `StyleProperties`. `PropertiesTests.AScriptHearsWhatIsSelectedAndItsStyle` |
| Open its style: Alt, Shift or Ctrl with a double-click | **done** | `PropertiesTests.Styled` |
| Open its style: long right-click, Curtain Wall > Style Properties | **differs** | As above: `StyleProperties` on the toolbar and the menu |
| Short cuts in the right-click menu and the `More...` button: delete, duplicate, isolate, hide, lock, control points on, flip, select, update, style, properties | **differs** | As above |
| Select all of this kind, button and menu. Skips hidden and locked ones and those in blocks | **done** | `SelCurtainWalls`. `SelectionTests.SelCurtainWallsSelectsOnlyCurtainWalls`; skipping hidden and locked ones is not tested |
| Split at points, or with curves that cross it | **done** | `EditToolKindsTests.ARailingAndACurtainWallAreSplitAtAPoint`. Splitting with curves that cross it: the same code as for walls, not tried on this kind |
| Fillet two curtain walls; with radius, join, trim | **differs** | Radius 0 works: `EditToolKindsTests.TwoRailingsAndTwoCurtainWallsMeetInAFilletOfNoRadius`. A radius is refused with a message, as it needs curved paths (opo issues 65 and 70) |
| Flip the direction | **done** | `FlipDirection`. `EditToolKindsTests` |
| Add, subtract and extract solids | **done** | `SolidKindsTests.ACurtainWallTakesAndGivesBackSolids` |
| Add and remove interferences | **done** | same code as walls: `SolidsTests`; not tried on this kind in Rhino |
| Move, rotate, copy, mirror, undo as any Rhino object | **done** | `MovingCurtainWalls`, `RotatingCurtainWalls`, `MirroringCurtainWalls` |

## With other objects

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Two that end in one point meet with their level frames | **differs** | Ours makes one corner post. Tried: the level frames meet in a mitre and the upright ones stay whole. Library issue 140. `TwoInOnePointShareTheirCorner` |
| Two that meet at more than 90 degrees, or are not alike | **differs** | Ours leaves both ends as they are. `OnesThatAreNotAlikeStayApart` |
| Transoms run into the post at an inner corner | **waits on OPO** | Library issue 140, point 1 |
| Doors in a curtain wall | **unsure** | The help does not name it. Ours refuses: `DoorsOpeningsAndWindowsDoNotGoIntoOne`. To try in VisualARQ |
| Curtain walls close off a room for spaces | **done** | `a_curtain_wall_and_columns_close_off_too` |

## In plans, sections and drawings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Floor plan and plan drawing: frame, mullions and panels cut and filled | **done** | `APlanDrawingFillsTheMullionsAndThePanesThatItCuts`, `AFloorPlanShowsWhatTheCutLeaves` |
| Sections and section drawings | **done** | `ASectionFillsWhatItCutsAndShowsTheRestBehind` |
| A file opens without the plug-in, as blocks | **done** | `WithoutCurvaLiteACurtainWallIsAnOrdinaryBlock` |

## Still open

1. A fixed number of columns and rows, and exact cells with a chosen starting side (waits on OPO, library issue 140).
2. Curved curtain walls (waits on OPO, issue 65).
3. Parts of different cell sizes, one above the other or side by side, and a grid of panes inside a cell are done. Another style inside a cell waits on OPO (`opo-missing-2.md`).
4. Curtain walls from leaning surfaces and other outlines, and the top point that leans (wait on OPO).
5. Level supports, more than one set of them, and supports with a profile are not built. One support cannot be left out.
6. Other panel materials, and leaving out the frame or mullions, wait on OPO, library issue 140.
7. A frame with its own profile, and a mitre where two meet (wait on OPO, library issue 140).
8. Only the covered part extends (waits on OPO, no open issue), and a sloped top (opo issue 67).
9. A picture and a tree of the parts in the style window. Not built.
10. The right-click menu of objects: Rhino gives a plug-in no entry there, so the commands are on the toolbar and the menu.

Lines: not counted again since supports, empty cells and grids in a cell were added.
