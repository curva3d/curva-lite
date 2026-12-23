# VisualARQ trial plan, 22 December 2026

Plan for the next watching round, written before any trial runs so that each one is quick once the working call is known. Notes go in `docs/behaviour/`, one file per kind, in our own words. Nothing here is code. Trials run in a new, unsaved model in millimetres, in a Rhino of our own, one VisualARQ trial at a time. The script call is the one the release thread's helper writes into `target/copies/HANDOVER.md`; until then nothing runs.

Each trial below gives: the setup, the commands to type (VisualARQ command names from its public help list), what to read on the command line, and what to measure. Measurements come from a read-only script that lists each object's kind, layer, bounding box, volume and style name, and writes the result to a file next to the script.

## Run order (one list, for the release helper; corrected 22 Dec after the site-index check)

Use commit a600f1f or later. Run one trial at a time, in this order:

1. Sliding doors (section 1)
2. Other door and window kinds: double, folding and pocket doors (section 2)
3. Sliding and hung windows (section 3)
4. The sill of a new window (section 4)
5. Surface roof openings and tags: a roof from a surface (Composite), whether it takes openings, and which guides and tags it shows (section 8, roofs)
6. Guide snapping: whether objects snap to a guide while drawing, and the view limit at insert (section 8, guides)
7. Table export: .xls, .csv or .xml, and units and separator (section 8, tables)
8. Grasshopper columns and beams: Model, Plan and Preview parts, order, plan-only parts (section 5)
9. A free window, turned in 3D, and whether the turn is kept after save (section 6)
10. Grasshopper slab styles (section 7)
11. The rest of section 8 (spaces, tags and annotations, IFC, railings, columns and beams, edit tools)

Checklists for each topic are in `docs/behaviour/checklist-*.md`. Each "to watch" line is a trial.

## 1. Sliding doors

Setup: a wall along x from 0,0 to 9000,0, height 2700, style of the wall as default.

- Type `vaDoor`, and read the command line prompts in order. Record each prompt in the note.
- Choose the sliding kind, if the command offers it, from its options on the command line. Record the option names exactly as VisualARQ prints them.
- Place the door at 3000,0 on the wall. Record the starting width and height the door takes, and the default leaf count.
- Measure: number of leaves, the x range of each leaf, which side each leaf moves to, whether one leaf is fixed, whether the leaves are aligned or overlap, and the opening side.
- Repeat with the leaf count changed, if the options allow it. Record what changes.

## 2. Double, folding and pocket doors

Same setup. For each kind, place the door and measure as above, with the same record.

- Double: two leaves, which side each opens to, and the gap between them.
- Folding: how many panels, and where they fold to.
- Pocket: where the leaf goes into the wall, and the depth it takes in the wall.

## 3. Sliding and hung windows

Setup: the same wall, height 2700, a window at 3000,0 with its sill at 900.

- Sliding: number of sashes, which way each moves, and whether one is fixed.
- Hung: which edge the sash hangs from, and how far it opens if the command gives an amount.
- Measure each sash's position in the wall and its size.

## 4. The sill of a new window

- Place a window with a sill on, and read the sill options on the command line and in the insert window.
- Measure: sill width and depth, how far it projects beyond the wall face on each side, and its height under the window.
- Check whether the sill is part of the window or a separate object (its layer and type, from the object's properties).

## 5. Parts of Grasshopper columns and beams

Setup: a column and a beam, each in a new style from a Grasshopper definition.

- Check whether Model, Plan and Preview can be turned off for a part after the style is made, and where that is set (style window, or command line).
- Check whether a part can be added or removed after the style is made.
- Check whether the order of the parts changes what is drawn. Swap two parts and compare.
- Plan-only part: what it draws in plan, and whether the real cut in the plan still shows through it.
- Record the starting ticks of a new part, and whether a plan-only part shows in a plan drawing.
- In the style window, record whether the parts are listed one by one.

## 6. A free window, turned in 3D

- Place a window in a wall. Use its control point or the turn option in its properties, and turn it about a vertical and a horizontal axis.
- Measure the turned position and the angle.
- Save the file, close it, open it, and measure again. Record whether the turn is kept.

## What to write for each trial

For each kind, one behaviour note in `docs/behaviour/` with: the setup, the prompts in order, the options named, the measured values with their units, what was not seen, and the name of the saved file or model used. The note says what VisualARQ does, not how its own help words it. No VisualARQ files are opened.

## 7. Grasshopper slab styles (watch points from docs/behaviour/50, on agents/style-parts)

Setup: a new unsaved model, a level with its cut plane on, and a Grasshopper slab style made through the wizard (the Slab Styles page, New, Grasshopper style).

- Thickness: does the style have a thickness input, and which of the six sliders in the tutorial's example is it.
- Level and elevation: how the level or elevation of a Grasshopper slab is set, in the wizard or on the object.
- Boundary: a Curve boundary and a Surface boundary, with Slab Add and Slab Subtract. Do they give the same slab.
- Plan only: what a part set to Plan only draws in plan, and whether the real cut still shows.
- Roof: is a roof Grasshopper style built from slab layers or from plain solids (only if time allows; roof styles are after slab styles in our order).
- Properties: does the Properties panel show the output values, and in which group.

## 8. Items still to watch after the help index check (22 Dec, corrected)

The help index now gives pages for spaces, guides, tags, annotations, tables and the IFC translator. Their checklists are `docs/behaviour/checklist-spaces.md`, `checklist-guides-grids.md`, `checklist-tags-annotations.md`, `checklist-tables.md`, `checklist-ifc.md`. The door and window pages were re-checked: the index has no separate page for sliding, double, folding, pocket or hung types, so those stay in the trial sections 1 to 3. Items to watch, added in this round:

- Spaces: the prompts of vaSpace for each way (points, curve, planar surface); whether spaces show in sections; tags on spaces.
- Guides: the snap to a guide while drawing (snap radius and Enabled switch); the view limit at insert (help says Top or Perspective; Front was seen to start); guides in sections.
- Tags and annotations: whether tag text updates when a property changes; tags in section views; annotation update.
- Tables: the export format (help says .xls and .csv; the panel says .csv or .xml); Grouping by quantity field; defaults for Dynamic and filters.
- IFC: the default class for each plain Rhino layer; units and scale on export and import; mesh quality of Brep objects in IFC 2x3.
- Railings, columns and beams: link to guides; multi-select editing; section display of a beam and column.
- Doors and windows: sliding, double, folding and pocket doors (leaf count, which side, plan and section); sliding and hung windows (sash count, rail or slot, plan and section); the sill of a new window.
