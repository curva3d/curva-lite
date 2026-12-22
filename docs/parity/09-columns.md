# Columns: everything VisualARQ does

Read from VisualARQ's public help on 15 December 2026 and compared with our code and tests. Only lines that say
"as tried" were tried by hand, in VisualARQ 3.2. Where the help gives no starting value, the line says "to try in VisualARQ".

Status: **done** (with the command and the test that shows it), **differs** (how), **missing**, **waits on OPO**,
**unsure** (why). "Not in description" means that `docs/behaviour` leaves it out too.

Our description: `docs/behaviour/10-columns-and-beams.md`. Core: `member.rs`, `profile.rs`. Tests: `members.rs`, `MemberTests.cs`,
`MemberViewTests.cs`, `MemberSharingTests.cs`, `ColumnCoverTests.cs`.

## Commands and buttons

Curva Lite has toolbars and a menu since commit f07e087. Buttons and entries exist for what Curva Lite has.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Command to place a column | **done** | `Column`. `AColumnStandsAtAPointOnItsOwnLayer` |
| Button Column on the Objects toolbar, left click | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| The same button, right click: Column Styles | **done** | `ToolbarTests.TheRightClickIsForStylesAndTheTooltipNamesBothClicks` |
| Toolbar Columns of its own: Column, Column Styles, Extend, Unextend | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot`; Extend and Unextend share one button, as Wall does |
| Menu Column: Column, Extend, Unextend, Column Styles | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Command and button Extend | **done** (`ColumnExtend`, `ReachTests.AColumnReachesASlabAndLetsGo`) | In the description under Later |
| Command option and button Unextend | **done** (`ColumnUnextend`, `ReachTests`) | Not in description |
| Command for column styles | **done** | `ColumnStyles`. `StylesOfColumnsAreMadeAndChangedInTheirWindow` |
| Profile from Curve: button on the Tools toolbar, left click, and menu Profile > From Curve | **done** | `ProfileFromCurve`, `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Profile Manager: the same button, right click, and menu Profile > Profile Manager | **differs** | `Profiles`: a button and a menu entry of its own, not a right click |

## Ways of making it

### 1. Place it with two clicks

Steps in VisualARQ:

1. Start the command. The insert panel opens. Pick the style and the other settings.
2. Click the insertion point.
3. Turn the column with the cursor. Click again when it is right.
4. Carry on with the next column. Enter or Esc ends.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Pick style and settings first, and change them between columns | **done** | `Column` opens the panel. `ItWorksWithThePanelOpen`, `ThePanelAndTheWindowLookRight` |
| Click the insertion point | **done** | Prompt "Place of column". `AColumnStandsAtAPointOnItsOwnLayer` |
| Turn it with the cursor, click again | **done** | Prompt "Direction of column". `TheSecondClickTurnsAColumnAndTheCommandGoesOn` |
| Leave it straight without a second click | **done** | Enter at the second prompt. The help does not say whether VisualARQ has this |
| Keep placing until Enter or Esc | **done** | `TheSecondClickTurnsAColumnAndTheCommandGoesOn` |
| Live preview of the column at the cursor and while turning | **done** | `TheSecondClickTurnsAColumnAndTheCommandGoesOn` checks the result; `ThePanelAndTheWindowLookRight` the picture |
| It stands on the construction plane | **done** | `AColumnStandsAtTheHeightOfTheConstructionPlane`. The help does not say so: to try in VisualARQ |
| It can stand in a wall or outside one | **done** | The same click. `AFloorPlanLeavesOutTheLinesOfAWallInAColumn` |

### 2. With a profile of your own

Steps in VisualARQ:

1. Draw a flat closed curve.
2. Run Profile from Curve, pick the curve, type a name. The profile joins the end of the list.
3. In Column Styles, make or change a style and pick that profile.
4. Place the column as in way 1. The profile keeps the size it was drawn at.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Column with a profile of your own | **done** | Columns take an outline of their own: `OwnProfileTests.AColumnStyleWithAnOwnProfileMakesColumnsOfThatShapeAndBeamsToo`, and Rust `own_profile.rs: a_column_from_an_own_profile_has_the_volume_of_the_outline_times_its_height`. The old wait cited library issue 149, which is closed upstream on GitHub: check the pinned engine (opo-rs rev f730a50 in the workspace Cargo.toml) and agents/new-opo. `docs/behaviour/34` is older than this |

### 3. From your own blocks

Steps in VisualARQ:

1. Draw the column in 3D, and its plan symbol in 2D. Make a Rhino block of each.
2. In Column Styles, use the last page of the New Style wizard, or the Blocks tab of an existing style.
3. Tick the model view, the plan view or both, and pick a block for each. The boxes only work when the file has a block.
4. Place the column as in way 1.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A style with a 3D block and a 2D block | **done** | In the description under Later |
| Only a 3D block: the plan shows the real cut of it | **unsure** | The block stands in the model as it is, so a plan cuts it as any block. Not tried in a plan for a column. `docs/behaviour/34` |
| Only a 2D block: the 3D view uses the normal column | **unsure** | A style with a block for plans only keeps the normal column in 3D (`BlockSource`, `PlanBlocks`). Not tried for a column. `docs/behaviour/34` |

### 4. From a Grasshopper definition

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A style made by Grasshopper, with an insertion point picked from its inputs | **differs** | Origin of the file only. The Insert point drop-down in `GhWizard.cs` (around line 295) is disabled and holds None only. `docs/parity/20-grasshopper-styles.md` |

## Command-line options and starting values

The help names no options for this command. It says that all settings are in the insert panel.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Start style | **unsure** | Ours: Concrete 300 x 300 mm. VisualARQ: to try in VisualARQ |
| Start height: from the style | **done** | Ours: 3 m by style. VisualARQ 3.2, as tried: 2700 mm by style. `a_column_and_a_beam_start_as_described` |
| Start alignment | **done** | Middle centre, as tried in VisualARQ 3.2 |
| Start offset, rotation, mirrored | **done** | 0, 0, No. VisualARQ 3.2 the same, as tried |
| Start load bearing | **done** | Yes, as tried in VisualARQ 3.2 |
| Start insert mark | **done** | A new column starts with the triangle; a record without the setting reads as none. `InsertMarkTests.AColumnStartsWithTheTriangleAndTheSettingIsInItsPanelButNotInThatOfABeam` |
| Extend, option Direction: Top or Bottom | **done** | The direction prompt in `ExtendCommand.cs` offers Top, Bottom and Unextend, and Enter gives Top (tried). Core test `extending_down_reaches_the_top_of_a_slab_below` |
| Extend, option Unextend | **done** | The same prompt in `ExtendCommand.cs` offers Unextend; `ColumnUnextendCommand` starts with it. `unextend_lets_go_of_all_or_of_the_ones_named` |
| Unextend, option All, for all boundary objects | **done** | `ExtendCommand`, option All; core test `unextend_lets_go_of_all_or_of_the_ones_named` |

## The insert dialog

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A panel opens when the command starts and closes when it ends | **done** | `Column`. `ItWorksWithThePanelOpen` |
| It shows every setting of the object | **differs** | Only the settings marked done below. Sizes of the finished object are empty in it |
| Each setting is also an option on the command line, such as `Height=3` | **done** | `SeveralOptionsWorkTogetherAndBetweenPoints`, `AnOptionWithoutAValueStillAsks` |
| The panel can be docked | **done** | `InsertWindowTests.ThePanelTakesTheSettingsWhenItIsOpen` |
| Groups that fold open and shut: General, Display, Geometry, Location | **done** | `InsertWindowTests.TheSettingsAreInFourGroupsInTheSameOrder`, `AFoldedGroupStaysFoldedInTheNextWindow` |
| A picture of the chosen style, in plan and in 3D, which folds away | **done** | `InsertWindowTests.EveryKindHasAPictureThatLeavesTheModelAlone`, `AFoldedPictureIsNotWorkedOut` |
| The settings you used last are there the next time | **done** | Until the file closes. `InsertWindowTests.TheValuesStayForTheNextObjectOfThatKind` |

## Settings in the properties panel

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One page for columns in Rhino's Properties panel, for one or several columns at once | **done** | `ThePanelChangesThemAndShowsTheirSizes` |
| Name | **done** | `Name`. `EveryWallSettingCanBeChanged` shows the shared text field |
| Description | **done** | `Description`, the same field |
| Style, from the list of the file | **done** | `Style`. `StylesOfColumnsAreMadeAndChangedInTheirWindow` |
| Tag | **done** | `Tag`. Shown by tags: `TagTests.cs` |
| Load bearing | **done** | `Load bearing`. `ThePanelChangesThemAndShowsTheirSizes` |
| Volume, shown | **done** | `ThePanelChangesThemAndShowsTheirSizes` |
| Height: of the style, or its own | **done** | Empty means from the style. `one_object_can_have_its_own_size` |
| Profile: choose from the sizes kept in the style | **done** | `MemberSizeTests.TheWindowAddsChangesAndDeletesASize`, `ABeamIsPlacedWithAChosenSize`. A size that is deleted leaves `Other` with its numbers |
| Profile > Other: type your own sizes | **done** | Width, Depth, Web thickness, Flange thickness and Wall thickness are all typed fields in `SettingField.cs` (around line 700). `MemberSizeTests` checks that web thickness shows and wall thickness does not for a kind that lacks it. The old line was out of date |
| Insertion point: pick a new one with the Point icon | **done** | Button Location… in the panel, command `ColumnSetPoint`, also a button and a menu entry. `SetPointTests.AColumnStandsOnAPickedPointInOneStep` |
| Insertion point: its coordinates | **done** | X, Y and Z in one box; typing moves the column. Whether Z moves the whole column is to confirm: ours moves it by its point. `SetPointTests.ThePanelOfAColumnShowsItsInsertionPointAndMovesItWhenTyped` |
| Insert mark in plan: none, triangle, axes or circle | **done** | Red, about 14 pixels, in views that look straight down only. `InsertMarkTests`, and a picture of the view: `InsertMarkPictureTests`. Not in plan drawings or when printed: the description is not clear |
| Alignment: nine places of the profile | **done** | `TheAlignmentSaysWhichPlaceOfTheProfileIsOnThePointOrLine`, `the_nine_alignments_put_their_place_on_the_line` |
| Alignment offset, two distances | **done** | `Horizontal offset`, `Vertical offset`. `ThePanelChangesThemAndShowsTheirSizes` |
| Rotation around the insertion point | **done** | `ThePanelChangesThemAndShowsTheirSizes` |
| Mirrored | **done** | `mirrored_turns_the_profile_in_its_place` |
| Isocurve density | **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object | Not in description |
| Show isocurves, on or off | **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object | Not in description |
| Plan visibility: hidden, projection, or projection with what is overhead | **done** | `PlanVisibilityTests`. Starts as projection |
| Link to guides, on or off | **done** | `ConstraintsPage.cs` has a three-state box named Link to guides, in the Constraints page of Rhino's Properties panel (the help calls it a Guides page). Its undo names are `Follow guides` and `Let go from guides`. `a_beam_moves_or_is_stretched_and_a_column_moves`, `WhatWasLetGoStays` |
| Link to levels, on or off. The level must allow it as well | **done** | `Link to level`. `TheyGoAlongWithTheirLevel`, `levels_take_columns_and_beams_along` |
| Section attributes of one object: fill and outline where it is cut | **unsure** | Rhino's own page can be there for our blocks; no test sets it |
| Parameters: your own fields, by object, by style or for the whole file, shown in tags, spaces and tables | **done** (`field_kinds.rs`; style tab: `AttributeTests.AStyleOfEveryKindHasOwnFieldsAndItsObjectsShowTheValueAndCanHaveAnotherOne`) | Not in description |
| IFC export, as the right IFC type by itself | **done** | Written with its class, name, description, tag and storey (`ifc.rs: every_kind_that_stands_on_its_own_is_written_with_its_class_name_and_tag`). Own fields and added solids are not in the file, as the writer takes none; the message says so. |

## Style settings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with all styles of this kind | **done** | `ColumnStyles`. `StylesOfColumnsAreMadeAndChangedInTheirWindow` |
| New style | **differs** | New copies the first style at once. VisualARQ has a wizard: name, profile, standard size, coating, blocks. Not in description |
| Duplicate a style | **done** | Button Duplicate. `TheWindowMakesRenamesChangesAndDeletesStyles` |
| Delete a style, only when nothing uses it | **done** | Button Delete, which says why not. `AnImpossibleSizeOfABeamStyleIsRefusedWithAMessage` |
| Rename a style | **done** | Type in Name. `TheWindowMakesRenamesChangesAndDeletesStyles` |
| A change to a style changes every object that has it | **done** | OK makes one undo step. `ChangingAStyleChangesItsWallsInOneStep` |
| New, duplicate, rename and delete also from a right-click menu and from tool buttons at the top | **done** | Right-click menu: `StyleTests.TheListOfEveryStylesWindowHasARightClickMenuWithNewDuplicateRenameAndDelete`. The buttons are at the top, above the list, in the one window that every kind uses: `CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle` |
| A picture of the style in plan or 3D, which you can turn, zoom and click parts in | **differs** | The window draws the style on an example, in plan and in 3D, from the shape that the core makes, as the insert window does: `CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle`. It does not turn, zoom or let parts be clicked |
| Parts of a style in a tree, with arrows to move them up and down | **missing** | One page of values. Not in description |
| Style made from a Grasshopper definition, with a wizard of 4 steps, and editing it again | **done** | `GrasshopperStyle`. `docs/parity/20-grasshopper-styles.md` |
| Parameters tab: your own fields, with values by style | **done** | `AttributeTests.AStyleOfEveryKindHasOwnFieldsAndItsObjectsShowTheValueAndCanHaveAnotherOne` |
| Attributes by style and by part: layer and visibility | **done** | `AttributeTests.EveryKindOfObjectFollowsItsStyle`, `ALayerOfAWallHasItsOwnLayerColourAndMaterial` |
| Attributes: render material | **differs** | A style has a material by name, kept as data. It does not change how the column renders |
| Attributes: display colour, line type and scale, print colour, print width | **done** | The tab Attributes of the style window. `AttributeTests.TheChoicesOfThePrintWidthAndTheLineType` |
| Attributes: section style, the fill and outline where it is cut | **done** | `AttributeTests.AWallWithLooksIsCutAsOneFace` and the section row of the tab |
| Each attribute can come from the object, its parent, the layer or the projection | **done** | The tab says for each attribute where it comes from. `AttributeTests.AnObjectGivesItsOwnLooksToPartsThatAreByObject` |
| Profile: rectangle, circle, I section, rectangular and round tube | **done** | `every_kind_of_profile_has_its_size`, `EveryKindOfProfileGivesOneGoodSolid` |
| Profile: library of the main European and North American steel sections | **done** | Core `steel_sections` and the Profile choice of the style window. `MemberSizeTests` |
| Profile: other shapes of VisualARQ's list | **unsure** | The help does not list them: to try in VisualARQ. Ours has no channel or angle for columns |
| Profile: one of your own, at the end of the list | **done** | See way 2. Column styles offer the profiles in the window: `OwnProfileTests.TheWindowOfColumnStylesOffersTheProfilesAndTakesTheirSize`. The old wait is out of date |
| Height by style | **done** | `StylesOfColumnsAreMadeAndChangedInTheirWindow` |
| Several sizes in one style, to choose from when placing | **done** | `MemberSizeTests.TheWindowAddsChangesAndDeletesASize`, `ABeamIsPlacedWithAChosenSize` |
| Coating: add it or delete it at any time | **done** | `CoatingTests.ACoatingIsOffAtFirstAndSwitchedOnItGrowsTheColumnBy20MillimetresAllRound`. Off in all styles at first |
| Coating: thickness | **done** | `CoatingTests.AThicknessOfItsOwnChangesTheRing`. Starts at 20 mm, on all sides and over the whole height. Rectangles and circles exact; other profiles of straight sides are pushed out at the corners; a profile that cannot take it is refused with a message |
| Blocks tab: pick the 3D and the 2D block | **done** | In the description under Later |
| An impossible size is refused with a message | **done** | `impossible_sizes_are_refused_with_the_reason` |

## Control points and arrows

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One point at the base, at the alignment place, moves the column | **done** | `AColumnHasAPointAndAnArrowForItsHeight` |
| One arrow at the top changes the height | **done** | `AColumnHasAPointAndAnArrowForItsHeight` |
| They show as Rhino's control points do, with F10 | **differs** | Ours show for one selected object, and for several with `PointsOn`; F10 does nothing. Not in description |
| Points of several columns at once | **done** | `PointsOn` shows them and Shift picks points to move together. `ReachTests.TheControlPointsOfSeveralObjectsShowWithPointsOnAndMoveTogether`, `SetPointTests.PointsOnShowsThePointsOfSeveralObjectsOfEveryKind` |

## Edits and other commands

### Extend

Steps in VisualARQ:

1. Run Column: Extend. Select the columns, Enter.
2. Choose Top (upwards) or Bottom (downwards) on the command line.
3. Select the objects to reach: a surface, polysurface, wall, stair, slab or roof. Enter.

To undo it: run it again, choose Unextend, select the columns, then select the objects to let go or choose All, Enter.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Extend up to what is above, and take its shape | **unsure** | Slabs and level surfaces are reached (`ReachTests`). The sloped end cites OPO issue 55, which is closed upstream on GitHub (opo-format/opo-rs, "Linear members: cut ends, and mitred bends in a swept path"). Check the pinned engine (opo-rs rev f730a50 in the workspace Cargo.toml) and agents/new-opo before calling it a wait |
| Extend down to what is below | **done** | Core test `extending_down_reaches_the_top_of_a_slab_below` |
| Only the covered part of a column extends, the rest keeps its height (tried) | **waits on OPO** | Needs a step in OPO. No open issue: in `opo-missing-2.md` |
| The end follows by itself when the other object changes, at once (tried) | **done** | Core test `a_wall_goes_up_to_the_underside_of_a_slab_and_follows_it`; `ReachTests.AColumnReachesASlabAndLetsGo` |
| The link ends when the other object is deleted | **done** | Core test `deleting_the_slab_gives_back_the_own_height` |
| Unextend, with chosen objects or All (tried) | **done** | `unextend_lets_go_of_all_or_of_the_ones_named`; `ReachTests.AColumnReachesASlabAndLetsGo` |

### Profile from Curve

Steps in VisualARQ: pick one flat closed curve; type the profile name. A name that is taken: type another one, or replace
the old profile.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Make a profile from a curve | **done** | `OwnProfileTests.TheCommandMakesAProfileFromAFlatClosedCurveInOneUndoStep`; the volume: Rust `a_column_from_an_own_profile_has_the_volume_of_the_outline_times_its_height` |
| A taken name asks: change it or replace | **partly** | It asks whether to replace; a script answer: **not tested** |
| Works for columns, beams, doors, windows, openings, railing parts and curtain wall parts | **differs**: columns and beams only | OPO's objects for doors, windows, railing parts and mullions take only their fixed kinds of profile, so they cannot take an outline. The command says so |

### Profile Manager

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with your own profiles, with a picture | **differs** | A list, as `docs/behaviour/24` says, with the number of corners and the size; no picture. `OwnProfileTests` |
| New profile in the window; it starts as a rectangle | **done** | A new profile starts as a rectangle of 300 x 300 mm. `OwnProfileTests.ANewProfileStartsAsARectangleAlsoWhenThereAreNoneAndWhenThereAreSome` |
| Duplicate a profile | **done** | The Duplicate button of the window, as for every style |
| Rename a profile | **done** | Rust `changing_a_profile_changes_the_styles_and_columns_that_use_it` |
| Change geometry: pick another closed curve | **done** | The button "Take the selected curve" of the window of `Profiles` |
| Extract curve: put the curve back in the model at a point you pick, to edit it | **done** | `ProfileExtract` (button and menu entry). The lower left corner of the curve goes on the point, in the construction plane. `OwnProfileTests.TheCurveOfAProfileIsPutBackInTheModelAtAPointAndMakesTheSameProfileAgain` |
| Types: tick for which kinds and parts the profile is offered (beam; column; railing rail, post, baluster; door; window; curtain wall frame, mullion, support) | **waits on OPO** | OPO draws the frames and parts of doors, windows and railings only from its own kinds of profile. No open issue: in `opo-missing-2.md` |
| Delete, only when nothing uses it | **done** | `OwnProfileTests.AProfileThatAStyleUsesCannotBeDeleted` |

### Others

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Open the properties: button or menu, then pick the object | **done** | `ObjectProperties` opens Rhino's Properties panel. `PropertiesTests.WithoutASelectionTheCommandsAskForAnObject` |
| Open the properties: double-click the object | **done** | Opens Rhino's Properties panel. `PropertiesTests.ADoubleClickShowsTheProperties` |
| Open the properties: long right-click, Column > Properties | **differs** | Rhino gives a plug-in no entry in its own right-click menu of objects, as far as we found. The commands `Properties` and `StyleProperties` are on the toolbar and the menu |
| Open its style: button or menu, then pick the object | **done** | `StyleProperties`. `PropertiesTests.AScriptHearsWhatIsSelectedAndItsStyle` |
| Open its style: Alt, Shift or Ctrl with a double-click | **done** | `PropertiesTests.Styled` |
| Open its style: long right-click, Column > Style Properties | **differs** | As above: `StyleProperties` on the toolbar and the menu |
| Short cuts in the right-click menu and the `More...` button: delete, duplicate, isolate, hide, lock, control points on, flip, select, update, style, properties | **differs** | As above. Delete, duplicate, hide, lock and select are Rhino's own; `Update`, `Flip`, `Properties` and `StyleProperties` are on the toolbar and the menu |
| Select all of this kind, button and menu. Skips hidden and locked ones and those in blocks | **done** | `SelColumns`. `SelectionTests.SelColumnsSelectsOnlyColumns`; skipping hidden and locked ones is not tested |
| Move, rotate, copy, mirror, undo as any Rhino object | **done** | `MovingColumnsAndBeams`, `RotatingColumnsAndBeams`, `MirroringColumnsAndBeams`, `moving_turning_and_mirroring_keep_the_shape` |
| Add, subtract and extract solids | **done** | `SolidKindsTests.AColumnTakesAndGivesBackSolids` |
| Add and remove interferences | **done** | same code as walls: `SolidsTests`; not tried on this kind in Rhino |

## With other objects

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A column in a wall cuts the wall's lines in plan | **done** | `AFloorPlanLeavesOutTheLinesOfAWallInAColumn`, `ARoundColumnInAWallIsDrawnWhole` |
| The same in the 3D view: the lines between both show | **differs** | In 3D the wall is cut by the column (`cuts.rs`). No line is drawn where they meet, as both are solids of their own |
| Columns close off a room for spaces | **done** | `a_curtain_wall_and_columns_close_off_too` |

## In plans, sections and drawings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A cut column shows filled in a floor plan | **done** | `AFloorPlanLeavesOutTheLinesOfAWallInAColumn` |
| In plan drawings | **done** | `APlanDrawingShowsAColumnInAWallAndABeamAbove`, `APlanDrawingShowsTheInsideOfARoomBetweenColumns` |
| In sections and section drawings | **done** | `ASectionShowsColumnsAndBeams` |
| Insert mark, only in plan | **done** | `InsertMarkTests`; the conduit draws in floor plans only |
| Coating drawn as its own ring | **done** | `CoatingTests.InAPlanTheCoatingIsARingWithItsOwnSectionStyle`, `TheCoatingHasLooksOfItsOwnAndCanBeHidden`; an I profile: `AColumnOfIProfileTakesACoatingToo` |
| Coating of an own profile | **done** | `own_profile.rs: a_column_from_an_own_profile_takes_a_coating_around_its_outline`: the ring is 20 mm wider on each side and the column keeps its volume |
| Coating in a section drawing, with its own hatch | **done** | `CoatingTests.InASectionDrawingTheCoatingHasItsOwnHatchAndTheColumnHasNone` |
| A file opens without the plug-in, as blocks | **done** | `WithoutCurvaLiteTheyAreOrdinaryBlocks` |

## Still open

1. A picture of the style in the style window, which turns and zooms, and a tree of its parts (a large window of its own; not built).
2. Extend to a stair or a roof, and the sloped end that follows what is above (OPO issue 55 is closed upstream on GitHub: check the pinned engine and agents/new-opo; roofs are with another branch).
3. Only the covered part of a column extends (waits on OPO, no open issue).
4. Profiles of your own for doors, windows and railing parts (OPO takes no free outline; no open issue).
5. The right-click menu of objects: Rhino gives a plug-in no entry there, so the commands are on the toolbar and the menu.

Counts: not recounted here. The verdicts of each waiting line against the newest OPO are in docs/parity/opo-verdicts/ (22 Dec 2026).
