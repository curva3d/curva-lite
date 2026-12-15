# Wall tools

From VisualARQ's public help, read on 15 December 2026. Extending walls was tried in VisualARQ 3.2 that day, the rest
not yet. Points marked **(to confirm)** are our reading.

## Extending up or down

Commands `WallExtend`, `ColumnExtend` and `CurtainWallExtend` work the same way.

1. Select the objects.
2. Choose `Top` or `Bottom`, or `Unextend`. Enter takes `Top`, as tried in VisualARQ 3.2 for walls and columns.
3. Select what they reach: surfaces, solids, walls, stairs, slabs or roofs.

- The top (or bottom) follows the shape of what is above (or below) it, such as a sloping slab.
- Where that does not cover the object, the object keeps its own height. Where it covers part of it, only that part
  changes.
- When what it reaches changes, a wall follows, as tried in VisualARQ 3.2. Columns and curtain walls follow after `Update`
  **(to confirm)**.
- When it is deleted, they go back to their own height.

**Unextend.** The `Unextend` option of the same command, for the selected objects and either all they reach (its
option `All`) or the ones picked. A wall that was extended also gets an arrow, pointing down at the middle of its top.
Dragging it gives back the wall's own height.

## Giving a wall another path

Command `WallSetPath`: select a wall, then a flat open curve. The wall takes the shape and place of the curve. Its
doors and windows move along.

## Walls from solids

- `WallFromSolid`: select a closed Rhino solid, then a flat open curve drawn beforehand. The solid becomes a wall. Doors
  and windows go along that curve and cut the solid.
- `WallSetCustomSolid`: select a wall, then a closed Rhino solid. The wall takes that shape and keeps its own path for
  its doors and windows.
- Such a wall keeps the shape it was given. Its arrows and path points stretch that shape, but its settings such as
  thickness and height no longer change it.

## Later

Curved paths, where Curva Lite does not have them yet.
