# Curved walls and wall joints

From VisualARQ's public help, read on 15 December 2026, and what descriptions 01, 03 and 04 saw there. Points marked
**(to confirm)** are our reading. What is not written here works as for straight walls.

**OPO.** Its walls have straight paths only, and no issue asks for more. Curved walls need a request to OPO first. The
wall joints below do not need curved walls, but do need OPO to take the kind of joint.

## Making them

Curved walls come from curves, not from clicking. `Wall`, option `FromCurves`, in three steps: choose the settings,
select the curves, press Enter. The settings can also be changed after the curves are selected.

| Curve | Result |
|---|---|
| Arc | One curved wall |
| Free curve, part of an ellipse | One curved wall |
| Polyline with arcs | One wall for each piece, straight or curved, joined at their ends **(to confirm)** |
| Circle, ellipse, closed free curve | One wall that closes on itself, without ends **(to confirm)** |
| Curve that is not level | No wall, as in description 04. The help asks only that a curve is flat **(to confirm)** |

A curve that bends more tightly than the wall is thick on its inner side cannot become a wall. It is skipped and counted
in the message **(to confirm)**.

`WallSetPath` (description 23) and the arc of `FilletObjects` (description 22) make curved walls too.

## Shape and sizes

- The faces and the lines between layers run at a fixed distance from the path. Each layer has the same thickness
  everywhere.
- Left and right, and so the order of the layers, are seen along the direction of the curve.
- Length and area are measured along the middle of the wall, whatever its alignment.
- Wrapping at ends and openings works as for a straight wall.
- In plans a curved wall shows as true curves, not as short straight pieces **(to confirm)**.

## Control points and arrows

| Point | What it does |
|---|---|
| Start and end | Moves that end. The other points of the curve stay **(to confirm)**. |
| Points of the curve | Change its shape. An arc has the points that Rhino gives an arc **(to confirm)**. |
| Arrow up, arrow down | Height, and the height of the path |
| Side arrows | None: only straight walls have them |

## Doors, windows and openings

- They snap to the curved path within one wall thickness, as for straight walls, and slide along it.
- They stay straight. Each turns to the direction of the path at its own middle **(to confirm)**.
- The hole has straight, parallel sides **(to confirm)**. With an automatic cut depth it goes right through, so it is
  deeper than the wall is thick.
- The alignment (interior, centre, exterior) is measured at the middle of the door **(to confirm)**.
- When the path changes, a door keeps its distance from the start of the wall **(to confirm)**. What no longer fits
  behaves as past the end of a straight wall.
- A door can be wider than the wall is curved: its frame then sticks out at one side. That is not an error.

## Corners

- Cleanup radius and maximum extension work as for straight walls, measured from the ends of the curve.
- To meet another wall, an arc goes on along its own circle and a free curve goes on straight **(to confirm)**.
- A mitre between a curved and a straight wall runs from the crossing of the inner faces to the crossing of the outer
  faces.
- Two walls that go over into each other smoothly, as in a polyline with arcs, meet square to the path. Walls of the
  same style show no line there.
- Another wall can end against a curved one, or cross it, at any place.

## The kind of joint

Where walls meet, their joint has one of these kinds:

| Kind | Result |
|---|---|
| None | The walls are not joined there. Each ends as drawn **(to confirm)**. |
| Mitre | Both are cut along the line between the crossings of their faces |
| Butt | One runs through. The other stops at its face. |
| Automatic, the start | Mitre between walls of the same style, butt between walls of different styles |

To change it: select all the walls that meet, then press the button of the joint in the Properties panel and choose.
The help names no command for it.

- The choice belongs to that corner. The other ends of these walls do not change **(to confirm)**.
- It stays after saving, undo and moving the walls together. When the walls no longer meet, it is forgotten
  **(to confirm)**.
- Core layers still meet core layers, as in description 03. With a butt, the core of the second wall stops at the core of
  the first, as at a T joint **(to confirm)**.
- With a butt, the wall that was drawn first runs through **(to confirm)**.
- **Three or more walls.** The order in which they are joined decides the shape. Each wall has a `Sort order` in its
  settings to change that. It starts as the order of drawing. A lower number goes first **(to confirm)**.
- Between two layers that touch, a line shows when their hatches differ and none when they are the same. Until layers
  have hatches of their own (description 31), the same style counts as the same hatch.

## Later

Curved curtain walls, beams and railings. They follow the same rules for curves, points and arrows.

## Covers

- `01-walls.md`: "2. From curves" (arcs, circles, ellipses, free curves); "Geometry" (sort order); "Wall joint button"; "Control
  points and arrows" (points of a curved path); "Other walls" (line between layers with the same hatch).
- `08-common.md`: "Fillet" (it needs curved walls).
- `10-beams.md`, `12-railings.md`, `13-curtain-walls.md`: "Ways of making it", arcs and free curves, only as far as "Later" says.
