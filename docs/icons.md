# Icons for Curva Lite

The list of commands comes from `docs/visualarq-capabilities.md` and the toolbar. VisualARQ's icons were not opened, copied or
traced: each icon is drawn from what its button does.

## The look

- Solid shapes without outlines. Building parts are seen from above and aside, or from the front where that is clearer.
- **Blue** is the thing the button is about. **Grey** is what it belongs to, such as the wall around an opening.
- **White with a dark line** is paper: drawings, tables and lists.
- **Orange** is only what the button does. Usually it is a round mark at the lower right. A few edit tools, such as split and
  flip, show the action itself in orange instead.
  The white shape in a mark has square ends and, where it can, lies on whole pixels at 24, so that it stays crisp.
- **Red** is only a clash.

The drawings are SVG files of 24 x 24 in `rhino/toolbar/icons`. `tools/toolbar.ps1` puts object and mark together, makes the
object a little smaller when it has a mark, and makes the dark icons. A colour that is not in `rhino/toolbar/colours.json` stops the build.
Every two buttons must differ enough at 16, 24 and 32 pixels, in light and dark
(`ToolbarTests.TheIconsCanBeToldApartInLightAndDark`).

## Every button

| Button | What it does | Drawing | Mark |
|---|---|---|---|
| Wall | Draw walls from point to point | `wall` |  |
| Wall from curves | Make walls from curves | `wall` | `curves` |
| Wall styles | Wall styles | `wall` | `styles` |
| Curtain wall | Draw curtain walls between two points | `curtain-wall` |  |
| Curtain wall from curves | Make curtain walls from curves | `curtain-wall` | `curves` |
| Curtain wall from surfaces | Make curtain walls from upright rectangular surfaces | `curtain-wall` | `surfaces` |
| Material of curtain wall cells | Give the panels of some cells of a curtain wall another material | `curtain-wall` | `material` |
| Curtain wall styles | Curtain wall styles | `curtain-wall` | `styles` |
| Beam | Draw beams between two points | `beam` |  |
| Beam from curves | Make beams from curves | `beam` | `curves` |
| Beam styles | Beam styles | `beam` | `styles` |
| Column | Place columns | `column` |  |
| Column styles | Column styles | `column` | `styles` |
| Column Grasshopper style | Make a column style from a Grasshopper file | `column` | `grasshopper` |
| Beam Grasshopper style | Make a beam style from a Grasshopper file | `beam` | `grasshopper` |
| Door | Place doors | `door` |  |
| Window | Place windows | `window` |  |
| Window styles | Window styles | `window` | `styles` |
| Door from curves | Make doors from closed curves | `door` | `curves` |
| Door styles | Door styles | `door` | `styles` |
| Window from curves | Make windows from closed curves | `window` | `curves` |
| Opening from curves | Make openings from closed curves | `opening` | `curves` |
| Opening styles | Opening styles | `opening` | `styles` |
| Opening array | Copy doors, windows or openings along their wall and upwards | `opening` | `array` |
| Window shape | Give a window style the shape of a closed curve | `window` | `shape` |
| Opening shape | Give an opening style the shape of a closed curve | `opening` | `shape` |
| Opening | Place openings | `opening` |  |
| Stair | Draw a stair | `stair` |  |
| Clearance contour of a stair | Draw the outline of the hole that a stair needs | `stair` | `outline` |
| Stair styles | Stair styles | `stair` | `styles` |
| Railing | Draw a railing from point to point | `railing` |  |
| Railing from curves | Make railings from open curves | `railing` | `curves` |
| Railing styles | Railing styles | `railing` | `styles` |
| Slab from two corners | Draw a slab between two corners | `slab` |  |
| Slab from three points | Draw a slab from one edge and its width | `slab` | `three-points` |
| Slab from curves | Make slabs from closed curves | `slab` | `curves` |
| Slab from surfaces | Make slabs from flat, level surfaces | `slab` | `surfaces` |
| Add boundary to slab | Make a slab larger with closed curves | `slab` | `add` |
| Subtract boundary from slab | Make holes in a slab with closed curves | `slab-hole` | `subtract` |
| Subtract stair clearance from slab | Cut the hole that a stair needs in a slab | `slab-hole` | `stair` |
| Slab styles | Slab styles | `slab` | `styles` |
| Roof from two corners | Draw a shed, gable or hip roof between two corners | `roof` |  |
| Roof from three points | Draw a roof from one edge and its width | `roof` | `three-points` |
| Change roof slope angle | Give roofs one slope angle | `roof` | `slope` |
| Roof edge slopes | Give each edge of a roof its own slope | `roof` | `edges` |
| Roof styles | Roof styles | `roof` | `styles` |
| Space | Fill rooms with spaces | `space` |  |
| Space from curves | Make spaces from closed curves | `space` | `curves` |
| Space from surfaces | Make spaces from flat, level surfaces | `space` | `surfaces` |
| Set outline of space | Give a space another room or outline | `space` | `outline` |
| Set spatial element | Let objects close off rooms | `space` | `set` |
| Unset spatial element | Objects no longer close off rooms | `space` | `remove` |
| Space styles | Space styles | `space` | `styles` |
| Tag | Put tags beside the selected objects | `tag` |  |
| Tag at a point | Tag one object after the other, where you click | `tag` | `point` |
| Tag styles | Tag styles | `tag` | `styles` |
| Section line | Draw a section line | `section` |  |
| Reverse section line | Let section lines look the other way | `section` | `reverse` |
| Add jog | Add jogs to a section line | `jog` | `add` |
| Remove jog | Remove jogs from a section line | `jog` | `subtract` |
| Section styles | Styles of section lines | `section` | `styles` |
| Plan drawing styles | Styles of plan drawings | `plan-drawing` | `styles` |
| Section drawing styles | Styles of section drawings | `section-drawing` | `styles` |
| Guide | Draw guides between two points | `guide` |  |
| Guide grid | Draw a grid of guides between two corners | `guide-grid` |  |
| Guide from curves | Make guides from flat curves | `guide` | `curves` |
| Guide styles | Guide styles | `guide` | `styles` |
| Plan drawing | Make a drawing of a floor plan | `plan-drawing` |  |
| Section drawing | Make a drawing of a section | `section-drawing` |  |
| Opening elevation | Make drawings of the selected doors and windows seen from the front | `opening-elevation` |  |
| Opening elevation styles | Opening elevation styles | `opening-elevation` | `styles` |
| Levels | Buildings and levels | `levels` |  |
| Building boundary | Set the outline of a building from two corners or a closed curve, so that a view can show the building alone | `boundary` |  |
| Set level view | Floor plan of a level, or back to the model | `levels` | `view` |
| About Curva Lite | Version and licence of Curva Lite | `about` |  |
| Curva Lite help | Help of Curva Lite | `help` |  |
| Show the Curva Lite toolbar | Bring the toolbar of Curva Lite back | `show-toolbar` |  |
| Clashes | Clash tests and the clashes they find | `clashes` |  |
| Clash tests | Make and change clash tests | `clashes` | `list` |
| Sections | List of section lines | `section` | `list` |
| Table | Place a new table | `table` |  |
| Tables | List of tables | `table` | `list` |
| Export table | Write a table to a file | `table` | `export` |
| Export to IFC | Write walls, doors and windows of a level to an IFC file | `building` | `export` |
| Export selected to IFC | Write the selected objects to an IFC file | `building-selected` | `export` |
| IFC export options | Level and project name for IFC files | `building` | `settings` |
| Export to DWG | Write each layout to a DWG file with flat lines at true size | `plan-drawing` | `export` |
| Profile from curve | Make a profile from a flat closed curve, for columns and beams | `profile` | `curves` |
| Profile extract | Put the curve of an own profile in the model, to edit it | `profile` | `extract` |
| Profiles | Own profiles: rename, give them another curve, or delete one that nothing uses | `profile` | `list` |
| Table styles | Table styles | `table` | `styles` |
| Update drawings | Make plan and section drawings again | `plan-drawing` | `update` |
| Update spaces | Fill the rooms of spaces again | `space` | `update` |
| Update tables | Make placed tables again | `table` | `update` |
| Furniture | Place furniture from blocks | `furniture` |  |
| Furniture styles | Furniture styles | `furniture` | `styles` |
| Element | Place elements from blocks | `element` |  |
| Element styles | Element styles | `element` | `styles` |
| Annotation | Place annotations from blocks | `annotation` |  |
| Annotation styles | Annotation styles | `annotation` | `styles` |
| Fields | Fields of your own for objects: make, change and remove them | `fields` |  |
| Flip direction | Turn walls, curtain walls, beams, railings, doors and windows round | `flip` |  |
| Split objects | Divide walls, curtain walls, beams, railings and slabs at points or curves | `split` |  |
| Wall joint | Choose how the walls at a corner meet: automatic, none, mitre or butt, and the sort order | `joint` |  |
| Fillet objects | Join two walls, curtain walls, beams or railings at a corner | `fillet` |  |
| Wall set path | Give a wall the path of a curve | `wall` | `path` |
| Curtain wall set path | Give a curtain wall the path of a curve | `curtain-wall` | `path` |
| Beam set path | Give a beam the path of a curve | `beam` | `path` |
| Railing set path | Give a railing the path of a curve | `railing` | `path` |
| Column set insertion point | Give a column a new insertion point | `column` | `point` |
| Beam set start or end | Give a beam a new start or end point | `beam` | `point` |
| Furniture set position | Give a piece of furniture a new position | `furniture` | `point` |
| Element set position | Give an element a new position | `element` | `point` |
| Annotation set position | Give an annotation a new position | `annotation` | `point` |
| Railing set start or end | Give a railing a new start or end point | `railing` | `point` |
| Curtain wall set start or end | Give a curtain wall a new start or end point | `curtain-wall` | `point` |
| Door set position | Give a door another place | `door` | `point` |
| Window set position | Give a window another place | `window` | `point` |
| Opening set position | Give an opening another place | `opening` | `point` |
| Wall extend | Make walls reach slabs | `wall` | `extend` |
| Wall unextend | Let walls go of the slabs they reach | `wall` | `unextend` |
| Column extend | Make columns reach slabs | `column` | `extend` |
| Column unextend | Let columns go of the slabs they reach | `column` | `unextend` |
| Curtain wall extend | Make curtain walls reach slabs | `curtain-wall` | `extend` |
| Curtain wall unextend | Let curtain walls go of the slabs they reach | `curtain-wall` | `unextend` |
| Add solids | Take closed solids into walls, slabs and other objects | `solid` | `add` |
| Subtract solids | Take volumes out of walls, slabs and other objects | `solid` | `subtract` |
| Extract solids | Make added and subtracted solids Rhino solids again | `solid` | `extract` |
| Add interferences | Cut objects with solids or other objects that stay where they are | `cut` | `add` |
| Remove interferences | Stop other objects from cutting an object | `cut` | `remove` |
| Wall from solid | Make a wall in the shape of a solid along a line | `wall` | `solid` |
| Set custom solid of wall | Give walls the shape of a solid | `wall` | `shape` |
| Object properties | Properties of the selected objects | `properties` |  |
| Style properties | Style of a selected object | `properties` | `styles` |
| SelCurvaLite | Select all Curva Lite objects | `select` |  |
| SelSameStyle | Select objects of the same style as a picked one | `styles` | `select` |
| SelSameKind | Select objects of the same kind as a picked one | `same-kind` | `select` |
| SelWalls | Select walls, or the walls that join them, or their doors or windows | `wall` | `select` |
| SelCurtainWalls | Select all curtain walls | `curtain-wall` | `select` |
| SelDoors | Select all doors | `door` | `select` |
| SelWindows | Select all windows | `window` | `select` |
| SelOpenings | Select all openings | `opening` | `select` |
| SelSlabs | Select all slabs | `slab` | `select` |
| SelRoofs | Select all roofs | `roof` | `select` |
| SelColumns | Select all columns | `column` | `select` |
| SelBeams | Select all beams | `beam` | `select` |
| SelStairs | Select all stairs | `stair` | `select` |
| SelRailings | Select all railings | `railing` | `select` |
| SelSpaces | Select all spaces | `space` | `select` |
| SelTags | Select all tags | `tag` | `select` |
| SelTables | Select all tables | `table` | `select` |
| SelGuides | Select all guides | `guide` | `select` |
| SelSectionLines | Select all section lines | `section` | `select` |
| SelFurniture | Select all furniture | `furniture` | `select` |
| SelElements | Select all elements | `element` | `select` |
| SelAnnotations | Select all annotations | `annotation` | `select` |
| SelOpeningElevations | Select all opening elevations | `opening-elevation` | `select` |
| SelPlanDrawings | Select all plan drawings | `plan-drawing` | `select` |
| SelSectionDrawings | Select all section drawings | `section-drawing` | `select` |
| Export styles | Write styles to a file | `styles` | `export` |
| Import styles | Take styles from a file | `styles` | `import` |
| Make template | Make a template file with the ready styles | `styles` | `template` |
| Scale styles | Make every size in the styles larger or smaller by a number | `styles` | `scale` |
| Update | Update the selected objects, or all of them when none is selected | `update` |  |

## Panels, pages and ways of making

They show the same files, which are inside the plug-in (`rhino/CurvaLite/UI/Icons.cs`). The page of an object shows its drawing.
The panels show `levels`, `section`, `table`, `clashes` and `insert`. The ways of making are the `way-*` files: there orange is
what the user gives, and blue is what is made of it.

## Drawn for features still to come

| Button | Drawing | Mark |
|---|---|---|
| Roof from curves | `roof` | `curves` |
| Roof from surfaces | `roof` | `surfaces` |
| Add boundary to roof | `roof` | `add` |
| Subtract boundary from roof | `roof` | `subtract` |
| Explode roof into slabs | `roof` | `explode` |
| Spiral stair | `stair-spiral` | |
