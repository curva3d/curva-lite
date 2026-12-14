# Slabs

Cleared to build. From VisualARQ's public help, read on 14 December 2026. Not tried out there yet. Points
marked **(to confirm)** are our reading.

A slab is a flat plate with a boundary, a style with layers, and holes.

## Making one

Command `FloorSlab`, because Rhino already has `Slab`. The options are on the command line and in the panel,
as for walls.

| Way | Steps |
|---|---|
| Rectangle | Two opposite corners. This is how the command starts. |
| 3Point | Start and end of one edge, then the width. |
| FromCurves | Pick closed, flat, level curves. Each makes one slab. The curves stay. |
| FromSurface | Pick flat, level surfaces. Their holes become holes in the slab. The surfaces stay. |

- The boundary lies at the height of the construction plane, or of the curve or surface.
- Boundaries of straight lines only in the first version. Curves and surfaces with arcs are skipped with one
  message, as for walls.
- A boundary that crosses itself makes nothing and says why.

## Settings

| Setting | Meaning |
|---|---|
| Style | The layers from top to bottom. The first style and its thickness come from OPO. |
| Thickness | From the style. |
| Alignment | Top, Center or Bottom: which part of the slab lies on the boundary. Starts at Top **(to confirm)**. |
| Elevation | Height of the boundary. |
| Link to level | As for walls. |
| Area, Volume | Shown, not typed. Holes are taken off. |

Command `SlabStyles` opens the same window as `WallStyles`, for slabs.

## Editing

- One control point at each corner of the boundary and of each hole.
- `SlabAdd` joins a closed curve to a slab: the slab grows by that area. `SlabSubtract` takes the area of a
  closed curve away, inside the slab as a hole or at its edge.
- A change that would leave nothing, or several loose pieces, is refused with a message **(to confirm)**.
- Moving, rotating, copying, undo, saving and units work as for walls. Layer: Slabs.

## With other objects

- Slabs show in floor plans, sections and drawings like walls, with their layers as lines in a section.
- Where a wall and a slab overlap, VisualARQ cuts one with the other by the order of their layers. **The first
  version leaves both whole.**

## Joints in drawings

Where walls of the same style join, the line between them is left out in plan and section drawings, and in the
fills of floor plans and live sections. Their layer lines run on. VisualARQ's help says this for walls, slabs
and beams that are cut the same way. Walls of different styles keep the line.

## Later

Curved boundaries, sloped edges, changing the thickness of one layer of one slab, and slabs cutting walls,
roofs, stairs and other slabs.
