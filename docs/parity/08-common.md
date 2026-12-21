# Parity: what every object shares

Checked on 15 December 2026 against VisualARQ's public help, descriptions 22, 24 and 25, and the code and tests of Curva
Lite. Curva Lite itself was not tried by hand. Toolbars, menus, keys and double clicks are in `00-toolbar-and-menu.md`.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour` leaves it out. "Tried" means tried in VisualARQ 3.2 on 15 December 2026, by script
in a new file with its first styles. "Needs the mouse" means it could not be tried by script.

# Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Object properties | `ObjectProperties` opens Rhino's Properties panel, `PropertiesTests.AScriptHearsWhatIsSelectedAndItsStyle` | **differs**: no window of its own |
| Style properties, for what is selected | `StyleProperties`, same test | **done** |
| Flip direction | `FlipDirection`, `EditToolTests` | **done** |
| Split | `SplitObjects`, `EditToolTests` | **done** |
| Fillet | `FilletObjects`, `EditToolTests`, radius 0 only | **differs** |
| Add, subtract and extract solids | `AddSolids`, `SubtractSolids`, `ExtractSolids` | **done** |
| Add and remove interferences | `AddInterferences`, `RemoveInterferences` | **done** |
| Update | `UpdateDrawings`, `UpdateSpaces`, `UpdateTables` kept; one `Update` added | **done** `UpdateTests.UpdateIsOneUndoStep` |
| Profile from curve, profile manager | `ProfileFromCurve`, `Profiles`, `OwnProfileTests` | **partly**: columns and beams only |
| Document parameters | none | **missing** |
| Select commands | none (description 24) | **partly**: see `19-not-started.md`, "Selection commands" |
| Clashes, clash tests | none | **missing**. Not in description |
| Help, about | none | **missing**. Not in description |

# The insert dialog

- Opens while a command runs that makes an object, and closes with it — **done** (`PanelTests.TheCommandOpensItsPanelAndClosesItAgain`)
- Dockable — **done** (`InsertWindowTests.ThePanelTakesTheSettingsWhenItIsOpen`)
- Groups General, Display, Geometry and Location — **done** (`InsertWindowTests.TheSettingsAreInFourGroupsInTheSameOrder`)
- Groups fold with a small arrow — **done** (`InsertWindowTests.AFoldedGroupStaysFoldedInTheNextWindow`)
- Preview below: from above and in perspective — **done** (`InsertWindowTests.EveryKindHasAPictureThatLeavesTheModelAlone`)
- The preview can be folded, and is then not worked out — **done** (`InsertWindowTests.AFoldedPictureIsNotWorkedOut`)
- The values come back the next time the same kind is made — **done** (`InsertWindowTests.TheValuesStayForTheNextObjectOfThatKind`). After a restart of Rhino, VisualARQ starts from its own values again (tried twice), as ours does
- The same settings afterwards in the properties panel — **done** (`SettingsPage`, the same list of fields)
- Follows options typed on the command line — **done** (`TypedOptionTests.SeveralOptionsWorkTogetherAndBetweenPoints`)

# The object properties dialog

The window of the properties command and of a double click. In Curva Lite both open Rhino's Properties panel (`PropertiesTests.ADoubleClickShowsTheProperties`).

1. Select one or more objects and start the command, or start it and select them.
2. Choose an object in the list, at the top left.
3. Change its values in the tabs, on the right.

- The window — **missing**
- The list of the selected objects — **missing**. Not in description
- A preview of the chosen one, from above or in perspective, that turns, zooms and moves with the right mouse button, and can be hidden — **missing**. Not in description
- Tabs, by kind: Style, Location, Geometry, Profile, Intersections, Opening, Steps, Mark — **missing**. Not in description

# The properties panel

- A page with the icon of the kind in Rhino's panel — **done** (`SettingsPage`; `PanelTests.EveryWallSettingCanBeChanged`)
- Several objects of one kind change together, in one step — **done** (`PanelTests.SeveralWallsChangeTogetherInOneStep`)
- Different values say so — **done** (`SettingsControl`, "Varies")
- Wrong values change nothing and say why — **done** (`PanelTests.AValueThatCannotBeUsedChangesNothing`)
- Name, description, style and tag for each kind — **differs**: doors have one style and openings none; section lines have no style
- Insertion point, with a button to pick another — **missing**. Not in description
- Path, with a button to pick another curve — **missing**. Not in description
- Groups as in the insert dialog — **done** (`SettingsControl` shows both with `SettingGroups`). No test for the panel
- Page with parameters — **missing**. Not in description
- Page with constraints: link to levels and link to guides — **done**: both are on the page Constraints (`ConstraintsPageTests`) (`GuideTests.WhatWasLetGoStays`)
- Page with the IFC tag: type and values — **missing**. Not in description
- Page with section attributes — **missing**. Not in description
- Render material and texture mapping of an object — **unsure**: Rhino's own pages are there for a block, but nobody tried whether our shapes follow them
- Button "More" with delete, duplicate, isolate, hide, lock, control points, flip, select, update, style properties and properties — **done** (`SettingsPage` and `MoreMenu`; each entry runs the Rhino command of its name, not tried one by one)

# Display settings of each object

No object of ours has these, and no description names them.

- Show isocurves, or not — **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object
- Density of isocurves — **done** as an attribute of the style, in its group Display: off as it starts, or on with a density from 0 (`AttributeTests.IsocurvesAreOffAsTheyStartAndAStyleCanTurnThemOnWithADensity`, `attributes.rs`). Not one for each object
- Plan visibility: hidden in plan — **missing**
- Plan visibility: shown when at or below the cut — **differs**: ours always does this. Tried: the start for walls, columns, doors, windows, curtain walls and railings
- Plan visibility: also shown when above the cut but within its level, with the look set in the options — **missing**. Tried: the start for beams, slabs and stairs
- Plan cut elevation, for doors, windows and openings: by level (the start), middle, or a height — **missing**. All three tried; the height is one in the model

# The style window

Ours: one window for each kind (`StylesWindow`). Tests: `StyleTests.TheWindowMakesRenamesChangesAndDeletesStyles`, `TheCommandOpensItsWindowAndOkOrCancelDecides`.

- List of styles — **done**
- New style — **done**, but see the next line
- New style in steps, for walls, columns, doors, windows, stairs and tables — **missing**. Not in description
- New style from a Grasshopper definition: choose the file, general values, geometry, parameters — **missing**. Tried: offered for walls, doors and windows, not for openings; the other kinds were not looked at
- Duplicate — **done**
- Rename — **done**
- Delete, refused when in use — **done** (`StyleTests.TheWindowRefusesWhatCannotBe`)
- Parts of a style as a tree that opens, with new, delete, up and down for parts — **differs**: rows or boxes for each kind
- Right-click menu in the tree — **missing**. Not in description
- Preview from above or in perspective, that can be turned and hidden — **missing**: ours shows the change on the objects in the model (`StyleTests.ThePreviewShowsTheLayers`)
- Click a part in the preview to choose it — **missing**. Not in description
- Change is seen before OK, and Cancel puts all back — **done** (`StyleTests.TheCommandOpensItsWindowAndOkOrCancelDecides`)
- Open on the style of the selected object — **done** (`PropertiesTests.Styled`)
- Tab Attributes, see below — **missing**
- Tab Geometry — **differs**: there for what each kind has
- Tab Sizes, with named sizes for a profile: columns, beams, doors, windows, openings (tried) — **missing**
- Tab Blocks: a 2D and a 3D block as the look of doors, windows, openings, columns, furniture, elements and annotations — **missing**
- Tab Parameters — **missing**. Not in description
- Import and export styles to other files — **missing** as commands of their own. Tried: VisualARQ has a command for each. Export asks for a file that exists (the start) or a new one, with a Rhino version and a unit, and then goes on to a next step. In ours a style comes along with its objects (`StyleTests.Imported`)

## Attributes of a style and of each part

No style of ours has them. The description is `docs/behaviour/31-style-attributes.md`. What a hatch needs goes through OPO's material.
Tried in the styles of walls and slabs. A style starts with everything by object. A layer of it starts with everything by parent, but its material by object.
| Attribute | Choices |
|---|---|
| Layer | by object, or a layer |
| Visibility | by layer, by object, hidden |
| Material | by layer, by object, or a material |
| Display color | by layer, by object, by material, or a color |
| Print color | the same, and by display |
| Linetype | by object, by layer, or a linetype |
| Linetype scale | by object, or a typed number |
| Print width | by layer, by object, default, hairline, a width, no print |
| Section style | by layer, by object, by clipping plane, custom |

- Layer, and visible or not — **missing**
- Render material — **missing**. Beams, columns, windows and curtain walls have a material from OPO, which is not the same
- Seen: color, linetype and its scale, print color, print width — **missing**
- Cut: section style — **missing**
- For spaces (hatch) and documentation (text style, scale, font, height, alignment): see `15-spaces.md` and `16-tags.md`
- Each by object, by parent, by layer, or by what is seen — **missing**

# Parameters

Values of one's own, on any object, also plain Rhino objects. Nothing of this exists in Curva Lite, and no description names it.

- For the document: add, edit, remove, in Rhino's document properties — **missing**
- For a style, with a value that an object can change — **missing**
- For one object, in the properties panel — **missing**
- Each has a name, a category, a kind of value and a description — **missing**. Kinds seen: text, integer, number, length, area, volume, angle, scale, ratio, percentage, yes or no, currency (tried)
- Which value wins when the document, the style and the object have the same name: needs the mouse
- Limited to kinds of objects — **missing**
- Limited to layers — **missing**
- Shown in tags, labels of spaces and tables — **missing**

# Options

Nothing of this exists in Curva Lite, and no description names it.

- For the document: look of what is above the cut — **missing**. Tried: a thin, black, continuous line in a new model
- For the document: a layer for each kind of object — **done** (Document Properties, page Curva Lite; `DocumentLayersTests`). Without a choice the layers are today's (`LayerTests.EveryWallOfARunIsOnTheLayerWhateverIsCurrent`). Overhead display attributes: **missing**
- For Rhino: language, 11 of them — **missing**: English only, no list, as decided
- For Rhino: level marks in front, back, left and right views on or off — **done** (`LevelMarksTests.TheSwitchesAreRememberedAndCanBeTurnedOff`, `OnlyViewsThatLookAlongTheHorizonGetMarks`). A captured print without marks: **not tested**
- For Rhino: messages in another color — **not possible**: Rhino gives plug-ins no colour for messages, so no switch or colour is on the options page
- For Rhino: welcome window — **not built**, decided: Curva Lite has no such window
- For Rhino: scale symbol in parallel views — **done** (`LevelMarksTests.TheScaleBarIsTheLongestRoundLengthThatFits`, `MarksFollowTheZoomAndPerspectiveHasNoScale`). A captured print without it: **not tested**
- For Rhino: look for a newer version — **not built**, decided: Rhino's Package Manager does that

# Profiles

1. Start profile from curve.
2. Select a flat closed curve.
3. Type a name. A name that is taken asks for another, or to replace it.

- From a curve — **done** (`OwnProfileTests`), for columns and beams only
- Profile manager: list, new, duplicate, rename, delete when unused — **missing**
- Give a profile another curve from the model — **missing**
- Put its curve back in the model — **missing**. Not in description
- Choose what it can be used for: beam, column, railing parts, door, window, curtain wall parts — **missing**. Not in description
- Preview — **missing**. Not in description

# Control points and arrows

- They come on when one object is selected — **done** (`ChangingTests.SelectingAWallOrDoorShowsItsControlPoints`)
- Rhino's control points on and off, also for several objects — **missing**: only for one selected object, and without Rhino's command. Not in description
- Object snaps, grid and ortho while dragging or drawing — **done** (`DrawingTests.TypedPointsWorkAsInRhinosOwnLine` for typed points; `PreviewGetPoint` is Rhino's own). No test for object snaps

# Edit tools

None exist. Description 22 has all of them.

## Flip

1. Select walls, curtain walls, beams, railings, doors or windows. Also in the right-click menu.

- Start and end change places, and inside and outside (tried) — **done** (core `edit_tools.rs`)
- Doors and windows in a wall stay where they are. Tried: they also keep their side and the way they open — **done** (core `edit_tools.rs`)

## Split

By points:

1. Select walls, curtain walls, beams or railings.
2. Choose `Point`.
3. Click points. They lie on the path.

By curves:

1. Select walls, curtain walls, beams, railings or slabs.
2. Select the curves. They cut where they seem to cross in the view.

- By points — **done** for walls (`EditToolTests.SplittingAtAPointMakesTwoWalls`); beams, curtain walls, railings in core `edit_tools.rs`
- By curves (tried for all five kinds) — **done** (`ReachTests.AWallIsSplitWhereACurveCrossesItInTheView`); a slab is cut along the whole polyline, and a true curve is refused with the reason (`ReachTests.ASlabIsSplitAlongAWholePolylineAndACurveIsRefused`)

## Fillet

1. Select the first object near its end: wall, curtain wall, beam or railing.
2. Select the second one, of the same kind and in the same plane, near its end.

| Option | Choices | Starting value |
|---|---|---|
| Radius | a length | 1 |
| Join | Yes: one object; No: a new object between them | No |
| Trim | Yes or No | Yes |
| ExtendArcsBy | Arc or Line | Arc |
The starting values were tried.

- The command — **done** (`EditToolTests.TwoWallsMeetInACornerWithAFilletOfNoRadius`)
- Each option: radius, join, trim, extend arcs — **differs**: all asked; radius above 0 and arcs wait on OPO; Join makes two walls, curtain walls or railings on one line one object, but a corner stays two objects (a wall is one straight run: OPO); trim off with radius 0 is refused
- With an arc between the two: for walls it **waits on OPO** (opo 70), for beams and curtain walls on opo 65
- Radius 0, for a straight corner, needs none of that — **missing**

## Add, subtract and extract solids

Add or subtract:

1. Select one or more objects of the plug-in (the help says one for subtract).
2. Select closed extrusions or polysurfaces that touch them.

Extract:

1. Select the object.
2. Select the solids in it, or choose `All`. Enter.

- Add — **done** (`SolidsTests.AddedSolidsAreJoinedToTheWallInPlanAndInVolume`, `solids.rs`). Other kinds of object use the same code; only walls are tried in Rhino
- Subtract — **done**, the solid goes away (`SolidsTests.SubtractedSolidsAreTakenOutOfTheWall`)
- Extract, with `All`, or a click near the solid, which lights up while the cursor is over it — **done** (`SolidKindsTests`, `SolidsTests.ASolidIsChosenOnTheDrawingByClickingNearIt`). `Number` is for scripts
- A control point in the middle of each solid, to move it — **done** (`SolidsTests.ControlPointInTheMiddleOfASolidMovesIt`)
- The object can still be changed by its settings — **done**, the solid moves with it (`SolidsTests.ASolidThatIsAddedMovesWithTheWall`). It stays where it is in the frame of the object when the object is stretched

## Interferences

Add:

1. Select one or more objects of the plug-in.
2. Select what cuts them: closed extrusions, polysurfaces or objects of the plug-in.

Remove:

1. Select the objects.
2. Select what cuts them.

- Add — **done** (`SolidsTests.ACutterThatMovesCutsElsewhereAndWhenItIsDeletedTheHoleStays`, `AnObjectOfCurvaLiteCanCutAnother`)
- Remove — **done**, also `All` for cutters that were deleted (same test)
- The cutting objects stay as they are — **done**: the cut follows when they move, and the hole stays when they are deleted (same test)

# Other commands

## Select

None exist. They leave out what is hidden, locked or in a block.

- All objects of the plug-in — **missing**
- One command for each kind, also for openings (tried) — **missing**
- For walls also: connected walls, and the doors or windows in them (tried) — **missing**
- Same kind as the selected one — **missing**
- Same style as the selected one — **missing**

## Update

1. Select objects.
2. Press Update.

- One command for every kind — **differs**: drawings, spaces and tables each have their own (`DrawingChangeTests.ADrawingIsOnlyUpdatedWhenAsked`, `TablePlacingTests.ATableInTheModelIsMadeInOneStepAndKeepsWhatItShowedUntilUpdated`)
- Most changes show by themselves — **done** (`ChangingTests`)

# With Rhino

- Move, rotate, copy, mirror, array, cut, copy and paste — **done** (`ChangingTests`, `SharingTests.Pasted`). No test for array
- Commands that do not work on blocks do nothing — **done** (`ChangingTests.BendChangesNothing`)
- Explode gives ordinary solids — **done** (`ChangingTests.ExplodingMakesOrdinarySolids`)
- Opens as blocks without the plug-in — **done** (`SharingTests.WithoutCurvaLiteTheFileHasOrdinaryBlocks`)
- Enter or the space bar repeats the last command — **unsure**: Rhino does it by itself, no test
- Files of older versions open — **done** (`FollowLevelTests.AFileOfAnOlderVersionFollowsToo`)
- It offers a copy of a file from an older version — **missing**. Not in description
- With another unit, it asks whether styles and profiles are scaled — **differs**: real sizes stay when the model is scaled, and the numbers stay when not, without a question (`UnitTests.WhenTheModelIsScaledTheRealSizesStay`)
- Templates with a set of styles — **done**: `StylesTemplate` writes the template; see "Styles between files, templates and units"
- Scale symbol in parallel views — **missing**. Not in description

# Styles between files, templates and units

Checked in the code and tests of Curva Lite on 20 December 2026. VisualARQ was not tried: its steps are not in its help, so the reading of section 9 of description 41 is ours ('decided' there).

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Export the styles of every kind, or of one kind | `StylesExport`, `-StylesExport`, button in each styles window; `StyleFileTests.ExportWritesAFileWithAVersionAndEveryKind`, `ExportOfOneKindOrOfChosenStylesWritesOnlyThose` | **done** |
| Import styles into a file, also from another file | `StylesImport`, `-StylesImport`, button in each window, a `.3dm` file too; `StyleFileTests.StylesAreReadStraightFromAnotherRhinoFile`, `TheWindowOfAKindTakesStylesIntoItsDraftAndOkMakesOneStepWithTheirLayer` | **done** |
| Name taken | the same style is not doubled, another one gets a number; `ADifferentStyleWithATakenNameGetsANumberAndItsLayerAndMaterialComeAlong`, `ImportingAFileOfTheSameStylesAddsNothing`, Rust `equal_styles_are_not_doubled_and_others_get_a_number` | **done** |
| Import is one undo step | `OneAction` in the tests above | **done** |
| What the styles point to (layers, materials, profiles) | layers and materials are carried; profiles are in the style; Rust `a_new_style_comes_with_its_layer_and_material` | **done** |
| Blocks that a style names | left out with a message for now | **missing**: no style names a block yet |
| A damaged or newer file | refused with a message, nothing changes; `ADamagedOrNewerFileIsRefusedWithAMessageAndNothingChanges`, Rust `a_damaged_or_newer_file_is_refused_and_changes_nothing` | **done** |
| Template file with the ready styles, 1 mm tolerance | `StylesTemplate`, `-StylesTemplate`; `TheTemplateIsInMillimetresWithAToleranceOfOneMillimetreAndHasEveryKind` | **done** (VisualARQ copies its templates at install; ours is written only by the command) |
| Imperial template | none | **missing**: metric first |
| Change of unit: scale the styles, yes or no | asked once; `-StylesScale` for scripts; `ScalingTheStylesIsOneStepAndMakesTheirSizesLarger`, `AChangeOfUnitAsksOnceAndYesLeavesTheStylesWithTheirRealSizes`, `NoKeepsTheNumbersOfTheStylesInTheNewUnit`, Rust `scaling_makes_every_length_of_every_kind_larger_and_leaves_looks_alone` | **done** |

# Panels

- Levels: see `05-levels.md`
- Sections: see `06-sections-and-drawings.md`
- Tables: list, new, remove, put in the model, export, styles, dynamic, filters, add and take out objects: see `17-tables.md`
- Clashes: tests between two sets, collisions and gaps that are too small, list of results, zoom, pause, export — **missing**. Not in description

# In plans, sections and drawings

- Objects show as 2D in a floor plan, and cut in sections — **done**, see the list of each kind
- One look for what is above the cut — **missing**

## Missing, in order of importance for an architect

1. Attributes of styles and parts: layer, material, color, line, and the hatch where it is cut.
2. A properties window of its own, with a list of what is selected.
3. Styles to and from other files.
4. Plan visibility, for roofs, beams and cupboards above the cut.
5. Selection commands, and one Update.
6. Fillet, split and flip. A fillet with an arc waits for opo 65 and 70.
7. Parameters, also in tags and tables.
8. Add and subtract solids, and interferences.
9. Profiles from curves, named sizes, and styles from blocks.
10. Rhino's control points on, for several objects.
11. IFC tag, clashes, Grasshopper styles.
12. Options: layer for each kind, and other languages.

Solids on objects of every kind, also with layers, mirroring and copying:

- A hole goes through every layer of a wall, and an added solid has the look of the object — **done** (`SolidsTests.AHoleGoesThroughEveryLayerOfAWallAndWhatIsAddedLooksLikeTheWall`)
- Mirror, rotate and copy take the solids along — see `SolidsTests.AMirroredWallHasItsSolidsMirroredToo` and `ARotatedAndACopiedWallKeepTheirSolids` for what is tried
- Doors, windows, openings, beams and roofs: the core takes solids on doors (`solids.rs`); beams, windows and openings are not tried in Rhino — **missing**
