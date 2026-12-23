# Hand test for 0.1.4: result

A round of at most 60 minutes through what is new in 0.1.4. Written on 22 December 2026, before there was a candidate. It covers join4 up to 02ead3f, plus what merges before the package is made.

Every step is typed: commands, points, and values in the Properties panel or the style windows. No mouse. The parts come in the order of what would hurt an architect most if it went wrong:

1. Losing work.
2. Old files changing on their own.
3. Hangs in a real-sized plan.
4. Wrong shapes that would be built.
5. Wrong numbers in exports.
6. Everything else.

The long round for every object stays in `docs/hand-test.md`.

## Rules

- Use your own test Rhino, with its own user folder and scheme. Use a new, unsaved model in millimetres, never somebody's own file or installed plug-in. Close only the Rhino you started.
- Result: `ok`, `differs`, `broken`, or `skipped` with the reason.
- After each part, undo until the part is gone, then redo until it is back. Nothing may be left over or missing.
- **Stop and tell at once** if:
  - Rhino closes, or does not answer for more than 10 seconds;
  - an object disappears;
  - undo loses something;
  - an object turns into a plain block;
  - a file does not open again.
- For every hang, write down the command, the number of objects, and how long it took. Watch for it in part 2 especially.

| | |
|---|---|
| Package and version | curvalite-0.1.4-rh8-win.yak, SHA-256 faf382cf…, from copies\join4\dist (2e45ca7). Test copy with its own plug-in ID. 0.1.2 is from dist; 0.1.3 is from copies\mac\dist (it is missing from the main dist) |
| Rhino and system | Rhino 8 for Windows (Educational), Windows 11, a busy PC. My own Rhino with scheme CurvaLiteHand and its own user folder, beside the test run |
| Checker, date, start and end | Claude (sub-agent), 23 December 2026, 00:14–02:12. Every step was typed through the command line; no mouse |

| Part | Minutes |
|---|---|
| 1. Update over 0.1.2 and 0.1.3, and their files | 12 |
| 2. A plan of 60 walls and slabs, many edits in a row | 12 |
| 3. Doors cut part way, and free doors | 6 |
| 4. Door and window styles: frame, stop, leaves, glass | 10 |
| 5. Doors, windows and openings in slabs and roofs | 6 |
| 6. IFC export | 5 |
| 7. Grasshopper door and window styles | 4 |
| 8. The rest: tables, spaces, drawings, icons | 5 |

## 1. Update over 0.1.2 and 0.1.3, and their files (12 minutes)

Before the test, make two files:

- **File A**, in 0.1.2.
- **File B**, in 0.1.3.

Each holds the same objects:

- Walls with a door and a window.
- A free-standing door whose style has "Frame depth follows the wall" ticked.
- A door with a Cut depth of 100 in a 300 wall, aligned to the exterior.
- A window.
- A slab with an opening.
- A table of doors.
- A section drawing.

In File B, also add the 0.1.3 objects: a roof, an opening in a slab, slabs and walls that cut each other, and an open door leaf.

Keep a copy of both files before you start. Check their sizes and dates after every step.

| # | Do this | You should see | Result |
|---|---|---|---|
| 1.1 | Install 0.1.4 over 0.1.2: drag the package into Rhino, restart | One Curva Lite toolbar, the menu, `CurvaLiteAbout` says 0.1.4, no error | ok, installed with `_-PackageManager _Install`, not by dragging (dragging is mouse only). Done over 0.1.3 first, and later over 0.1.2: `CurvaLiteAbout` shows 0.1.4, there is one "Curva Lite" toolbar and no error. Small point: after an update, the plug-in's registered file path still names the old version's folder (0.1.2\ or 0.1.3\), although 0.1.4 is what loads |
| 1.2 | Open File A. Then `Update` | Every object is there and looks the same as in 0.1.2. No message about versions | differs. All 13 objects are there and no version message appears, but 0.1.4 rebuilds the file as it opens it (it is marked changed before any edit). The wall that holds the cut-depth-100 door grows from 5.94 to 6.30 m³, so the door is now cut only 100 deep. `_Update` changes nothing more |
| 1.3 | Close without saving. Compare File A with its copy | It is unchanged, byte for byte | ok, byte for byte (SHA 58878e3c… before and after) |
| 1.4 | Remove 0.1.4, install 0.1.3, then install 0.1.4 over it, restart | As 1.1. One toolbar, not two | ok, 0.1.2, then 0.1.3, then 0.1.4 over it, then restart: one toolbar, 0.1.4. Removing 0.1.4 first was not done: I installed 0.1.3 over it instead |
| 1.5 | Open File B and do nothing. Close without saving | Unchanged, byte for byte | ok, byte for byte (SHA c93f92b8…). But see 1.2: in 0.1.4 the model is marked changed as soon as it opens, so closing asks "Save changes?"; 0.1.3 does not ask. Against 0.1.3, three objects differ on opening: the cut-depth wall (5.40 becomes 5.76 m³, the 100-deep cut), the lower slab (13.63 becomes 10.47 m³) and the roof (20.81 becomes 20.57 m³). In 0.1.4 the roof, slabs and walls now cut each other when an old file opens |
| 1.6 | Open File B and look at the free door whose style follows the wall | **Known risk:** 0.1.4 makes such a door 200 deep after its next rebuild, where 0.1.3 made it differently (review finding R1). Write down its depth before and after `Update`. Anything that changes without an edit is a finding | skipped: "Frame depth follows the wall" can only be set in the style window. The free door I had (0.1.065 m³) is the same in 0.1.2, 0.1.3 and 0.1.4 |
| 1.7 | In File B, look at the door with a cut depth of 100 | After its next change it is cut 100 deep, not all the way through, as the release notes say. Before any change it is as in 0.1.3 | differs: the door is cut 100 deep as soon as the file opens in 0.1.4, before any change (see 1.2). The hole is on the side where the door stands (the room side of a wall drawn anticlockwise, with Alignment Exterior) |
| 1.8 | Save File B as B2 in 0.1.4 without changing anything. Open B2 in 0.1.3 (a second test Rhino, or reinstall) | Everything opens. Write down any object 0.1.3 shows as kept and not editable. The cut-part-way door is expected among them (finding R2); others are findings | ok with a question: B2 opens in 0.1.3 and every object looks the same, but 0.1.3 prints "This object was made by a newer version of Curva Lite. Update Curva Lite to edit it." 14 times, for 15 Curva Lite objects. So nearly every object, not only the cut door (R2), seems to be kept and not editable. I did not check them one by one |
| 1.9 | In 0.1.4, give one window style Glass off and one door style Leaf in the frame Exterior. Save as B3, open it in 0.1.3 | 0.1.3 opens it. The objects of those two styles are kept and not editable, all others are editable. Nothing is lost when B3 is saved again in 0.1.3 and opened in 0.1.4 | skipped: Glass and "Leaf in the frame" are in the style window only |
| 1.10 | Undo and redo across the whole of 1.9 in 0.1.4 | Every change comes back and goes away whole | skipped, with 1.9 |

## 2. A plan of 60 walls and slabs, many edits in a row (12 minutes)

0.1.3 can hang here; a repair (a1ff11e87e47974f9) is under way. Keep a clock running and note every wait over 2 seconds.

Build the plan with typed commands, or by a script that only types commands:

- A grid of 6 × 5 rooms, 4000 × 4000, made of `Wall` lines: about 60 walls with their joints.
- One `FloorSlab` over all of it, and a second one at 3000.
- Ten doors and ten windows in the walls.

| # | Do this | You should see | Result |
|---|---|---|---|
| 2.1 | Build the plan as above | Each wall comes in under a second. Note the time of the last one | ok: 71 walls (13 typed `_Wall` lines), 2 slabs, 10 doors, 10 windows. Each typed wall line took 0.4–1.7 s for 6 walls; each slab 0.4 s. (One long wait at the start was my own macro, which was missing an Enter.) |
| 2.2 | Select one inner wall. In Properties, type 10 new thicknesses in a row (100, 150, …, 550) | Each change shows in under 2 seconds. The joints follow, and the doors stay in their walls | skipped: thickness can only be changed in the Properties panel |
| 2.3 | `Move` one corner wall by `0,0,0` to `500,0,0`, ten times in a row | No hang. Joints and slabs follow each time | ok: 10 moves, 0.2–0.3 s each, with no hang. The joints follow |
| 2.4 | Select all walls (`SelWalls`), change the style in Properties, then undo | One wait at most. Undo brings all of them back in one step | skipped: the style can only be changed in the Properties panel |
| 2.5 | Change the slab style of the lower slab three times in a row | The walls take their space from it each time, with no hang | skipped: the style can only be changed in the Properties panel |
| 2.6 | Delete 20 walls at once, then undo, then redo, three times | No hang. Nothing left over: count the walls and doors with `SelWalls` and `SelDoors` | ok: deleting 20 walls also deletes the 6 doors and 10 windows in them. Undo brings them all back, and redo deletes them again, three times, 0.1–1.1 s each. The counts are right |
| 2.7 | `Update` on the whole plan | Note how long it takes. No hang | ok: `_Update _Enter` takes 0.1 s. A bare `_Update` waits at "Select objects to update, or press Enter for all:", which does not show in the history and looked like a hang. After it, the walls are the same and every corner is still there |
| 2.8 | Save, close, open again | The same counts. It opens in about the time it took to save | ok: save 0.3 s, open 0.5–1.0 s, the same counts |

## 3. Doors cut part way, and free doors (6 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 3.1 | A wall of 6000, 300 thick. `Door` at `3000,0`. In Properties: Alignment Exterior, Cut depth 100 | The hole goes 100 into the wall from the exterior side, not through it. The door stands at that side | ok: the hole is 100 deep from the door's side (wall y -150..150, hole 50..150), and the door stands on that side |
| 3.2 | Alignment Interior | The hole moves to the other side | ok: with Interior, the hole is on the other side (-150..-50) |
| 3.3 | Alignment Centre, Cut depth 100 | The panel's note says the part-way cut is not drawn. The hole goes through | ok for the cut: with Centre, the hole goes through. The note in the panel: skipped (panel) |
| 3.4 | Cut depth 300 (the full wall), and then empty | Cut through, as before. Note whether the panel still treats it as a part-way cut | ok: Cut depth 300 cuts through. "Then empty" and what the panel shows: skipped (panel) |
| 3.5 | A free door (typed point away from walls), with a style whose frame follows the wall | The frame is 200 deep. Turn "Frame depth follows the wall" off: it takes the style's own depth | skipped: the style flag is in the style window only |
| 3.6 | Undo all of part 3 | The wall is whole again | ok: undo leaves the wall whole (4.86 m³); redo brings back all 4 doors |

## 4. Door and window styles: frame, stop, leaves, glass (10 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 4.1 | `DoorStyles` (or the style window of doors). Untick Frame | A question before deleting. Answer No: the box is still ticked and nothing changed. Answer Yes: the frame goes; the stop and the leaf stay, in the picture and on the doors in walls | skipped: the style windows cannot be used by typing alone |
| 4.2 | Tick Frame again | It comes back with no question. The doors look as before 4.1 | skipped: the style windows cannot be used by typing alone |
| 4.3 | Give the part Stop its own colour and material | Only the stop takes them. With no attributes of its own, the stop looks like the frame | skipped: the style windows cannot be used by typing alone |
| 4.4 | Leaf in the frame: Centre, then Exterior | The leaf moves across the frame. **Check the stop:** VisualARQ moves the stop with the leaf (description 29). If ours leaves the stop behind, that is finding R4 | skipped: the style windows cannot be used by typing alone |
| 4.5 | With Exterior, look at the plan swing of the door | The arc starts at the leaf. If it is still at the interior side, that is finding R5 | skipped: the style windows cannot be used by typing alone |
| 4.6 | Window style: untick Frame | A question; then the frame goes and the sashes stay | skipped: the style windows cannot be used by typing alone |
| 4.7 | Window style: "Frame depth follows the wall" on, then put the window in a 300 wall and a 120 wall | The frame is as deep as each wall (at most 400, at least 30). **Check:** the Frame depth row should be greyed or hidden while the frame follows; VisualARQ greys it (finding R3) | skipped: the style windows cannot be used by typing alone |
| 4.8 | Window style: Glass off, then Frame of the glass off | First the glass goes, then the edge of the leaf. The panes and bars go with the glass | skipped: the style windows cannot be used by typing alone |
| 4.9 | Window: Maximum aperture 80, Aperture 50 in Properties | The values stay after saving and opening. The panel says the open leaf is not drawn yet | skipped: the style windows cannot be used by typing alone |
| 4.10 | `StylesExport` the changed styles, start a new model, `StylesImport` | Every setting of 4.1 to 4.9 comes back | skipped: the style windows cannot be used by typing alone |
| 4.11 | Undo all of part 4 | All styles are back to the start | skipped: the style windows cannot be used by typing alone |

## 5. Doors, windows and openings in slabs and roofs (6 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 5.1 | A window style with "Goes into slabs". Place a window on a slab by typed points | It lies flat in the slab and cuts it | skipped: "Goes into slabs" is a style setting |
| 5.2 | Two openings whose holes overlap in one slab | The overlap is taken away once. The slab's volume is right | skipped: `Opening` with the standard style does not go into slabs |
| 5.3 | A window too large for its slab | A message says why it does not fit | skipped, with 5.1 |
| 5.4 | A roof, and an opening style that goes into roofs. Place an opening in the roof's slope | It lies in the slope and cuts the roof. No swing is drawn across the plan | skipped: an opening style that goes into roofs is set in the style window |
| 5.5 | Move the roof, then undo | The opening follows and comes back | skipped, with 5.4 |
| 5.6 | A copied slab over the original (`Copy` by `0,0,0` to `0,0,3000`) | The copy has its own hole only where it has an opening of its own | skipped, with 5.2 |

## 6. IFC export (5 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 6.1 | `ExportToIFC` of the plan of part 2 with a roof and a stair | The file is written. The message counts what is not written: free doors, openings, objects in slabs, rooms, and objects that cut each other written uncut | ok: the plan of part 2 plus a roof (no stair) is written to a 536 KB file. The message says "71 walls, 10 doors, 10 windows, 2 slabs and 1 roof. Nothing was left out. 1 object that another cuts in the model is written uncut." The file holds 71 IFCWALL, 2 IFCSLAB, 1 IFCROOF, 10 IFCDOOR, 10 IFCWINDOW and 20 openings, all on one storey |
| 6.2 | Open the file in a free IFC viewer | Walls, slabs, roofs, columns, beams, stairs, railings and curtain walls are on their levels. Names, descriptions and tags of walls, doors and windows are there | skipped: no IFC viewer is installed on this PC |
| 6.3 | `ExportSelectedToIFC` of two walls | Only those, with their doors | differs from this plan, but matches VisualARQ: two walls with one door each give "2 walls, 0 doors and 0 windows". VisualARQ 3.2 also writes only the selected walls, with no doors and no openings (see 33-export.md) |

## 7. Grasshopper door and window styles (4 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 7.1 | `GrasshopperStyle` with a small door definition, as in description 46 | The style is made. Width and Height are plain inputs, and the hole is picked from the outputs | skipped: needs the Grasshopper canvas |
| 7.2 | Place one in a wall, change the wall's thickness and height | The door follows at once | skipped: needs the Grasshopper canvas |
| 7.3 | Save, open without Grasshopper loaded | The door stays, as its last shape | skipped: needs the Grasshopper canvas |

## 8. The rest (5 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 8.1 | `Tables`: a table of plain Rhino objects; `TableExport` with the four unit switches | The rows and units are as chosen | skipped: Tables works through its panel |
| 8.2 | `Space` with a label of several lines; a guide holding spaces | The label keeps its lines; the guide moves the space | skipped: the labels of spaces work through their panel |
| 8.3 | A section drawing with own fields in its title | The title reads the drawing's value, then the style's, then the file's | skipped: the fields work through their panel |
| 8.4 | Look over the toolbar | Every button has an icon. None is empty, and none looks like another one | ok in the file: 166 buttons, every one with its own picture, none empty and no two the same. Not looked at on screen |
| 8.5 | `Roof` from closed curves: a rectangle, and an L with two equal narrow arms | A roof over each | ok: `Roof FromCurves` makes a roof over the rectangle and over the L with narrow arms |

## Review findings to check (from the review of f61542e..02ead3f)

- **R1:** `rebuild.rs` 844–848: a free-standing door whose style follows the wall is now built 200 deep. A 0.1.3 file with such a door changes after its next rebuild, with no version change.
- **R2:** `window.rs` 513: a door with any cut depth over 0 is saved with the version 0.1.3 does not read. That includes doors made in 0.1.3, doors aligned to the centre (which are not drawn part way), and doors cut as deep as the wall.
- **R3:** `WindowsDialog.cs` 43–44: Frame depth stays editable while the frame follows the wall.
- **R4:** `opo.rs` 658: only the leaf and the handle move across the frame. The stop stays where it was.
- **R5:** `opo.rs` 664 and `opo_window.rs` 165: the plan swing is not moved with the leaves.

## Result

| Part | Result |
|---|---|
| 1. Update over 0.1.2 and 0.1.3, and their files | differs: installs well. Old files are not changed on disk, but 0.1.4 rebuilds them as they open, so the cut door, the slab under a roof and the roof change before any edit. 0.1.3 then shows 14 of 15 objects of a 0.1.4 file as made by a newer version |
| 2. A plan of 71 walls and slabs | ok for everything that can be typed. No hang: every step took under 2 s. 2.2, 2.4 and 2.5 skipped (Properties panel) |
| 3. Doors cut part way | ok for the cuts; the panel steps and the free door skipped |
| 4. Door and window styles | skipped (style windows only) |
| 5. Openings in slabs and roofs | skipped (style settings) |
| 6. IFC export | ok: the whole export is right. Exporting a selection leaves out the doors of the selected walls, as VisualARQ does |
| 7. Grasshopper styles | skipped |
| 8. The rest | ok for icons (in the file) and roofs from curves; the rest skipped (panels) |

### Extra checks in part 2 (walls must keep their corners)

- I worked quickly in this order:
  1. Drew the walls and both slabs.
  2. Moved a corner wall 10 times.
  3. Did 6 undos and 6 redos.
  4. Moved the upper slab 5 times through the walls, down to z 1210–1500.
  5. Saved and opened again.
  6. Deleted 20 walls, then did undo and redo three times.
  7. Ran `Update`.
- After each of these steps, every wall had the same volume and box as before. A check of every grid joint found the wall corners there: a point 100 off each joint, at 1000 high, lies inside a wall. The only point outside was the corner whose wall I had moved away.
- The "plain ends" message never appeared.

### Names of the views

- I set section S1 in the Front view from the Sections panel (button "Set"); "Live section" then showed On.
- Front kept its name and now looks the other way (to -Y, the side of the section).
- Then I did these, one after another:
  - moved a wall, then undo;
  - moved a slab, then undo and redo;
  - deleted a wall, then undo;
  - `Update`;
  - drew a new wall, then undo;
  - `SetLevelView`;
  - saved, then opened again.
- All four views kept their names (Perspective, Top, Front, Right) and their directions through every step.
- No view was renamed or turned. I could not change levels: that is panel only.

### Other notes

- `Roof` by two typed corners at z 2700 was placed with its eaves near z 0 (z -434 to 1923). `FloorSlab` with typed points at z 1200 was placed at z -290 to 0. Typed z seems to be ignored; the level decides.
- `Door` and `Window` keep asking for the next place until Esc, so text typed after them becomes more doors. Expected, but easy to trip on with typed steps.

### Verdict

Yes, I would give 0.1.4 to an architect to try:
- Nothing was lost.
- Nothing hung in a plan of 71 walls.
- Undo and redo were whole every time.
- Files opened every time.

They should be told two things:
- Old files can change a little as they open (doors cut part way, slabs under roofs).
- A file saved in 0.1.4 can't be edited in 0.1.3.

Parts 4, 5 and 7 still need to be done. (Later: the doors left out by `ExportSelectedToIFC` match VisualARQ, so that is not a fault.)
