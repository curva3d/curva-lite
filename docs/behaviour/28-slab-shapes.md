# Slab shapes

From VisualARQ's public help, read on 15 December 2026. Not tried out there yet. Points marked
**(to confirm)** are our reading. What is not written here works as in [09-slabs.md](09-slabs.md).

## Curved boundaries

- `FloorSlab`, option `FromCurves`, takes any closed, flat curve: a circle, an ellipse, a free curve, or lines and arcs
  together. `FromSurface` takes flat surfaces with such edges, with their holes.
- The edge of the slab is truly curved, not made of short straight pieces.
- Two clicks and `3Point` still make rectangles. There is no way to click a curved edge.
- A curve that crosses itself makes nothing and says why, as before.

| Boundary | Control points |
|---|---|
| Straight pieces | One at each corner |
| Arc | Those that Rhino gives an arc **(to confirm)** |
| Free curve | Those of the curve it was made from |
| Hole | The same, for its own outline |

Dragging a point keeps the rest of the boundary. A straight edge stays straight, and an arc stays an arc
**(to confirm)**.

Areas, volumes, plans, sections and drawings use the true curve.

## Sloped slabs

The help speaks of sloped slabs when it explains holes, but not of how to make one. Our reading, all
**(to confirm)**:

- `FromCurves` and `FromSurface` also take flat curves and surfaces that slope. The slab then slopes as they do.
- Rotating a level slab out of the level gives a sloped slab. Now it is put back.
- Two clicks and `3Point` on a sloped construction plane make a sloped slab.
- An upright curve makes no slab.

What follows from a slope:

| Thing | On a sloped slab |
|---|---|
| Layers and thickness | Measured square to the slope |
| Alignment top, centre, bottom | Which face, or middle, the boundary lies on, measured square to the slope |
| Elevation | The height of the lowest point of the boundary **(to confirm)**. Typing another moves the whole slab up or down. |
| Holes | Cut straight down, not square to the slope |
| Area | Of the sloped face, not of its outline from above **(to confirm)** |
| Control points | Moved within the plane of the slab **(to confirm)** |

## Edge cut

How the outer edges are cut. A setting of each slab.

| Edge cut | The side of the edge is |
|---|---|
| Plumb, the start | Upright |
| Square | Square to the slope |
| Flat | Level: the slab ends in a level face below **(to confirm)** |

- On a level slab, plumb and square give the same edge, and flat changes nothing **(to confirm)**.
- The same choice for all edges of a slab.
- The boundary stays where it was drawn. The cut changes what lies above or below it.
- The sides of holes stay upright with every choice **(to confirm)**.
- It is the same setting as for roofs (description 14).

## Thickness of one layer of one slab

- Below the style, the Properties panel lists the layers of the slab, each with its thickness.
- A thickness that is typed there counts for this slab only. The style does not change.
- An empty field takes the thickness of the style again.
- When the style changes a thickness later, slabs with their own value for that layer keep it **(to confirm)**.
- When another style is chosen, or a layer is removed from the style, own values of layers that are gone are dropped
  **(to confirm)**.
- The total thickness shows the sum. The boundary stays where the alignment puts it.
- Several slabs of one style change together. With different styles the list is hidden **(to confirm)**.
- The limits are those of the style.

## Adding and subtracting on several slabs at once

Commands `SlabAdd` and `SlabSubtract`:

1. Select one or more slabs. Enter.
2. Select one or more closed, flat curves. Enter. The help says one for adding and one or more for subtracting. Ours
   takes several for both.

- Curves can lie at any height and can slope. What counts is their outline seen from above.
- Curves with arcs and free curves count too, so a round hole is possible.
- Each slab is changed on its own. One undo takes back all.
- A slab that a curve does not reach stays as it is **(to confirm)**.
- A slab that would lose everything, or fall into loose pieces, is left unchanged. One message says how many and why. The
  others are still changed **(to confirm)**.
- The curves stay in the model, and the slabs do not follow them.
- `SlabSubtractStair` keeps taking one slab and one stair.

## What OPO needs

No issue asks for curved boundaries, sloped slabs or edge cuts in slabs. Library issue 136, about roofs, asks for a slope and
the three edge cuts. Curved and sloped slabs need their own request. Thickness per layer and several slabs at once need
nothing from OPO.

## Later

The same list of layers for one wall, with a top and a bottom offset for each layer.

## Covers

- `07-slabs.md`: "3. From curves" and "4. From surfaces" (curved and sloped); "Command-line options and starting values" (edge cut);
  "Geometry" (thickness of each layer, edge cut); "Control points and arrows" (curved boundary); "Add a boundary"; "Subtract
  boundaries"; "Shared edits" (tilting).
