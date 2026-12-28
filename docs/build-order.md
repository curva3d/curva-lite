# Build order

For the code agent. Everything that can be built now without waiting on OPO, in steps of about one day's agent work.
Written on 15 December 2026 from `docs/parity/` and `docs/behaviour/`. Shared things come forward when several objects
need them.

## How to use it

- Take the steps in this order. A step that gets stuck is set aside; go on with the next.
- `P07` is the file in `docs/parity/` with that number, `B09` the one in `docs/behaviour/`. After it is the section.
- Every step has a description. If something is missing in it, ask before building that part, and build the rest.
- Points marked "(to confirm)" can be built as written.

**A step is done when** its own column is true, and:

1. Each line it covers in the parity file is marked done, with its test, or has the reason why not.
2. Undo takes it back in one step, and it stays after saving and opening.
3. It works from its button, menu line and command line, and with several objects selected where that makes sense.
4. `docs/hand-test.md` has its steps, and someone has tried them with the mouse.

## The steps

| # | Step | Covers | Read | Done when |
|---|---|---|---|---|
| 1 | **Shared: finish what is under way.** Toolbar, menu, insert window, last values, double-click; what is selected already; the starting sizes of doors, windows and openings | P00; P08 "The insert dialog"; P02 to P04 "Command-line options and starting values" | B25, B01, B02, B11 | The "Before you start" part of `docs/hand-test.md` passes. A door starts at 900 x 2000, a window at 900 x 1000 at 1000, an opening at 900 x 1000. After a restart, and in a new model, the insert window has the starting values again |
| 2 | **Slabs: making and editing.** The command goes on; several slabs and curves in Add and Subtract; a slab of two pieces, or of none; the stair height has to be typed | P07 "Ways of making it", "Edits and other commands" | B09, B28 | Cutting a slab in two leaves one object. Every result is said on the command line, and nothing is refused for leaving nothing or loose pieces |
| 3 | **Slabs: own thickness** for each layer of one slab; load bearing | P07 "Geometry", "General" | B28, B09 | Only the one slab changes. Emptying the field gives the thickness of the style again |
| 4 | **Shared: attributes of styles and layers.** The tab, the choices, the values; slabs and walls first, then every other style window | P08 "Attributes of a style and of each part"; "Each layer" in P01 and P07 | B31, first half | A layer of a wall has its own Rhino layer, colour and material, and one object can have its own |
| 5 | **Shared: hatches where things are cut.** Section styles in floor plans, live sections and drawings; no line between equal hatches, where colour does not count; drawings keep layers and colours | P06 "Live section", "Section styles of objects", "What the drawings show"; P01, P07 "In plans, sections and drawings" | B31, B27 "Lines that disappear" | A section through wall and slab shows a hatch for each layer, the same in the view and in the drawing. With the same hatch, the line between the core of the wall and the slab goes, and the lines between the layers of one wall stay |
| 6 | **Shared: the newer OPO engine and objects** | `docs/architecture.md`, "What OPO can do, and Curva Lite does not use yet" | B03 | All tests pass on it, and the speed limit holds. The models of the old version open unchanged |
| 7 | **Walls: layers and joints.** The first layer of a wall goes to its right, which changes what is built; core to core at a T, a crossing and a corner with layers in opposite order; walls of two thicknesses. Which of two styles runs through (core, then thicker, then first drawn) waits on opo 69 | P01 "Each layer", "Other walls" | B03 "The solids", "Where walls meet" | The first layer is on the right, with each alignment. Walls in models that exist look as before. The `gap` tests for joints in `layers.rs` are turned round and pass |
| 8 | **Walls: making and settings.** `Close` and `Undo` while drawing; curves selected already; height in the style; length, area, volume and thickness shown | P01 "Ways of making it", "Geometry", "The style" | B01, B04, B03 "The values of one wall" | Each works, and the thickness of one layer of one wall too. The offsets of a layer wait on OPO |
| 9 | **Shared: flip, split and set path**, for walls, curtain walls, beams and railings | P08 "Flip", "Split"; P01 "Set path" | B22, B23 | A door goes with the part that has its middle. Both parts keep name, tag, style and height. A flipped wall stays in place, with its layers the other way round. On a new path, doors go to the nearest point. Fillet with radius 0 goes along; the arc waits |
| 10 | **Shared: extend and unextend**, for walls, columns and curtain walls, to a level underside that covers the whole object | P01 "Extend", "Unextend"; P09, P13 "Extend" | B23 | The object follows at once when the slab moves, can also get shorter, and gets its own height back when the slab goes. Of two slabs above each other, the lower one counts. A slope or a part covered gives a message; VisualARQ makes a step there, which waits on OPO |
| 11 | **Shared: plan visibility**, the look of what is above the cut, and plan cut elevation | P08 "Display settings of each object"; "Display" in P02 to P04 | B31 "Plan visibility" | A high window shows in plan, at its middle or at a height that is typed, and a beam above the cut shows dashed. Beams, slabs and stairs start with what is overhead, the others without |
| 12 | **Shared: named sizes**, and the list `Profile` with `Other` | P08 "The style window"; P02 to P04, P09, P10 (sizes) | B29 "Named sizes", B34 "Several sizes in a style" | Windows and columns have it. Changing a size changes every object that uses it. Deleting it leaves them with `Other` and the same numbers |
| 13 | **Doors: styles.** `DoorStyles` with frame, stop, one leaf, handle and sizes; new in steps | P02 "Style settings" | B29 | Two styles side by side. Only settings that OPO shows are offered. Walls and curtain walls start as what a style goes into, slabs and roofs do not |
| 14 | **Doors: open leaf and cut depth** | P02 "Opening", "Geometry", "In plans, sections and drawings" | B01, B29 "Leaves", "What OPO has" | The leaf stands open in 3D, and the plan shows one leaf. 50% is a right angle and 100% half a turn |
| 15 | **Windows: kinds of leaves**, handles, cut depth | P03 "The style", "Handle", "Geometry" | B30 | Sliding, awning and hopper can be chosen for each leaf. Awning and hopper both open to the opening side. How far a leaf is open has no setting yet |
| 16 | **Windows: other shapes and from curves** | P03 "From curves", "The style" | B30, B29 "Shape", "From curves" | A closed, upright curve with straight sides gives a window with its hole and one fixed pane. Curves with arcs are skipped with a message: OPO's outline has straight sides only. A level curve gives a free one that cuts no slab, as long as the style does not go into slabs |
| 17 | **Openings: styles and arrays.** `OpeningStyles` with sizes; shapes with straight sides, also from curves; `OpeningArray`, also for doors and windows | P04 "Style settings", "From curves", "Opening array" | B29, B24 | An array of three by two windows undoes in one step. The frame of an opening comes only if OPO has one. A level curve gives a free opening that cuts no slab, as long as the style does not go into slabs |
| 18 | **Columns and beams: steel sections** and all sizes of a profile | P09, P10 "Style settings", "Settings in the properties panel" | B34 "Several sizes in a style" | IPE, HEA, HEB, angles and tubes by name, from sources with a free licence. No channel or angle for columns |
| 19 | **Shared: styles from blocks**, for columns, doors, windows and openings | P09 "From your own blocks"; P02 to P04 "The style" | B34 "Columns from blocks", B29 "From blocks" | Model and plan each show their block, and the hole stays |
| 20 | **Shared: another path or point** from the panel, and control points of several objects (F10) | P09, P10, P12, P13 "Settings in the properties panel", "Control points and arrows" | B34 "Another path", B25 "Control points of several objects" | It works for columns, beams, railings and curtain walls. F10 shows the points of a wall and a door together |
| 21 | **Stairs.** Winders, also for one turn; clearance contour; first step number; limits of the comfort rule | P11 "Balanced stair", "Each flight and each landing", "Clearance contour" | B34 "Stairs with winders", "Clearance contour"; B12 "Settings", "Styles" | A stair with a landing in one turn and winders in the other. A second stair counts on from the first, and the first number can also be 0 or negative. The comfort rule starts off and is a switch in the style only; when it is on and a new stair breaks it, a question asks whether to go on |
| 22 | **Railings.** The next railing in one command; smaller gaps under the rail; glass or mesh | P12 "Along points", "Ours only" | B34 "Railings one after the other", B13 | No gap is larger than the one typed |
| 23 | **Curtain walls.** From upright, rectangular surfaces; another material for the panel of one cell | P13 "From surfaces", "Infill" | B34 "Curtain walls from surfaces", B15 "Another material for one cell" | Leaning and other surfaces are skipped, with one message. One cell has another material, also after saving. The curtain wall has the height of its surface, and the surface stays |
| 24 | **Spaces.** A name after each click; one at a time from curves and surfaces | P15 "Ways of making it" | B34, part on spaces; B16 | Five rooms with their names in one command. A column in a room is left out of the usable area and stays in the built one |
| 25 | **Tags.** Use what is selected at once; frame from a block; font and alignment | P16 "Ways of making it", "Style settings" | B17, B31 "The attributes" | Selected objects get tags without Enter. A tag shows its text in a block of the file |
| 26 | **Tables: lists instead of typing.** Window to place a table, columns, sort and sharing from lists, filters with Apply, page for a placed table | P17 "Ways of making it", "The Table Report panel", "Style settings" | B35, B18 | A table style is made without typing a code. The filters need a try with the mouse in VisualARQ first |
| 27 | **Guides.** Along curves; first label; grid options at both corners; snap radius; one page for both links | P18 "Ways of making it", "Style settings" | B34 "Guides from curves", B24 "Links to levels and guides" | A column on a curved guide moves with it. A grid starts with 4 rows and 6 columns, with letters for the columns and numbers for the rows |
| 28 | **Shared: own fields.** Making them in three places, and their values | P08 "Parameters" | B32 | A field "Fire rating" on a style, with another value on one door |
| 29 | **Shared: own fields in tags, labels and tables** | P15, P16 "Style settings"; P17 "Columns" | B32 "Where they show" | The value shows in all three, and can be typed in the table |
| 30 | **Shared: right-click menu, selecting, one `Update`** | P00 (right-click); P08 "Select", "Update" | B25 "Long right click", B24 | Every kind has its name in Rhino's menu. The select commands skip hidden and locked objects |
| 31 | **Shared: solids and interferences** | P08 "Add, subtract and extract solids", "Interferences" | B22 | Plans, sections and volumes have the result, and the objects can still be changed. With an interference, the cut follows when the cutting object moves, and the hole stays when that object is deleted |
| 32 | **Walls from solids** | P01 "From a solid", "A custom solid" | B23 "Walls from solids" | A door cuts such a wall |
| 33 | **Export to DWG** | P19 "Export to DWG" | B33 "DWG" | A layout becomes a file with flat lines at true size |
| 34 | **Export to IFC, first part:** walls, doors and windows of one storey | P19 "IFC" | B33 "IFC", step 1 | The file opens in another program. The message says what was left out. The file is IFC 4.3, the only version that OPO writes. VisualARQ offers only 2x3. Choices that OPO does not have are not shown |

Not in the order you gave, but also possible now. They follow after step 34:

| # | Step | Covers | Read |
|---|---|---|---|
| 35 | Levels: several at once, duplicate, top and bottom offset, level marks at the right edge with a dashed line, right-click menu. Also two changes to what is built: the link switch of a level starts off, and the list shows elevations from zero at the start | P05 | B36, B05, B06 |
| 36 | Section lines with jogs, and their styles, with seven kinds of arrow. In a drawing the pieces stand side by side, not unfolded | P06 "Section lines" | B37, B07, B31 "The attributes" |
| 37 | Drawing styles with overrides, ceiling plans, areas from a curve. Also three changes to what is built: the border of a plan starts on, and the title of a section starts as `A - A'`; deleting a section line also deletes its drawings, in one undo step and with a message | P06 "Drawings" | B08, B31 "Drawings" |
| 38 | Opening elevations: finish the command, its button and its styles | P19 "Opening elevations" | B20 |
| 39 | Furniture and elements, in plans, tables and tags too. Uses step 19 | P19 "Furniture", "Elements" | B21 |
| 40 | Annotations | P19 "Annotations" | B24 "Annotations" |

Left out by the owner's rule (plan decision 10): styles made with Grasshopper, and Grasshopper components.

Clashes, templates and the language were left out of this list as nobody had described them. They are described now:
`docs/behaviour/40-clashes.md` and `docs/behaviour/41-small-commands.md`.

## Left for the mouse in VisualARQ

These could not be tried by script. Build them as described. Try them by hand in VisualARQ before the step counts as done.

| Step | What to try |
|---|---|
| 13, 15 | A second leaf: the side of its hinges, and sliding leaves in one line or behind each other |
| 13, 16, 17 | A door, window or opening clicked into a slab or roof |
| 15 | What a plan shows for hung, awning and hopper windows |
| 17 | `OpeningArray`: whether the number counts the first one, and the distance upwards |
| 19 | Styles from blocks: the base point, and what height and size do to the block |
| 20 | Control points of several objects |
| 24 | Whether the outline of a room shows under the mouse |
| 25 | The frame of a tag from a block |
| 26 | The filters of a table, and whether the choices stay for the next one |
| 30 | The options of the command that selects walls: they did not come up by script |

## What waits on OPO

When an issue closes, take the newer engine or object first. Then build what the issue unlocks, once the step in the last
column is done.

| Issue | Unlocks | After step |
|---|---|---|
| opo 55 | Beams cut to fit each other, with their end cuts and cut length (P10; B34). Also needed for columns with a sloped end | 6 |
| opo 65 | Curved slabs and round holes (P07; B28). Then curved beams, railings and curtain walls (B34), and fillets with an arc for them (B22) | 2 |
| opo 66 | Wrapping at ends and openings (P01; B03) | 7 |
| opo 67 | Curtain walls that lean, or with another outline (P13; B34) | 23 |
| opo 68 | Walls, slabs and columns that cut each other (P01, P07, P09; B27). Roofs and slabs with library 136. Stairs, and roofs against walls, need nothing: they leave each other whole, as tried in VisualARQ 3.2 | 5 |
| opo 69 | The kind of a wall joint, butt by itself between styles, sort order (P01; B26) | 7 |
| opo 70 | Curved walls, with their openings; then fillets with an arc for walls (P01; B26, B22) | 9 |
| library 133 | How far a window stands open, in 3D and in plan (P03; B30) | 15 |
| library 136 | Roofs (P14; B14). Roofs and walls do not cut each other | 5 |
| library 137 | Sills cut out of the wall, and glazing bars that stop at the leaf (P03) | 15 |
| library 138 | Stairs without a slab, treads, risers, a landing in a straight flight (P11; B34) | 21 |
| library 139 | Railings: free parts, other profiles, closed corners (P12; B13) | 22 |
| library 140 | Curtain walls: exact cells, empty cells, no frame, mitred corners (P13; B15) | 23 |
| library 141 | Rooms in IFC (P15; B33) | 34 |
| library 145 | Sloped slabs, with their edge cuts (P07; B28) | 3 |
| library 146 | Spiral and curved stairs, balanced winders (P11; B34). How a spiral stair is made is settled by a try | 21 |
| library 147 | Double, sliding, folding and glazed doors (P02; B29) | 13 |
| library 148 | Hung windows (P03; B30) | 15 |
| library 149 | Profiles from curves, and channels and angles for columns (P08 "Profiles"; B24, B34) | 18 |
| library 150 | Turning back at one landing, round landings (P11; B34) | 21 |
| library 151 | Side lights, other door shapes, more than three leaves, stop and sill sizes of windows (P02, P03; B29, B30) | 13, 15 |
| opo-rs 101, 118 | The rest of the IFC export: all kinds of objects, several storeys, types (P19; B33) | 34 |

**Asked for last:**

- Library 152: a wall with a stepped or sloped top. OPO's wall has one height. Step 10 needs it to follow a sloping slab, a roof or a
  stair.
  Checked on 21 Dec against the OPO that Curva Lite uses (f730a50): the wall template has `top_mode` (storey or unconnected), `base_offset`,
  `top_offset` and one `height`, all for the whole wall. The scene of the engine reads one `bottom` and one `top` for each wall. Missing: a top
  that is a line along the wall (height at stations, with steps or slopes) or a surface, and the same top for each layer, so that cuts, joins and
  openings follow it. Until then a wall that reaches a slab or a roof that slopes keeps one height (`ReachTests`).
- Library 154: top and bottom offset for each layer of a wall (positive top goes up, positive bottom goes in). Checked the same way: a layer of the
  wall template has `material`, `thickness`, `function`, `core` and `wrap`, and no offset along the height. Missing: the two values in the layer,
  taken into the layer solids, the cuts of description 27 and the joins.
- Library 153: windows with arcs in their outline: round, quarter arc, pointed and round arch. Steps 16 and 17 need them. Opo issue 65
  only names openings in passing, and library issue 151 asks for doors.
- Library 154: layers of a wall that end lower or higher than the wall (P01 "Each layer"; B03 "The values of one wall"). OPO's layers have
  only a material, a thickness and a function.
