# Roofs

Built on OPO's pitched roof (shed, gable and hip over a rectangle, one slope for all); the rest waits on OPO: see `docs/parity/14-roofs.md`. From VisualARQ's public help, read on 14 December 2026. Not tried out
there yet, unless the text says so. Points marked **(to confirm)** are our reading.

A roof is a set of sloping slabs over a closed boundary. They meet at the ridge, the hips and the valleys.

## Making one

Command `Roof`.

1. Pick the type: shed, gable or hip.
2. Click two opposite corners. For a shed roof the first corner is on the low side.

`3Point` draws a turned rectangle: the start and the end of one edge, then the width. `FromCurves` makes one
roof for each closed, level curve with straight edges that you select; the curve stays. For now that curve must be a
rectangle, or for a hip roof an L with two arms of the same width, each less than half of the length and the depth of
the L. Other outlines wait on OPO. A shed roof from a curve is low along the first edge of the curve. A roof over an L
takes no openings, its corners can be dragged as long as the arms stay equal, and it does not follow guides.

| Type | Slopes |
|---|---|
| Shed | One |
| Gable | Two, with a ridge between them |
| Hip | One for each side of the boundary |

## Settings

| Setting | Meaning |
|---|---|
| Name, description, tag, style | As for walls |
| Type | Shed, gable or hip. Starts as hip. Can be changed later. |
| Slopes | In degrees. One value for the whole roof, or one for each slope. Starts at 32.66. |
| Height | Shed and gable: from the base to the ridge. Changing it changes the slopes. |
| Axis angle | Gable: the direction of the ridge in plan |
| Top cut height | Hip: cuts the roof off flat at this height. Starts at 0, which cuts nothing **(to confirm)** |
| Edge cut | How the edge is cut: flat (level), plumb (upright) or square to the slope. Starts as in the style, which says plumb. |
| Alignment | Whether the boundary lies on the top, the middle or the bottom of the roof. Starts at the top. |
| Elevation, Link to level | As for slabs |
| Thickness, area, area of each slope, volume | Shown, not typed |

The starting values were tried in VisualARQ 3.2 on 15 December.

## Styles

Command `RoofStyles` opens the same window as `WallStyles`. A roof style picks a slab style, which gives the
layers, and sets the edge cut.

## Editing

- A control point at each corner of the boundary. Dragging one keeps the slopes and the thickness.
- Shed and gable roofs also have control points for the place of the ridge and its direction.
- An arrow changes the height.
- `RoofAdd` and `RoofSubtract` add a closed curve to the boundary or cut it out, as for slabs. The curve does
  not have to be at the height of the roof.
- `RoofChangeSlopeAngle` sets one angle for all slopes.
- `RoofExplode` makes a separate roof slab of each slope, and the roof is removed; the slabs take its place. Undo brings the roof back. Seen in VisualARQ 3.2 (agents/tried, commit 1107d72): four closed slab solids, each with the volume of its share of the roof (2.851 and 1.425 m³ in the trial). Rhino's own `Explode` also removes the roof, but leaves four plain closed polysurfaces with no style, so it is not the yardstick.
- The public help says the roof is kept and a copy is made. The program does not do that; the program wins. The doors and tags of the roof are not checked in the trial; the core removes them with the roof, as for a delete (to confirm).
- Moving, rotating, copying, undo, saving and units work as for walls. Layer: Roofs.

## With other objects

- Roofs that touch or cross are cut where they meet **(to confirm)**.
- Roofs and walls leave each other whole, with every mix of core and normal layers, as tried in VisualARQ 3.2 about six times.
- A normal layer of a roof cuts a normal layer of a slab, as tried there on 15 December.
- In VisualARQ 3.2 a roof lost two of its four slopes when its slab style was changed to core, as tried once. That is a fault, which
  we do not copy.

## In plans, sections and drawings

- A plan cuts the roof at the cut height. The part above the cut does not show. A roof that is wholly below the
  cut shows its edges, ridge, hips and valleys **(to confirm)**.
- Sections and section drawings show the layers, filled where they are cut.

## Roofs from surfaces

Tried in VisualARQ 3.2 on 22 December, in a new unsaved model in millimetres, with typed commands only.

- `-vaRoof` offers `FromSurfaces` at its first prompt. If a surface is selected first, the roof is made at once. The surface
  **stays** as a separate object. The roof hangs below the surface: the surface becomes the roof's top face.
- Two surfaces were tried:
  - A flat sloped surface, 6000 by 4000 in plan and rising 2000. The roof was 300 thick measured square to the slope
    (335 upright). It had one part and a volume of 8.05 m³.
  - A curved surface: a curve through 40000,0,0, 43000,0,1500 and 46000,0,0, extruded 4000 along y. The roof was one
    solid of 7.97 m³.
- **Holes (`vaRoofSubtract`).** The prompts are "Select roof", then "Select closed and planar curve to subtract".
  - Flat sloped roof, with a level 1000 by 1000 square at z 0 under it: the hole went straight up and its sides were
    upright. The volume fell by 0.335 m³, which is 1 m² times the upright depth.
  - Curved roof, with the same kind of square at z 0, and again with a square at z 1458: **nothing changed**, and no
    message was shown.
  - For comparison, a roof drawn from two corners took a 2000 by 1000 hole without trouble (its volume fell by 0.713 m³).
- **Windows and openings.** A window and an opening were each made with `FromCurves`, from a closed curve lying in the
  plane of the flat roof's top. Both were laid in that plane, tilted with the slope, but the roof was **not** cut: its
  volume stayed the same. The window and the opening were free objects, not held by the roof.
  - With typed points, `vaWindow` asks for the insert point twice and places nothing. So placing a window or door
    into a roof with the mouse was not tried.
  - VisualARQ 3.2 has no separate skylight command: no command name contains "skylight".
  - No door was tried in a roof.
- **Tags.** `-vaTag` first opens a small window to choose the tag style ("Default" is the only one in a new model). Then it
  asks "Select objects to tag. Press Enter when done ( Point )". The tag of a roof with no name shows "-".
  - On the flat sloped roof from a surface, and on a roof drawn from two corners, the tag sits at z 0, at the roof's
    middle in x and 500 in front of the low edge (y −500).
  - On the curved roof from a surface, the tag went to the model's **origin** (0,0,0), far from the roof.
- **Guides.** A guide, G1, was drawn with `-vaGuide` along y 0 from x 29000 to 37000, under the low edge of the flat roof.
  Then only the guide was selected and moved 1000 in −y with Rhino's `Move`.
  - The roof did **not** move or change.
  - The plain surface the roof was made from, whose low edge lay on the guide, moved the whole 1000 with it. So the roof
    and its surface came apart.
  - Objects whose edges ran outside the guide's length did not move.
  - Undo put both back.

## Later

Curved boundaries, and doors and windows placed into a roof with the mouse.
