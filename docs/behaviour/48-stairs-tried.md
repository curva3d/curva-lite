# Stairs, as tried in VisualARQ 3.2

Tried on 22 December 2026 (Rhino 8 Educational, new unsaved model, millimetres, the Default stair style). Every point was typed; the mouse was never used. Shapes were measured with a small RhinoCommon script that reads each part's box, volume and upward faces. Nothing comes from VisualARQ's files or help.

This adds to `12-stairs.md` and to the spiral and winder parts of `34-more-ways-of-making.md`. It answers some "to try in VisualARQ" lines of `docs/parity/11-stairs.md`. Where this file and `34` disagree, this file is what was seen.

## The command and its options

`-vaStair` (and `vaStair`) asks:

1. "Specify stair insert point", with one option: **Spiral**.
2. "Next point. Press Enter when done", with one option: Undo. This prompt comes again after every point.

There is **no FromCurves option** for stairs in VisualARQ 3.2. The command names `vaStairFromCurves`, `vaStairFromCurve`, `vaSpiralStair` and `vaStairSpiral` did not start anything. So a stair from a curve could not be tried, and it may not exist in this version.

The Spiral option asks "Stair center", with an option **Linear** to go back to the normal stair, and then "End direction". After the second point the stair is made and the command ends.

## Straight stair and turns (typed points)

Starting values, as in `12`: height 3000, width 1000, 15 steps, tread 250, so a riser of 200.

| Points typed | What came out |
|---|---|
| 0,0; 2000,0; 2000,3000; Enter | An L stair. Flight 1 has 6 steps along +x. A square landing, 1000 × 1000, at height 1200, is centred on the turn point 2000,0. So the typed point is the **middle of the landing**, and the first flight stops half a width short of it. Flight 2 has the 9 steps that are left, along +y, and **ends at y 2825, not at the typed 3000**. |
| The same | The command did **not** end by itself when the steps ran out: it kept asking for a next point until Enter. (This answers the open parity line: it does not end by itself.) |
| 0,60000; 2000,60000; 2000,62000; 0,62000; Enter | A U stair made of two quarter turns. There are two square landings, at heights 1200 and 2000, each centred on its turn point. |
| 0,50000; 3000,50000; 6000,50000; Enter (points in one line) | **No landing** in a straight line. The steps go on evenly through the middle point, and the stair ends after its 15 steps, at x 3825. |
| 0,70000; 2000,70000; 0,72000; Enter (a turn of 135°) | **Accepted, with no message.** The second flight goes back at 135°. The landing reaches past the turn point, to x 3207, so it is long and pointed. Its shape was not measured in detail. |
| 0,50000 typed twice, then on | **Accepted, with no message**, but the result is broken: the first tread points the wrong way (along +y), and one landing piece has no volume. |

## Parts of a stair (Default style)

A straight stair of 15 steps is one block of 31 parts:

- **15 risers**: boards 25 thick, 175 high (the riser of 200 less the tread thickness).
- **15 treads**: boards 25 thick, 325 deep. That is the 250 tread, plus a 50 nosing, plus the 25 riser. On a turn, the landing is one tread board of the landing's size.
- **1 slab under the steps**, as one closed body with a stepped top.

All parts are on the stair's layer.

## The panel (Properties, page Stair)

| Group | Rows |
|---|---|
| General | Type (stair), Name, Description, Style, Tag |
| Display | Isocurve Density, Show Isocurves, Plan Visibility (Hidden, Projection, Projection with Overhead; starts on Projection with Overhead) |
| Geometry | Volume (shown only), Height, Width. A spiral stair also has **Turning Angle**, **Radius** and **Clockwise** (a tick box). |
| Location | Elevation, Alignment (Left, Center, Right) |
| Steps | Step Count, Tread, Riser (shown only, e.g. "200.000 mm"), **Pass Slope Rule** (shown only; "Disabled" while the style's rule is off), Step Starting Number |
| Slab | Two lengths, both 0.000 at the start: the slab thicknesses at the top and the bottom, as in `12` |

Height, Width, Turning Angle, Radius, Elevation, Tread and the two slab lengths each have a pick button beside them.

## Spiral stairs

Typed: Spiral, centre 10000,0,0, then 11000,0,0.

- The **second point gives the direction of the first step**, even though the prompt says "End direction". The first riser lies along the line from the centre towards +x, from radius 500 to 1500 (width 1000, centred on a radius of 1000).
- It turns **counter-clockwise** while it climbs. The starting values are Radius 1000 and Turning Angle 214.86°, as in `34`.
- **Clockwise exists** as a tick box in the panel of the spiral stair. `34` says VisualARQ has none: that is wrong. Ticking it mirrors the stair: the first step stays at the same place, and the rest turns the other way.

| Change in the panel | Result |
|---|---|
| Turning Angle 400 | **Refused without a message**; it stayed at 214.86 |
| Turning Angle 360 | Taken. The tread became 418.879 (2π × 1000 ÷ 15). Radius unchanged. |
| Radius 500 (half the width) | **Refused without a message** |
| Radius 501 | Taken. The tread became 209.858; the angle stayed 360. |
| Radius 800 | Tread 335.103; the angle stayed 360 |
| Tread 300 (at radius 800) | Taken. The angle became 322.29; the radius stayed. |

So: changing the radius keeps the angle and changes the tread; changing the tread keeps the radius and changes the angle.

## The style window (`vaStairStyles`)

The tabs are Attributes, Type, Steps, Rules and Parameters.

- **Attributes**: Layer, Visibility, Material, Display Color, Linetype, Linetype Scale, Print Color, Print Width, Section Style. All start "By Object".
- **Type**: "Stair type" with one tick box, **Balanced** (off at the start), and a **Radius** of 200 that is greyed out while Balanced is off.
- **Steps**:
  - Tread Slab: "Draw tread slab" (on), Thickness 25, Nosing 50.
  - Riser Slab: "Draw riser slab" (on), Thickness 25.
  - "Show step numbers" (on) and "Show arrow" (on).
- **Rules**: "Enable rules" (off). Slope rule (2 × Riser) + Tread, with Minimum 54.000 and Maximum 50.000, greyed out while the rules are off. This matches `12`.
- **Parameters**: the usual list of own fields, with Name and Description.

The style has **no setting for stringers, nor for the slab under the steps** or its thickness. Treads and risers can each be switched off. The style tree shows an expand arrow under Default, which was not opened. A picture of a two-flight stair stands under the tree.

## Not reached

- Plan drawings of a spiral stair and of a stair with turns (no time).
- Messages for very high or very low risers.
- The Balanced type.
- The parts under the style in the tree.
- Stairs from curves: no way to make them was found (see the start of this file).
