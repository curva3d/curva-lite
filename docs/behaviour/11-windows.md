# Windows

Cleared to build. From VisualARQ's public help, read on 14 December 2026. Its starting values were tried in VisualARQ 3.2
on 15 December. Points marked **(to confirm)** are our reading.

VisualARQ's help says that windows behave exactly like doors. Everything not written here works as in
[01-first-wall-and-door.md](01-first-wall-and-door.md).

## Placing one

Command `Window`. As `Door`: it snaps into a wall within one wall thickness of its line, then a click sets the
side it opens to. Away from a wall it stands free and cuts nothing.

## Settings

As for doors, with these differences:

| Setting | Starts as |
|---|---|
| Style | The first one: one leaf with hinges at the side, in a frame |
| Size | 900 mm wide, 1000 mm high, as tried in VisualARQ 3.2. The styles keep OPO's values, with 1200 x 1350 mm. Emptying a field gives the size of the style. |
| Elevation | 1000 mm, as tried there, measured from the bottom of the wall. The last value typed stays for the next window in the same command **(to confirm)**. |

The other starting values are those of a door, as tried there: maximum aperture 50%, aperture 0%, and the rest of the table in
description 01.

## Styles

Command `WindowStyles` opens the same window as `WallStyles`.

| Part | Settings |
|---|---|
| Size | Width and height. One window can have its own. |
| Leaves | One to three, side by side. Each one is fixed, opens at the side, or tilts. |
| Frame | Width, depth, material |
| Leaf | Width and depth of its edge |
| Glass | Thickness, and the number and width of glazing bars |
| Sill | Inside and outside, each on or off, with how far it sticks out |

The names and limits are those of OPO's window. An impossible size is refused with a message.

First styles: one leaf, two leaves, and one fixed pane.

## Editing

- Control points as for a door: left, centre and right of its base, and one for the opening side.
- Everything in the door's table, "Changing them afterwards", is true for windows too.
- New windows go on a layer called Windows.

## In plans, sections and drawings

- A window that the plan cuts shows its frame, its glass and its sills, with its wall cut around it.
- A window that lies fully above or below the cut is not cut. The wall shows whole there.
- The way it opens shows in plan as for a door.
- Sections and section drawings show the frame, the leaf and the glass.

## Limits for now

What OPO's window cannot do stays out of the window, and the user does not see a setting that does nothing.
Two examples are showing a leaf open in 3D, and sliding windows.

## Later

Windows from curves and in other shapes, sliding, hung and awning windows, handles, windows in slabs, roofs and
curtain walls, and styles made of blocks.
