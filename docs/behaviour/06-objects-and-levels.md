# Objects that follow levels, and hiding levels

Cleared to build. From VisualARQ's public help, read on 14 December 2026. Not tried out there yet. Points
marked **(to confirm)** are our reading.

## Objects that follow their level

- Each level has a switch, **Linked**, in the Levels panel. Each wall, door and opening has a switch,
  **Link to level**, in its properties. An object follows only when both are on. Both start on **(to confirm)**.
- An object belongs to the level whose elevation is at or below its base, and below the next level of that
  building. An object below the lowest level belongs to none **(to confirm)**.
- When the elevation of a level or of its building changes, the objects on it move up or down with it. This
  also happens when the change comes from typing a height.
- A wall that stands on its level and is exactly as high as the level gets the new height of the level. Other
  walls keep their height.
- Doors and openings in a wall move with the wall. They are never moved twice.
- With several buildings, levels can overlap in height. An object that fits levels of more than one building
  follows the first building in the list **(to confirm)**.
- Plain Rhino objects do not follow **(to confirm)**.
- The change of the level and everything that moved with it are one undo step.
- Deleting a level moves nothing.
- A door or opening that no longer fits after its wall got lower is handled as when the wall is edited by hand.

## Hiding levels

- Each level has a switch, **Visible**. It works for the active view only.
- Hiding a level hides what lies between its elevation and that of the next level, also in plain Rhino objects.
  An object that crosses the border is shown only in part. The top level has no upper limit, and the lowest
  level of a building no lower limit **(to confirm)**.
- Objects are not changed, locked or put on another layer. Other views stay as they are.
- A hidden level cannot be the current level. Hiding the current level makes the level below current. If there
  is none, the construction plane stays.
- Double-clicking a level makes it visible, and also the levels above it in that building.
- **Isolate** shows one level, hides all others and makes it current. **Show all** shows everything and turns
  the cut off.
- What is hidden is kept with the view, like the cut.

## Later

Hiding by building boundary, saved level states, sub-levels. Top and bottom offsets are in
[36-more-on-levels.md](36-more-on-levels.md).
