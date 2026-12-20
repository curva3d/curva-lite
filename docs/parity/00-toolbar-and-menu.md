# Parity: toolbars and menu

Checked on 15 December 2026 against VisualARQ's public help and the code of Curva Lite, as of commit 72ab98f. Not tried by hand.
Read it next to `docs/behaviour/25-toolbar-and-menu.md`.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure**.
"Tried" means tried in VisualARQ 3.2 on 15 December 2026. "Needs the mouse" means it could not be tried by script.

Curva Lite has a toolbar and a menu since commit f07e087, but no entries in the right-click menu. In the tables a row is done when
everything it names has a button or an entry. It differs when only a part has. The tests for all rows are
`ToolbarTests.EveryButtonAndMenuEntryRunsACommandOfCurvaLite` and
`ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot`.
The column "What it can run today" says what is behind it:

- a command: the button starts it;
- `Wall`, option `FromCurves`: the button starts the command in that way at once;
- nothing yet: there is no button until the command exists.

## How the toolbars work

- Rhino toolbars that can be moved, docked and changed: **done** (`ToolbarTests.RhinoLoadsTheFileByItself`)
- They appear by themselves after installing, and can be opened again from Rhino's own list of toolbars: **done** (same test). Not tried after a real install
- One group with four tabs (objects, edit, documentation, tools), plus the small toolbars as loose ones: **differs**: three tabs, as there are no edit tools yet
- A left click and often a second command on the right click: **done** (`ToolbarTests.TheRightClickIsForStylesAndTheTooltipNamesBothClicks`)
- A tooltip that names both: **done** (same test)
- A triangle on a button with a row, opened by holding the left button down: **done** (`ToolbarTests.EveryRowStartsWithTheButtonThatOpensIt`)
- Own icons for each button: **done** (`ToolbarTests.TheIconsCanBeToldApartInLightAndDark`)

## Tab 1: objects

| Button: left / right | What it can run today | Status |
|---|---|---|
| Wall / wall styles | `Wall` / `WallStyles` | **done** |
| Curtain wall / styles | `CurtainWall` / `CurtainWallStyles` | **done** |
| Beam / styles | `Beam` / `BeamStyles` | **done** |
| Column / styles | `Column` / `ColumnStyles` | **done** |
| Door / styles | `Door` / nothing yet: there is no `DoorStyles` | **differs** |
| Window / styles | `Window` / `WindowStyles` | **done** |
| Opening / styles | `Opening` / nothing yet: there is no `OpeningStyles` | **differs** |
| Stair / styles | `Stair` / `StairStyles` | **done** |
| Railing / styles | `Railing` / `RailingStyles` | **done** |
| Slab / styles | `FloorSlab` / `SlabStyles` | **done** |
| Roof / styles | nothing yet | **missing** |
| Furniture / styles | nothing yet | **missing** |
| Element / styles | nothing yet | **missing** |

### Row of the wall button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Wall / wall styles | `Wall` / `WallStyles` | **done** |
| From curves / set path | `Wall`, option `FromCurves` / nothing yet | **differs** |
| Turn around | `FlipDirection` | **done** |
| Extend / unextend | `WallExtend`, `WallUnextend` (and for columns and curtain walls) | **done** |
| From solid / set custom solid | nothing yet | **missing** |

### Row of the curtain wall button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Curtain wall / styles | `CurtainWall` / `CurtainWallStyles` | **done** |
| From curves | `CurtainWall`, option `FromCurves` | **done** |
| From surfaces | nothing yet | **missing** |
| Extend / unextend | `WallExtend`, `WallUnextend` (and for columns and curtain walls) | **done** |

### Row of the beam button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Beam / styles | `Beam` / `BeamStyles` | **done** |
| From curves | `Beam`, option `FromCurves` | **done** |

### Row of the column button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Column / styles | `Column` / `ColumnStyles` | **done** |
| Extend / unextend | nothing yet. Tried: the command extends, and has `Unextend` as an option. Which click of the button does what needs the mouse | **missing** |

### Row of the stair button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Stair / styles | `Stair` / `StairStyles` | **done** |
| Spiral stair | nothing yet: `Stair` has no such option | **missing** |
| Outline of the free height | nothing yet. `SlabSubtractStair` cuts it into a slab, but gives no curve | **missing** |

### Row of the railing button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Railing / styles | `Railing` / `RailingStyles` | **done** |
| From curves | `Railing`, option `FromCurves` | **done** |

### Row of the slab button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Slab / styles | `FloorSlab` / `SlabStyles` | **done** |
| From curves | `FloorSlab`, option `FromCurves` | **done** |
| From surface | `FloorSlab`, option `FromSurface` | **done** |
| Add boundary | `SlabAdd` | **done** |
| Subtract boundary | `SlabSubtract` | **done** |
| Subtract stair clearance | `SlabSubtractStair` | **done** |

### Row of the roof button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Roof / styles | nothing yet | **missing** |
| From curve | nothing yet | **missing** |
| From surface | nothing yet | **missing** |
| Add boundary | nothing yet | **missing** |
| Subtract boundary | nothing yet | **missing** |
| Explode into slabs | nothing yet | **missing** |
| Change slope angle | nothing yet | **missing** |

## Tab 2: edit tools

| Button | What it can run today | Status |
|---|---|---|
| Add solids | `AddSolids` | **done** (`ToolbarTests`) |
| Subtract solids | `SubtractSolids` | **done** (`ToolbarTests`) |
| Extract solids | `ExtractSolids` | **done** (`ToolbarTests`) |
| Add interferences | `AddInterferences` | **done** (`ToolbarTests`) |
| Remove interferences | `RemoveInterferences` | **done** (`ToolbarTests`) |
| Flip direction | `FlipDirection` | **done** |
| Split objects | `SplitObjects` | **done** |
| Fillet objects | `FilletObjects` | **differs** |

## Tab 3: documentation

| Button: left / right | What it can run today | Status |
|---|---|---|
| Annotation / styles | nothing yet | **missing** |
| Space / styles | `Space` / `SpaceStyles` | **done** |
| Tag / styles | `Tag` / `TagStyles` | **done** |
| Section / styles | `SectionLine` / nothing yet: there are no section line styles | **differs** |
| Guide / styles | `Guide` / `GuideStyles` | **done** |
| Opening elevation / styles | `OpeningElevation` / nothing yet | **missing** |
| Plan view / styles | `PlanDrawing` / nothing yet | **differs** |
| Section view / styles | `SectionDrawing` / nothing yet | **differs** |
| Level manager | `Levels` | **done** |
| Section manager | `Sections` | **done** |
| Table report / table styles | `Tables` / `TableStyles` | **done** |

### Row of the space button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Space / styles | `Space` / `SpaceStyles` | **done** |
| From curves | `Space`, option `FromCurves` | **done** |
| From surface | `Space`, option `FromSurfaces` | **done** |
| Element that closes off rooms: set | `SpatialElementSet` | **done** |
| Element that closes off rooms: unset | `SpatialElementUnset` | **done** |

### Row of the guide button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Guide / styles | `Guide` / `GuideStyles` | **done** |
| Guide grid | `GuideGrid` | **done** |
| From curves | `Guide`, option `FromCurves` | **done** |

## Tab 4: tools

| Button: left / right | What it can run today | Status |
|---|---|---|
| Update selected objects | nothing for a selection. A row with `UpdateDrawings`, `UpdateSpaces` and `UpdateTables`, which each do a part | **differs** |
| Opening array | `OpeningArray`, `OpeningArrayTests` | **done** |
| Profile from curve / profile manager | `ProfileFromCurve`, `Profiles` | **done** |
| Object properties / style properties | `ObjectProperties` / `StyleProperties` | **done** |
| Document parameters | nothing yet | **missing** |
| Clashes panel / clash tests | nothing yet | **missing** |
| Export to DWG | nothing yet | **missing** |
| Select all objects (opens the row of select buttons) | nothing yet | **missing** |

### Row of the select button

None of these has a command in Curva Lite yet. All are described in `docs/behaviour/24-small-tools.md`.

- Everything of the plug-in: **missing**
- Walls: **missing**
- Curtain walls: **missing**
- Beams: **missing**
- Columns: **missing**
- Doors: **missing**
- Windows: **missing**
- Stairs: **missing**
- Railings: **missing**
- Slabs: **missing**
- Roofs: **missing**
- Furniture: **missing**
- Elements: **missing**
- Spaces: **missing**
- Tables: **missing**
- Tags: **missing**
- Opening elevations: **missing**
- Sections: **missing**
- Plan drawings: **missing**
- Section drawings: **missing**
- Annotations: **missing**
- Guides: **missing**
- Same kind: **missing**
- Same style: **missing**

VisualARQ's list has no button for openings, but it has the command (tried). Ours can have one.

## Menu bar

One menu with a group for each kind. What the help names in each group, in its order:

| Group | Entries | What it can run today | Status |
|---|---|---|---|
| Wall | Wall; From curves; Set path; Extend; Unextend; From solid; Set custom solid; Wall styles | `Wall`, its `FromCurves`, `WallStyles` | **differs** |
| Curtain wall | Curtain wall; From curves; From surfaces; Extend; Unextend; Styles | `CurtainWall`, its `FromCurves`, `CurtainWallStyles` | **differs** |
| Beam | Beam; From curves; Styles | all three | **done** |
| Column | Column; Extend; Unextend; Styles | `Column`, `ColumnStyles` | **differs** |
| Door | Door; Styles | `Door` | **differs** |
| Window | Window; Styles | both | **done** |
| Opening | Opening; Opening array; Styles | `Opening` | **differs** |
| Stair | Stair; Spiral stair; Clearance outline; Styles | `Stair`, `StairStyles` | **differs** |
| Railing | Railing; From curves; Styles | all three | **done** |
| Slab | Slab; From curve; From surface; Add boundary; Subtract boundary; Subtract stair clearance; Styles | all seven | **done** |
| Roof | From boundary; From curve; From surface; Add boundary; Subtract boundary; Explode to roof slabs; Change slope angle; Styles | nothing | **missing** |
| Element | Element; Element styles; Furniture; Furniture styles. Furniture has no group of its own | nothing | **missing** |
| Edit tools | Add, subtract and extract solids; Add and remove interferences; Flip direction; Split; Fillet | the solids and interferences, in the Tools tab and the Solids menu | **differs** |
| Annotation | Annotation; Styles | nothing | **missing** |
| Space | Space; From curve; From planar surface; Element set; Element unset; Styles | all six | **done** |
| Tag | Tag; Styles | both | **done** |
| Section | Section; Styles | `SectionLine` | **differs** |
| Guide | Guide; From curves; Guide grid; Styles | all four | **done** |
| Opening elevation | Opening elevation; Styles | `OpeningElevation` | **missing** |
| 2D views | Plan view; Plan view styles; Section view; Section view styles | `PlanDrawing`, `SectionDrawing` | **differs** |
| Table | Table; Table report; Export; Styles | `Table`, `Tables`, `TableExport`, `TableStyles` | **done** |
| Profile | From curve; Profile manager | nothing | **missing** |
| Properties | Object properties; Style properties; Document parameters | `ObjectProperties`, `StyleProperties` | **differs** |
| Select | One entry for each kind; Same type; Same style | nothing | **missing** |
| Clashes | Clashes; Clash tests | nothing | **missing** |
| Loose entries | Update; Export to DWG; IFC export options | the three update commands | **differs** |
| Help | Help pages; support; website; a window with version, licence and user | nothing | **missing** |

Where `Levels` and `Sections` stand in this menu is not in the help. It names only Rhino's menu of panels and the menu of
a viewport title. Needs the mouse.

## Rhino's own menus

- Menu of panels: Levels, Sections and Tables are there because Curva Lite registers them as panels — **done** (`CurvaLitePlugIn.cs`; `Levels`, `Sections` and `Tables` open them). No test looks at the menu itself.
- Menu of a viewport title: Levels, Sections and the choice of a level as the view: **missing**. Not in description.

## Long right click on an object

VisualARQ adds one group with the name of the object to Rhino's menu.

- The group itself, with the name of the kind: **missing**
- Properties: **missing**
- Style properties: **missing**
- Flip direction: **missing**
- What belongs to the kind (the help shows a picture for walls only). Needs the mouse for each kind: **missing**
- Section line: add jog, remove jog, turn the viewing direction around. Only the last has a command (`ReverseSection`): **missing**. Not in description.
- Table: export: **missing** (`TableExport` is on the command line). Not in description.

## Keys and clicks

- Double click on an object opens its properties: **done** (`PropertiesTests.ADoubleClickShowsTheProperties`)
- Alt, Shift or Ctrl with a double click opens the properties of its style: **done** (`PropertiesTests.Styled`)
- Typing: all commands share a prefix in VisualARQ, so typing it lists them all — **differs**: ours have plain names by the owner's decision 4 in `docs/plan.md`, and nothing lists them. The menu does that job.
- Enter ends a command, and options can be clicked or typed — **done** (`TypedOptionTests.SeveralOptionsWorkTogetherAndBetweenPoints`)

## What description 25 left out

Written before the toolbar was built. Those marked * have nothing behind them yet, so no button now.

1. The menu groups have other names and places than the toolbar rows: "Element" holds furniture, "Opening" holds the opening array, plan and section drawings share one group, and there are groups for tables, profiles, properties and selecting.
2. Table: the button opens the panel. Placing a table and exporting one are in the menu and in the panel. Ours need `Table` and `TableExport` there.
3. Document parameters*, clashes panel and clash tests*, export to DWG*, IFC export options*.
4. The menu of a viewport title, with Levels, Sections and setting the view to a level.
5. The right-click entries for section lines (jogs*, turning around) and tables (export).
6. `SpaceSetOutline` belongs with spaces. In VisualARQ it is a typed command and a button in the settings: the help gives it no button of its own.
7. `3Point` for slabs and `FromCurves` for openings* have no button in VisualARQ either, only an option.
8. Loose small toolbars, so that a row can stay open on the screen.
9. Help and About at the end of the menu. An About window with the version is needed for reports of problems.
10. `UpdateDrawings`, `UpdateSpaces` and `UpdateTables` need a place until there is one `Update`.

## Missing, in order of importance for an architect

1. The entries in the right-click menu.
2. The selection buttons.
3. Buttons for what does not exist: door and opening styles, flip, extend, spiral stair, roof, furniture.
4. One `Update` for everything selected.
5. The tab with edit tools.
6. Help and About.
7. A button for `OpeningElevation`, when it is finished.
