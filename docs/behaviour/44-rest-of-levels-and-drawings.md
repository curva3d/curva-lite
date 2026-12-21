# Rest of levels and drawings

From VisualARQ's public help, read on 21 December 2026, and from tries in VisualARQ 3.2 on 15 and 21 December. "Tried" means seen
there. Points marked **(to confirm)** are our reading. "Ours" marks a choice of our own.

This file answers the lines of `docs/parity/05-levels.md` and `06-sections-and-drawings.md` that said "Not in description", and the
missing ones around them. It adds to 05, 06, 08, 36, 37 and 38. Where 38 leaves something open that is settled here, this file counts.

Rules for everything below:

- What changes the file is one undo step: levels, outlines, states, drawings. What changes only a view is not in Rhino's undo. Ours.
- What a view shows is kept with that view and saved in the file, as the cut and hidden levels are now.
- Everything works on Rhino 8 for Windows and Mac.

---

# Levels

## Sub-levels

A sub-level is a level inside a level: a raised floor, a landing, a mezzanine.

| Value | Start |
|---|---|
| Elevation | 1000 mm above its level (tried four times) |
| Cut plane height | 1000 mm above its own elevation (tried four times; the help says 10 cm). From the window for several: 100 mm (tried) |
| Top and bottom offset | 0 (tried) |
| Linked | The same as its level (tried) |
| Height | The distance to the level above, not to the next sub-level (help) |

- **Making one:** select a level or a sub-level, then the button `New sub-level` or the right-click menu. A sub-level can hold
  sub-levels too.
- **In the list:** the highest level is on top, so a sub-level stands just above the row of its own level, one step further in (tried).
  A level with sub-levels can be folded.
- **It works as a level** for the construction plane, the cut, floor plans, plan drawings and `SetLevelView`.
- **When its level moves** in elevation, its sub-levels move along and keep their distance (tried: 3000 to
  3500 took the sub-level from 4000 to 4500). The height of the level below followed.
- **Deleting a level** deletes its sub-levels, without a question (tried). Objects stay.
- **Duplicating a level** copies its sub-levels **(to confirm)**: when tried, VisualARQ's Rhino closed by itself. Duplicating a sub-level gives one with the same values, in the
  same level, called `... - Copy 01`.
- An object never moves twice when a level and its sub-level are both linked and at one elevation (description 06).

### Several at once

Right-click a level, `Add sub-levels`. The window is that of `Add levels` (description 36), with other starting values, as tried:

| Field | Start |
|---|---|
| Number | 1 |
| Name | `Sub-level` with the number |
| Start number | 00 there; 1 in ours, as for levels |
| Start elevation | 1000 mm, from the level |
| Height | 1000 mm |
| Cut plane | 100 mm |
| Offsets | Grey, not used |
| Direction | Up |

The preview shows the whole building with the new rows in it.

### Switches of a level and its sub-levels

- A click on `Linked` of a level sets its sub-levels to the same value (tried).
- `Visible` works for that row only (tried). A level then covers the space from its elevation up to its first sub-level, and the
  sub-level from there to the next. With a sub-level at 1000, hiding the level hid only the lowest 1000 mm of the walls.
- So `Visible` of a sub-level does not change that of its level either.

## Outline of a building

An outline says which ground a building covers. With it, hiding works for one building in a model with several.

### Setting it

Each building has a button for its outline in the list, and `Set outline` in its right-click menu. The button looks different when
there is an outline.

1. Pick the first corner, or choose `FromCurve` or `None` (tried).
2. Pick the opposite corner. A rectangle shows while the cursor moves.

- **`FromCurve`:** pick a closed curve made of straight pieces, with no inner corner and at most 8 sides (help). The curve stays, and
  the outline does not follow it afterwards (tried: the curve was moved and then deleted, the outline stayed). Anything else is refused with a message that says which of the three is
  wrong, and the command asks again. Ours.
- **`None`:** removes the outline. So does `Remove outline` in the menu.
- A second time replaces the outline.
- The curve or corners can be at any height: only their place in plan counts.

### Extract

`Extract outline` in the menu makes a closed polyline in the model from it, at the elevation of the building and on the current
layer, without a question (tried with a building at 0 and the first layer current). The outline stays.

### How it shows

While the building is selected in the list, its outline shows as a dotted line at the elevation of the building, in all model views
(tried in Top and Perspective). It is no object: it cannot be selected or snapped to, and does not print. `Show outlines` in the
right-click menu shows all of them at all times, for the whole panel. The entry is grey while the building has no
outline. In VisualARQ it was ticked when we first saw it with an outline, so it starts on. With it on, the outline also showed while a
level was selected, but not in every picture; we did not find out why. Ours: on means always.

### What hiding does with it

| Hidden | Building without outline | Building with outline |
|---|---|---|
| A level | Everything between its limits, everywhere | Only what is inside the outline, between its limits (tried) |
| A building | Not possible: it has no switch then (tried) | Everything inside the outline, at any height (tried) |

- It works in the active view only (tried).
- Hiding a building leaves the switches of its levels as they are (tried), so showing it again brings back what was there.
- An object that crosses the outline shows only in part, as with levels.
- Where two outlines overlap, what is in the shown building shows. Ours.
- Without an outline a level is limited only by height. So with several buildings, give each one an outline.

## The row for the surroundings

The first row of the list, `Surroundings`, stands for everything outside all outlines: streets, trees, neighbours. VisualARQ calls it
Environment.

- It has only a name and the switch `Visible`. It cannot be renamed, moved or deleted.
- It gets its switch when the first building gets an outline. Without one it has no switch (tried).
- Hiding it hides everything outside the outlines, at any height, in the active view (tried).
- When the last outline is removed, the surroundings show again. Ours.
- It starts shown (tried).
- Its right-click menu has only `Show all`.

## Isolate and show a building

| Entry | What it does in the active view |
|---|---|
| Show building | Turns on the building and leaves the rest as it is (help), also the switches of its levels |
| Isolate, on a building | Turns on the building, hides the surroundings and all other buildings that have an outline. Grey without an outline (tried) |
| Isolate, on a level | Shows this level, hides all other levels and buildings, and moves the construction plane to it (help) |
| Show all | Shows everything, the surroundings too, and turns the cut off |

- Several rows can be selected. `Isolate` then keeps all of them. Ours.
- When the building of the current level is hidden, the construction plane stays where it is. Ours.

## The plan of a level as a faint reference

Each level and sub-level has a switch, `Reference plan`. With it on, the active view shows the plan of that level lying on the
construction plane, so that you can draw one floor over another.

- It shows only what the cut plane of that level cuts: outlines of walls, columns and so on. Nothing from below the cut (help).
- It shows in one faint colour, Rhino's colour for locked objects, and changes with it (help). No fills. Ours.
- It lies on the construction plane of that view and moves with it, also when that view goes to another level (tried: the plan of a
  sub-level lay at 3000 after Level 01 became current).
- It cannot be selected or changed, and does not print. It can be snapped to (tried: with that level hidden,
  a line began exactly on the corner of a wall in its reference plan, at the height of the construction plane).
- It follows the model. Walls moved on that level show at their new place.
- It starts off. Several can be on at once (tried with a level and a sub-level).
- A click on the switch of a level sets its sub-levels to the same value (tried).
- For the current level the switch looks off. A click on it is kept and shows when another level becomes current (tried).
- It shows in that view only, also in a perspective view.
- Tried: the reference in Top went away while Front or Right was the active view, and came back with Top or Perspective. Ours: it stays.
- A hidden level can still show as a reference. Ours: that is the usual case.
- It never shows in plan drawings.

## Floor plans and ceiling plans in a view

Two buttons with a small menu each. All work on the selected level and the active view.

| Entry | View | Cut | Display mode | Zoom | Live section |
|---|---|---|---|---|---|
| Align floor plan | From above | On | Stays | Stays | Stays |
| Set floor plan | From above | On | Hidden line | To the outline of the building, or all objects without one | Off |
| Align ceiling plan | Ceiling | On | Stays | Stays | Stays |
| Set ceiling plan | Ceiling | On | Hidden line (tried) | As for floor plans | Off |

- **Ceiling view:** what is above the cut, laid out as in the floor plan below it: the left wall is on the left in both, as if the
  floor were a mirror. Rhino 8 has this view as `Top Reflected`.
- **What shows with the cut on in a ceiling view:** everything above the cut plane instead of below it, and not only up to the next
  level (tried from Level 00, cut at 1400: a box at 2000, a wall of Level 01 and a box at 4000 showed, a box at 500 did not). Hidden
  levels stay out: boxes above a hidden sub-level at 4500 did not show. `Set ceiling plan` left `Visible` of Level 01 on, while
  `Set floor plan` turned it off (both tried).
- **Name of the view:** `Top - Level 00` after `Set floor plan`, and `Top - Ceiling Reflected Level 00` after `Set ceiling plan` (both
  tried). Ours for the second: `Ceiling - Level 00`. The cut in a side view gives `Front - Level 00` there (tried).
- **Current level:** turning the cut on makes its level current. In VisualARQ 3.2 it also turned off `Visible` of the rows above
  (tried once). What is above the cut is hidden anyway, so ours leaves those switches alone.
- **Hidden line:** VisualARQ changes a wireframe view into Hidden (tried). When Rhino has no mode with that name, use `Technical`.
  Ours.
- `Show all` or turning the cut off gives the view its plain name back. The display mode stays as it is.

## Drawings from the panel

The same two menus have `Insert plan drawing` and `Insert ceiling plan drawing`. They start `PlanDrawing` with the selected level, and
floor or ceiling, already chosen (help). The window for the style comes first when there is more than one, then the area and the place.
Without a selected level they are grey.

## The same levels in all views

A switch in the buttons of the panel. With it on, hiding a level, building or the surroundings in one model view does the same in all
others.

- It does not count for ceiling views (help).
- In a layout it is grey and does nothing (help).
- It starts off (tried).
- Turning it on gives all model views what the active view has, at once (tried). Turning it off changes nothing.
- The cut goes along (tried): with the switch on, turning it on in one view turned it on in all four. The reference plans go along
  too: with the switch on, those of Top were also on in Front (tried).
- Tried once: after turning it off, Perspective still had the cut, the hidden levels and the references, but Right had none of them.
  So "turning it off changes nothing" is ours, and so is that all views get the same.
- The switch is kept in the file. Ours.

## Level states

A level state keeps under a name what is hidden, so that it can be brought back.

A button opens a small panel with a list of states and the buttons `New`, `Load` and `Delete` (tried). The last two are grey until a
state is selected.

| Button | What it does |
|---|---|
| New | Adds `Level state 01` at once, with what the active view shows now (tried). The next is 02. The name is open for typing at once (tried). Whether a second click later opens it again **(to confirm)** |
| Load | Gives the active view what the selected state has. Double click does the same (tried) |
| Delete | Removes the state. No view changes |

- **A state holds** which levels, sub-levels and buildings are hidden, and the surroundings. It does not hold the current level, and the
  cut stayed on when a state from before the cut was loaded (both tried once).
- So a state can hide the current level. It stays current then, as tried there.
- A level that was made after the state shows when the state is loaded. A level that is gone is left out. Ours.
- Two states cannot have the same name. Ours.
- The list starts empty and is saved in the file.
- With `the same levels in all views` on, `Load` works for all of them. Ours.

## Level marks in side views

The marks are described in 36. This is what was still open.

- They show in views straight from the front, back, left and right, and not in views from above or in perspective (tried).
- Each has the name of the level and its elevation. The elevation is measured from the building or from zero, as the button of the
  panel says (help). When tried they always showed it from the building; ours follows the button.
- The mark of the current level of the **active** view is highlighted, in all side views (tried: a double click on a level in Perspective
  changed the marks in Front and Right). 36 says of that view; this counts.
- They cannot be printed, selected or changed (help).
- **Switch:** `Show level marks`, in Rhino's Options, on the page of Curva Lite. It counts for all files on that computer (help).
  It starts on (tried).
- Sub-levels have a mark too. Hidden levels keep theirs (both tried).
- Marks that are closer together than their own height push each other apart, or the lower one leaves its name out. Ours: the lines
  stay at the right height in any case.

---

# Drawings

## Settings in the properties

New rows for plan and section drawings:

| Setting | Meaning | Start |
|---|---|---|
| Elevation | Height of the drawing in the model, from zero | That of the construction plane when it was placed |
| Absolute tolerance | How exact curves are drawn | That of the file |
| Angle tolerance | The same, for directions | That of the file |

- **Elevation:** typing a number moves the drawing up or down. Its place in plan stays, and it is not made again. Moving the drawing
  with Rhino changes the number.
- **Tolerances:** each has a switch between `From file` and an own number. An own number has to be above zero. A change makes the drawing
  again. While it says `From file`, a change of the tolerance of the file counts at the next update. Ours.
- When the unit of the file changes and the model is scaled, an own absolute tolerance is scaled too. Angles never.
- Several drawings selected: rows with different values say so, and a typed value counts for all.

## Place of a drawing

- A drawing has a control point at its insertion point (help, for sections). For a plan that is the lower left corner of its area.
  Ours has it for both.
- Dragging it moves the whole drawing, with its title. The section line, the level and the area stay.
- It snaps as any other point.

## Place of the title

- The title has a control point of its own (help, for sections). Ours for both kinds.
- Dragging it moves only the title. The distance to the drawing is kept when the drawing moves, turns, or is made again.
- **Start:** below the drawing. For a plan centred **(to confirm)**.
- A copy of a drawing keeps the place of its title.
- An empty title has no control point. Ours.

## Update by the section line

`UpdateDrawings` also takes section lines. Every drawing made from a selected section line is made again (help).

- Selected drawings and lines can be mixed. A drawing is made once, also when its line is selected too.
- A section line without drawings does nothing, and a line in the command history says so. Ours.
- Selected plain objects do not count.
- `Update` in the right-click list of the Sections panel does the same. Ours.
- One undo step for all.

## Own fields

Drawings and section lines can have own fields, as in description 32: in the document, in their style and on the object.

- The styles of plan drawings, section drawings and section lines have the tab `Fields`, like all other styles (help).
- Fields of the document can be meant for these kinds: they are in the list `Objects` of a field.
- The values are on the page `Fields` of the properties.
- **In the title** of a drawing: `%<parameters["Sheet"]>%` and `%<style.parameters["Sheet"]>%`, as in the label of a space
  **(to confirm)**. In the texts of a section line the same.
- A change of a value changes the title at once, without making the drawing again. Ours.

---

## Still open

Nothing above that is marked **(to confirm)** stops the building of it. Build our reading. Still open after a second
turn on 21 December: duplicating a level with sub-levels, renaming a state by a second click, where the title of a plan starts, and own
fields in titles and section lines. The properties of drawings, their control points and the update by the section line come from the
help only; they were not tried.

## Covers

- `05-levels.md`: "New sub-level"; "Several levels at once" (sub-levels); "Duplicate" (sub-level); "The list" (surroundings); "For each
  level" (reference plan, switch of sub-levels); "For the view" (align and set floor and ceiling plans, drawings from the panel, all
  views, states); "Right-click menu of the list" (isolate and show a building); "Boundary of a building"; "In plans, sections and
  drawings" (marks and their switch).
- `06-sections-and-drawings.md`: "Settings in the properties panel" (own fields, tolerances, elevation); "Style settings" (own fields);
  "Control points" (place of a drawing and of its title); "Edits" (update by the section line).
