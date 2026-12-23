# Release notes

## 0.1.5

New since 0.1.4:

- Spiral stairs, stairs made of boards, and a Spiral option in the `Stair` command. A stair now goes on until you press Enter, so it can have more than one turn.
- Roofs: hip and shed roofs over any straight outline, with courtyards and a slope for each edge, and roofs made from flat surfaces.
- Doors and windows: sliding, hung, folding, double swing and pocket, plus awning and hopper windows whose sash opens with the aperture.
- Doors and windows inside curtain walls. Curtain walls can also lean, and have supports and different cells.
- Style windows: new styles are made step by step, with a picture and a list of parts.
- Guides from curves, with labels that count on, and your own number of rows and names.
- Grasshopper styles for walls, furniture, elements and annotations.
- Tables can be exported as an XML spreadsheet, or as CSV with commas or semicolons. Excel files stay possible.
- Making a space from curves asks for one curve at a time.
- The message after an IFC export names what was left out.

Fixed:

- Editing large models is faster.
- The volume of a slab that is cut by walls or other slabs is now what is left of it. 0.1.4 gave the volume of the whole slab.
- A slab is cut exactly at corners where three or more walls meet at odd angles.
- The lines of a wall in a plan stop at a column, also when the wall has a door.
- When a difficult corner is worked out later, it no longer gets in the way of Undo.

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
