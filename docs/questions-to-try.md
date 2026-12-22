# Still to try in VisualARQ, and what OPO cannot make

Branch `agents/doors-3`, 22 December 2026. What was tried is in `docs/behaviour/29-*.md`, "Tried in VisualARQ 3.2 (22 December
2026)". Where a description is silent, the code does nothing yet.

## To try

1. **The plan swing of a leaf in the middle or at the exterior side.** Where does the arc start, and where exactly do the leaf and
   the stop stand (middle of the frame depth; flush with a face)? We move the leaf and its hardware, and mirror it for exterior.
2. **Windows at an aperture in plan.** A new window of VisualARQ has the aperture type Swing. What does the plan show at 50%, and do
   hung windows move a share of their height at 100%? We only keep the value until OPO shows it (library 133).
3. **Cut depth of a door in the middle of its wall.** With 100 mm and alignment centre, is there a hollow inside the wall, or does it
   cut all the way? We cannot make a hollow inside a wall, and say so as "not shown".
4. **A deleted frame.** Does the hole in the wall stay the same size, and does the stop stay where it was? Ours keeps both.

## For OPO, no engine work here

- **Own values in the IFC file** (own fields, place of the leaves, frame, aperture): the writer takes name, description and tag
  only. It needs a list of named values for each object, written as a property set.
- **How far a window leaf is open, in 3D and in plan:** library issue 133 (open).
- **Several leaves of a door, fixed leaves, glass in a door, side lights, a width for each leaf:** library issues 147 and 151 (open).
- **A place of the leaves in the frame as a value of `door-single-swing` and `window-casement`** (interior, centre, exterior). We
  move the leaf and its hardware ourselves; a value of OPO's own would also move the stop and make the plan swing follow. Not opened
  yet: wait for question 1.
- **The stop of `door-single-swing` as a part of its own** (`Stop`), and its width. It is made as part of `Frame`; we tell it apart
  by its width, when the style gives it attributes or leaves the frame out.
- **The depth of a window frame** is limited to 30 to 400 mm in `window-casement`, so a frame that follows a thicker wall stops at
  400 mm.
