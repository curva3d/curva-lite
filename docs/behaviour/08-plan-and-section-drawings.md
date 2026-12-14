# Plan and section drawings

Cleared to build. From VisualARQ's public help on plan views, read on 14 December 2026. Not tried out there
yet. Points marked **(to confirm)** are our reading.

A drawing is one flat object in the model: the linework and fills of a floor plan or a section, made from the
3D model. It can be placed anywhere, printed, and put in a layout. It is made once and then updated when asked,
so it is not a live view.

## Making one

- `PlanDrawing`: choose a level, give two corners of the area to include, then the point where the drawing goes.
- `SectionDrawing`: choose a section line, then the point where the drawing goes.
- The drawing lies flat on the construction plane, on the current layer, at true size.

## What it shows

- **Cut:** the outline of everything that is cut, with a heavier line, and a fill. Wall layers show as lines.
- **Beyond the cut:** the visible edges behind or below it, with a thinner line. Hidden edges are left out.
- Doors in a plan show their open leaf and swing. Openings show as a gap.
- Plain Rhino objects are drawn too. Objects that are hidden, or on a layer that is off or does not print, are
  left out.
- Other drawings and section lines are left out **(to confirm)**.
- The title is shown under the drawing. It starts as the name of the level or the reference of the section
  **(to confirm)**.

| Setting | Meaning |
|---|---|
| Title, Name, Description | Text. |
| Level, or Section | What is drawn. It can be changed. |
| Cut plane height | Follows the level, or a height of its own. Plans only. |
| View depth | Plans only. Level: down to the level itself. Level below: one level further. Unlimited: everything below the cut. No projection: only what is cut. Starts at Level **(to confirm)**. |
| Show boundary | Shows or hides the area of a plan. Starts off **(to confirm)**. |

## Updating

- `UpdateDrawings` makes the selected drawings again, or all of them when none is selected. One undo step.
- A drawing that is out of date says so in its properties. It is never changed without being asked.
- A drawing whose level or section line was deleted stays as it is and cannot be updated. A message says why.
- Control points: the corners of the area of a plan. After dragging one, that drawing is made again.
- Moving, rotating, copying, undo and saving work as for other objects. Without the plug-in a drawing opens as a
  normal block with lines and fills.
- Making a drawing of a large model can be cancelled with Esc, and then nothing changes.

## Later

Scale, ceiling plans, areas from a curve, styles for drawings, fills by material, automatic updates.
