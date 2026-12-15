# Parity: toolbars and menu

Checked on 15 December 2026 against VisualARQ's public help and the code of Curva Lite. Not tried by hand.
Read it next to `docs/behaviour/25-toolbar-and-menu.md`.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure**.

Curva Lite has no toolbar, no menu bar entry and no entries in the right-click menu. So every button and menu line below
is **missing**. The column "What it can run today" says what is behind it:

- a command: the button only has to start it;
- `Wall`, option `FromCurves`: the button has to start the command in that way at once;
- nothing yet: leave the button out until the command exists.

## How the toolbars work

- Rhino toolbars that can be moved, docked and changed: **missing**.
- They appear by themselves after installing, and can be opened again from Rhino's own list of toolbars: **missing**.
- One group with four tabs (objects, edit, documentation, tools), plus the small toolbars as loose ones: **missing**.
- A left click and often a second command on the right click: **missing**.
- A tooltip that names both: **missing**.
- A triangle on a button with a row, opened by holding the left button down: **missing**.
- Own icons for each button: **missing**. `UI/Icons.cs` draws icons for the kinds of objects and panels, not for the ways and edits.

## Tab 1: objects

| Button: left / right | What it can run today | Status |
|---|---|---|
| Wall / wall styles | `Wall` / `WallStyles` | **missing** |
| Curtain wall / styles | `CurtainWall` / `CurtainWallStyles` | **missing** |
| Beam / styles | `Beam` / `BeamStyles` | **missing** |
| Column / styles | `Column` / `ColumnStyles` | **missing** |
| Door / styles | `Door` / nothing yet: there is no `DoorStyles` | **missing** |
| Window / styles | `Window` / `WindowStyles` | **missing** |
| Opening / styles | `Opening` / nothing yet: there is no `OpeningStyles` | **missing** |
| Stair / styles | `Stair` / `StairStyles` | **missing** |
| Railing / styles | `Railing` / `RailingStyles` | **missing** |
| Slab / styles | `FloorSlab` / `SlabStyles` | **missing** |
| Roof / styles | nothing yet | **missing** |
| Furniture / styles | nothing yet | **missing** |
| Element / styles | nothing yet | **missing** |

### Row of the wall button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Wall / wall styles | `Wall` / `WallStyles` | **missing** |
| From curves / set path | `Wall`, option `FromCurves` / nothing yet | **missing** |
| Turn around | nothing yet (`Flip`) | **missing** |
| Extend / unextend | nothing yet | **missing** |
| From solid / set custom solid | nothing yet | **missing** |

### Row of the curtain wall button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Curtain wall / styles | `CurtainWall` / `CurtainWallStyles` | **missing** |
| From curves | `CurtainWall`, option `FromCurves` | **missing** |
| From surfaces | nothing yet | **missing** |
| Extend / unextend | nothing yet | **missing** |

### Row of the beam button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Beam / styles | `Beam` / `BeamStyles` | **missing** |
| From curves | `Beam`, option `FromCurves` | **missing** |

### Row of the column button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Column / styles | `Column` / `ColumnStyles` | **missing** |
| Extend / unextend | nothing yet. One help page names both on one button, another says unextend is a left click: to try in VisualARQ | **missing** |

### Row of the stair button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Stair / styles | `Stair` / `StairStyles` | **missing** |
| Spiral stair | nothing yet: `Stair` has no such option | **missing** |
| Outline of the free height | nothing yet. `SlabSubtractStair` cuts it into a slab, but gives no curve | **missing** |

### Row of the railing button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Railing / styles | `Railing` / `RailingStyles` | **missing** |
| From curves | `Railing`, option `FromCurves` | **missing** |

### Row of the slab button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Slab / styles | `FloorSlab` / `SlabStyles` | **missing** |
| From curves | `FloorSlab`, option `FromCurves` | **missing** |
| From surface | `FloorSlab`, option `FromSurface` | **missing** |
| Add boundary | `SlabAdd` | **missing** |
| Subtract boundary | `SlabSubtract` | **missing** |
| Subtract stair clearance | `SlabSubtractStair` | **missing** |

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
| Add solids | nothing yet | **missing** |
| Subtract solids | nothing yet | **missing** |
| Extract solids | nothing yet | **missing** |
| Add interferences | nothing yet | **missing** |
| Remove interferences | nothing yet | **missing** |
| Flip direction | nothing yet. Section lines have `ReverseSection` | **missing** |
| Split objects | nothing yet | **missing** |
| Fillet objects | nothing yet | **missing** |

## Tab 3: documentation

| Button: left / right | What it can run today | Status |
|---|---|---|
| Annotation / styles | nothing yet | **missing** |
| Space / styles | `Space` / `SpaceStyles` | **missing** |
| Tag / styles | `Tag` / `TagStyles` | **missing** |
| Section / styles | `SectionLine` / nothing yet: there are no section line styles | **missing** |
| Guide / styles | `Guide` / `GuideStyles` | **missing** |
| Opening elevation / styles | `OpeningElevation` / nothing yet | **missing** |
| Plan view / styles | `PlanDrawing` / nothing yet | **missing** |
| Section view / styles | `SectionDrawing` / nothing yet | **missing** |
| Level manager | `Levels` | **missing** |
| Section manager | `Sections` | **missing** |
| Table report / table styles | `Tables` / `TableStyles` | **missing** |

### Row of the space button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Space / styles | `Space` / `SpaceStyles` | **missing** |
| From curves | `Space`, option `FromCurves` | **missing** |
| From surface | `Space`, option `FromSurfaces` | **missing** |
| Element that closes off rooms: set | `SpatialElementSet` | **missing** |
| Element that closes off rooms: unset | `SpatialElementUnset` | **missing** |

### Row of the guide button

| Button: left / right | What it can run today | Status |
|---|---|---|
| Guide / styles | `Guide` / `GuideStyles` | **missing** |
| Guide grid | `GuideGrid` | **missing** |
| From curves | `Guide`, option `FromCurves` | **missing** |

## Tab 4: tools

| Button: left / right | What it can run today | Status |
|---|---|---|
| Update selected objects | nothing for a selection. `UpdateDrawings`, `UpdateSpaces` and `UpdateTables` each do a part | **missing** |
| Opening array | nothing yet | **missing** |
| Profile from curve / profile manager | nothing yet | **missing** |
| Object properties / style properties | nothing yet. The settings are in Rhino's Properties panel only | **missing** |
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

VisualARQ's list has no button for openings. Ours can have one.

## Menu bar

One menu with a group for each kind. What the help names in each group, in its order:

| Group | Entries | What it can run today | Status |
|---|---|---|---|
| Wall | Wall; From curves; Set path; Extend; Unextend; From solid; Set custom solid; Wall styles | `Wall`, its `FromCurves`, `WallStyles` | **missing** |
| Curtain wall | Curtain wall; From curves; From surfaces; Extend; Unextend; Styles | `CurtainWall`, its `FromCurves`, `CurtainWallStyles` | **missing** |
| Beam | Beam; From curves; Styles | all three | **missing** |
| Column | Column; Extend; Unextend; Styles | `Column`, `ColumnStyles` | **missing** |
| Door | Door; Styles | `Door` | **missing** |
| Window | Window; Styles | both | **missing** |
| Opening | Opening; Opening array; Styles | `Opening` | **missing** |
| Stair | Stair; Spiral stair; Clearance outline; Styles | `Stair`, `StairStyles` | **missing** |
| Railing | Railing; From curves; Styles | all three | **missing** |
| Slab | Slab; From curve; From surface; Add boundary; Subtract boundary; Subtract stair clearance; Styles | all seven | **missing** |
| Roof | From boundary; From curve; From surface; Add boundary; Subtract boundary; Explode to roof slabs; Change slope angle; Styles | nothing | **missing** |
| Element | Element; Element styles; Furniture; Furniture styles. Furniture has no group of its own | nothing | **missing** |
| Edit tools | Add, subtract and extract solids; Add and remove interferences; Flip direction; Split; Fillet | nothing | **missing** |
| Annotation | Annotation; Styles | nothing | **missing** |
| Space | Space; From curve; From planar surface; Element set; Element unset; Styles | all six | **missing** |
| Tag | Tag; Styles | both | **missing** |
| Section | Section; Styles | `SectionLine` | **missing** |
| Guide | Guide; From curves; Guide grid; Styles | all four | **missing** |
| Opening elevation | Opening elevation; Styles | `OpeningElevation` | **missing** |
| 2D views | Plan view; Plan view styles; Section view; Section view styles | `PlanDrawing`, `SectionDrawing` | **missing** |
| Table | Table; Table report; Export; Styles | `Table`, `Tables`, `TableExport`, `TableStyles` | **missing** |
| Profile | From curve; Profile manager | nothing | **missing** |
| Properties | Object properties; Style properties; Document parameters | nothing | **missing** |
| Select | One entry for each kind; Same type; Same style | nothing | **missing** |
| Clashes | Clashes; Clash tests | nothing | **missing** |
| Loose entries | Update; Export to DWG; IFC export options | nothing | **missing** |
| Help | Help pages; support; website; a window with version, licence and user | nothing | **missing** |

Where `Levels` and `Sections` stand in this menu is not in the help. It names only Rhino's menu of panels and the menu of
a viewport title: to try in VisualARQ.

## Rhino's own menus

- Menu of panels: Levels, Sections and Tables are there because Curva Lite registers them as panels — **done** (`CurvaLitePlugIn.cs`; `Levels`, `Sections` and `Tables` open them). No test looks at the menu itself.
- Menu of a viewport title: Levels, Sections and the choice of a level as the view: **missing**. Not in description.

## Long right click on an object

VisualARQ adds one group with the name of the object to Rhino's menu.

- The group itself, with the name of the kind: **missing**
- Properties: **missing**
- Style properties: **missing**
- Flip direction: **missing**
- What belongs to the kind (the help shows a picture for walls only): to try in VisualARQ for each kind: **missing**
- Section line: add jog, remove jog, turn the viewing direction around. Only the last has a command (`ReverseSection`): **missing**. Not in description.
- Table: export: **missing** (`TableExport` is on the command line). Not in description.

## Keys and clicks

- Double click on an object opens its properties: **missing**
- Alt, Shift or Ctrl with a double click opens the properties of its style: **missing**
- Typing: all commands share a prefix in VisualARQ, so typing it lists them all — **differs**: ours have plain names by the owner's decision 4 in `docs/plan.md`, and nothing lists them. The menu has to do that job.
- Enter ends a command, and options can be clicked or typed — **done** (`TypedOptionTests.SeveralOptionsWorkTogetherAndBetweenPoints`)

## What description 25 left out

Please add these before building. Those marked * have nothing behind them yet, so no button now.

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

1. The toolbar with objects, and the rows with each way of making them.
2. The menu in the menu bar.
3. Double click for properties, and with a key for the style.
4. The entries in the right-click menu.
5. The selection buttons.
6. Commands that have no button because they do not exist: door and opening styles, flip, extend, spiral stair, roof, furniture.
7. One `Update` for everything selected.
