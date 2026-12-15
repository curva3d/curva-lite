# Stairs

Cleared to build after windows. From VisualARQ's public help, read on 14 December 2026. The hole in a slab and the starting
values were tried in VisualARQ 3.2, on 15 December. Points marked **(to confirm)** are our reading.

A stair is one or more straight flights, joined by landings.

## Making one

Command `Stair`.

1. Click the start point, at the foot of the stair.
2. Move the cursor to turn the first flight. The whole stair shows as you go.
3. Click where the flight ends and the stair turns. A landing joins the two flights.
4. Enter finishes. The last flight takes the steps that are left.

The length is not free: it follows from the number of steps and the tread. A click only sets where a flight
stops, to a whole number of steps, and the direction of the next one.

## Settings

| Setting | Meaning |
|---|---|
| Name, description, tag, style | As for walls |
| Height | From the foot to the top. Starts at 3 m, as tried in VisualARQ 3.2. With a next level at another distance, it starts as that distance **(to confirm)**. |
| Width | The same for every flight. Starts at 1 m, as tried there. |
| Elevation, Link to level | As for walls, at the foot |
| Alignment | Left, centre or right: which side of the stair lies on the points. Starts at the centre, as tried there. |
| Number of steps | Starts at 15, as tried there for 3 m. For other heights **(to confirm)** |
| Tread | Depth of a step. Starts at 250 mm, as tried there. |
| Riser | Shown, not typed: the height divided by the number of steps |
| Volume | Shown, not typed |
| First step number | The number on the lowest step in plans. A whole number; starts at 1, as tried there. |
| Comfort rule | On or off for this stair. Starts as in its style **(to confirm)**. |

**First step number.** The others count on from it, through all flights. For a second stair that goes on from the first, type the
number after its last. It only shows when the style shows step numbers. Whether 0 or less is allowed **(to confirm)**.

## Styles

Command `StairStyles` opens the same window as `WallStyles`.

- The slab below the steps, and its thickness, or no slab.
- Treads: thickness and nosing. Risers: thickness.
- Whether a plan shows the arrow, and the step numbers.
- The comfort rule: two risers and one tread together are between 540 and 700 mm. When it is on and a stair
  breaks it, the panel says so. The stair is still made.
- The two limits can be typed in the style, below the switch, in the units of the file: `Lowest sum` and `Highest sum`. They start
  at 540 and 700 mm. The lowest has to be smaller than the highest, else the old number comes back with a message.
- A change of the limits never changes a stair that is there. Only the note in its panel comes or goes **(to confirm)**. Whether
  the limits change the steps of new stairs **(to confirm)**: with 250 mm treads and a highest sum of 700 mm, 14 steps would do
  for 3 m, and VisualARQ starts with 15.

## Editing

- A control point at the start, at each turn and at the end. Dragging one turns its flight. It never stretches
  the stair.
- Moving, rotating, copying, undo, saving and units work as for walls. Layer: Stairs.

## In plans, sections and drawings

- A plan cuts the stair at the cut height. The part below the cut shows its steps, a cut line and the arrow.
  The part above shows dashed, if OPO supplies it.
- Sections and section drawings show the steps and the slab, filled where they are cut.

## With slabs

Command `SlabSubtractStair` cuts the hole a stair needs in the slab above it. It asks for one slab, one stair and
the free height above the steps. As tried in VisualARQ 3.2, that height has no starting value: it has to be typed.
The hole does not follow the stair afterwards, as tried there.

## Later

The thickness of the slab at the top and at the bottom, which start at 0 in VisualARQ 3.2, as tried. Spiral stairs,
stairs without landings at the turns, curved landings, railings on stairs, and stairs cutting
walls and slabs by themselves.
