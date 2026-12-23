# Export to IFC and DWG

From VisualARQ's public help, read on 15 December 2026. The window with the IFC options was tried in VisualARQ 3.2 that day, once. It
was cancelled, so no file was made. Points marked **(to confirm)** are our
reading. Where the help says nothing, the text has a choice of ours, marked **(to confirm in VisualARQ)**. VisualARQ's way
and its starting value win wherever we can find them.

IFC carries the building to other programs: each wall as a wall, with its data. DWG carries the sheets: each layout as flat
lines.

## IFC

### Making a file

1. Choose `Save As` or `Export` in Rhino, with the file type IFC. The help names only `Save As`.
2. The window with the export options opens by itself while a file is made, as tried in VisualARQ 3.2. So it does with `Options...`
   in the window of step 1 and with the command `IfcExportOptions`, also in the menu. A tick `Always use these settings`, off at the
   start, stops it from opening.
3. Choose a name and place. Save.

- The model itself does not change.
- Exporting a selection writes only what is selected, and nothing that hangs on it. Tried in VisualARQ 3.2 on 23 December 2026:
  three walls of 300, and a door in each of two of them, standard styles, no levels. Of two selected walls that hold doors,
  `Export` with the type IFC wrote the two walls and nothing else: no door, no opening, and no void or fill relation.
  The walls are written as plain shapes, so the holes of the doors are not in the file either. The same model with
  everything selected wrote the 3 walls, the 2 doors, 2 openings, and the relations that cut each hole and put each door
  in it. Neither file has a storey or a building, as the model has no levels.
- So to have the doors of a wall in the file, select them with the wall. Curva Lite 0.1.4 does the same with
  `ExportSelectedToIFC` ("2 walls, 0 doors and 0 windows"), which matches; whether ours writes the holes of the walls
  that were not selected with their doors **(to check)**.
- A message at the end says how many objects were written, and how many were left out and why **(to confirm in VisualARQ)**.

### Export options

Two tabs, as tried there. The choices are kept with the file **(to confirm)**.

**Options**

| Setting | Choices | Starts as |
|---|---|---|
| Version | VisualARQ 3.2 offers only IFC 2x3, as tried. OPO writes only IFC 4.3. | IFC 4.3 for us, as long as OPO writes nothing else |
| Curves as polylines | Yes, no | Yes, as tried there |
| Surfaces as meshes | Yes, no. In IFC 2x3 solids always become meshes. | Yes, as tried there |
| What to export | Objects and properties, or geometry only | Objects and properties, as tried there |

- OPO's writer gives exact solids and has none of the last three choices yet. Until it has, the window does not show them.
- "Geometry only" writes shapes without data.
- Meshes are as fine as the render mesh settings of the file, or those of the object when it has its own. A mesh that is
  already in the model is written as it is.

**Layers**

- A list of all layers, each with a tick and an IFC type. The tab is there in VisualARQ 3.2; its list could not be read by script.
- Without the tick, the plain Rhino objects on that layer are not written. Whether that also holds for objects of Curva Lite
  **(to confirm)**.
- The type starts as `Ifc Proxy` **(to confirm)**: a thing without a meaning.

### What each object becomes

Objects of Curva Lite get their type by themselves:

| Curva Lite | IFC |
|---|---|
| Wall, curtain wall | `IfcWall`, `IfcCurtainWall` |
| Beam, column | `IfcBeam`, `IfcColumn` |
| Door, window | `IfcDoor`, `IfcWindow`, each in its hole (`IfcOpeningElement`) **(to confirm)** |
| Opening | `IfcOpeningElement` **(to confirm)** |
| Stair, railing | `IfcStair`, `IfcRailing` |
| Slab, roof | `IfcSlab`, `IfcRoof` |
| Space | `IfcSpace` |
| Level | `IfcBuildingStorey` with its name and height **(to confirm)**. Objects without a level go to the one below them **(to confirm in VisualARQ)**. |
| Furniture, element | `IfcFurniture`, `IfcBuildingElementProxy` **(to confirm)** |
| Tags, tables, guides, section lines, drawings, annotations | Nothing **(to confirm)** |

With each object go its name, description and tag, its sizes, its material, and for walls and slabs the layers **(to
confirm)**. Own fields (description 32) go along too **(to confirm)**.

An object keeps its IFC identity (`GlobalId`) from one export to the next, so that other programs can see what changed **(to
confirm in VisualARQ)**.

### Plain Rhino objects

The Properties panel gets a page `IFC` for objects that are not of Curva Lite, one or several at once.

| Setting | Meaning | Starts as |
|---|---|---|
| Type | `By layer`, `No export`, `Ifc Proxy`, or a type from the list | `By layer` |
| Name | Text | Empty |
| Description | Text | Empty |
| Tag | A number or mark of this one piece | Empty |

The types are those of VisualARQ:

- **Building:** beam, column, covering, curtain wall, door, footing, member, pile, plate, railing, ramp, ramp flight, roof,
  slab, stair, stair flight, wall, window, part of a building element.
- **Concrete:** reinforcing bar, reinforcing mesh, tendon, tendon anchor.
- **Services:** distribution element, energy conversion device, flow fitting, flow moving device, flow segment, flow storage
  device, flow terminal, flow treatment device, electrical element.
- **Other:** element assembly, discrete accessory, fastener, mechanical fastener, equipment element, furnishing element,
  transport element, virtual element.

Electrical element and equipment element are not in IFC 4.3. There they become a proxy with that name **(to confirm in
VisualARQ)**.

### What OPO can do

OPO has a writer, `opo-ifc`. Curva Lite uses it for walls, doors and windows, and for the other objects that are made of an
OPO object.

| Part | OPO's writer, at the pinned version `d2b2aef` |
|---|---|
| Version | IFC 4.3 only |
| Project, site, building | Written. Only the name of the project is given. |
| Storey | One for each level, or only the one chosen |
| Walls | Joined, as exact solids |
| Doors and windows in walls | With the hole they cut and the link between wall, hole and door, and with the sizes of their style |
| Holes in slabs and roofs | In the slab or roof itself, without an IfcOpeningElement |
| Slabs, roofs, columns, beams, stairs, railings, curtain walls | As objects that stand on their own: the OPO shape, turned about the vertical and moved |
| Name, description, tag, identity | Given for every object; the identity is the object's own id |
| The same file again | The same identities |

**Not in the file, and said in the message** (to ask in opo-rs issue 118):

- Own fields of an object: the writer takes none.
- Shapes that lean, as a sloped beam, and mirrored profiles: the writer only turns about the vertical and moves.
- Added or removed solids, coatings, and profiles of the file.
- Curtain walls with parts, corners shared with another, or cells of their own, which are made after OPO's shape.
- Rooms (library issue 141): the writer takes OPO objects only, and there is none for a room.
- Openings, and doors and windows that stand free. The writer puts doors and windows only in walls: of what lies in a
  slab or a roof, only the hole is written. A wall is written without the holes of its openings.
- Doors, windows, columns and beams made from a Grasshopper file, which the writer cannot take; a wall is then written
  without the hole.
- What is done to a door or window after OPO made it: a frame, glass or handle taken away, another place of the leaves,
  open leaves, and a cut depth (the file cuts right through the wall).
- Furniture.
- The side a window opens to, when it is turned in the wall: OPO's window cannot be turned round, so its opening side stays
  where OPO puts it. Its frame and hole stand where the model has them.
- Plain geometry from Rhino, IFC 2x3 and IFC 4, curves as polylines, and geometry only.

A door or window stands in the depth of its wall as in the model, also when it is turned or mirrored, and its hole goes
through the wall.

Objects that cut each other are written as their styles make them, uncut, and the message says how many. Types (one `IfcDoorType` for all doors of a style),
plan symbols, materials, layers and quantities are as the writer makes them (opo-rs issue 101).

Curva Lite moves some shapes after OPO made them: the nine places of a column, the side a window opens to. The writer has to
take the shape as it stands, or the file differs from the model.

**Ours in any case:** the window with options, the page in the Properties panel, types by layer, which object is on which
level, and Rhino's geometry.

### In steps

1. The newer engine, with walls, doors and windows for one storey.
2. The request to OPO for the list above.
3. Plain Rhino objects, with types by layer and by object.
4. IFC 2x3 and the choices for meshes and polylines.

A file that leaves out slabs or stairs must say so in its message.

## DWG

### Making the files

Command `ExportToDWG`, with a button on the tab Tools and a line in the menu.

1. A window lists the layouts of the file, each with a tick. Tick those to export. At the start all are ticked **(to confirm
   in VisualARQ)**.
2. Choose a folder. Each layout becomes one file with its name **(to confirm)**.
3. Choose one of Rhino's export schemes for DWG. At the start it is the one that Rhino used last **(to confirm in
   VisualARQ)**.
4. OK writes the files.

- Files that are there already: one question for all of them **(to confirm in VisualARQ)**.
- Cancel at any step writes nothing. Esc stops a long export; files that are done stay.
- A model without layouts says so.

### What Rhino can write

Tried in Rhino 8: `FileDwg.Write` writes the model space only. A headless document writes nothing when it was made empty and filled
with objects; and paper space and viewports are not written from any document. So the sheet is drawn in the model space at the size
of the page, with a frame for the page and for each detail, and the flat lines of each detail lie beside it at true size. A detail
with a viewport on paper space (to confirm in VisualARQ) has to wait for a way to write it.

### What is in a file

| In Rhino | In the DWG |
|---|---|
| What is drawn on the sheet itself: title block, text, dimensions | The same, on the sheet (paper space) |
| A detail on the sheet | A viewport of the same place, size and scale |
| What the detail shows | Flat lines, hatches and text in the model space, at true size **(to confirm)** |
| Size and settings of the sheet | The same |

- A detail shows its objects as Rhino does: cut plans with their fills, dashed lines above the cut, hidden lines left out
  **(to confirm)**.
- Layers, colours, line types and print widths stay **(to confirm)**. Objects get the layer they have in Rhino.
- Several details of one sheet lie beside each other in the model space **(to confirm)**.
- Layers that are off in a detail are left out of it.
- A detail with perspective becomes flat lines too, without a scale **(to confirm)**.
- A shaded or rendered detail gives its lines only **(to confirm)**.
- Plan and section drawings, tags and tables are flat already, and go as they are.

### What is needed

OPO has no part in it. Rhino writes the DWG file itself. Ours are the window, and the flat lines of each detail. Those lines
can come from the same work that makes plan and section drawings. So nothing waits.

## Later

- Reading IFC. The help says on its first page that VisualARQ imports IFC, without any steps. To try in VisualARQ.
- IFC types and fields for one object of Curva Lite.
- IFC 5. OPO's own files are already in its format.

## Covers

- `19-not-started.md`: "IFC"; "Export to DWG".
- `08-common.md`: what it says about the page IFC Tag.
- `01-walls.md` to `15-spaces.md`: the lines on IFC export.
