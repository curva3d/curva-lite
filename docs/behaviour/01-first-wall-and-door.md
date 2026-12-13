# First wall and door

**Status:** cleared to build. The owner decided on 13 December 2026 that Curva Lite does what VisualARQ
does. Sources: VisualARQ's public help (pages and pictures) and public forum answers. Points marked
**(to confirm)** are not answered there.

This is step 1 of the plan. It proves that Curva Lite objects behave properly inside Rhino before
anything else is built. It is small on purpose.

## Drawing a wall

1. Type `Wall`. A panel shows the wall's settings before you start.
2. Click the start point, then the next points. You see the real wall, with its thickness, and a live
   dimension with its length.
3. Typed coordinates, lengths and angles, object snaps and Ortho work as in Rhino's own commands.
4. Each click adds the next wall from the end of the last one. Enter, Esc or right-click finishes.
5. Each straight piece is its own wall. Walls already drawn stay when you press Esc.

`FromCurves` comes in step 2, with curved walls and more styles.

### Settings

| Setting | Starts as |
|---|---|
| Name, description, tag | Empty |
| Style | Generic 300 mm: one layer, 300 mm thick |
| Load bearing | Yes |
| Height | From the style: 2.7 m. Each wall can have its own. |
| Elevation | 0 |
| Alignment | Centre. Left and right are measured looking along the wall's direction. |
| Alignment offset | 0 |
| Cleanup radius | Automatic: half the wall's thickness, so 150 mm |
| Maximum extension | 1 m |

In a file that uses other units, the real size stays the same.

### Corners

- When a wall's end comes within the cleanup radius of another wall's line, the two join by themselves.
  The wall is lengthened or shortened to meet the other, by no more than the maximum extension.
- The line you drew does not move. Only the wall's shape changes.
- Walls of the same style meet with a mitre. Step 1 has one style, so every corner is a mitre.
- A wall that ends against the side of another stops at its face.
- Walls join only where they overlap in height **(to confirm)**.

## Placing a door

1. Type `Door`. A panel shows the door's settings, and a door follows the cursor.
2. Near a wall's line, it snaps into the wall, turns with it and shows the opening it will cut.
   Click to place it, then click the side it opens to.
3. Away from any wall, click to place it, then set its direction, then its opening side. It stands free
   and cuts nothing.
4. Carry on placing doors. Enter or Esc finishes.

### Settings

| Setting | Starts as |
|---|---|
| Name, description, tag | Empty |
| Style | Hinged: one swing leaf in a frame |
| Size | 700 mm wide, 2000 mm high. This is the size of the opening in the wall. |
| Cut depth | Automatic: enough to cut right through the wall |
| Alignment in the wall | Centre. Also interior and exterior. |
| Alignment offset | 0 |
| Horizontal alignment | Centre. Also left and right. |
| Vertical alignment | Bottom. Also top. |
| Elevation | 0, measured from the bottom of the wall |
| Opening side | The side you clicked |
| Maximum aperture | 50% |
| Aperture | 50%. 0% is closed and 100% is fully open. |

## Changing them afterwards

| You do this | This happens |
|---|---|
| Select one wall or door | Its control points appear. |
| Drag a wall's start or end point | The wall stretches or turns. Corners and doors update. |
| Drag a wall's side arrow | The wall gets longer or shorter without turning. |
| Drag a wall's top arrow | The height changes. |
| Drag a wall's bottom arrow | The wall's line moves up or down. |
| Drag a door | It slides along its wall or jumps to another. The old opening closes. |
| Drag a door clear of every wall | It comes loose and stands free. The opening closes. |
| Drag a free door to a wall | It snaps in and cuts its opening. |
| Drag a door's opening-side point across the wall | It opens to the other side. |
| Change a value in the Properties panel | The object updates at once. Several selected objects change together. |
| Move, copy, rotate or mirror a wall and its doors together | Everything stays as it was, in the new place. |
| Move only a wall | Its doors go with it **(to confirm)**. |
| Copy only a wall | The copy has no doors **(to confirm)**. |
| Delete a door | The opening closes. |
| Delete a wall | Its doors stay and stand free **(to confirm)**. |
| Scale a wall or door along one direction | The wall's length or height changes, or the door's width or height. Thickness comes from the style and stays **(to confirm)**. |
| Use a Rhino command that does not work on blocks, such as `Bend` | Nothing changes. |
| `Explode` | It becomes ordinary Rhino solids and is no longer a wall or door. |
| Undo | One undo takes back one action, including every corner and opening it changed. |

Walls and doors affect each other even when their layer is turned off.

## Saving and sharing

- Save, close and reopen: every wall and door is still editable.
- Without Curva Lite, each wall and door opens as a normal Rhino block with the right shape.
- Copy and paste between two files keeps walls and doors editable.

## Installing

A test package installs from Rhino's Package Manager, using a folder on this PC. Nothing is published
for other people in this step.

## How we know it is finished

- Every row in the table above has an automatic test inside Rhino 8.
- Changing one wall takes under 0.05 seconds in a model with 100 walls and 50 doors.
- The owner draws a small plan with it, following a short list, and says whether it feels right.
- The owner tries the same file on a Rhino without Curva Lite.

## Not in this step

Windows, curved walls, the style editor, door handles, levels, plan symbols, hatches and Rhino 9. They
come in later steps. Rhino 9 is checked once it is installed on this PC.
