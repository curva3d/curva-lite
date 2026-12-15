# Curtain walls

Cleared to build after railings. From VisualARQ's public help, read on 14 December 2026. Not tried out there
yet, unless the text says so. Points marked **(to confirm)** are our reading.

A curtain wall is a grid of panels along a straight line, with a frame around it and mullions between the
panels.

## Making one

Command `CurtainWall`.

1. Click the start.
2. Click the end. The length shows while you move, and can be typed.
3. The command asks for the next start, until Enter. The walls do not follow on from each other by themselves.

`FromCurves` makes a curtain wall for each straight piece of the flat curves you select.

## Settings

| Setting | Meaning |
|---|---|
| Name, description, tag, style | As for walls |
| Height | Starts as the style's height. A curtain wall can have its own. |
| Alignment | Left, centre or right of the line, seen along its direction |
| Alignment offset | Moves the curtain wall sideways from the line |
| Elevation, Link to level | As for walls |
| Length, area, thickness, volume | Shown, not typed. The area is length times height. |

## Styles

Command `CurtainWallStyles` opens the same window as `WallStyles`. A style has a height and these parts.

**Grid.** One of:

- A fixed number of columns and rows.
- A fixed width and height of the cells. Either can be off, which gives one cell in that direction. The grid
  starts from the start, the middle or the end. What is left over at the end is either a smaller cell, or is
  added to the last one **(to confirm)**.
- One cell.

**Panels.** A material and a thickness, or empty. A gap between panels. They sit on the inner side, the middle
or the outer side of the frame.

**Frame.** Around the edge. One profile for the top and bottom, another for the sides. Can be left out.

**Mullions.** Between the cells. One profile for the horizontal ones, another for the vertical ones. Can be left
out.

Profiles are those of columns and beams. We offer what OPO's curtain wall offers, and ask OPO for the parts
above that it lacks.

## Joining

Where two curtain walls end in one point, their horizontal frames meet in a mitre **(to confirm)**.
OPO has no mitre yet and makes a corner post, so that is what we show.

A curtain wall and a wall, slab, beam or column that cross both stay whole, as tried in VisualARQ 3.2 on 15 December.

## Editing

- Control points at the start and the end. Arrows at the top and both ends stretch it.
  The arrow at the bottom moves the whole curtain wall up or down.
- Moving, rotating, copying, undo, saving and units work as for walls. Layer: Curtain walls.

## In plans, sections and drawings

A plan and a section show the frame, mullions and panels they cut, filled. A section shows the rest as seen
**(to confirm)**.

## Later

Curved and leaning curtain walls, curtain walls from surfaces, cells divided again, a style inside a cell,
supports behind the panels, doors in a curtain wall, and extending one to a slab or roof.
