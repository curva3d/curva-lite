# Sliding windows and the sill of a new window (trials 3 and 4 of the 22 December plan)

Tried in VisualARQ 3.2 late on 22 December. The model was new and unsaved, in millimetres. The Default wall ran from 0,0 to 9000,0: 250 thick, 2700 high, faces at y −125 and +125. Other test runs used the PC at the same time.

## Window kinds

A new window style is made with `vaWindowStyles`, then New, then "Window style". Its **Opening type** has five choices: **Swing** (the start), **Sliding**, **Awning**, **Hopper** and **Hung**. As with doors, the kind belongs to the style; `-vaWindow` offers only `FromCurves` on the command line.

The wizard pages after the type start like this (all the same for a Sliding window):

| Page | What it starts with |
|---|---|
| Profile | Rectangular |
| Sizes | Width 900, height 1000 |
| Frame | On. Width 50, depth 100. "Adjust depth to wall thickness" is off. |
| Stop | On. Width 20, depth 30. |
| Leaves | One leaf. Width Auto (Size 100%, Width 800). Thickness 50. "Invert opening side" is off. |
| **Sill** | **On**. Thickness 50. **Interior extension 0**, **interior depth 0**. **Exterior extension 50**, **exterior depth 50**. |
| Blocks | Both off |

The insert window of `vaWindow` starts at Elevation 1000, Max Aperture 50% and Aperture 0%. A new style does not become the current one: it had to be picked in the Style list.

## The sill of a new window (trial 4)

A Sliding window from the new style was placed with `FromCurves` on an upright 900 × 1000 rectangle, from x 6000 to 6900 and z 900 to 1900, in the wall's middle plane. The window took its place and size from the rectangle: the bottom of the window is at 900.

Three widths, measured apart:

| What | x | Width |
|---|---|---|
| **Hole in the wall** | 6000 to 6900 | **900**. The wall lost 0.225 m³ = 0.9 × 1.0 × 0.25. |
| **Frame** (outside edges) | 6000 to 6900 | **900**, the same as the hole. 50 wide, 100 deep (y −50 to 50). |
| **Sill** | 5950 to 6950 | **1000**: the hole plus the exterior extension of 50 on each side. |

So the "1100 for a window of 1000" in description 30 is the **sill**: 100 longer than the window, 50 at each end.

More about the sill:

- It is one solid, part of the window. It is not an object of its own: the window has 7 parts, and the sill is one of them.
- It fills the **lowest 50** of the opening (z 900 to 950), its thickness. The frame stands on it (z 950 to 1900).
- In depth it runs from y −175 to y 125. That is **50 out past the wall face on one side** (the exterior depth) and **flush with the other face** (interior depth 0). Here the exterior side was −y and the interior side +y.
- Although the interior extension is 0, the sill is a single block 1000 long over its whole depth. The part inside the wall did not come out shorter than the part sticking out.

## Sliding window (trial 3)

The same window as above.

- **Closed (Aperture 0%).** It has one sash of 800 (x 6050 to 6850, z 1000 to 1850) in the plane y 0 to 50. In it is a glass pane 4 thick (x 6100 to 6800, y 23 to 27). The stop is at y −30 to 0, and a handle is at the sash's −x end.
- **Open (Aperture 100%, Max Aperture 50%)**, placed the same way at x 7500 to 8400: the sash, its glass and its handle moved **800 to +x**. That is the whole sash width, away from the handle, in the same plane. So the sash stood at 8350 to 9150, past the frame and inside the wall, and here even **150 past the wall's end** at 9000. The frame, stop and sill did not move, and the wall was not cut for the sash.
- So a sliding window acts like a one-leaf sliding door: one sash, nothing fixed, and it moves its full width.

## Hung window (trial 3)

A second new style, "Hung test", with Opening type **Hung** and every other page left as it started, placed the same way (900 × 1000 rectangles at z 900 to 1900):

- **Closed.** One sash of 800 × 850 (x 550 to 1350, z 1000 to 1850) in the plane y 0 to 50, with glass, stop and sill as in the sliding window. The handle sits at the **+x** end (x 1215 to 1335, about z 1420), not at the −x end as in the sliding window.
- **Open (Aperture 100%, Max Aperture 50%).** The sash, its glass and its handle moved **850 straight up**, the sash's whole height, in the same plane: to z 1850 to 2700. That is past the frame's top (1900) and inside the wall, right up to the wall's top at 2700. The frame, stop and sill did not move, and the wall was not cut for the sash.
- So the starting Hung window is **one sash that slides up**. It does not hang from an edge and does not turn. There is no second, fixed sash unless one is added.

## Not seen

- Awning and Hopper windows, and a Hung window with two sashes: no time was left before the hand test of 0.1.4.
- More than one sash, and a fixed sash, in a sliding window (doors did these as in `trial-sliding-doors.md`).
- The sill with Interior depth or Interior extension above 0.
- The sill of a window placed with a typed point, not from curves.
