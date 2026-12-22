# Tables: everything VisualARQ does

Read from VisualARQ's public help on 15 December 2026 and compared with our code and tests. Only lines that say
"tried" were tried by hand, in VisualARQ 3.2. Where the help gives no starting value, the line says "to try in VisualARQ".

Status: **done** (with the command and the test that shows it), **differs** (how), **missing**, **waits on OPO**,
**unsure** (why). "Not in description" means that `docs/behaviour` leaves it out too.

Our description: `docs/behaviour/18-tables.md`. Core: `table.rs`, `table_rows.rs`, `table_export.rs`. Tests: `tables.rs`,
`TableTests.cs`, `TablePlacingTests.cs`.

## Commands and buttons

Curva Lite has toolbars and a menu since commit f07e087. The Tables panel has buttons of its own.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Command to open the Table Report panel | **done** | `Tables`. `TheCommandsAndStartingStylesAreThere` |
| Button Table Report on the Documentation toolbar, left click | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| The same button, right click: Table Styles | **done** | `ToolbarTests.TheRightClickIsForStylesAndTheTooltipNamesBothClicks` |
| Menu Table: Table, Table Report, Export, Table Styles | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Command to put a table in the model | **done** | `Table`. `ATableInTheModelIsMadeInOneStepAndKeepsWhatItShowedUntilUpdated` |
| Command to export a table | **done** | `TableExport`. `ExportWritesCsvForAPointOrACommaAndExcel` |
| Command for table styles | **done** | `TableStyles`. `TheTableStylesWindowChangesColumnsSortAndRows` |
| Update a placed table | **done** | `UpdateTables`. VisualARQ uses the one Update command for all: `docs/behaviour/24` |

## Ways of making it

### 1. Put a table in the model or on a layout

Steps in VisualARQ:

1. Start the command. The insert window opens.
2. Pick the table style.
3. Pick how objects are chosen: `Dynamic table` lists every object of the types in the style, also later ones. `Select objects individually` asks you to select them; it only lets you take the types of the style.
4. Click the place of the table.

The table also joins the list in the panel.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with the styles and the two choices | **done** | The insert window. `InsertWindowTests.TheWindowIsThereWhileTheCommandRuns` |
| Pick the style | **done** | Option `Style`. `ATableInTheModelIsMadeInOneStepAndKeepsWhatItShowedUntilUpdated` |
| Dynamic table | **done** | Option `Objects=Dynamic`. `a_dynamic_table_takes_new_objects_and_a_picked_one_does_not` |
| Select objects by hand | **done** | Option `Objects=Picked`. `ATableThatIsNotDynamicListsOnlyItsObjects` |
| Only the types of the style can be selected | **differs** | Ours lets you select any object of Curva Lite and lists only the right ones. Not in description |
| Click the place; the table hangs at the cursor | **done** | Prompt "Top left corner of the table". Same test as above |
| It joins the panel | **done** | `TableTests.cs`, `ANewTableListsTheDoorsByMarkInOneStep` |
| It works on a layout too | **done** | `ATableOnALayoutHasLettersOfItsSizeOnPaper` |

### 2. New table in the panel

Steps in VisualARQ: press New table in the panel; the same window opens as in way 1; the table appears in the list with the name of
its style, which you can change.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Button New | **done** | The panel. `ANewTableListsTheDoorsByMarkInOneStep` |
| It asks for the style and the objects first | **differs** | Ours makes a table with the first style at once; you change the style in the list |
| It takes the name of its style until you type another | **done** | `ANewTableListsTheDoorsByMarkInOneStep` |

### 3. Put a table of the panel in the model

Steps in VisualARQ: choose a table in the list; press Insert table; click the place in the model or on a layout.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Button Insert table | **done** | Button `Put in model`. `ThePanelFollowsTheModel` covers the panel; placing in `TablePlacingTests.cs` |

## Command-line options and starting values

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Start style | **done** | Two ready styles, `Openings` first (doors, windows and openings; type, reference, width, height, elevation, quantity; sorted by type, width, height; total row; alike rows share) and `Spaces`. The column Opening side of VisualARQ's list is left for the user to add, so that 0.1.3 still reads an ordinary file. Tables of older files still find `Doors`, `Windows` and `Rooms` (`a_new_file_starts_with_the_openings_and_spaces_styles_and_an_old_table_still_finds_its_own`) |
| Start choice of objects | **done** | Dynamic. VisualARQ 3.2 the same, as tried |
| Scale in the model | **differs** | VisualARQ: the scale of the annotation style, 1 with Rhino's own (tried). Ours: 100, so that it can be read at once; doc 45 keeps this on purpose |
| Export: units shown | **done** | All off at the start, as in VisualARQ (tried). `ExportStartsWithNoUnitsAndAPoint` |
| Export: decimal separator | **done** | Point at the start, or comma, as in VisualARQ (tried) |

## The insert dialog

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with style and object choice, and the settings kept for next time | **differs** | The window is there, as in way 1. No test checks that the settings are kept |

## Settings in the properties panel

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A page for a placed table in Rhino's Properties panel | **done** | Name, style and dynamic; the drawing follows at once, in one undo step. `TablePageTests.ThePageChangesTheTableInOneStepAndTheDrawingFollowsAtOnce`. The description is on it too, `TablePageTests` |
| Name | **done** | The page has a Name box, and the panel shows the same name. Earlier it was only in the panel. `TablePage.cs`, `TablePageTests.ThePageChangesTheTableInOneStepAndTheDrawingFollowsAtOnce` |
| Description | **done** | A table with a description has record version 2; one without keeps version 1. `TablePageTests`, `tables.rs` |
| Style | **done** | The page has a Style list of the table styles. Earlier it was only in the panel. `TablePage.cs`, `TablePageTests.ThePageChangesTheTableInOneStepAndTheDrawingFollowsAtOnce` |
| Dynamic, on or off | **done** | Also on the page. Off keeps the objects it lists now. `TablePageTests.ATableThatIsNotDynamicKeepsTheObjectsItHas` |
| Tag, plan visibility, isocurves | **done** | None for tables in VisualARQ (tried). Do not build |
| Link to levels or guides | **unsure** | The help lists none |

## The Table Report panel

### List of tables

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Name, style and dynamic or not, for each table | **done** | `TableTests.cs`, `ANewTableListsTheDoorsByMarkInOneStep` |
| Name can be typed | **done** | In the list. No test of typing it |
| New, remove, put in model, export and styles as buttons with pictures | **differs** | Ours are text buttons |
| Remove a table from the panel | **done** | Button `Remove`. No test of the button |
| Open the styles of the chosen table | **done** | Button `Styles` opens the window at the chosen table's style, as the note in the panel says. `TablesPanelMenu.cs` `EditStyle` sets `TableStylesCommand.Next`, read in `TableStylesCommand.cs` |

### Rows of the chosen table

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Rows are up to date at once | **done** | `ThePanelFollowsTheModel` |
| Include objects, for tables that are not dynamic | **done** | Button `Add selected`. `ATableThatIsNotDynamicListsOnlyItsObjects` |
| Exclude objects, for tables that are not dynamic | **done** | Button `Take out selected`. The same test |
| Include and exclude by picking in the model after the button | **differs** | Ours uses what is selected before. Not in description |
| Those two buttons are off for a dynamic table | **differs** | Ours are on, and say that Dynamic must be off first |
| Button Dynamic table | **done** | A box in the list of tables |
| Filters: leave out by level, style and layer | **done** | Button `Filters`. `FiltersLeaveOutObjectsByLayerAndStyle`, `filters_leave_out_objects_by_layer_style_and_level` |
| Filters: a box to tick for each one, on means shown | **done** | `TableFilterTests.ATickMeansShownApplyShowsAtOnceAndCancelGoesBack` |
| Filters: Apply shows the result while the window stays open | **done** | OK, Apply and Cancel; Cancel after Apply puts the old filters back. The same test |
| The button shows that a filter is on | **done** | `Filters (on)`. `FiltersLeaveOutObjectsByLayerAndStyle` |
| Click a row: its objects light up | **done** | `ARowSelectsItsObjectsAndSelectedObjectsSelectTheirRows` |
| Double-click a row: zoom to them | **done** | `TablesPanel.cs`, `Zoom`. No test |
| Double-click an empty place: nothing is selected | **done** | `ClearSelection`, which the double-click calls; the double-click itself is not tested by mouse |
| Objects selected in the model light up their rows | **done** | `ARowSelectsItsObjectsAndSelectedObjectsSelectTheirRows` |
| Click a header to sort; again to turn it round | **done** | `AHeaderClickSortsByItAndTheNextTurnsItRound` |
| Type name, tag, height and other values of an object in the row | **done** | `TypingInARowChangesAllItsObjectsButNotWhatIsWorkedOut` |
| Style in the row from a list that drops down | **done** | The Style column of the row is a drop-down of the table styles (`styleCell` in `TablesPanel.cs`). Earlier note said typed text, now out of date |
| Worked-out values, such as area, cannot be typed | **done** | The same test; it says why |
| Right-click a row: insert table, export, add, remove, zoom, select, unselect, clear selection, edit style | **done** | Menu items, select, unselect, clear, and add and remove off for a dynamic table. `TableTests.TheMenuOfARow...`; the style button opening at the chosen style is not tested |

## Style settings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A window with all table styles | **done** | `TableStyles`. `TheTableStylesWindowChangesColumnsSortAndRows` |
| New style: a wizard with name, object types, fields and quantity field | **done** | Four steps with Back and Next: name, kinds in boxes, columns, quantity and the columns that share a row, with a preview line. `New` in the table styles window. `TableWizardTests.EachStepSaysWhatIsMissingAndBackKeepsWhatWasChosen`, `TheQuantityStepSharesRowsOnlyWithAQuantityColumnAndThePreviewSaysSo` |
| Run the wizard again with Edit | **done** | The button `Steps…` goes through the steps again with what the style has. `TableWizardTests.NewAsksTheStepsAndAddsTheStyleAndStepsChangeTheChosenOne` |
| Duplicate, rename, and delete when nothing uses it | **done** | `a_style_change_reaches_its_tables_and_a_style_in_use_stays` |
| New, duplicate, rename and delete also from a right-click menu and from tool buttons at the top | **done** | Right-click menu: `StyleTests.TheListOfEveryStylesWindowHasARightClickMenuWithNewDuplicateRenameAndDelete`. The buttons are at the top, above the list, in the one window that every kind uses: `CommonGapsTests.TheStylesWindowOfEveryKindHasItsToolButtonsAboveTheListAndAPictureOfTheStyle` |
| Attributes: layer and visibility | **done** | In the table style window with the attributes of every style. `AttributeTests` (tables included) |
| Attributes: text style and dimension style | **differs** | Ours has the text height and a font (`a_table_style_can_have_a_font...`, `TableListTests.ATableStyleHasAFontForItsLetters`). The Rhino annotation style is chosen and gives the font and the height (`CommonGapsTests.ATableStyleHasTheSameChoiceOfAnAnnotationStyle`, `tables.rs a_table_style_can_name_a_rhino_annotation_style_and_one_without_keeps_the_older_version`). A model scale: not in description |
| Attributes: colour of the lines | **done** | `Line colour` |
| Attributes: line type, line print width, line print colour | **done** | Layer, visibility, colours, line type and print width are in the style window and follow the style. `AttributeTests` (`EveryKindOfObjectFollowsItsStyle`, `EveryChoiceInTheWindowCanBeMade`) |
| Decimals follow the display precision of the document | **done** | Numbers take the document's model distance display precision: `DocumentModel.cs` `Format` (`ModelDistanceDisplayPrecision`), passed to `table_rows.rs` `cell`. No table test names it, so it is code evidence only |

### Types

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Choose the object types from a list of boxes, one or more | **done** | In the steps of a new style. The style window still takes typed names for a style that is changed there. `TableWizardTests` |
| Walls, doors, openings, windows, slabs, columns, beams, stairs, railings, curtain walls, spaces | **done** | `KINDS` in `table.rs`; no single test of all |
| Roofs, furniture, elements | **done** | Tables list roofs, furniture, elements and annotations (`a_tag_and_a_table_know_furniture`, `a_table_of_roofs_lists_them_with_their_area_and_a_tag_shows_it`) |
| Plain Rhino objects, by their parameters | **differs** (partly built, reviewed 22 Dec: the objects' own parameters are still missing) | A style can list points, curves, surfaces, polysurfaces, extrusions, meshes, blocks and text: name, layer, length, area, volume and block name (`a_table_style_can_list_plain_rhino_objects_by_what_the_caller_says_of_them`, `PlainObjectTests`, not run in Rhino yet). Their own parameters: help only, not built |

### Columns (property fields)

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Add and delete columns, and change their order | **done** | Buttons `Add`, `Remove`, `Up`, `Down`. `TheTableStylesWindowChangesColumnsSortAndRows` |
| Title of a column | **done** | `Title` |
| Value from a list, for each object type | **done** | `Shows` is a list of plain names, and `Other kinds` is typed. `TableListTests.ColumnsShowAValueChosenByItsPlainName` |
| Value from one style only, or from a Grasshopper style | **done** (a style from Grasshopper waits on OPO) | The value tab of the selected column: lines of a type, a style or All styles, and a value, with Add and Remove; the line for a style wins over All styles; the lines of a type that is not ticked come back with the tick. `TableListTests.TheValueTabHasLinesForATypeAndAStyle...`, `a_column_can_show_another_value_for_one_style...` |
| Value from your own parameters, of object, style or document | **done** (`FieldTests.ATypedValueInATableRowBecomesTheObjectsOwnValue`; typing too) | In the description under Later |
| Quantity column, how many objects share a row | **done** | Value `quantity`. `a_door_table_has_a_row_for_each_mark_with_how_many_there_are` |
| Show the unit or not, for each column | **done** | `Unit` |
| Point or comma, for each column | **done** | `Comma` |

### Sort

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Sort by several columns, the first one first | **done** | A list with Add, Remove, Up and Down; the typed field stays. `TableListTests.ARowOfTheSortListHasAColumnAndADirectionAndTheListCanBeChanged` |
| Up or down for each | **done** | The same field. `TheTableStylesWindowChangesColumnsSortAndRows` |
| A click on a header changes it only in the panel, not in the placed table | **done** | `AHeaderClickSortsByItAndTheNextTurnsItRound` |

### Grouping

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Objects with equal values share a row | **done** | A list of the columns to tick, besides the typed field. `TableListTests.SharingIsTickedPerColumnAndWithoutAQuantityColumnTheUserIsAsked`. Before: `a_door_table_has_a_row_for_each_mark_with_how_many_there_are` |
| It needs a quantity column, and offers to make one | **done** | The window asks and adds it; the typed field still refuses with a message. `TableListTests.SharingIsTickedPerColumnAndWithoutAQuantityColumnTheUserIsAsked`, `a_style_that_cannot_be_used_is_refused` |
| Lengths, areas and volumes add up; other values only show when they are equal | **done** | `rooms_that_share_a_row_add_up_their_areas_and_keep_only_what_they_have_alike` |

### Totals

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A last row with totals, on or off | **differs** | Ours shows it when a column has a total; there is no switch for the whole table |
| Sum, average or count of different values, for each column | **done** | `Total`. `rooms_that_share_a_row_add_up_their_areas_and_keep_only_what_they_have_alike` |
| Sum and average are off for text | **differs** | The choice is still offered, but a column of text shows no sum and no average, and count works: `the_sum_and_the_average_of_a_column_of_text_show_nothing` |
| Text around the total, such as `Total: %<sum>%` | **done** | `Total text` |
| Border around the cell with the total | **done** | Column setting `Border`: a heavier border around that cell. `a_column_can_ask_for_a_border_around_its_total...`, `TableWizardTests.ABorderAroundATotalIsDrawnHeavier` |

## Control points and arrows

| VisualARQ | Status | Curva Lite |
|---|---|---|
| One point, at the top left corner | **done** | `ItsCornerIsItsControlPoint` |

## Edits and other commands

### Update

Steps in VisualARQ: select the table; run Update. A placed table does not change by itself.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Update one table, or all | **done** | `UpdateTables`. `ATableInTheModelIsMadeInOneStepAndKeepsWhatItShowedUntilUpdated` |
| Button for it, and the same command for all objects | **differs** | `UpdateTables` has a button. One `Update` for all is in `docs/behaviour/24` |

### Export

Steps in VisualARQ:

1. Run Export, or press the button in the panel, or right-click the table. From the panel and the right-click menu the table is known; else select it.
2. A window asks: show units or not; comma or point.
3. Choose folder, name and type of file: XLS or CSV.

The file does not follow the model. Export again and write over it.

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Export a table from the panel | **done** | Button `Export`. `ExportWritesCsvForAPointOrACommaAndExcel` tests the command |
| Export a placed table that you select | **done** | The same test |
| Export from the right-click menu of a placed table | **differs** | Closed to plug-ins in Rhino. Reached from the Export button of the tables panel, the panel row menu, and the `Export` command with the table selected |
| Window with units and separator | **differs** | Ours asks on the command line: `Units`, `Decimal` |
| Units for each type, such as lengths and areas apart | **done** | Four switches in the export, `Lengths`, `Areas`, `Volumes`, `Angles`, all off at the start (`each_kind_of_number_shows_its_unit_in_a_file_by_its_own_switch`) |
| CSV | **done** | `a_csv_file_opens_in_excel_with_a_decimal_point_or_comma` |
| Excel | **differs** | Ours writes the newer `.xlsx`; VisualARQ writes `.xls` |

### Others

| VisualARQ | Status | Curva Lite |
|---|---|---|
| Open the properties: button or menu, then pick the object | **done** | `ObjectProperties` opens Rhino's Properties panel. `PropertiesTests.WithoutASelectionTheCommandsAskForAnObject` |
| Open the properties: double-click the object | **done** | Opens Rhino's Properties panel. `PropertiesTests.ADoubleClickShowsTheProperties` |
| Open the properties: long right-click, Table > Properties | **differs** | Rhino closes its right-click menu for objects to plug-ins, so there is none to add to. The same is reached with the double-click (Properties panel), Alt, Shift or Ctrl with a double-click (style), the toolbar buttons Object properties and Style properties, the `Sel...` commands, and the Properties panel pages. |
| Open its style: button or menu, then pick the object | **done** | `StyleProperties`. `PropertiesTests.AScriptHearsWhatIsSelectedAndItsStyle` |
| Open its style: Alt, Shift or Ctrl with a double-click | **done** | `PropertiesTests.Styled` |
| Open its style: long right-click, Table > Style Properties | **differs** | Rhino closes its right-click menu for objects to plug-ins, so there is none to add to. The same is reached with the double-click (Properties panel), Alt, Shift or Ctrl with a double-click (style), the toolbar buttons Object properties and Style properties, the `Sel...` commands, and the Properties panel pages. |
| Short cuts in the right-click menu and the `More...` button: delete, duplicate, isolate, hide, lock, control points on, flip, select, update, style, properties | **differs** | Rhino closes its right-click menu for objects to plug-ins, so there is none to add to. The same is reached with the double-click (Properties panel), Alt, Shift or Ctrl with a double-click (style), the toolbar buttons Object properties and Style properties, the `Sel...` commands, and the Properties panel pages. |
| Select all of this kind, button and menu. Skips hidden and locked ones and those in blocks | **done** | `SelTables`. `SelectionTests.SelTablesSelectsOnlyTables` |
| Move, rotate, copy, delete, undo as any Rhino object | **done** | `TablePlacingTests.cs`, `ItsCornerIsItsControlPoint` |
| Tables come back with their file | **done** | `TablesComeBackWithTheirFile` |

## With other objects

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A table lists only its own file's objects | **unsure** | Objects in linked blocks: to try in VisualARQ |

## In plans, sections and drawings

| VisualARQ | Status | Curva Lite |
|---|---|---|
| A table can stand in the model or on a layout | **done** | `ATableOnALayoutHasLettersOfItsSizeOnPaper` |
| A file opens without the plug-in, as blocks | **done** | `TablePlacingTests.WithoutCurvaLiteATableInTheModelIsAnOrdinaryBlock` |

## Missing, in order of importance for an architect

1. Your own fields in tables, such as price, fire rating or finish.
2. Choosing types, values, sort and grouping from lists instead of typing them.
3. Roofs, furniture and elements in tables, once these exist.
4. A right-click menu on rows: zoom, select, add, remove, insert, export.
5. A page for a placed table in the Properties panel, with description.
6. Filters with Apply, and ticks that mean shown.
7. Style and other choices from a list in a row.
8. Font, line types and print widths of a table, and a border around totals.
9. The wizard for a new table style.

Counts: not recounted here. The verdicts of each waiting line against the newest OPO are in docs/parity/opo-verdicts/ (22 Dec 2026).
