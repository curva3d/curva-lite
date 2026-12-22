# Trying a package by hand

The plan for an independent checker: someone who did not write the code tries a package in Rhino with the mouse,
next to VisualARQ. It covers what `docs/parity/` says is built, and the toolbar, menu and insert window that are new
in the coming package. One object takes about fifteen minutes, the start and the shared round about ten more.

## How to use it

1. Install the package in Rhino 8. Work in new, unsaved models in millimetres, never in somebody's own files.
2. Do each step in Curva Lite, then the same in VisualARQ in a second model. VisualARQ has its own styles and some
   other starting sizes; compare the behaviour, and note the starting values that you see.
3. **Mouse** says **yes** where only a real mouse shows the fault: clicks on buttons, dragging, what follows the
   cursor, double-clicks. The other steps can be done with typed points.
4. Fill in **Result**: `ok`, `differs` (works, but not as in VisualARQ), `broken`, or `skipped` with the reason. Give
   each result that is not `ok` a number in the list at the end.
5. "Type" means on Rhino's command line. Points such as `4000,3000` are typed while the command asks for a point.

| | |
|---|---|
| Package and version | |
| Rhino version | |
| VisualARQ version | |
| Checker and date | |

## Before you start

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| A1 | Start Rhino after installing | The Curva Lite toolbar with the tabs Objects, Documentation and Tools, and a menu `Curva Lite`. No error | yes | |
| A2 | Hold the cursor over each button | A tip that names the left click and, where there is one, the right click | yes | |
| A3 | Hold down the Slab button | A row: two corners, three points, curves, surfaces, add, subtract, stair clearance | yes | |
| A4 | Switch Rhino to dark and back | Every icon can still be told from the others | yes | |
| A5 | Click Wall. In the insert window fold and unfold General, Geometry, Location and Preview | Each folds. The picture shows the wall and changes when you type another height | yes | |
| A6 | Press `Dock` in the insert window (the panel opens floating; drag it to the side), press Esc, click Wall again | The settings are now in the docked panel, and no second window opens. Esc leaves nothing behind | yes | |
| A7 | Click Levels, then `New building` | A list with Floor 1 at elevation 0, with a cut plane height of 1400 | yes | |
| A8 | Click Slab. In the row at the top of the insert window click Three points, Curves, Surfaces, then Two corners | The button of the present way stays pressed, and the command line asks for what that way needs: the start of an edge, curves, surfaces, a first corner. Nothing is made | yes | |
| A9 | Do the same with Wall, Curtain wall, Beam, Railing and Guide (Points, Curves), Space (Point in a room, Curves, Surfaces) and Tag (Selected objects, One by one). Then Door, Window, Opening, Column and Stair | The first seven switch as in A8. The other five have one way, and no row | yes | |
| A10 | Click Slab and type `_3Point` on the command line | Three points is pressed in the row too | no | |

## The shared round

Do this once for **every** object, with the object from its first step. Its table has a line for it. "The object" is
what you just made.

| # | Do this | You should see |
|---|---|---|
| S1 | `Undo`, then `Redo` | One undo takes back the whole command; one redo brings back all of it |
| S2 | Click the object, change three settings in the Properties panel, undo three times | Each change shows at once, and each undo takes back one |
| S3 | Type `abc` as a size, then a size of 0 | Refused with a reason in plain words. The object stays as it was |
| S4 | Copy it 6000 to the side, then change the copy | Only the copy changes |
| S5 | Move, rotate by 30° and mirror the copy | It keeps its shape and settings. Undo takes back each |
| S6 | Select both, change one setting | Different values show as "Varies". Both change, in one undo step |
| S7 | Double-click the object; then double-click with Alt, with Shift, with Ctrl | The Properties panel; then each time the styles window, on the style of this object |
| S8 | Save as a new file, close, open | The same objects, settings, styles and control points. They can still be changed |
| S9 | In the Levels panel select Floor 1 and click `Floor plan` in the Top view | The view is cut at 1400. What the object's table says under "Plan" |
| S10 | Click Section line: a start, an end, then the side to look to; Enter for the reference. In the Sections panel select it and click `Align` | The view looks at the cut. Cut parts are filled. What the object's table says under "Section" |
| S11 | Click Plan drawing and Section drawing, place both. Change the object, then tab Tools, Update drawings | Both drawings agree with the live views, and follow after the update. With View depth "Level" a plan drawing leaves out what lies below the level, such as the floor slab |

S2, S5 with dragging, and S7 need the real mouse. Once for each package, also open a saved file on a Rhino without
Curva Lite: every object is there as an ordinary block.

**Styles**, once for each object that has them. Right-click the button. Use New, Duplicate, another name, and change each
value while you look at an object of that style in the model. It changes at once. Cancel puts everything back; OK
keeps it, in one undo step. Delete a style that is in use: refused, with the reason.

## 1. Slab

Tab Objects, button Slab.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 1.1 | Click Slab. Click a corner, move the cursor, then click the opposite corner. Make two more, then Enter. Do it again and end with Esc | Each slab follows the cursor. The command asks for the next first corner until Enter or Esc, and what was made stays. One undo takes back all slabs of one command | yes | |
| 1.2 | Click Slab, type `0,0`, then `4000,3000`, Enter | Area 12 m² (shown in mm², the unit of the model), thickness 290, volume 3.48 m³. Its top is at 0 | no | |
| 1.3 | Hold Slab, click Slab from three points: two ends of a slanting edge, then the width; then Enter | A turned rectangle. Before Enter it asks for the next edge | yes | |
| 1.4 | Draw three closed polylines and a circle. Slab from curves, select two polylines and the circle, Enter; select the third, Enter; Enter. Undo, select all three polylines first, then click Slab from curves | Two slabs and one message that the curved one is skipped; then it asks for more curves, and the third gives a slab too. The second time the three slabs are there at once, without a question; then it asks for more until Enter | yes | |
| 1.5 | Make a flat level surface with a hole. Slab from surfaces, select it, Enter; then Enter. Then once with the surface selected before | A slab with the hole, and the command goes on as in 1.4. The second time at once | no | |
| 1.6 | Change Style, Alignment (Top, Center, Bottom), Elevation, Link to level; look at Area and Volume | The slab lies under, across or above its level. Thickness, area and volume cannot be typed | no | |
| 1.7 | Drag a corner, and a corner of a hole | The slab follows the cursor and keeps its other corners | yes | |
| 1.8 | Make two slabs with a gap between them. Add boundary to slab: select both, Enter, then a closed polyline at height 5000 over the edges of both and one far away, Enter | It shows the larger slabs while you select. Both grow by the part outside them and stay two slabs. The command line says that 1 curve does not touch a slab | no | |
| 1.9 | Subtract boundary from slab, on both: one closed polyline inside the first, and one that slopes inside the second. Then one that cuts the first from side to side. Then one around the whole second slab | Two holes; the sloping one as it looks from above. The first stays one slab of two pieces: one click selects both, and the area counts both. The second slab is gone, and the command line says so. Each undo takes back one command | no | |
| 1.10 | Make a stair under a slab at 3000. Subtract stair clearance from slab: slab, stair, then 2000. Again, with Enter instead of a height | The height has no starting value, and nothing is shown before. A person has 2 m above each step. Enter without a height changes nothing | no | |
| 1.11 | Tilt it with `Rotate3D` | It is put back level | no | |
| 1.12 | The styles round, with a new layer in the middle | The thickness grows and the layers show in the section | yes | |
| 1.13 | Shared round. Plan: the outline below the cut. Section: every layer, filled | As said | part | |
| 1.14 | Select one of two slabs with the style "Floor 290 mm". In the Properties panel, group Layers, type 250 for Concrete, Enter. Then empty the box, Enter. Then select both and type 100. Then give one another style and select both | Only the one slab gets thicker: 340 in total, and its top stays. Empty gives 200 back, in grey. With both, both change in one undo step. With two styles the group Layers is hidden | yes | |
| 1.15 | Look at Load bearing of a new slab, and set it to No. Save, close, open | It starts at Yes. No stays after opening | no | |
| 1.16 | Drag a corner of the second piece of the slab that was cut in two; then drag it over the first piece | It moves. Over the other piece it is refused with a reason | yes | |

Not built yet: sloped slabs, curved edges, a cut of the edges other than upright.

## 2. Wall

Tab Objects, button Wall.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 2.1 | Click Wall. Click a start and two corners. Click `Undo` on the command line, click the corner again, click a third, then click `Close`; Enter | Each wall follows the cursor with its length. Undo takes back the last wall and goes on from the corner before it. Close is offered from the third point on, and draws the last wall to the start. Corners are mitred. One Rhino undo takes the whole run | yes | |
| 2.2 | Click Wall, type `0,0`, then `5000` and an angle, then a point | The length and angle are used. 300 thick, 2700 high | no | |
| 2.3 | While drawing: Enter once, draw elsewhere, then Esc. Again, with `Undo` right after the first click | Enter asks for a new start. Esc keeps the walls that were made. Undo before the first wall asks for the start again | yes | |
| 2.4 | Draw a line, a polyline and an arc. Hold Wall, click Wall from curves, select all, Enter; then Enter. Then once with the curves selected before | Walls along the straight parts, and a message that the arc is skipped. It asks for more curves until Enter. The second time the walls are there at once | yes | |
| 2.5 | Let a wall end 250 before the centre line of another, then draw one that crosses it | They join across the gap. At the crossing the solids share no space | no | |
| 2.6 | Change Style, Load bearing, Height, Elevation, Link to level | The wall and its corners follow | no | |
| 2.7 | Change Alignment (Left, Centre, Right), Alignment offset | The wall shifts beside its line and the corners stay closed | no | |
| 2.8 | On the wall that ends there: Cleanup radius 0, undo, then Maximum extension 0 | The joint of 2.5 opens both times, and closes again after undo | no | |
| 2.9 | Drag an end, a side arrow, the top arrow and the bottom arrow | It stretches or turns; gets longer; gets higher; its line goes up or down | yes | |
| 2.10 | Draw a corner with style "Outside wall 350 mm" | Each layer runs round the corner and meets itself | no | |
| 2.11 | Put a door in a wall. Move the wall, copy only the wall, delete the wall, undo | The door goes along; the copy has none; both go; both come back | no | |
| 2.12 | The styles round: move a layer up and down, change its thickness and kind | Walls and corners follow at once | yes | |
| 2.13 | Shared round. Plan: cut and filled, layers as lines, corners clean. Section: the same | As said | part | |

Known, do not report: at a T or a crossing the cores of layered walls do not run into each other, walls of two
thicknesses make no clean corner, and layers do not turn round ends and holes.
Not built yet: curved walls, walls from solids, set path, extend, flip, split, fillet.

## 3. Door

First draw a wall of 6000. Tab Objects, button Door. The right click has nothing yet.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 3.1 | Click Door. Move along the wall, click, then click a side | The door snaps into the wall and shows its hole. It opens to the side you clicked | yes | |
| 3.2 | Go on: place a second, then Enter | The command asks again until Enter. Doors are 900 x 2000 | yes | |
| 3.3 | Click Door, click away from any wall, give a direction, then a side | A door that stands free and cuts nothing | yes | |
| 3.4 | Change Width, Height, Elevation | Hole and door follow | no | |
| 3.5 | Change Alignment (Exterior, Centre, Interior), its offset, Horizontal and Vertical alignment | Alignment shows only where the frame is thinner than the wall. The offset moves the door in the wall's thickness; the other two move it along and up from its point | no | |
| 3.6 | Change Opening side, Hinge (Start, End), Maximum aperture, Aperture | The plan shows the new leaf and swing | no | |
| 3.7 | Drag it along the wall, then to another wall, then far from both | It slides; jumps and closes the old hole; comes loose | yes | |
| 3.8 | Drag the point of the opening side across the wall, then each base point | It opens to the other side; it moves by its left, centre or right | yes | |
| 3.9 | Copy it along the wall, then delete the first | The copy has its own hole. The first hole closes | no | |
| 3.10 | Raise it, then rotate it in the wall | The hole rises with it. It turns back into line with the wall | no | |
| 3.11 | Shared round. Plan: gap in the wall, open leaf and swing. Section: frame and leaf in the hole | As said. S7: a message that door styles cannot be changed yet | part | |

Known, do not report: in 3D the leaf is always closed; Cut depth is kept but does nothing. Not built yet: door styles,
double, sliding and folding doors, side lights, other shapes, doors from curves.

## 4. Window

First draw a wall of 6000. Tab Objects, button Window.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 4.1 | Click Window. Move along the wall, click, then click a side | It snaps in and shows its hole. 900 x 1000, standing 1000 above the bottom of the wall | yes | |
| 4.2 | Type Elevation `900` in the insert window, place two more, Enter | Both at 900. The value stays for the next one | yes | |
| 4.3 | Click Window away from any wall: place, direction, side | A window that stands free | yes | |
| 4.4 | Change Width and Height, then empty both | It changes; empty gives the sizes of the style again | no | |
| 4.5 | Change Alignment, its offset, Horizontal and Vertical alignment, Elevation | It moves in, along and up the wall, and the hole with it | no | |
| 4.6 | Change Opening side and First leaf | Plan and swing follow | no | |
| 4.7 | Drag it along the wall, to another wall, its side point and its base points | As for doors | yes | |
| 4.8 | Styles: two leaves, then three; each leaf fixed, hinged at the side, tilting | The windows of that style change at once | yes | |
| 4.9 | Styles: inner and outer sill off and on; glazing bars | Sills and bars come and go | yes | |
| 4.10 | Copy, delete, undo; move the wall | The holes follow each time | no | |
| 4.11 | Styles: a leaf that is awning, hopper, sliding to the start, sliding to the end. Turn Handle on, set its height, then Handle type: lever, knob, set into the leaf; Plate: rectangle (upright, level) and square | The leaf shows how it opens in plan and at the front; the handle is where its height says; the handle and its plate follow each choice | yes | |
| 4.12 | Window, option Cut depth: `None`, then `100`, then Auto | `None` leaves the wall whole behind the window; `100` cuts only that deep from the side of the alignment (Alignment not Centre); Auto goes right through | no | |
| 4.13 | Draw an upright closed polyline of a triangle across a wall. Window, FromCurves, pick it. Then a level one; then Window Shape on a style | A window of that shape in the wall; the level curve stands up as a free window; Window Shape gives a style that shape. A curve with arcs is left out with a message | yes | |
| 4.14 | Windows from the three kinds of curve; then Properties: Handle part under Style attributes, Attributes tab, part Hardware | The handle takes the colour and layer you give that part | no | |
| 4.15 | Shared round. Plan at 1400 with the window at 900: frame, glass, sills, swing. Section: frame, glass and sills | As said | part | |

Known, do not report: leaves are closed in 3D. Not built yet: up-and-down sliding, more than three leaves,
leaves of their own widths, round and arched shapes, round plates.

## 5. Opening

First draw a wall of 6000. Tab Objects, button Opening. The right click has nothing yet.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 5.1 | Click Opening, move along the wall, click; place another, Enter | Holes of 900 x 1000, from the bottom of the wall. It does not ask for a side | yes | |
| 5.2 | Place one away from any wall, with a direction | An outline that stands free | yes | |
| 5.3 | Change Width, Height, Elevation | The hole follows | no | |
| 5.4 | Type 100 for Cut depth, then each Alignment | With Exterior and Interior the rest of the wall stays. With Centre it goes right through, and a message says so | no | |
| 5.5 | Change Alignment offset, Horizontal and Vertical alignment | It moves as a door does | no | |
| 5.6 | Drag it along the wall, to another wall, and off it; then its arrows | The old hole closes each time | yes | |
| 5.7 | Let it run over a door | One hole. Deleting either leaves the other's hole | no | |
| 5.8 | Shared round. Plan: a gap with its outline. Section: a gap | As said. S7: a message that opening styles cannot be changed yet | part | |

Not built yet: opening styles, other shapes, opening arrays, openings from curves.

## 6. Column

Tab Objects, button Column.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 6.1 | Click Column. Click a place, move the cursor, click a direction | It follows the cursor, then turns with it | yes | |
| 6.2 | Go on: a place, then Enter for the direction; then Enter | It stands straight. The last Enter ends the command. Volume 0.27 m³ | yes | |
| 6.3 | Change Width, Depth, Height | It changes. Empty gives the size of the style | no | |
| 6.4 | Change Alignment to each of the nine places, then both offsets | The column moves round its point, which stays | no | |
| 6.5 | Change Rotation, Mirrored, Elevation, Link to level, Load bearing | As named | no | |
| 6.6 | Drag the base point, then the top arrow | It moves; it gets higher | yes | |
| 6.7 | Styles: Rectangle, Circle, I / H section, Rectangular hollow, Circular hollow, each with its sizes | The columns change at once | yes | |
| 6.8 | Put it half in a wall | Both stay whole; nothing is cut | no | |
| 6.9 | Shared round. Plan: cut and filled. Section: filled | As said | part | |

Not built yet: profiles of your own, extend, cuts where it meets a wall or slab.

## 7. Beam

Tab Objects, button Beam.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 7.1 | Click Beam. Click a start and an end; then a second beam; Enter | Each follows the cursor. The next beam asks for a start of its own | yes | |
| 7.2 | Click Beam, type `0,0,3000`, then `4000,0,3000`, Enter | 250 x 500, 4 m long, volume 0.5 m³. Its top is at 3000 | no | |
| 7.3 | Type `0,2000,3000`, then `4000,2000,4000` | A sloping beam | no | |
| 7.4 | Draw a polyline of three parts and an arc. Hold Beam, click Beam from curves | Three beams. A message that the arc is skipped | yes | |
| 7.5 | Change Width, Depth, Alignment (nine places), both offsets, Rotation, Mirrored, Elevation | As named. Length and volume cannot be typed | no | |
| 7.6 | Drag each end point, then each end arrow | The end moves; the beam gets longer in its own direction | yes | |
| 7.7 | Styles: IPE 270, Glulam 140 x 400 mm, then a channel and an angle | The profile changes. Mirrored turns a channel round | yes | |
| 7.8 | Shared round. Plan, with the beam at 3000: one dash-dot line, which you can click. Section: filled | As said | part | |

Known, do not report: ends are square, also where two beams meet. Not built yet: end cuts, curved beams, profiles of
your own.

## 8. Stair

Tab Objects, button Stair.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 8.1 | Click Stair. Click the foot, then move the cursor far away and click. Press Enter if it still asks | The whole stair follows the cursor, in whole steps. Its length comes from its steps, not from your click | yes | |
| 8.2 | Click Stair, type `0,0`, then `5000,0`. Press Enter if it still asks | 15 steps with a riser of 200 and a tread of 250. It ends 3000 up | no | |
| 8.3 | Type `0,0`, `3000,0`, then `3000,4000`. Press Enter if it still asks | Two flights with a landing at the corner. Still 15 steps | no | |
| 8.4 | Draw one with three flights that turns back. Then try a turn of more than 120° | The first works. The second is refused with a reason | yes | |
| 8.5 | Change Height to 2700, then to 4800, back to 3000; Width, Alignment | At 2700 still 15 steps, with a riser of 180. At 4800 it has 16, as a riser can be 300 at most. The stair lies left, centre or right of its line | no | |
| 8.6 | Change Number of steps, Tread. Then switch the comfort rule on in the style, and draw a stair that breaks it | The riser follows. The panel has a note for a stair outside the rule. The new stair asks whether to go on: Yes makes it, No leaves it out | no | |
| 8.7 | Change Elevation and Link to level | It goes up; it follows its level | no | |
| 8.8 | Drag the foot, a corner and the end | A flight turns. It never stretches, as its steps decide its length | yes | |
| 8.9 | Styles: slab thickness, arrow, step numbers, comfort rule | Solid and plan follow | yes | |
| 8.10 | Shared round. Plan: lower steps, cut line, dashed upper part, arrow and numbers. Section: one solid, filled | As said | part | |

Not built yet: spiral and curved stairs, balanced steps, a landing in a straight flight, one landing for a half turn.

## 9. Railing

Tab Objects, button Railing.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 9.1 | Click Railing. Click three points, Enter | The railing follows the cursor round the corner. The command ends. One undo takes it all | yes | |
| 9.2 | Click Railing, type `0,0`, `3000,0`, Enter | 3 m long, 1 m high, with a top rail, posts and balusters | no | |
| 9.3 | Type `0,0`, `3000,0,1500`, Enter | It slopes. Posts and balusters stay upright | no | |
| 9.4 | Draw an open and a closed polyline. Hold Railing, click Railing from curves | One railing. The closed one is skipped with a message | yes | |
| 9.5 | Change Height, Alignment, Alignment offset, Elevation, Link to level, Load bearing | As named. An empty height gives the style's | no | |
| 9.6 | Drag a point sideways, then up | Only the parts beside it change | yes | |
| 9.7 | Styles: rail diameter, distance of posts, gap of balusters, gap at the bottom, height; then "Horizontal bars" | No gap is larger than the one you typed | yes | |
| 9.8 | Shared round. Plan: seen from above, below the cut. Section: what the line cuts is filled | As said | part | |

Not built yet: closed and curved railings, railings that follow a stair by themselves, profiles of your own.

## 10. Curtain wall

Tab Objects, button Curtain wall.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 10.1 | Click Curtain wall. Click a start and an end; a second one; Enter | It follows the cursor. The next one asks for a start of its own | yes | |
| 10.2 | Type `0,0`, then `6000,0`, Enter | 6 m long, 3 m high, area 18 m², cells about 1500 wide | no | |
| 10.3 | Draw a polyline of two parts and an arc. Hold the button, click Curtain wall from curves | Two that share a corner post. A message that the arc is skipped | yes | |
| 10.4 | Change Height, Alignment, Alignment offset, Elevation, Link to level | As named. An empty height gives the style's | no | |
| 10.5 | Drag an end point, an end arrow, the up arrow, the down arrow | It turns or stretches; gets longer; its top and its bottom move. The cells are divided again | yes | |
| 10.6 | Pull one end away from the shared corner, then back | Each gets a post of its own, then one again | yes | |
| 10.7 | Styles: cell width, storey height, sizes of mullions and transoms, glass, which runs through, caps | The walls change at once | yes | |
| 10.8 | Style "Glass with spandrels" | A closed band at the storey | no | |
| 10.9 | Shared round. Plan: posts and glass, cut. Section: transoms and glass, cut | As said | part | |

Not built yet: from surfaces, curved or leaning ones, doors and windows in a cell, extend.

## 11. Space

First draw four walls with corners at `0,0`, `5000,0`, `5000,4000` and `0,4000`. Tab Documentation, button Space.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 11.1 | Click Space. Move into the room, click, Enter | The room fills before you click. Area 17.39 m², perimeter 16.8 m | yes | |
| 11.2 | Click Space in a room with a gap in its walls | An area of 0 or a message. Never a wrong outline | yes | |
| 11.3 | Hold Space: Space from curves, then Space from surfaces | A space for each closed curve and level surface | yes | |
| 11.4 | Change Name, Area type, Height, Elevation, Link to level | The label shows the name. Volume follows the height | no | |
| 11.5 | Move a wall, then Tools, Update spaces | The space changes only after the update | no | |
| 11.6 | Drag the point of the room into another room, then the label | It fills the other room; only the label moves | yes | |
| 11.7 | Draw a box across the room. Set spatial element on it; then Unset | After an update the space ends at the box; then no longer | no | |
| 11.8 | Set outline of space: a point, FromCurve, FromSurface | The space gets that outline and keeps its name | no | |
| 11.9 | Styles: hatch, scale, turn, colour, outline, border and hatch at the label, text, text height | The space changes at once | yes | |
| 11.10 | Shared round. Plan: fill and label. Section: what VisualARQ shows; note the difference | As said | part | |

Not built yet: parameters of your own, choosing which layers of a wall count.

## 12. Tag

First place a door and a window, and type `D1` and `W1` as their Tag. Tab Documentation, button Tag.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 12.1 | Click Tag, click both, Enter | A tag shows beside each as you click it: D1 and W1 | yes | |
| 12.2 | Hold Tag, click Tag at a point: an object, a place; then Enter | The tag is where you clicked | yes | |
| 12.3 | Tag an object whose Tag is empty | A message that the tag has nothing to show | no | |
| 12.4 | Move the door, then change its Tag | The tag goes along, and shows the new text | no | |
| 12.5 | Set Fixed position to Yes and move the door | The tag stays in its place | no | |
| 12.6 | Change Orientation (Horizontal, Vertical, Aligned with object), Text, Style | As named | no | |
| 12.7 | With Fixed position No, drag the tag itself, then move the object | It has no control points. It keeps its new distance from the object | yes | |
| 12.8 | Delete the door, undo | The tag goes and comes back with it | no | |
| 12.9 | Styles: text, text height, each frame | None, rounded, rectangle, hexagon, and a block; at once | yes | |
| 12.10 | Shared round. Plan: shown. Section and section drawing: not shown | As said | part | |
| 12.11 | Styles: pick a font from the list, then Alignment left, centre, right, with a two-line text such as `D1\nA long second line` | The letters are in that font. The lines lie at their left ends, their middles or their right ends | yes | |
| 12.12 | Draw a rectangle with a hatch around a text in a block (base point at its middle). In Styles choose Frame `Block` and the block | The tag is framed by the block at the size it was drawn. Solids in the block are left out. A block with text shows the text | yes | |
| 12.13 | Edit the block (make it wider), then look at the tag. Then delete the block | The tag follows the block at once. With the block gone, the tag has no frame and keeps its text | yes | |
| 12.14 | Select a few doors, then click Tag | They are tagged at once, without Enter | yes | |
| 12.15 | Type `%<colour>%` as the text of a tag or a column | It is refused with a reason, as every code that is not a value | no | |

Not built yet: the Rhino annotation style of a tag, parameters of your own.

## 13. Table

First have three doors with tags and a space. Tab Documentation, button Tables.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 13.1 | Click Tables, click `New` | A panel with a table that lists every door | yes | |
| 13.2 | Click a row, then double-click it | The door is selected; the view zooms to it | yes | |
| 13.3 | Click the head of a column twice | Sorted up, then down | yes | |
| 13.4 | Type another tag in a row, then in a value that is worked out | The door changes; the second is refused with a reason | yes | |
| 13.5 | Add a door, delete one | The table in the panel follows by itself | no | |
| 13.6 | Turn Dynamic off. Use `Add selected` and `Take out selected` | Only the doors that you chose | yes | |
| 13.7 | `Filters`, by level, style and layer | What is filtered out leaves the list | yes | |
| 13.8 | `Put in model`, click a corner; the same on a layout | The table follows the cursor. On paper its text is 2.5 mm high | yes | |
| 13.9 | Hold Tables, click Table: change Style, Scale and Objects, then place it | A new table as chosen | yes | |
| 13.10 | Change a door, then Tools, hold, Update tables | The placed table changes only now | yes | |
| 13.11 | `Export` to CSV and to Excel, with and without units, point and comma | Both files open in Excel with the same values | no | |
| 13.12 | Styles: add, remove and move columns, totals, groups | The tables follow | yes | |
| 13.13 | S1, S4, S5 and S8 of the shared round, with the placed table | As said | no | |
| 13.14 | Select a placed table. In its properties open the page Table: change Name, Description, Style, Dynamic | The drawing and the panel follow at once. One undo takes the change back. Dynamic off keeps the doors it lists now | yes | |
| 13.15 | Click Table: in the window choose the style, Dynamic off (then select doors), a Name and a Description, then a corner | A table as chosen. The next table starts with the same style, scale and Dynamic | yes | |
| 13.16 | Filters: untick a level or style, press `Apply`, then `Cancel` | Apply shows the result with the window open. A tick means shown. Cancel puts back the filters from before | yes | |
| 13.17 | Styles: choose what a column shows from the list; sort with `Add`, `Up`, `Down`; tick the columns that share a row | The table follows. Without a quantity column the window asks whether to add one | yes | |
| 13.18 | Right-click a row | Insert table, export, add and remove objects (off for a dynamic table), zoom, select, unselect, clear the selection, edit the table style at that style | yes | |
| 13.19 | Double-click an empty place in the rows | The selection is cleared | yes | |
| 13.20 | Table styles, `New` | Four steps with Back and Next: name, kinds of objects (boxes), columns (title and what it shows), quantity with the columns that share a row. The preview line shows the header. Cancel changes nothing | yes | |
| 13.21 | Table styles, `Steps…` on a style | The same steps with what the style has. Finish changes the style | yes | |
| 13.22 | In the style window tick `Border` of a column with a total, then Update tables | A heavier border around the cell with that total | yes | |
| 13.23 | Table styles, choose a `Font`, then Update tables | The letters of the table take that font | yes | |
| 13.24 | Table styles, type `door/Style name: height` in the Others cell of a column, then Update tables | Doors of that style show their height there, other doors show what the column says | yes | |
| 13.25 | Table styles, select a column and use Add under "Value of the selected column", then choose a type, a style and a value | The line shows in the list; Update tables shows that value for objects of that style | yes | |
| 13.26 | Guide styles, choose a Font, then Update | The labels of the guides take that font | yes | |

Not built yet: values per style in the column list, the page of the style with the text and dimension styles of Rhino.

## 14. Guide

Tab Documentation, button Guide.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 14.1 | Click Guide. Click a start and an end; a second one; Enter | Lines with labels that count on | yes | |
| 14.2 | Type the option `Label`, then `A`; draw two | A and B | no | |
| 14.3 | Hold Guide, click Guide grid: a corner, Rows 3, Columns 4, then the other corner | The grid follows the cursor. Seven guides: A to C and 1 to 4 | yes | |
| 14.4 | Draw a polyline of two parts, an arc and a circle. Guide from curves, type `A` for the first label | Three guides, one for each curve, A, B and C, along the shape of each. A circle has one label. A curve that is not flat is skipped with a message | yes | |
| 14.5 | Change Name (which is the label), Enabled, Text direction, Text place, Elevation, Top and Bottom elevation | As named | no | |
| 14.6 | Draw a wall, a column and a slab edge on guides. Move one guide | What lies on it goes along or stretches. One undo takes all back | yes | |
| 14.7 | Set Enabled to No and move it | It moves alone | no | |
| 14.8 | Select the wall, page Constraints in its properties, untick `Link to guides`. Move the guide | The wall stays. Link to levels is on this page too, and not on the page of the wall | yes | |
| 14.9 | Drag an end of a guide; then copy a guide | It turns alone: what lies on it stays. The copy takes the next label and moves nothing. A curved guide has no handles at its ends | yes | |
| 14.10 | Styles: shown nowhere, on every level, on the current plane; label shape; kinds it holds | At once. A kind that is off is no longer moved | yes | |
| 14.11 | Shared round. Plan: lines and labels. Front view: only guides that run away from you, as upright lines. A curved guide does not show there | As said | part | |
| 14.12 | Put a column on an arc guide and another beside it. Move the guide | The column on it goes along; the other stays. One undo takes all back | yes | |
| 14.13 | In Guide styles set the snap radius to 5 mm. Put a column 4 mm from a guide, then move the guide | The column goes along | yes | |

Not built yet: nothing that the description names for guides, but their own fonts and colours.

## 15. Section lines and drawings

Tab Documentation, buttons Section line, Plan drawing and Section drawing. Right-click a button for its styles.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 15.1 | Click Section line. In the window choose a style. Click three or four points, then Enter, then the side and the depth | A line with a jog at each inner point. The arrows and texts look as the style says | yes | |
| 15.2 | Select the line. Click Add jog and click a point on the line; Enter. Then Remove jog and click near a jog | A jog more, then one less. Each click is its own undo step | yes | |
| 15.3 | Drag a jog point, then the text at either end | The line follows; the text stays where it was dragged | yes | |
| 15.4 | Right-click Section line. New style, a colour, a line type, an arrow, a text height. Close with OK | A new style in the list. A line drawn with it has these looks | yes | |
| 15.5 | Select a line and change Style in its properties | The line takes the looks of that style. Undo returns it | yes | |
| 15.6 | Delete a style that is used, or the first one | It stays, and a message says why | no | |
| 15.7 | Click Plan drawing, choose the option Points, click four or more points, then Enter, then a place | A drawing of the area inside the edge only. The edge is a polygon | yes | |
| 15.8 | Plan drawing, option Plan type = Ceiling, Scale 2 | The drawing looks up and is twice as large | yes | |
| 15.9 | Plan drawing, option From curve, pick a closed curve | The drawing follows the curve | yes | |
| 15.10 | Right-click Plan drawing and Section drawing. New style: change colour of what is seen, print width of what is cut | New drawings made with the style show it. Old ones do not change before Update drawings | yes | |
| 15.11 | In the properties of a drawing change Style, Scale, Plan type, Update by itself | The drawing is made again. With Update by itself on, moving a wall makes it again once the command ends | yes | |
| 15.12 | Delete a section line that has two drawings | The drawings go too, the command line says "2 drawings", one Undo brings all three back | no | |
| 15.13 | Section drawing of a line with jogs, and a live section of it (Sections panel, Live) | Pieces side by side; in the live section each piece cuts along itself | yes | |
| 15.14 | Right-click Section line, a style with arrow Block and the name of a block of the file | The block stands at both ends; without the block a triangle | yes | |
| 15.15 | Sections panel: select a line, Add jog, click, Enter; Remove jog | Jogs come and go. The right-click menu of an object cannot be added to by a plug-in | yes | |

Not built yet: a block arrow does not follow its block when the block is changed later.
## 16. Furniture, element and annotation

Tab Objects, buttons Furniture and Element; tab Documentation, button Annotation. Make a block first in a new file: a box 500 x 500 x 900 mm with its base point at one corner, named `Chair`, and a rectangle of 500 x 500 mm named `Chair plan`.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 16.1 | Click Furniture in a file without styles | A list of the blocks of the file. After you choose `Chair`, a style `Chair` with the size of the block, and then the chair follows the cursor | yes | |
| 16.2 | Click a point, then a direction | The chair stands there, turned to the direction. One undo takes it away, and the style stays | yes | |
| 16.3 | Change Alignment to Centre, then Upper right; Vertical alignment to Middle | The chair moves so that this place of its outline lies on the point | no | |
| 16.4 | Change Scale, Rotation, Name, Description, Tag | As named; the tag shows the name | no | |
| 16.5 | Select it. Look for a control point; drag it | One point at its place. The chair follows and stays upright. One undo | yes | |
| 16.6 | Draw a level above, change Elevation of Floor 1 in Levels with `Link to level` on, then off, in the chair's properties | The chair goes along when it is on, and stays when it is off | yes | |
| 16.7 | Styles window: set the block for plans to `Chair plan`. Look at the Top view, then the Front view and the perspective | Top: the rectangle, not the box. Every other view: the box | yes | |
| 16.8 | Make a live section through the chair, and a plan drawing and a section drawing of the room | Section: the box. Plan drawing: the rectangle. Section drawing: the box | yes | |
| 16.9 | Rename the block `Chair` in Rhino's block manager, or delete it, then look at the chair | A box of lines in its place, never nothing | no | |
| 16.10 | Import a file as a block in the styles window | A style with the size of what was imported | yes | |
| 16.11 | Click Element and do 15.1 to 15.4 | Same, on the layer `Elements`, with its own styles | yes | |
| 16.12 | Click Annotation, choose a 2D block | It shows in every view, also in the live section, and is in no section drawing | yes | |
| 16.13 | Column styles window: set a block for the model, place a column | The block stands at the point of the column, unstretched. Delete the block from the file: the ordinary column shows, and Rhino's command line says so once | yes | |
| 16.14 | The same for a window in a wall | The wall keeps its hole. After the block is gone the ordinary window shows | yes | |
| 16.15 | Select kind: Furniture, Elements, Annotations | Only those objects are selected | no | |
## Export to DWG

Make a model with a wall, a door and a slab, and two layouts: one with a plan detail at 1:50 and a title, one with a section detail. Open the files in AutoCAD, or in a viewer, or in Rhino with Import.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| E1 | Tab Tools, click Export to DWG. Then the same from the menu `Curva Lite` | The window opens both times | yes | |
| E2 | Untick one layout, press Browse, choose a folder, choose AutoCAD 2007, press OK | One file for the ticked layout, with the name of the layout. The command line says how many files were written | yes | |
| E3 | Do it again into the same folder | One question for all files that are there; No keeps them, Yes writes them again | yes | |
| E4 | Open the file: the sheet, then the detail | The sheet is drawn at the size of the page with a frame for the page and for each detail. Beside it lie the flat lines of the detail at true size (measure a wall: its real length). Walls are hatched where they are cut. VisualARQ puts the sheet on paper space with a viewport: note what the file of VisualARQ looks like | no | |
| E5 | Set a floor plan cut on the detail (a view of a level) and export | The cut walls have an outline and a hatch; doors have their swing; what lies above the cut is dashed | no | |
| E6 | Make a perspective detail and export | Its lines are there, without a scale | no | |
| E7 | Export a big model and press Esc while it works | It stops. Files that were done stay; there is no file with `.part` in its name | yes | |
| E8 | Type `-ExportToDWG`: Replace, Version, LightweightPolylines, FullLayerPath, Colour; then the layouts or All; then the folder | The options of the file change as named | no | |
| E9 | Press Esc in another program while an export runs | The export goes on | yes | |
## Own fields

First draw two walls of the same style, and a door in one of them. Tab Tools, button Fields.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| F1 | Click Fields. Add: name `Fire rating`, type Text, objects: wall. Add `Price`, type Currency, no limits | Both are in the list. `Fire rating` is not offered for the door | yes | |
| F2 | Add a field `fire rating` | A message that the name is taken. Capitals do not count | yes | |
| F3 | In the list choose kind `door` in the first filter, then a layer in the second | Only the fields that doors, and objects on that layer, have | yes | |
| F4 | Type a value in the column Value of `Price` | It is the starting value of every object | yes | |
| F5 | Document Properties, page Curva Lite fields | The same list, with the same buttons | yes | |
| F6 | Wall styles, tab Fields: the file's fields for walls are there. Add a field `Finish` and a value, and give `Fire rating` the value `EI30` | Both walls show the style's values in Properties, page Fields | yes | |
| F7 | Select one wall. Properties, page Fields: type `EI60` | Only this wall changes. The other keeps `EI30` | yes | |
| F8 | Empty that box | The style's value comes back | yes | |
| F9 | Select both walls: different values | The box is empty and says "varies". Typing changes both | yes | |
| F10 | Tag a wall with the text `%<element.parameters["Fire rating"]>%`, then change the value | The tag shows the value and follows at once | yes | |
| F11 | The same with `%<element.style.parameters["Fire rating"]>%`; in a space label with `%<parameters["Finish"]>%` | The value of the style; the label of the space | yes | |
| F12 | Make a table of walls. In Value of the selected column choose `Field: Fire rating`. Type a value in a row | The cells show the values. Typing makes it the object's own value | yes | |
| F13 | Remove `Fire rating` in Fields | The question says how many objects have a value. One undo brings the field and its values back | yes | |
| F14 | Copy the wall into a file that has `Price` as a Text field, then paste | The wall is there; the command line says that the value of `Price` was left out | yes | |
| F15 | Type `-Fields` and use List, Add, Remove, Value, ObjectValue | Each does what its name says on the command line, with no window | no | |
| F16 | Menu Curva Lite, Properties, Fields | The same window as the button | yes | |
| F17 | In the Fields window, make a field "Finish" for spaces only, limited to layer Fire, value Oak. Draw a room and a label text `%<parameters["Finish"]>%` in its style. Move the room to layer Fire (ChangeLayer: not tried; a test run that did it lost the space from the model, which is to be looked at) | The label shows nothing, then Oak | yes | |
| F18 | The same with a wall and a tag text `%<element.parameters["Finish"]>%` for a field of walls | The tag follows the layer of the wall | yes | |
| F19 | Draw a plain Rhino line. Select it. Properties, page Fields. Type a value, then Undo | The fields of the file show; the value comes and goes with undo | yes | |
| F20 | Give a style a value of a field of the file, and a wall an own value. Remove the field in the Fields window | The question says how many objects and styles lose a value. After yes, no object or style shows it. One Undo brings all back | yes | |
| F21 | Open a second file. Copy a wall with a value of a field "Supplier" from the first and paste it in the second (no field there) | The field "Supplier" is made in the second file, a message says so, the wall shows the value. One Undo takes both away | yes | |
| F22 | In the second file make "Supplier" a yes or no field first, then paste the same wall | A message says the value was left out because the kinds differ | yes | |

Not built yet: fields in IFC, fields of Grasshopper styles, fields of plain Rhino objects in tags and tables, fields of styles carried in a paste.

## 17. Clashes

First have two walls that cross each other in plan, and a third wall 300 mm from the first. Tab Tools, button Clashes
(left click) and Clash tests (right click on the same button, or the menu Curva Lite > Clashes).

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 17.1 | Click Clashes. Click `New clash test` | A test named "Clash test 1", paused, with hard clash on at tolerance 0 and soft clash off | yes | |
| 17.2 | Click Play | The test runs; the list shows the crossing walls as a hard clash with a volume; the wall at 300 mm as no clash until soft clash is on | yes | |
| 17.3 | In the Clash tests window turn on soft clash, clearance 500 mm, then Play again | The wall at 300 mm now appears as a soft clash with its distance | yes | |
| 17.4 | Click a clash in the list | Its two objects turn blue and the overlap red, and nothing else is drawn | yes | |
| 17.5 | Click beside the model | The colours go away | yes | |
| 17.6 | Show the clash, then close the Clashes panel | The colours are gone when the panel closes | yes | |
| 17.7 | Right-click a clash row | A menu: select objects, zoom to the clashing objects, show the issue, show and zoom, zoom to set A, zoom to set B. Each works on the row under the cursor | yes | |
| 17.8 | Click the head of a column twice | Sorted up, then down | yes | |
| 17.9 | Move one wall; then delete it | The list follows the move. After the delete the clash is gone and any colours are cleared | yes | |
| 17.10 | In the filter of set A choose the level of the walls, then Play | Only the objects of that level are checked. The filter shows the level's name, not an id | yes | |
| 17.11 | Type `_-ClashTests`, then `New`, a name, `Yes`, `0.01`, `No`, Enter for the rest, then `List` | The new test is listed as paused with its clash count | no | |
| 17.12 | Export a test as CSV, then as XML | Each file has one line per clash, with its kind, volume or distance, and the two objects | yes | |
| 17.13 | Save, close, open the file | The tests are there, paused as they were saved | yes | |
| 17.14 | Undo the new test; redo it | The test goes away, then comes back | no | |

Once with a plain Rhino solid beside a Curva Lite wall (15.2 with a solid from Rhino's own Box): it is checked like a wall.
## 18. Opening elevation

First a wall with two equal doors and a window. Tab Documentation, button Opening Elevation (right click: its styles).

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 18.1 | Select the three, click Opening Elevation, click two points | A drawing for each kind of opening, side by side along the line, with sizes, how each leaf opens, and a tag that also shows in plan | yes | |
| 18.2 | Right click the button | The window Opening elevation styles: Standard and Large text | yes | |
| 18.3 | Make a style: text height, colour and print width for the outside, inside, sign and size lines. OK | The drawings of that style, after Update drawings, have those letters, colours and widths | yes | |
| 18.4 | Double-click a drawing; then Shift or Ctrl with a double-click | Its properties, where Style can be chosen; with Shift or Ctrl its style window | yes | |
| 18.5 | Delete the style a drawing has | The drawing is drawn with the first style | no | |
| 18.6 | Menu Curva Lite > Opening elevation | Opening Elevation and Opening Elevation Styles | yes | |
## 19. Edit tools

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 19.1 | Select a wall with a door, run `FlipDirection` | The wall stays, its layers change sides, the door keeps its place and way of opening | no | |
| 19.2 | Run `SplitObjects` on a wall with a door, option `Point`, click 2 points | Parts keep name and style; the door goes with the part that has its middle | yes | |
| 19.3 | `SplitObjects` on a wall and a slab with a curve across both, in plan | Both divide where the curve seems to cross | yes | |
| 19.4 | `WallSetPath`, pick a wall, then a straight curve | The wall takes the place of the curve; the curve stays; doors stay beside it | no | |
| 19.5 | `FilletObjects` radius 0 on two walls, clicking near the ends | They meet in a corner. A radius above 0 says it waits on OPO | yes | |
| 19.6 | Draw a slab above a wall, `WallExtend`, Enter (Top), pick the slab. Then raise the slab | The wall reaches its underside and follows it | no | |
| 19.7 | Select the extended wall | A small arrow points down at the middle of its top. Drag it: the wall lets go | yes | |
| 19.8 | `WallUnextend`, pick the wall, `All` | The wall gets its own height back | no | |
| 19.9 | Same with `ColumnExtend` and `CurtainWallExtend` | As for walls. A beam is refused | no | |

| 19.10 | `WallExtend` to a plain flat Rhino surface, then move the surface | The wall follows it. Delete it: the wall has its own height | no | |
| 19.11 | Same with the underside of a Rhino box, and a sloping surface | The box works. The sloping surface says that it waits | no | |
| 19.12 | Select two walls, F10, Shift-click an end point of each, drag one | Both move by the same distance, in one undo step | yes | |
| 19.13 | Select a wall, `More…` in Properties | A menu with Delete, Duplicate, Isolate, Hide, Lock, Control points, Flip direction, Select similar, Style properties, Properties. Each does what it says | yes | |
| 19.14 | Type 0.3 in the box of one layer in Properties of a layered wall | Only that wall gets thicker. Empty the box: the style's thickness is back | no | |
| 19.15 | `FilletObjects`, Join Yes, on two walls on one line that touch | One wall, doors go along. At a corner they meet but stay two, with a message | no | |
| 19.16 | `SplitObjects` a slab with a bent polyline, then with an arc | The polyline cuts along its whole length, the arc is refused with the reason | no | |

Not built yet: a step at the edge of a slab, curved paths, fillet with a radius, one object around a corner, sloping reaches.

## 20. Styles between files, templates and units

Two new Rhino files, A and B, in metres. In A make a wall style `Brick 200` with one layer of 200 mm and, on its Attributes tab, the layer
`Imported::Brick` and a render material `Imported brick` for the layer.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 20.1 | In A open `WallStyles`, press Export…, choose a name | A file `.json` is written and the window says nothing is wrong. The command line shows nothing else | yes | |
| 20.2 | In B open `WallStyles`, press Import…, pick the file, leave every box ticked, OK | The window shows `Brick 200` in its list. After OK the layer `Imported::Brick` and the material are in B, with A's colours | yes | |
| 20.3 | Undo once | `Brick 200` is gone, and so are the layer and the material | yes | |
| 20.4 | Redo; then import the same file again | Nothing is added again. The message says they were in the model already | yes | |
| 20.5 | In B change `Brick 200` to 250 mm; import the file again | A style `Brick 200 2` with 200 mm comes. `Brick 200` keeps 250 mm | yes | |
| 20.6 | Type `_StylesExport` | A window with a box for each kind and each style. Untick all but one style, OK, choose a name: the file has only that style | yes | |
| 20.7 | Type `_StylesImport`, pick the file of 16.6 | The window lists only what the file has | yes | |
| 20.8 | Type `_-StylesExport`, Enter for all kinds, then a file name | No window. The file is written and the line says which kinds | no | |
| 20.9 | Type `_-StylesImport`, the file, `Wall`, `Brick 200` | No window. The style is taken, or the line says it is there already | no | |
| 20.10 | Import a Rhino file (`.3dm`) of the owner that has styles | Its styles are taken, as from a file of ours. A Rhino file without Curva Lite styles says so | yes | |
| 20.11 | Open the exported file in a text editor, change `version` to 99, import it | "This file of styles was made by a newer version of Curva Lite…", and nothing changes | no | |
| 20.12 | Cut the file in half and import it | "This is not a file of Curva Lite styles…", and nothing changes | no | |
| 20.13 | Type `_StylesTemplate` | A window to save: the name shown is the template folder of Rhino with `Curva Lite.3dm`. Cancel: no file is written | yes | |
| 20.14 | Type `_-StylesTemplate`, a name in your documents folder | The file is written. Rhino's template folder has nothing new | no | |
| 20.15 | Start Rhino with Curva Lite for the first time on a PC (or restart it) | Nothing is written into Rhino's template folder by Curva Lite | no | |
| 20.16 | New file from that template (File > New) | Millimetres, tolerance 1 mm, the same styles of every kind. Changing a style does not change the template file | yes | |
| 20.17 | In a file in metres choose Document Properties > Units > Millimetres (scale the model) | Curva Lite asks once whether to scale the styles. Yes: the wall style is still 300 mm thick | yes | |
| 20.18 | The same with a file in metres, Centimetres, without scaling, and answer No | The styles keep their numbers: the wall style is 0.3 mm… of the new unit, as the numbers say. A style that cannot have that size is refused with a message and keeps its real size | yes | |
| 20.19 | Change the unit with a script (`-DocumentProperties`) | The command line says the styles keep their real sizes. `_-StylesScale 1000` then gives the other choice, in one undo step | no | |

## Levels

Not tried by hand yet (branch `agents/levels`, docs/behaviour 36, docs/parity 05). Level marks in views are built elsewhere.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| L1 | Press New level in Levels | The list has columns Top offset and Bottom offset. The new level has -0.35 and -0.05 (unit of the file). Type -0.5 in the top offset, undo: -0.35 is back | yes | |
| L2 | Select the building, press Add levels. Put 3 in the number and 3 in the start elevation, OK | The list in the window changes while you type. One undo takes all three levels away. Start elevation 0 shows the first elevation in red. Down counts the names down | yes | |
| L3 | In Add levels type `x` in the number | The window says why, and OK does nothing | yes | |
| L4 | Select a level, press Duplicate. Then a building | The copy is `... - Copy 01` at the same elevation. A building copy has its levels. One undo each | yes | |
| L5 | Select a level, press Sub-level, then delete the level | A row set in further, 1 m above the level, no offsets. The sub-level leaves with its level | yes | |
| L6 | Select a building, press Boundary: Rectangle with two corners, FromCurve with a closed convex polyline of 3 to 8 sides, None, Extract | Each does as named. A curve with a dent is refused with a message | yes | |
| L7 | Two buildings with boundaries and boxes inside and outside. Select one, press Isolate building, then Show building, then Hide outside | Isolate building shows only its boxes. Show building shows its levels again. Hide outside hides what is in no boundary | yes | |
| L8 | Right-click a building, then a level | Building: Show all, Show building, Add level, Add levels, Duplicate, Isolate building, Delete. Level: Show all, Isolate, Add sub-level, Duplicate, Delete | yes | |
| L9 | Type `-Levels` | It lists the levels and asks what to do (AddBuilding, AddLevel, AddLevels with every option of the window, AddSubLevel, Duplicate, Change, Delete, Boundary, ShowBuilding, IsolateBuilding, Isolate, ShowAll, Environment). Names are `Level` or `Building/Level` | no | |
| L10 | Look at the Documentation tab and the menu | The button Building boundary is after Levels in both | yes | |
| L11 | Make a new level, turn Linked off, change its elevation | Walls on that level stay. A new level has Linked on | yes | |
| L12 | Select three levels with Ctrl, click the visible switch of one. Then Linked, then Delete | All three change together. Each is one undo step | yes | |
| L13 | Press From zero off, then on again | At the start it is on and the list shows elevations from zero in the model. Off shows them from the building. Nothing moves, and a typed elevation is read as shown. The choice is still there after saving and opening | yes | |
## Openings

Not tried by hand yet (branch `agents/openings`, docs/behaviour 02, 29, 31, 38, docs/parity 04).

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| O1 | Draw a wall and an opening. Select the opening and look at Properties | The last two rows are Area and Volume, as text you cannot type. A 900 x 2100 mm opening in a 300 mm wall: 1.89 m² and 0.567 m³. With a cut depth of 100 mm the volume is a third of that | yes | |
| O2 | Press Door set position (menu Door, or the Location button in Properties). Click another place along the wall. Do the same with a window and an opening | Each slides to the place, into the wall nearest the click. One undo step each | yes | |
| O3 | Open Opening styles. Right-click the list: New, Duplicate, Rename, Delete. Add a size, name it, type its width and height | Each does as named, and a style that has openings cannot be deleted. The last size cannot be deleted | yes | |
| O4 | In Opening styles choose the shape Circle, then Pointed arch, Round arch, Quarter arc, Rectangle. Then place an opening | The hole in the wall has that outline at the size of the opening. Own shape is shown for a shape taken from a curve | yes | |
| O4b | Place an opening of shape Circle with its bottom on the floor, then undo and redo | The hole is round and nothing flickers. Known: with the bottom exactly on the floor the wall keeps its old block and Rhino says it could not build one (tests ignore this case) | yes | |
| O5 | In Properties choose a named size in Profile of an opening, then type a width | The size gives width and height. A typed width makes the profile Other | yes | |
| O6 | Select all openings with the button Select openings. Then select one and press Select same style | Only openings, and only those of that style | yes | |
| O7 | Select an opening, press Add solids with a box, then Subtract, then Extract | Each is one undo step; the opening stays an opening | yes | |
| O8 | Make a window at 1.8 m high above the cut in a floor plan with the cut on. In Properties set Plan visibility to Projection with overhead | The window shows dashed above the cut. With Projection it does not show | yes | |
| O9 | Draw a slab of 10 x 10 m. In Opening styles set Goes into slabs to Yes for Standard. Draw an opening with a click in the slab and a second click for its direction | The opening lies flat. The slab has a hole of the size of the opening, in plan, section and 3D. With Goes into slabs at No (as it starts) the opening stands free and the slab is whole | yes | |
| O10 | Draw a closed level curve on the slab and use Opening, FromCurves | One opening that lies where the curve is, with its shape, cutting the slab | yes | |
| O11 | Move, rotate, copy and delete the slab. Move the opening off the slab. Delete the opening | The opening goes with the slab, the hole stays in it. Off the slab the opening is free and the slab is whole. Deleting the opening gives the slab back as it was | yes | |
| O12 | Change the elevation of the slab in Properties | The opening follows it | no | |
| O13 | In the window styles, choose One leaf, press Add size, name it Wide and give it 1.8 x 1 m; then place a window and choose Profile Wide in Properties | The window is 1.8 x 1 m; typing another width changes Profile to Other | no | |
| O14 | Draw an opening with a circle style that stands on the floor, then one that reaches the top of the wall, then one that reaches the end of the wall | The wall is cut in each case, with no message that it could not be made | no | |
| O15 | Switch roofs on in the style of the opening, draw a hip roof, then draw a closed curve on its slope and use Opening, FromCurves | The roof is cut where the curve is, only on that slope; the opening is drawn in the slope | no | |
| O16 | Move, copy, mirror and delete the roof together with the opening | The opening goes with the roof and the hole stays; with the roof deleted, the opening is deleted; Undo brings both back | no | |
| O17 | Make a window from the same curve, and a click on the slope with Door | The window and the door lie in the slope, tilted, and cut the roof | no | |
| O18 | Switch slabs on in the door and window styles, draw a floor slab, then click a door and a window on it | Each lies flat in the slab and cuts it | no | |
| O19 | Click a window on the ridge of a roof, then an opening over another opening | The window is refused with a reason; the two openings make one hole | no | |
| O20 | Draw a closed rectangle and a closed L with equal arms, then Roof, FromCurves | A roof on the rectangle and a hip roof with a valley on the L; the curves stay; another shape is refused with a reason | no | |

## 20. Own profiles and the right-click menu of style windows
## 21. Own profiles and the right-click menu of style windows

Draw an L-shaped closed curve in the Top view, 0.3 m wide, 0.4 m deep and 0.1 m thick. A wall with a window in it.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| 21.1 | Select the curve, `ProfileFromCurve`, type `L` | A message that the profile is made and that doors, windows and railing parts cannot use it. One undo step | yes | |
| 21.2 | The same again with `L` | It asks whether to replace the profile | no | |
| 21.3 | `ColumnStyles`, choose Own profile `L` | The width and depth become 0.3 and 0.4. The picture shows an L | yes | |
| 21.4 | Place a column of that style; then a beam of a beam style with `L` | An L-shaped column and an L-shaped beam, with the volume of 0.06 m2 times the length | yes | |
| 21.5 | `Profiles`: rename `L` to `Ell` | The styles and columns that used it follow | yes | |
| 21.6 | `Profiles`: delete `Ell` while a style uses it | Refused with a message. Free ones can be deleted | yes | |
| 21.7 | Export column styles, import them in a new file | The profile comes along and the columns look the same | yes | |
| 21.8 | `DoorStyles` and `OpeningStyles`: choose a block for the model and one for plans; place a door | The door shows as the block, the hole stays in the wall; plans show the plan block; delete the block: the plain door comes back | yes | |
| 21.9 | Select the window, `OpeningArray`, and follow its prompts | Copies in the wall, one undo step | yes | |
| 21.10 | Right click the list of any styles window (walls, doors, windows, slabs, columns, tags, tables and so on) | A menu with New, Duplicate, Rename and Delete that do what the buttons do | yes | |
| 21.11 | Select a door, then Location… > Pick position, and click a point on another wall | The door moves there, keeps its size and cuts that wall. One undo step. The same for a window and an opening | no | |
| 21.12 | `DoorStyles`, Hinged: choose Handle height from Top of the leaf, height 100 mm, Plate Round | The handle is 100 mm from the top of the leaf, on a round plate | yes | |
| 21.13 | `DoorStyles`, Hinged: switch on Leaf opens the other way | The leaf and its swing are on the other side of the wall | yes | |
| 21.14 | Select a door, set Aperture to 50% | The leaf stands open at a right angle in 3D, with its handle. At 0% it is shut again. The volume and area show in the properties | yes | |
| 21.15 | `DoorStyles`, Hinged: set Leaf in the frame to Centre, then Exterior | The leaf and its handle stand in the middle of the frame, then on the other side of it, the mirror image of how it started | yes | |
| 21.16 | `WindowStyles`, One leaf: set Leaves in the frame to Centre; switch off Glass; switch off Frame of the glass | The sash moves to the middle of the frame; the glass goes; then the edge of the leaf goes | yes | |
| 21.17 | Select a door in a wall, set Alignment to Exterior and Cut depth to 100 mm; then 0 | The hole goes only 100 mm into the wall from the exterior face and the leaf stands where it did; at 0 no hole is cut | yes | |
| 21.18 | Select a window, set Aperture to 30% | The panel says the aperture is not shown yet; nothing else changes | no | |
| 21.19 | `DoorStyles`, Hinged: switch off Frame; answer No, then Yes; switch it on again | No changes nothing; Yes takes the frame away and the stop and the leaf stay; switching it on brings it back without a question | yes | |
| 21.20 | `WindowStyles`: switch on Frame depth follows the wall, in a wall of 300 mm | The frame is as deep as the wall; switched off it is 100 mm again | yes | |
| 21.21 | `DoorStyles`, Attributes: give the stop a colour of its own | Only the stop takes it | yes | |

## All together

With one small house from the objects above, ten minutes.

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| Z1 | Raise the elevation of Floor 1 in Levels | Everything linked to it goes along, and nothing else | yes | |
| Z2 | Select everything, copy it 20 m to the side | The copy is whole: holes, corners, tags. Changing it leaves the first alone | no | |
| Z3 | Undo until the model is empty, then redo to the end | The house comes back as it was, without an error | no | |
| Z4 | Run every entry of the menu `Curva Lite` once, and Esc | Each starts the command of its name | yes | |

## Grasshopper styles (columns)

Needs Grasshopper and a small `.gh` file: a number slider `Width`, a number slider `Height`, a Center Box from them, a Brep output `Box` and a number output `Volume` (Volume of the box).

| # | Do this | You should see | Mouse | Result |
|---|---|---|---|---|
| G1 | `ColumnStyles`, press New, choose Grasshopper style, Browse to the file | A picture of the box appears as soon as the file is read. Next works | yes | |
| G2 | Step 2: no name, press Next; then a name that exists | A message each time. A name that is free goes on | yes | |
| G3 | Step 3: untick Preview, press Next | "Tick at least one piece for Preview." | yes | |
| G4 | Step 4: set Height to Object and Volume to Object, Finish, OK | The style is at the end of the list. The list says it is made from the file | yes | |
| G5 | Place columns of the style | Boxes of the file's size, with no question (you made the style) | yes | |
| G6 | Select one: page Column, part Grasshopper | Height is an editable value, Volume is read only. Change Height: only that column changes, one undo step | yes | |
| G7 | Edit the style (Edit button), change Width to Style and its value | All columns change. Cancel changes nothing | yes | |
| G8 | Save, open the file on a PC without Grasshopper, or without Curva Lite | The columns are there with their shapes | no | |
| G9 | Open the file from somebody else (new Rhino), change a value of a column | One question that says scripts run on this PC. No keeps the shape. Nothing was asked or run when the file opened | yes | |
| G10 | Break the file (rename its slider so a component fails) or press Esc during a long run | A message; the column keeps its last shape | yes | |
| G11 | `-GrasshopperStyle` | Asks for file, name, then options for each parameter. Enter makes the style | no | |

**G12 Beams.** Make a beam style from a .gh file that has an input called Length (button Beam Grasshopper style). Draw two beams of the same length and one longer one. They take the length from the line; the first two share one run.
**G13 Value list.** Use a file with a value list. The properties of a column show a drop-down; choosing an item redraws only that column.
**G14 Style window.** Make an input Editable by Style, then open the column styles: the input shows below the style. Changing it redraws all columns of the style. Right click the list: New has Object style and Grasshopper style.
**G15 Trust.** Change one component of the file and open a model with it: the question comes again. Press Esc while a slow definition runs, with another program in front: it keeps running.

## What was found

| No. | Step | What happened | What VisualARQ does | File or picture |
|---|---|---|---|---|
| 1 | | | | |
