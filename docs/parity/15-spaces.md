# Spaces: everything VisualARQ does

Read from VisualARQ's public help on 15 December 2026 and compared with our code and tests. Only lines that say
"tried" were tried by hand, in VisualARQ 3.2. Where the help gives no starting value, the line says "to try in VisualARQ".

Status: **done** (with the command and the test that shows it), **differs** (how), **missing**, **waits on OPO**,
**unsure** (why). "Not in description" means that `docs/behaviour` leaves it out too.

Our description: `docs/behaviour/16-spaces.md`. Core: `space.rs`, `room.rs`, `space_room.rs`, `area.rs`. Tests: `spaces.rs`, `rooms.rs`,
`SpaceTests.cs`, `SpaceStyleTests.cs`, `SpaceViewTests.cs`, `SpaceSharingTests.cs`, `SpatialElementTests.cs`. OPO has no space object yet
(library issue 141); Curva Lite keeps its own record meanwhile, so nothing on this list waits for it but IFC.

## Commands and buttons

Curva Lite has toolbars and a menu since commit f07e087. Buttons and entries exist for what Curva Lite has.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Command to make spaces | **done** | `Space`. `ItFillsTheRoomAroundTheClick` |
| Button Space on the Documentation toolbar, left click: from a point | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| The same button, right click: Space Styles | **done** | `ToolbarTests.TheRightClickIsForStylesAndTheTooltipNamesBothClicks` |
| Toolbar Spaces of its own: Space, Space Styles, From Curve, From Surface, Element Set, Element Unset | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Menu Space: Space (From Point), From Curve, From Planar Surface, Element set, Element unset, Space Styles | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Command for space styles | **done** | `SpaceStyles`. `EveryValueOfAStyleCanBeChangedInItsWindow` |
| Command to give a space another outline | **done** | `SpaceSetOutline`. `AnotherOutlineKeepsEverythingElse` |
| Command to make any object close off rooms | **done** | `SpatialElementSet`. `ALineASurfaceAMeshAndABlockDoTheSame` |
| Command to turn that off again | **done** | `SpatialElementUnset`. `ARailingOfCurvaLiteCanCloseARoomButOneWallIsNoChoice` |

## Ways of making it

### 1. From a point in a room

Steps in VisualARQ:

1. Start the command.
2. Click inside a room.
3. The insert window opens: type the name, choose the area type (Usable or Built) and the style. Click OK.
4. Click in the next room, and so on. Right click, Enter or Esc ends.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Click inside a room; everything that is closed off around it is filled | **done** | Prompt "Point in a room". `ItFillsTheRoomAroundTheClick` |
| The window for name, area type and style comes after each click, with OK | **differs** | The name is asked after each click now (`SpaceCommand.AskName`; Enter keeps the last name). Area type and style are still in our panel, open from the start and changeable between clicks. No OK |
| Click more rooms in one command | **done** | `OneCommandFillsSeveralRoomsAndEscKeepsThem` |
| A hatch and a label with the name and the values | **done** | `SpacesLookRight` |
| The room is closed off by walls, curtain walls, columns and objects that were set to do so | **done** | `CurtainWallsAndColumnsCloseARoomAndAColumnInItIsLeftOut`, `ASolidClosesARoomAlsoWithADoorInIt` |
| These can start at different heights, on one floor | **done** | `only_what_is_on_the_same_floor_counts` |
| A room that is not closed still gives a space, with 0 as its values | **done** | `ARoomThatIsNotClosedGivesASpaceWithoutAHatch` |
| The outline of the room shows while you move the cursor | **differs** | VisualARQ showed none while the cursor moved (tried, not with the real mouse: to confirm). Ours keeps its outline, as it helps. `ItStaysFlatAndItsPreviewShowsTheRoom` |

### 2. From curves

Steps in VisualARQ:

1. Click the button From Curve, or the menu.
2. Select a closed flat curve.
3. The insert window opens: name, area type, style. Click OK.
4. Pick the next one, or right click to end.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| The button From Curve | **done** | `ToolbarTests.AButtonMakesItsObjectFromWhatIsPicked` |
| The option to do it | **done** | Option `FromCurves` of `Space`, with its own button. `EachClosedFlatCurveGivesOneAndTheRestIsSkipped` |
| One curve at a time, each with its own name | **done** | Now true: each curve picked one at a time gets its name before it is made (`ObjectsFromAreas.RunOneSpace`). Curves selected before the command are ignored, as in VisualARQ. `EachClosedFlatCurveGivesOneAndTheRestIsSkipped` |
| A space with a hole, from one curve in another | **differs** | VisualARQ takes one curve and gives one space without a hole (tried). Ours: one space for each curve |

### 3. From flat surfaces

Steps in VisualARQ: the same as way 2, with the button From Planar Surface and a flat surface.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| The button From Planar Surface | **done** | `ToolbarTests.AButtonMakesItsObjectFromWhatIsPicked` |
| The option to do it | **done** | Option `FromSurfaces` of `Space`, with its own button. `ASurfaceGivesOneWithItsHoles` |
| Holes in the surface are holes in the space | **done** | `ASurfaceGivesOneWithItsHoles`. Tried once |

## Command-line options and starting values

| VisualARQ | Status | Curva Lite |
|---|---|---|
| FromCurves, FromSurfaces | **done** | With its own button. |
| Start area type | **done** | Usable. VisualARQ 3.2 the same each time, as tried |
| Start style | **done** | A new file starts with `Default`, as VisualARQ does; a file made before keeps its `Room` (`crates/curvalite-core/src/space.rs`, `old_files.rs`) |
| Start height: that of its level, 3 m with one level or none | **done** | `TheHeightIsThatOfItsLevelOrThreeMetres` |
| Start name | **differs** | Ours: empty (`space.rs`, `name: String::new()`). VisualARQ 3.2, as tried: `New space`, each time |

## The insert dialog

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with name, area type and style | **done** | `Space` shows these and all other settings. `ThePanelTheWindowOfStylesAndThePreviewLookRight` |
| OK makes the space; Cancel leaves it out | **differs** | Ours has no OK: the click makes it |
| The settings you used last are there the next time | **done** | Until the file closes. `InsertWindowTests.TheValuesStayForTheNextObjectOfThatKind` |

## Settings in the properties panel

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One page for spaces in Rhino's Properties panel, for one or several at once | **done** | `ThePanelChangesThemAndShowsTheirSizes` |
| Name, shown in the label | **done** | `Name`. `TheLabelHasTheValuesOfTheSpaceAndKeepsWhatItDoesNotKnow` |
| Description | **done** | `Description` |
| Style, from the list of the file | **done** | `Style`. `styles_change_how_spaces_look` |
| Tag | **done** | `Tag`. The help does not list it for spaces |
| Area type, shown only: to change it you make a new space | **done** | `Area type`. `ThePanelChangesThemAndShowsTheirSizes` |
| Area, volume and perimeter, shown | **done** | `ThePanelChangesThemAndShowsTheirSizes` |
| Height: by level, or its own | **done** | Empty means by level. `a_space_can_go_up_to_the_next_level_again` |
| Plan visibility and isocurves | **done** | VisualARQ has no page for either (tried). Nothing to build |
| Link to levels, on or off | **done** | `Link to level`. `ASpaceGoesAlongWithItsLevel` |
| Link to guides, on or off | **done** | A style of guides has `Holds spaces`, on at the start; a space with an outline of its own goes along with a guide, and can be let go as every object can (`a_space_with_its_own_outline_on_a_guide_moves_with_it_unless_the_style_or_the_user_lets_it_go`). A space that is the room around a point follows its walls |
| Parameters: your own fields, such as a floor finish or a cost, by object, by style or for the file, also in the label | **done** (`FieldTests.ASpaceLabelShowsAFieldOfTheFileAndTheOwnValueOfTheSpace`, `field_kinds.rs`) | In the description under Later |
| IFC export, as IfcSpace | **unsure** | Library issue 141 is closed upstream on GitHub, so this is not a plain wait on OPO. Check the pinned engine (opo-rs rev f730a50 has IfcSpace in `crates/opo-source/src/ifc_uml.rs`) and `agents/new-opo` (not in this worktree). Curva Lite has no IfcSpace export. The open OPO issue for the space object itself is 407. `docs/behaviour/33` |

## Style settings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with all styles of this kind | **done** | `SpaceStyles`. `AFileStartsWithTwoStyles`, `EveryValueOfAStyleCanBeChangedInItsWindow` |
| New style | **done** | Adds one at once, as VisualARQ does. `StylesAreMadeRenamedAndDeleted` in `SpaceStyleTests.cs` |
| Duplicate, rename, and delete when nothing uses it | **done** | The same test |
| A change to a style changes every space that has it | **done** | `styles_change_how_spaces_look` |
| New, duplicate, rename and delete also from a right-click menu and from tool buttons at the top | **done** | Right-click menu: `StyleTests.TheListOfEveryStylesWindowHasARightClickMenuWithNewDuplicateRenameAndDelete`. The buttons are at the top, above the list, in the one window that every kind uses: `CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle` |
| A picture of the style in plan or 3D | **differs** | The window draws the style on an example, in plan and in 3D, from the shape that the core makes, as the insert window does: `CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle`. It does not turn, zoom or let parts be clicked |
| Attributes: layer and visibility | **done** | Layer, visibility, colours, line type and print width are in the style window and follow the style. `AttributeTests` (`EveryKindOfObjectFollowsItsStyle`, `EveryChoiceInTheWindowCanBeMade`) |
| Attributes: text font, text height, alignment, and the Rhino annotation style | **done** | Ours has `Text height` only. The space style names a Rhino annotation style and takes its font and letter height (`spaces.rs a_space_style_can_name_a_rhino_annotation_style_and_one_without_keeps_the_older_version`). Alignment is not in ours. Not in description |
| Attributes: model scale of the text | **done** | Same as tags: each space has its own `scale`, 1 by default, and its text is `text_height * scale`. Older files keep 1. `spaces.rs another_unit_makes_it_larger`. To check in VisualARQ: the help does not say it |
| Attributes: display colour, line type and scale, print colour, print width | **done** | Layer, visibility, colours, line type and print width are in the style window and follow the style. `AttributeTests` (`EveryKindOfObjectFollowsItsStyle`, `EveryChoiceInTheWindowCanBeMade`) |
| Attributes: hatch pattern, its turn, scale and colour | **done** | `Hatch`, `Hatch scale`, `Hatch turn`, `Hatch colour`. `EveryValueOfAStyleCanBeChangedInItsWindow` |
| General: show the outline in plan view | **done** | `Outline in plan`. `AFloorPlanShowsOnlyTheSpacesOfItsLevelAndTheOutlineWhereTheStyleSays` |
| General: show the outline in 3D views | **done** | `Outline in other views`. The same test |
| Label: show a border | **done** | `Border around label`. `EveryValueOfAStyleCanBeChangedInItsWindow` |
| Label: show the hatch below the label | **done** | `Hatch below label`. The same test |
| Label contents: text with values in it, such as `%<area>%`, name, perimeter, height, volume | **done** | `Label`. `TheLabelHasTheValuesOfTheSpaceAndKeepsWhatItDoesNotKnow` |
| Label contents: your own parameters of the object or the style | **done** (`FieldTests.ASpaceLabelShowsAFieldOfTheFileAndTheOwnValueOfTheSpace`) | Needs parameters. Not in description |
| Decimals in the label follow the display precision of the document | **done** | `NumbersHaveAsManyDecimalsAsTheModelShows` |
| Type the label on several lines in a large box | **done** | A large box, a line for each line typed; the style keeps a sign for each new line (`ValueRows.AddText(lines: true)`, not run in Rhino yet) |
| Start values: hatch, outline and label of a new style | **done** | `Default`: crossing lines (`Grid`) turned 45 degrees, scale 0.5 (VisualARQ: 500 in millimetres), outline in plan and elsewhere, border, five lines: name, area, perimeter, height, volume (`styles_change_how_spaces_look`, `a_new_space_has_the_settings_it_was_given`) |

## Control points and arrows

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A point in the room. Dragging it into another room fills that one | **done** | `TheTwoControlPointsChangeTheRoomAndTheLabel` |
| A point on the label, which moves only the label | **done** | `TheTwoControlPointsChangeTheRoomAndTheLabel` |
| A space from a curve or surface has the points of its outline instead | **done** | `a_space_from_an_outline_has_its_corners` |
| Outline points on curved edges work as the curve's own points | **differs** | Ours has a curve as short straight pieces, with points only at real corners. Not in description |
| They show as Rhino's control points do, with F10 | **differs** | Ours show when one space alone is selected; F10 does nothing. Not in description |

## Edits and other commands

### Set another outline

Steps in VisualARQ: run Space Set Contour; select the space; click a point in another room, or choose From Curve or From Planar
Surface and pick one. The settings stay.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A point in another room | **done** | `SpaceSetOutline`. `AnotherOutlineKeepsEverythingElse` |
| From a curve | **done** | Option `FromCurve`. The same test |
| From a flat surface | **done** | Option `FromSurface`. The same test |

### Moving and updating

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Drag the hatch or the label into another room: the space takes that room | **done** | `MovingOrCopyingItToAnotherRoomFillsThatRoom` |
| After changes to walls, update the spaces by a command | **done** | `UpdateSpaces`. `ItFollowsWallsOnlyWhenItIsUpdated` |
| Update also from a button, and with the same command as all other objects | **done** | Now true: `Update` (`UpdateCommand.cs`, `_Update` in `CurvaLite.rui`) updates spaces with everything else. `UpdateSpaces` also has its own button (`toolbar.json`, `update-spaces`) |

### Spatial elements

Steps in VisualARQ: run Element set (or Element unset); select the objects; Enter. Spaces next to them change at once.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Any geometry can close off rooms | **done** | Curves, surfaces, solids, meshes and blocks. `ALineASurfaceAMeshAndABlockDoTheSame` |
| Spaces next to them change at once | **done** | `ASolidClosesARoomAlsoWithADoorInIt` |
| Unset | **done** | `SpatialElementUnset` |
| Spaces from curves and surfaces are not changed by them | **done** | The command leaves out spaces with their own outline. No test of its own |
| It stays set when the object is copied or saved | **done** | `ItStaysSetWhenItIsCopiedSavedAndInAnotherUnit` |
| Buttons Element Set and Element Unset | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |

### Others

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Open the properties: button or menu, then pick the object | **done** | `ObjectProperties` opens Rhino's Properties panel. `PropertiesTests.WithoutASelectionTheCommandsAskForAnObject` |
| Open the properties: double-click the object | **done** | Opens Rhino's Properties panel. `PropertiesTests.ADoubleClickShowsTheProperties` |
| Open the properties: long right-click, Space > Properties | **differs** | Rhino closes its right-click menu for objects to plug-ins, so there is none to add to. The same is reached with the double-click (Properties panel), Alt, Shift or Ctrl with a double-click (style), the toolbar buttons Object properties and Style properties, the `Sel...` commands, and the Properties panel pages. |
| Open its style: button or menu, then pick the object | **done** | `StyleProperties`. `PropertiesTests.AScriptHearsWhatIsSelectedAndItsStyle` |
| Open its style: Alt, Shift or Ctrl with a double-click | **done** | `PropertiesTests.Styled` |
| Open its style: long right-click, Space > Style Properties | **differs** | Rhino closes its right-click menu for objects to plug-ins, so there is none to add to. The same is reached with the double-click (Properties panel), Alt, Shift or Ctrl with a double-click (style), the toolbar buttons Object properties and Style properties, the `Sel...` commands, and the Properties panel pages. |
| Short cuts in the right-click menu and the `More...` button: delete, duplicate, isolate, hide, lock, control points on, flip, select, update, style, properties | **differs** | The `More…` button of the Properties page has them all (`MoreMenu.Commands`, `UI/MoreMenu.cs`). The right-click menu does not: Rhino closes its right-click menu for objects to plug-ins, so there is none to add to. The same is reached with the double-click (Properties panel), Alt, Shift or Ctrl with a double-click (style), the toolbar buttons Object properties and Style properties, the `Sel...` commands, and the Properties panel pages. |
| Select all of this kind, button and menu. Skips hidden and locked ones and those in blocks | **done** | `SelSpaces`. `SelectionTests.SelSpacesSelectsOnlySpaces` |
| Move, rotate, copy, mirror, undo as any Rhino object | **done** | `MovingARoomWithItsSpace`, `RotatingARoomWithItsSpace`, `MirroringARoomWithItsSpace` |

## With other objects

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Doors, windows and openings do not open a room | **done** | `doors_and_openings_do_not_open_a_room`. Tried with a door |
| A column or a ring of walls inside the room is left out of its area | **done** | `what_stands_in_a_room_is_left_out_of_its_area`. Tried: left out of the usable area, and a column stays in the built area |
| Usable area: without the walls around it | **done** | `four_walls_make_a_room` |
| Built area: up to the outer side of the plan | **done** | `TheBuiltAreaGoesUpToTheOuterSideOfTheWalls` |
| Spaces in tables, as a room list | **done** | `TableTests.cs`, see `17-tables.md` |
| Tags on spaces | **unsure** | See `16-tags.md`. That file does not mention spaces. Spaces have their own `Tag` field (see the Settings table above) |

## In plans, sections and drawings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A plan of its level shows hatch and label | **done** | `AFloorPlanShowsOnlyTheSpacesOfItsLevelAndTheOutlineWhereTheStyleSays` |
| Plan drawings | **done** | `APlanDrawingShowsTheHatchAndTheLabelOfItsLevel`, `APlanOfAPartTrimsTheHatchAndLeavesOutALabelOutsideIt` |
| Sections and section drawings | **unsure** | Ours leaves spaces out: `ASectionDoesNotShowSpaces` (`SpaceViewTests.cs`). The help does not say: to try in VisualARQ |
| A file opens without the plug-in, as blocks | **done** | `WithoutCurvaLiteASpaceIsAnOrdinaryBlock` |

## Missing, in order of importance for an architect

1. Your own fields for rooms, such as the floor finish, shown in the label and in tables.
2. A window after each click, so that each room gets its name at once.
3. Font, alignment and scale of the label text.
4. One space at a time from curves and surfaces, each with its own name.
5. The right-click menu to reach the settings, and selecting all spaces.
6. One Update command for all objects.
7. Layer, colours and line types per style.
8. A picture of the style in its window.
9. Rooms in IFC (waits on OPO, library issue 141).

Counts: not recounted here. The verdicts of each waiting line against the newest OPO are in docs/parity/opo-verdicts/ (22 Dec 2026).
