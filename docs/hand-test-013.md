# Hand test for 0.1.3

A round of at most 40 minutes through what is new in 0.1.3, as a user would do it: one small house, built in one model. The long
round for every object stays in `docs/hand-test.md`. Written before there was a candidate, from the descriptions and the parity
lists. Where a button has another name, note it and go on.

## Rules

- A new, unsaved model in millimetres. Never somebody's own file. Close only the Rhino you started.
- Click where the table says **mouse**. Type the points elsewhere.
- Result: `ok`, `differs`, `broken` or `skipped` with the reason. A picture for each that is not `ok`.
- When a part takes longer than its time, write down where you stopped and go to the next. If time is short, drop the steps marked
  *last*.
- After each part press Ctrl+Z until the part is gone, then Ctrl+Y until it is back. Nothing may be left over or missing.
- **Stop and tell at once:** Rhino closes or hangs, an object disappears, undo loses something, an object turns into a plain block, the
  file does not open again.

| | |
|---|---|
| Package and version | |
| Rhino and system | |
| Checker, date, start and end | |

| Part | Minutes |
|---|---|
| 0. Start | 2 |
| 1. Floors and an opening in a slab | 6 |
| 2. Walls and slabs that cut each other | 5 |
| 3. Open door leaves | 4 |
| 4. Split curtain wall | 4 |
| 5. Glass railing | 3 |
| 6. Roof | 5 |
| 7. Levels, outline and states | 5 |
| 8. Floor and ceiling plans | 4 |
| 9. Save and open | 2 |

## 0. Start (2 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 0.1 | Start Rhino after installing | One Curva Lite toolbar, the menu `Curva Lite`, no error. `Roof` is a button on the tab Objects | |
| 0.2 | Mouse: hold down the button Roof, then the button Opening | A row opens with the other ways. No empty button | |
| 0.3 | Click Levels, `New building`, then `New level`. Set the elevation of the upper one to 3000 | Two levels, at 0 and 3000 | |

## 1. Floors and an opening in a slab (6 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 1.1 | `FloorSlab`, style `Floor 290 mm`, points `0,0` and `10000,8000`. Make the upper level current and draw the same again | Two slabs with their tops at 0 and 3000. Each is linked to its level | |
| 1.2 | `OpeningStyles`: set `Goes into slabs` to Yes for the style you will use, OK | The window closes without a message | |
| 1.3 | Mouse, in Top: click Opening, click in the upper slab near `8000,6000`, then a second point for the direction | The opening lies flat in the slab. The slab has a hole as large as the opening, right through | |
| 1.4 | Select the opening. Type another width and height in Properties | The hole follows | |
| 1.5 | Draw a circle of radius 600 at `5000,6500`, on the top of the upper slab. Opening, FromCurves, pick it | One round opening that cuts the slab. The circle stays | |
| 1.6 | Move the upper slab up by 500, then undo | Both openings go along, and come back | |
| 1.7 | Drag the first opening off the slab, then undo. Then delete it, then undo | Off the slab: the slab is whole. Deleted: the same. After each undo the hole is back | |
| 1.8 | *Last:* set `Goes into slabs` back to No, then undo | Nothing breaks. Note what happens to the openings that are there | |

## 2. Walls and slabs that cut each other (5 minutes)

`Floor 290 mm` has a core of concrete under insulation and screed. `Outside wall 350 mm` has a core between plaster, insulation and
render. The core of the wall goes before everything of the slab, and the core of the slab goes before the outer layers of the wall.

| # | Do this | You should see | Result |
|---|---|---|---|
| 2.1 | Make the lower level current. `Wall`, style `Outside wall 350 mm`, height 6000, along `0,0`, `10000,0`, `10000,8000`, `0,8000`, Close | Four walls with clean corners. They pass through the edge of the upper slab. No message, and no long wait (note the seconds) | |
| 2.2 | `SectionLine` across the house from `5000,-2000` to `5000,10000`, then `SectionDrawing`, placed beside the house | At the upper slab the core of the wall runs through without a break. The concrete of the slab runs through the outer layers and stops at the core | |
| 2.3 | Move the upper slab up by 300, then update the drawing | The cut goes along. The wall is whole again where the slab was | |
| 2.4 | Undo. Delete the upper slab, then undo | The walls are whole without it, and cut again with it | |
| 2.5 | `Column` at `5000,0`, in the wall | The wall gives its space to the column, core too. Delete the column: the wall is whole | |
| 2.6 | *Last:* draw a second slab at the same height, half over the first | One keeps the shared space: the core before the rest, else the one made first. Note which | |

## 3. Open door leaves (4 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 3.1 | Mouse: click Door, click in the wall near `3000,0`, click the side. Look in Perspective, shaded | A door in the wall, and the wall cut all through its layers | |
| 3.2 | Look at Aperture in Properties | Note the starting value, and whether the leaf stands like that | |
| 3.3 | Set Aperture to 0, 25 and 50% | Shut; half way to a right angle; at a right angle. The handle goes along. The leaf turns on its hinges and does not go through its frame | |
| 3.4 | Set Aperture to 80% with Maximum aperture at 50% | The leaf goes no further than the maximum, or a clear message | |
| 3.5 | Swap the hinge side and the opening side | The leaf stands open at the other end, then on the other side of the wall. Look again in Top: the swing in plan is on the same side as the leaf in 3D | |
| 3.6 | `DoorStyles`, the hinged style: `Leaf opens the other way`, OK, then undo | All doors of the style turn, and turn back | |
| 3.7 | *Last:* a door with two leaves, Aperture 50% | Both leaves open, mirrored | |

## 4. Split curtain wall (4 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 4.1 | `CurtainWall` from `14000,0` to `14000,8000`, height 6000 | Equal cells | |
| 4.2 | `CurtainWallStyles`: `Split into parts`, `Parts side by side`. Type `40%, 1000; rest, 2000` in the field for the parts, OK | Two parts beside each other with narrow and wide cells. A post where they meet | |
| 4.3 | Change it to `Parts one above the other`, `3000, 1000; rest, 2000`, OK | Two parts above each other, each with its own cells. The lower one is 3000 high | |
| 4.4 | Type nonsense: `40%; abc` | The parts stay as they were, or a clear message. Nothing breaks | |
| 4.5 | Mouse: drag the end point 2000 further, then undo | The cells are divided again while dragging, and the split stays | |
| 4.6 | Set `No split`, then undo | One field of cells, then the parts are back | |

## 5. Glass railing (3 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 5.1 | Mouse: click Railing. On the upper slab, click `1000,1000`, `4000,1000`, `4000,4000`, Enter | A railing with a corner, standing on the slab | |
| 5.2 | `RailingStyles`: Infill `Glass panel`, OK | Glass between the posts. Gap and diameter of the bars are gone from the window, `Panel thickness` is there. In a shaded view you can look through the glass | |
| 5.3 | Panel thickness 20, then Infill `Mesh panel`, then back to `Glass panel` | Each shows at once. The thickness is kept | |
| 5.4 | Mouse: drag the corner point | The panels follow | |
| 5.5 | *Last:* a sloping railing: `6000,1000,3000` to `9000,1000,4500` | The posts stay upright and the glass follows the slope | |

## 6. Roof (5 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 6.1 | Mouse, in Top: click Roof, first corner, then move the cursor before the second click. Enter. Undo | The roof follows the cursor. The insert window shows type, style, slope and alignment, with a picture | |
| 6.2 | `Roof`, elevation 6000, points `-500,-500` and `10500,8500`, Enter | A hip roof on the walls, with a slope of 32.66 degrees | |
| 6.3 | In Properties change Type to Gable, then Shed, then Hip | Each shows at once, over the same rectangle | |
| 6.4 | Type the slope 45 | The ridge is 4500 above the edges (half of 9000). Thickness, area and volume change along | |
| 6.5 | Type a height of 3000 instead | The slope changes to fit, about 33.7 degrees | |
| 6.6 | `RoofChangeSlopeAngle`, pick the roof, 30 | The slope is 30, and the height no longer decides | |
| 6.7 | Mouse: drag a corner of the roof, then undo | It stays a rectangle, and the slopes follow | |
| 6.8 | `RoofStyles`: change a layer's thickness, OK | The roof changes. Known: the picture of the style may be empty and the table of layers low. Note how it looks | |
| 6.9 | Hold Roof, click the way with three points: `14000,12000`, `20000,15000`, then a width | A turned roof | |
| 6.10 | Update the section drawing of 2.2 | The roof is cut with its layers. The walls and the roof leave each other whole: they do not cut each other | |

Not there yet, do not report: roofs from curves or surfaces, a slope for each side, other edge cuts, holes in a roof.

## 7. Levels, outline and states (5 minutes)

Work in Perspective, shaded.

| # | Do this | You should see | Result |
|---|---|---|---|
| 7.1 | Draw a box outside the house, near `20000,0`. In Levels select the building. `Boundary`, Rectangle, `-1000,-1000` to `11000,9000` | A dotted outline on the ground while the building is selected. A row for the surroundings appears on top of the list | |
| 7.2 | Turn off Visible of the surroundings row, then on | The box and what else is outside goes and comes back. The house stays. Only in the active view | |
| 7.3 | Turn off Visible of the upper level | Everything of the house above 3000 goes, and nothing outside the outline does | |
| 7.4 | `States…`, `New`. Type the name `No top`. Then `Show all`, then select the state and `Load` | The name takes the typing at once. Show all shows everything. Load hides the upper level again | |
| 7.5 | Mouse: `Show all`, then a double click on the state | It loads | |
| 7.6 | Switch on `Same in all views`, hide the upper level, look at the other views. Switch it off, `Show all` | Hidden in all views at once. After switching off, only the active view changes | |
| 7.7 | Right-click the building: `Extract boundary`. Then `Set boundary`, FromCurve, with a polyline that has a dent | A closed polyline appears and the outline stays. The dent is refused with a message | |
| 7.8 | `Sub-level` in the upper level. Then change the elevation of the upper level by 500, and undo | The sub-level goes along, 1000 above it. Slab, openings and railing go along. Undo brings all back | |
| 7.9 | *Last:* right-click: `Show outlines`; select another row | Note how it starts. When on, the outline stays while another row is selected | |

## 8. Floor and ceiling plans (4 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 8.1 | Top is active, the lower level is selected: `Set floor plan` | From above, cut on, hidden lines, zoomed to the outline of the building. Walls are cut, the door swings to the right side. The view has the name of the level | |
| 8.2 | `Set floor plan` for the upper level | The upper slab with both openings. The railing seen from above | |
| 8.3 | `Set ceiling plan` for the lower level | What is above the cut, with left and right as in the floor plan. The openings in the upper slab show. The name says that it is a ceiling | |
| 8.4 | Note whether the roof shows too in 8.3 | VisualARQ shows all that is above the cut and not hidden, not only up to the next level | |
| 8.5 | `Align floor plan` after zooming in on the door | The same view from above with the cut on. Zoom and display mode stay | |
| 8.6 | `Plan drawing`: an area around the house, placed beside it. Then `Ceiling drawing`, placed below that | Two flat drawings: walls, slab openings, door and curtain wall cut or seen. They agree with the views | |
| 8.7 | Move the round opening by 500, update the drawings, then `Show all` in Top | Both drawings follow. The view gets its plain name back | |

## 9. Save and open (2 minutes)

| # | Do this | You should see | Result |
|---|---|---|---|
| 9.1 | Save under a new name in a folder for tests, close that Rhino, start it again, open the file | Everything looks the same: holes, cuts, open door, split, glass, roof, outline, states | |
| 9.2 | Select the roof, the round opening and the curtain wall, one by one | Each still has its own page in Properties. Change one value of one of them: it works | |
| 9.3 | Close Rhino, delete the test file | Nothing of the test is left | |

## What was found

| # | Step | What happened | Stops the release |
|---|---|---|---|
| | | | |

## Not in this round

Mac: nobody can try it at the moment. This list works there too, with Cmd for Ctrl. Also left out: IFC and DWG, a Rhino without the
plug-in, very large models, and all that did not change since 0.1.2.
