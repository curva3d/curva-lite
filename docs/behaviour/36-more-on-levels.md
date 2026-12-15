# More on levels

From VisualARQ's public help, read on 15 December 2026. Adding and copying levels was tried in VisualARQ 3.2 that day,
the rest not yet. Points marked **(to confirm)** are our reading. The panel itself is in [05-levels.md](05-levels.md);
hiding levels and objects that follow are in
[06-objects-and-levels.md](06-objects-and-levels.md).

## Several levels at once

Right click on a building, `Add levels`. A window opens. The starting values are those of VisualARQ 3.2, as tried, where the table
does not call them ours:

| Setting | Meaning | Start |
|---|---|---|
| Number of levels | How many | 1 |
| Name | Text with a place for the number: `%<startNumber>%` | `Floor %<startNumber>%`, ours. VisualARQ has `Level` with the number |
| First number | The number of the first level | 1, ours, as our first level is Floor 1. VisualARQ starts at 00 |
| Height | The same for all | 3000 mm |
| Cut plane height | The same for all | 1400 mm |
| Top offset | The same for all | -350 mm |
| Bottom offset | The same for all | -50 mm |
| Direction | Up: the first level is the lowest. Down: the first is the highest. | Up |
| Start elevation | That of the first level | 0, also when there are levels already |

- A list below shows the names and elevations, and changes while you type.
- Up: each next level has the next number. Numbers that the building already uses are skipped, as tried there.
- Down: VisualARQ 3.2 gives -01 at the start elevation, then -02 and -03, each one height lower, as tried. Ours are `Floor -1`,
  `Floor -2` and so on. Whether the first is 00 when that number is free **(to confirm)**.
- New levels can land at the elevation of old ones, as tried there. Curva Lite allows it too, and shows such an elevation in red
  in the list. The colour is our choice.
- OK adds all in one undo step. Objects in the model do not move.

## Duplicate

In the right-click menu:

- **A building:** a new one with the same levels and settings, at the same elevation **(to confirm)**. Its name gets a
  number.
- **A level:** a new one at the same elevation, as tried in VisualARQ 3.2, with the same cut plane height, offsets and Linked
  switch **(to confirm)**. Its name gets a number too. VisualARQ adds `- Copy 01`.

Objects are not copied.

## Top and bottom offset

Two more columns in the list, for each level. They only count when levels are hidden, and only in views with the cut off.

A level that comes with a new building starts with a top offset of -350 mm, as tried in VisualARQ 3.2. A bottom offset of -50 mm is
what the window for several levels starts with. Whether single new levels have it too **(to confirm)**. Levels in files from before
offsets get 0 for both, so that nothing looks different. This is our choice.

- Each level covers the space from its elevation to that of the next. The offsets move those two limits.
- **Top offset** moves the upper limit: a positive number up, a negative number down. With -300, the slab that lies in the
  upper 300 mm of the level is hidden together with the level above.
- **Bottom offset** moves the lower limit in the same way. With -300, the slab below the floor still shows when the level
  below is hidden.
- The signs are our reading **(to confirm)**.
- Where a level that is shown and one that is hidden now overlap, what is there is shown. A gap between two levels is hidden
  as soon as one of the two is hidden **(to confirm)**.
- The top offset of the highest level and the bottom offset of the lowest do nothing.
- Which level an object belongs to does not depend on them, as tried there by moving a level (description 06).

## Level marks

Views straight from the front, back, left and right show a mark for each level: a short horizontal line with its name and
elevation.

- They stand at the left edge of the view (to confirm in VisualARQ) and stay there while panning and zooming. Their text
  keeps its size on the screen **(to confirm)**.
- The mark of the current level of that view is highlighted.
- All buildings show their marks **(to confirm)**. Hidden levels too **(to confirm)**.
- They are not objects: they cannot be selected or snapped to, and they are not printed **(to confirm)**.
- A switch in the options of Curva Lite turns them off in all views. On at the start **(to confirm)**.
- Perspective views, floor plans and layouts have none **(to confirm)**.

**Elevation from the building or from zero.** A button in the panel changes how elevations are shown, in the list and in the
marks: measured from the building, the start, or from zero in the model. Typed elevations are read in the same way. Nothing
moves when it is pressed. The elevation of a building is always from zero. The choice is kept in the file **(to confirm)**.

## Several rows at once

With Ctrl or Shift, several levels can be selected, also of other buildings. Visible then works for all of them, in one step.
So do Linked and Delete **(to confirm)**. Other buttons use the row that was clicked last.

## Right-click menu

| On | Entries |
|---|---|
| Everything | Show all: shows every level and turns the cut off |
| A building | Show building, Add level, Add levels, Duplicate, Delete |
| A level | Isolate, Duplicate, Delete |

- `Show building` shows all levels of that building again **(to confirm)**.
- `Isolate` on a building needs a boundary in VisualARQ. It comes with boundaries.
- The buttons stay. An entry does the same as its button.

## Later

Sub-levels: in VisualARQ 3.2 one starts 1000 mm above its level, with a cut plane at 1000 mm and no top offset, as tried. The help
says a cut plane at 100 mm. Boundaries of buildings, saved level states, the plan of a level shown faintly on the
construction plane, the same
levels in all views, and the menu of a viewport title. Ceiling plans are step 37 of the build order.

## Covers

- `05-levels.md`: "Several levels at once"; "Duplicate" (building, level); "Starting values" (offsets); "The list" (offsets); "For each
  level" (several hidden at once); "For the view" (elevations from zero); "Right-click menu of the list"; "In plans, sections and
  drawings" (marks).
