# Double, folding and pocket doors (trial 2 of the 22 December plan)

Tried in VisualARQ 3.2 on 22 December, about 23:45. The setup was the same as for sliding doors (`trial-sliding-doors.md`): a new unsaved model in millimetres, the Default wall from 0,0 to 9000,0, and two doors on a 900 × 2000 rectangle at x 3000 to 3900. One door was closed (Aperture 0%), the other open (Aperture 100%, Max Aperture 50%). Other test runs used the PC at the same time.

## Which kinds there are

The kind of a door is the **Opening type** of its style, and it has only two choices: **Swing** and **Sliding**. There is no folding or pocket type:

- A **double door** is a Swing (or Sliding) style with two leaves.
- A **folding door** cannot be made from these settings. No fold, panel count or hinge between leaves was found.
- A **pocket door** cannot be made either. A sliding leaf runs past the frame into the space of the wall, but the wall is not cut for it, and no pocket or depth setting was found (see the sliding note).

## Double swing door

The same two-leaf style as in the sliding note (two Auto leaves of 400, Aligned leaves on) was switched to Swing.

**Both leaves as they start (no Invert).** Each leaf is hinged on its −x side, with its handle at the +x end:

- Closed: leaf 1 at 3050 to 3450 with its handle at x 3315 to 3435. Leaf 2 at 3450 to 3850 with its handle at 3715 to 3835. Both are at y 0 to 50.
- Open (Aperture 100%, Leaf 1 was set to Fixed leaf): leaf 1 stayed. Leaf 2 turned a **half turn** about its hinge at x 3450 and lay flat at x 3050 to 3450, y 50 to 100, on top of leaf 1.
- So two plain leaves both open the same way. This is not a pair that opens from the middle.

**Leaf 1 not fixed, Invert opening side on Leaf 2.** This is the real double door:

- Closed: both handles are at the middle: leaf 1's at 3315 to 3435, leaf 2's at 3465 to 3585. Leaf 2 is now hinged at x 3850.
- Open (Aperture 100%): leaf 1 turned about x 3050 to lie at **2650 to 3050**, and leaf 2 turned about x 3850 to lie at **3850 to 4250**. Both lie at y 50 to 100, flat against the wall face on the +y side, outside the opening.
- So Aperture 100% is a **half turn (180°)**, even with Max Aperture at 50%.
- The gap between the two closed leaves is 0: they meet at x 3450.

## Not seen

- A double door of unequal leaves (Width (%) or Width set by hand).
- Which face the leaves open to when Leaf Alignment is Center or Exterior.
- How Max Aperture changes the turn, at values other than 50%.
