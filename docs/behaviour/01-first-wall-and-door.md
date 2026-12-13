# First wall and door

**Status:** waiting for the owner's approval.

This is step 1 of the plan. It proves that Curva Lite objects behave properly inside Rhino before
anything else is built. It is small on purpose.

## Drawing a wall

1. Type `Wall`. The Properties panel shows the style, height and alignment before you start.
2. Click the start point, then the next points. You see the real wall, with its thickness, while you
   move the cursor.
3. Typed lengths and angles, object snaps and Ortho work as they do for Rhino's `Polyline`.
4. Press Enter to finish. Each straight piece is its own wall, and the corners join by themselves.

**Options in the command line:** Height, Alignment (left, centre, right), Flip, Close, Undo.

**Starting values:** one style, 230 mm thick (15 mm plaster, 200 mm block, 15 mm plaster), 2.7 m high,
centred on the line you draw. In a file that uses other units, the real size stays the same.

`FromCurves` comes in step 2, with curved walls and more styles.

## Placing a door

1. Type `Door`. A single swing door follows the cursor.
2. Near a wall, it snaps into the wall and shows the opening it will cut.
3. Click to place it. Move the cursor to choose which side it opens to and where the hinges are, then
   click again.
4. Carry on placing doors, or press Enter to finish.

**Starting values:** 900 mm wide, 2100 mm high.

A door can't be placed away from a wall in this step.

## Changing them afterwards

| You do this | This happens |
|---|---|
| Drag a wall's end point | The wall stretches or turns. Corners and doors update. |
| Drag a wall's top arrow | The height changes. |
| Drag a door | It slides along its wall, or jumps to another wall. The old opening closes. |
| Change a value in the Properties panel | The object updates at once. Several selected objects change together. |
| Move, copy, rotate or mirror a wall | Its doors go with it. |
| Delete a wall | Its doors are deleted too. |
| Delete a door | The opening closes. |
| Undo | One undo takes back one action, including every corner and opening it changed. |
| Scale or bend a wall with Rhino's own tools | Not supported yet. The wall stays as it was, and a message says why. |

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

Windows, curved walls, the style editor, levels, plan symbols, hatches and Rhino 9. They come in later
steps. Rhino 9 is checked once it is installed on this PC.
