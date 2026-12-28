# Release notes

## 0.1.6

New since 0.1.5:

- Curved walls: from arcs, circles and curves made of lines and arcs with `Wall` > FromCurves, and with the new `CurveWall` command, which also turns them straight again. They take doors and windows, join straight walls at their ends, and show as true arcs in plans.
- Slabs: a sloped slab can have its edge plumb, square to the slope or level.
- Roofs: add or subtract a boundary, a square cut and a flat cut-off at the eaves, and edges that keep their own slope.
- Stairs: a material for each part, flights that are a flat landing, and a list of the parts in the style window.
- Railings: a style can be a list of parts that you add, remove and put in order, also with glass or mesh.
- Doors: an entrance door, chosen under Opening kind. It is at least 1.6 m wide and 2.2 m high.
- Windows: glazing bars on the leaf, sizes with names in a style, and an angle that shows the sash of a swing window open in 3D. The sashes of hung and sliding windows move as far as you open them.
- Curtain walls: cells by number or by size, a frame round the edge, and turned mullions and transoms.
- Tables can hide their total row.
- Tags of spaces, slabs, roofs, stairs, railings, doors, windows, beams and columns are placed as in VisualARQ.
- In an IFC file, sliding, folding, pocket and double swing doors, and sliding and hung windows, are now written as what they are.

Removed:

- Grasshopper styles are no longer part of Curva Lite. When you open a file that has one, a message says so, and Curva Lite leaves the file as it is: you see the building, but the commands of Curva Lite do not work in it. The file still opens as before in 0.1.5. If you import or paste such an object into another file, it becomes an ordinary block there.

Fixed:

- Step numbers in plans are now 120 mm high, as in VisualARQ, also on existing stairs.
- The volume of a wall no longer loses twice what lies both in a door or window and in a slab, column or beam that cuts the wall.
- A window style with glazing bars could be refused when you placed the window.
- Going through the steps for a table style keeps the total of the Quantity column, and the sorting.
- Another style chosen in the Tables panel shows there at once.
- `ObjectProperties` and a double-click open the page of the object, not Rhino's own Object page.
- A click far away from a roof is no longer taken as its nearest edge.
- The picture of a new style shows your changes before you save them.
- A corner of a roof with a hole can be dragged without losing the hole.
- When a style in a file is damaged and cannot be used, a message now names it. Before, it went from the list without a word.

Good to know:

- Free curves cannot become walls yet; a message says so. `Wall set path` and Fillet do not take arcs yet.
- The first flight of a stair cannot be flat, and a stair with a flat flight is left out of an IFC file, with a message.
- Railing parts cannot have their own place, height, profile or turn yet.
- Where three walls meet in one butt corner at odd angles, another wall can fill the corner than in 0.1.5 after you edit it, and two of them can share a small piece there. The outline of the corner stays the same in nearly every case.
- If a very difficult meeting of walls takes too long to work out, the wall is shown with plain ends first, and Rhino keeps working. When the result comes later, the corner is put right by itself.
- Drawing or dragging a long railing, moving a whole building up and dragging a layered wall in a large model take a little longer than in 0.1.5: hundredths of a second in our measurements. This will be repaired in a later version.
- A Front view can turn into a Perspective view by itself, as in earlier versions. We do not know the cause yet. If you see it, choose Set View > Front, and please tell us what you did before.
- Two nested curves give two roofs, not a roof with a courtyard.
- Sliding and hung windows take only their width and height from the style. Its frame and sash sizes change nothing there yet.
- A stair cannot turn by 120° or more at one landing, as in 0.1.5; a message says so. Turn back with two landings.
- An open awning or hopper sash runs into the wall above or below its hole.
- The IFC file holds walls, doors, windows, openings, slabs, roofs, columns, beams, stairs, railings and curtain walls. Spaces, furniture, tags, sections, guides and tables are left out. Awning and hopper windows are written as closed casements, and the opening kind of a window is not written yet. An entrance door is left out too, because it is wider than an IFC door can be there yet; the export says so.
- `ExportSelectedToIFC` writes only what you select. To get the doors and windows of a wall, select them too.
- Drawings do not follow the model by themselves at first. Run `UpdateDrawings`, or turn on "update by itself" for a drawing.
- Do not open files from 0.1.6 in an older version. Objects that use something new are left alone there and cannot be edited.
- Mac: the package is built for Rhino 8 for Mac, but nobody has tried it there yet.

**Still missing, among others:** walls from free curves; curved beams, railings and curtain walls; a roof with a courtyard in one command. A list for each object is on our GitHub page, in the folder `docs/parity`.

## 0.1.5

New since 0.1.4:

- Spiral stairs, stairs made of boards, and a Spiral option in the `Stair` command. A stair now goes on until you press Enter, so it can have more than one turn.
- Roofs: hip and shed roofs over any straight outline, with a slope for each edge, and roofs made from flat surfaces.
- Doors that slide, fold, swing both ways or go into a pocket, and windows that slide or are hung. Awning and hopper windows open with the aperture. Choose them under Opening kind in the style window, or in the steps for a new style.
- Doors and windows inside curtain walls. Curtain walls can also lean, and have supports and different cells.
- Style windows: new styles are made step by step, with a picture and a list of parts.
- Guides from curves, with labels that count on, and your own number of rows and names.
- Tables can be exported as an XML spreadsheet, or as CSV with commas or semicolons. Excel files stay possible.
- Making a space from curves asks for one curve at a time.
- The message after an IFC export names what was left out.

Fixed:

- A choice made with the keyboard in a list of a style window, such as the kind of a wall layer or the total of a table column, was shown but not kept after OK.
- The lists in the Levels, Sections, Tables and Clashes panels stayed empty until the panel changed its size.
- Door stops keep their own colour.
- Editing large models is faster.
- The volume of a slab that is cut by walls or other slabs is now what is left of it. 0.1.4 gave the volume of the whole slab.
- A slab is cut exactly at corners where three or more walls meet at odd angles.
- The lines of a wall in a plan stop at a column, also when the wall has a door.
- When a difficult corner is worked out later, it no longer gets in the way of Undo.

Good to know:

- If a very difficult meeting of walls takes too long to work out, the wall is shown with plain ends first, and Rhino keeps working. When the result comes later, the corner is put right by itself.
- Drawing a very large curtain wall, such as 30 x 12 m, takes about a quarter longer than in 0.1.4.
- A Front view can turn into a Perspective view by itself, as in 0.1.4. We see it only in long runs of our automatic tests and do not know the cause yet. If you see it, choose Set View > Front, and please tell us what you did before.
- Two nested curves give two roofs, not a roof with a courtyard.
- A stair ends when its steps are used up, also when you drew it further. Its landings lie beside the point where you turn, not centred on it.
- Sliding and hung windows take only their width and height from the style. Its frame and sash sizes change nothing there yet.
- `SelWalls` asks which walls first, as in 0.1.4. Choose All for every wall.
- Windows that swing are still drawn closed, whatever their aperture.
- The IFC file holds walls, doors, windows, openings, slabs, roofs, columns, beams, stairs, railings and curtain walls. Spaces, furniture, tags, sections, guides and tables are left out.
- Sliding, hung, and top and bottom hung windows show a small open strip, about 1 cm wide, beside the inside sill board. This will be repaired in a later version.
- A hinged door whose leaf is set to Exterior has its stop on the wrong side of the leaf, as in earlier versions. The swing in the plan is right.
- An open awning or hopper sash runs into the wall above or below its hole.
- Going through the steps for a table style again sets the total of the Quantity column back to none. Set it once more in the style window.
- After you choose another style in the Tables panel, run `UpdateTables` if the table in the model does not change.
- In the IFC file, sliding, folding, double swing and pocket doors are written as hinged doors, and the new window kinds as ordinary windows.
- Do not open files from 0.1.5 in an older version. Objects that use something new are left alone there and cannot be edited.
- `ExportSelectedToIFC` writes only what you select. To get the doors and windows of a wall, select them too.
- Drawings do not follow the model by themselves at first. Run `UpdateDrawings`, or turn on "update by itself" for a drawing.
- Mac: the package is built for Rhino 8 for Mac, but nobody has tried it there yet.

## 0.1.4

- The frame of a door or window style can be deleted, after a question, and added again. The stop and the leaf stay.
- The frame of a window can follow the depth of its wall ("Frame depth follows the wall", off at the start).
- The stop of a door has attributes of its own. While it has none, it looks like the frame.
- The leaf of a door or window can stand at the interior side, in the middle or at the exterior side of its frame.
- A window can do without its glass or without the frame of its glass, and keeps an aperture and a maximum aperture.
- A door can be cut part of the way into its wall. **A door that was saved with a cut depth is now cut part way after its next
  change**, as the setting says. Until now it was cut all the way through.
- Files that use one of these cannot be opened by 0.1.3 or older. Other files are saved as before.
- A railing with corners has its round top rail and bars mitred there. Its volume is up to about 0.6% smaller after it is opened.
- Tables and tags can show `leaf_place`, `frame`, `aperture` and `maximum_aperture` of doors and windows.
- Door and window styles: New asks in steps for the name and kind, the parts and the sizes, with a picture. In the style window the
  parts are a list, where the ones that a style can do without are left out and added again, with the values of each beside it.
- 0.1.3 and older open files that use one of these, but cannot edit such a door, window or style: they say that it was made by
  a newer version. Other files are saved as before.
