# Sliding doors (trial 1 of the 22 December plan)

Tried in VisualARQ 3.2 on 22 December, about 23:30. The model was new and unsaved, in millimetres, with no Curva Lite. Commands were typed, and the style and insert windows were filled in from the keyboard. Other test runs were using the PC at the same time, so no times were measured.

Setup: one wall from `-vaWall 0,0,0 9000,0,0`, with the Default style: 250 thick, 2700 high, centred on y 0.

## Where the kind is chosen

- `-vaDoor` has only one option on the command line: "Specify insert point ( FromCurves )". There is no option for the kind of door.
- The kind belongs to the **door style**. The style wizard is opened with `vaDoorStyles`, then New, then "Door style" (the other choice is "Grasshopper Door style"). Its pages, in order:
  1. Style name. It starts as "New door style".
  2. Opening type. **Type** has two choices only: **Swing** (the start) and **Sliding**. Double, folding and pocket doors are not kinds of their own here.
  3. Structural opening profile. It starts as Rectangular.
  4. Sizes: width 900, height 2000.
  5. Frame: on, width 50, depth 100, with "Adjust depth to wall thickness" off.
  6. Stop: on, width 20, depth 30.
  7. Leaves: **one leaf**, called Leaf 1. Its width is Auto, with Size (%) 100 and Width 800 greyed out. Thickness 50. "Invert opening side" is off. Add and Delete buttons are there for more leaves.
  8. Blocks: "Use a block in model view" and "Use a block in plan view", both off.
  9. Preview, then Finish.
- The insert window of `vaDoor` has a Style list. A new style does **not** become the current one: the first door placed after the wizard still used Default.

## The door, closed (Aperture 0%)

The door was placed with `-vaDoor`, `FromCurves`, on an upright 900 × 2000 rectangle from x 3000 to 3900 in the wall's middle plane. Its parts:

| Part | x | y | z |
|---|---|---|---|
| Frame | 3000 to 3900 | −50 to 50 | 0 to 2000 |
| Stop | 3050 to 3850 | −30 to 0 | 0 to 1950 |
| Leaf (one, 800 wide, 50 thick) | 3050 to 3850 | 0 to 50 | 0 to 1950 |
| Handle, two small parts | 3055 to 3185 | 50 to 120 | about 830 to 960 |

- The wall got a 900 × 2000 hole: its volume fell by 0.45 m³.
- A Default (swing) door on the same rectangle has the same frame, stop and leaf. Only the handle is at the other end (x 3715 to 3835). So in 3D a closed sliding door differs only in where its handle is.
- In the insert window's plan preview, the sliding door shows no swing arc. It shows the leaf as a straight line with the handle at its end.

## The door, open (Aperture 100%)

In the insert window, Max Aperture starts at 50% and Aperture at 0%. Aperture was set to 100% before placing:

- The leaf moved **800 to +x**, to 3850 to 4650: its whole width, past the frame and away from the handle. It stays in the same plane (y 0 to 50), inside the wall's thickness.
- The handle moved with it, to x 3855 to 3985.
- The frame and stop do not move.
- With Max Aperture at 50%, Aperture 100% still moved the leaf its full width.
- The wall was **not cut** where the open leaf goes: the wall's volume stayed at 5.625 m³ (the plain wall minus the 900 × 2000 hole). So the leaf overlaps the solid wall. It does not slide into a pocket.

## Not seen

- More than two leaves, and "Invert opening side" on one leaf of two (see below for two leaves).
- Which side it slides to when the door is mirrored or placed from the other face.
- Max Aperture set to other values.

## Two leaves, aligned leaves and a fixed leaf

Changed afterwards in the style window (`vaDoorStyles`), with the two doors above still in the model: one closed, one at Aperture 100%. Both doors followed each change at once.

- The style's tree shows its parts: Frame, Stop, Leaf 1. With the style selected, New offers "Door leaf". With a leaf selected, New offers Handle and Glass.
- A leaf's own Geometry tab has these settings:
  - **Invert opening side**, off.
  - **Fixed leaf**, off.
  - Sizes: Auto, Width (%) or Width.
  - Thickness, 50.
- The style's Geometry tab has a leaf **Alignment** of Interior (the start), Center or Exterior.
- The style's Type tab, for Sliding, has a "Sliding leaves" group with one box: **Aligned leaves**, off at the start.

**Leaf 2 added (Auto sizes, Aligned leaves off).** Each leaf became 400 wide (Width (%) shows 50, Width 400).

| | Leaf 1 | Leaf 2 | Stop |
|---|---|---|---|
| Closed | x 3050 to 3450, y 0 to 50 | x 3450 to 3850, y −50 to 0 | y −80 to −50 |
| Open (100%) | x 3450 to 3850 | x 3850 to 4250 | the same |

- The leaves stand **in two planes**, one behind the other, and meet edge to edge in plan.
- When the door opens, both slide the **same way (+x)**, each by its own width (400). Leaf 1 ends where leaf 2 was, and leaf 2 goes past the frame into the wall. They do not overlap.
- Each leaf has its own handle at its −x end.
- The stop moved out to the face of the second leaf.

**Aligned leaves on.** Both leaves are in **one plane** (y 0 to 50), and the stop is back at y −30 to 0. Open, they move just as before: leaf 1 to 3450 to 3850 and leaf 2 to 3850 to 4250.

**Fixed leaf on Leaf 1 (aligned).** In the open door, leaf 1 **stays** at 3050 to 3450 and keeps its handle. Leaf 2 still moves 400, to 3850 to 4250. The opening then has a 400 wide gap at 3450 to 3850.

The wall is not cut for any of these leaves past the frame (see above).
