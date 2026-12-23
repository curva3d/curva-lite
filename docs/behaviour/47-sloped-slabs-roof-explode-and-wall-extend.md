# Sloped slabs, exploding a roof, and extending walls to slabs

Tried in VisualARQ 3.2 on 22 December 2026 (Rhino 8 Educational, new unsaved model, millimetres, default styles). Every point was typed; the mouse was never used. Shapes were measured with a small RhinoCommon script that reads the outer box, the volume and the faces of each object. Nothing here comes from VisualARQ's files or help. Where this file says "not tried", the point is still open.

The test slab in points 1 to 7 was 4000 long in x and 3000 in plan in y. It rose 1500 over the 3000, which is about 26.6°. Its thickness was 300, from the default style.

## 1. What gives a sloped slab

| Way | What came out |
|---|---|
| `-vaSlab`, two typed corners, active view's construction plane tilted (x along world x, y rising 1 in 2) | **A level slab**, top at world z 0, 300 thick. Its size did not match the typed corners: 6000 × 4000 in place of 4000 × 3000 (a Rhino point typed in that plane landed at world 4000, 2683, 1342). A tilted construction plane does not make a sloped slab. The odd size is worth trying again. |
| `-vaSlab`, option FromSurfaces, a sloped four-corner planar surface | **A sloped slab.** The surface became the top of the slab, which is Alignment Top. The surface itself stayed in the model. |
| `-vaSlab`, option FromCurves, a closed sloped planar polyline | **A sloped slab**, the same as from the surface (same volume, same faces). The curve stayed. |
| `-vaSlab`, option 3Point, typed points 0,30000,0, then 4000,30000,0 (the end of the edge), then 4000,33000,1500 (the width) | **A sloped slab**: the same as from the surface, with the typed points as the top. *(Tried in a second turn, the same day.)* |
| `-vaSlab`, two typed corners at different heights (0,40000,0 and 4000,43000,1500) | **A level slab** at the height of the first corner. *(Second turn.)* |

The sloped slab's thickness of 300 is measured square to its faces. So at a plumb end, the side is 335 high (300 ÷ cos 26.6°).

## 2. Elevation

On the sloped slab, Elevation showed 0.000. That is the height of the lowest point of the top face (the bottom's lowest point was at −335). Typing 1000 into Elevation moved the whole slab up by 1000: the top's low edge went to 1000 and the high edge to 2500. The slope did not change.

So, with Alignment Top, Elevation is the height of the lowest point of the top face. *Second turn:* on a slab made from a sloped surface, changing Alignment to **Center** put the surface in the middle of the slab's thickness (the slab went from −168 to 1668, where the top's low edge had been at 0). **Bottom** made the surface the underside (0 to 1835). Elevation still showed 0.000 with each alignment, and the volume did not change.

## 3. Area and volume

The panel showed **Area 13.42 m²**. That is the area along the slope (4 × 3.354); the plan area would be 12.00. Volume showed **4.02 m³** (13.42 × 0.3).

## 4. Slope values in the panel

The Slab page of the Properties panel shows **no slope, angle or direction row** for a sloped slab. Its rows were the same as for a level slab:

- General: Type, Name, Description, Style, Tag, Load Bearing.
- Display: Isocurve Density, Show Isocurves, Plan Visibility (Hidden, Projection, Projection with Overhead).
- Geometry: Volume, Area, Thickness, Layer Thicknesses, Edge Cut.
- Location: Elevation (an editable number with a pick button next to it), Alignment (Top, Center, Bottom).

The "More..." button at the bottom was not opened, so a slope row could still be behind it.

## 5. Control points of a sloped slab

*Second turn.* `PointsOn` shows one point at each corner of the outline, in 3D on the sloped plane (0,20000,0; 4000,20000,0; 4000,23000,1500; 0,23000,1500). One corner point was moved straight up by 1000 (by script, through Rhino's own control-point move). The slab did **not** warp. The point slid along the slope onto the slab's plane and ended at 4000,23400,1700. The slab stayed flat with the same slope, and grew to 3400 in plan on that side. So a control point keeps to the slab's plane: moving it up moves it uphill instead.

## 6. Edge cuts on a level slab

The Edge Cut list holds: By Style (Plumb), Square, Plumb, Flat. The slab's own value at the start was **Plumb**, and the style's value is also Plumb.

On a level slab, Square, Plumb and Flat gave **exactly the same solid** (volume 3.600, the same six faces). On a level slab the choice changes nothing that can be seen.

## 7. Edge cuts on the sloped slab

The slope ran along y. So the two ends in y are level edges (they run along x), and the two sides in x are sloped edges.

| Edge Cut | What changed |
|---|---|
| Plumb (start) | All four sides upright. Volume 4.025. |
| Square | The two level edges (the ends in y) tilted to stand square to the slab's faces. Their faces pointed along the slope (0, ±0.89, ±0.45), and the slab grew to 3134 in y. The two sloped sides stayed upright. The volume stayed at 4.025. |
| Flat | One end got a **level (horizontal) face** of 2.68 m², about 670 in plan, which took the place of part of the top face (the top fell from 13.42 to 10.42 m²). The other end kept an upright face 335 high. The lowest point rose from 665 to 1000, and the volume fell to 3.575. The two sloped sides stayed upright but became smaller (0.89 m² each, down from 1.01). Which end became level was not checked. |

Point 7 also asks how Flat acts on an edge that does not run level, here the two sloped sides. They did **not** become level: they stayed upright and only lost the part that the flat end cut away. A slab whose outline has an edge running at an angle across the slope was not tried.

## 8. Sides of a hole in a sloped slab

*Second turn.* The hole was cut with `vaSlabSubtract` (prompts: "Select slabs", then "Select closed and planar curves to subtract"). The curve was a level 1000 × 1000 rectangle at z 0, below the slab. The hole went straight up through the slab over the rectangle: 1 m² in plan. The volume fell from 4.293 to 3.958 m³, which is 1 m² × 0.335 (the slab's upright depth).

- With the slab's Edge Cut on **Plumb**, all four sides of the hole are **upright**, each 0.34 m² (1000 × 335).
- With Edge Cut changed to **Square**, the two sides that run level, across the slope, tilt to stand square to the slab (0.30 m² each). The two sides that run down the slope stay upright. So the sides of a hole follow the slab's edge cut, as the outer edges do.

## 9. Exploding a roof

A roof from `-vaRoof` with two typed corners (20000,0 and 26000,4000) came out as a **hip roof** with four parts. The top met the eave line at z 0, the ridge was at 1282, and the slope was about 33° (face normal 0.54, 0, 0.84). It was 300 thick, measured square to the faces, so the eave's lowest point was at −356.

Both ways of exploding were tried on 22 December on this same roof, with Undo in between. The note below was first written for Rhino's `Explode` only.

**`vaRoofExplode`.** The prompt is "Select roof". With the roof already selected, the command runs at once. The roof **is gone**. In its place there are **four slab objects**, one for each slope, on the roof's layer (Default). Each slab holds one closed solid with the same shape and volume as the pieces below: 2.851 m³ for each long side and 1.425 m³ for each hip end. Undo brings the roof back whole. Description 14 was wrong to say that the roof stays.

**Rhino's `Explode`.** It answered "Exploded an instance into 4 objects". The roof was gone here too. What came out:

- **Four plain closed polysurfaces**: two trapezoids along the long sides (2.851 m³ each) and two triangles at the hip ends (1.425 m³ each). They are no longer roof or slab objects: no style, no VisualARQ type, and no link to each other or to anything else.
- They were on the roof's layer (Default). The roof's parts had been on Default too, so a different layer per part was not seen.
- Edge cut as built: the eave faces are **upright** (plumb), and the faces where two pitches meet at a hip are upright planes at 45° in plan (a mitre).

## 10. Extending a wall to slabs (`vaWallExtend`)

The prompts are: Select walls to extend (Unextend), then Select extension direction (Top, Bottom, Unextend), then Select boundary objects (Unextend), then Enter.

**Sloped slab over part of a wall.** The wall ran along x = 8000 from y −1000 to 5000 and was 2700 high. The sloped slab from point 1 was moved up 3000 and covered y 0 to 3000, with its underside rising from 2665 to 4165. After Extend Top to the slab:

- Under the slab, the wall's top **follows the sloped underside**, from 2665 at y 0 to 4165 at y 3000. Near y 0, where the underside is lower than the wall's own height, the wall is cut down below 2700.
- Beyond the slab (y −1000 to 0 and 3000 to 5000), the wall keeps **its own height of 2700**.
- At the slab's edge at y 3000 there is an upright step from 4165 down to 2700.
- Every layer of the wall did the same.

**Stepped slabs, one wall with a bend under them.** Two level slabs were used:

- Slab A: underside 2700, over y 0 to 3000.
- Slab B: underside 3200, over y 3000 to 6000.

Both ran over x 13000 to 18000. One `-vaWall` was drawn through 14000,1000, 14000,4500, 17000,4500 and 17000,7000. That made three walls, 2700 high. All three were extended Top to both slabs:

| Wall | Under what | Result |
|---|---|---|
| Along x = 14000, y 1000–4500 | A, then B | 2700 up to y 3000, then 3200. Upright step **at the slab edge** (y 3000), not at a bend. |
| Along y = 4500 | B only | 3200 all along. |
| Along x = 17000, y 4500–7000 | B, then nothing | 3200 up to y 6000, then its own 2700. Upright step at the slab edge. |

The bend at 14000,4500 lies under slab B, so both walls meet there at 3200 and there is no step at the bend. A step that falls exactly on a bend was not tried. One layer of the first wall had an extra corner point at 3000 near the step, which was not looked into.

## Not reached in this turn

- The "More..." part of the panel.
- Stairs: see `48-stairs-tried.md`.
- Flat edge cut on a hole, and which end of a slab Flat makes level.

## Plan: what sloped slabs still miss

In the order an architect misses them. Curva Lite has sloped slabs from sloped curves and flat surfaces, walls that
go up to them, and openings in them.

1. **Sloped slabs and walls cut each other.** A ramp or a sloped ground slab touches walls in almost every model,
   and without the cut both are counted twice in volumes and sections. The rule is the one of level slabs: the core
   of the wall goes through the slab, and the core of the slab takes the finishes of the wall. A wall that was
   extended up to the slab already ends at it, so neither takes anything.
2. **Sloped slabs and other slabs, roofs, columns and beams.** The landing or floor at the foot and head of a ramp
   overlaps it. A level slab and a sloped one should cut by their kinds of layer and their styles, as two level
   slabs do.
3. **Square and level edge cuts (points 6 and 7).** Curva Lite makes plumb edges only. The shape for the other two
   is there already; what is missing is the choice, in the style and in the Properties panel, with By Style first.
4. **Slope values that can be typed**: angle and direction for a slab drawn level (VisualARQ has none, point 4, so
   this is beyond it and comes last).
5. **Doors and windows in a sloped slab.** For now they are refused with a message that says so, and an opening is
   taken instead. Making them needs a frame that lies on the slope.

Also open, and not about the slab itself: a leaning curtain wall has no row for its lean in Properties, and does
not meet other curtain walls in a mitre.
