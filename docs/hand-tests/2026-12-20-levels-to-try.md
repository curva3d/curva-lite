# Levels: what to try by hand

Not tried by hand yet. Steps for whoever checks the work of branch `agents/levels` (docs/behaviour 36, docs/parity 05). Open a
new file, then the Levels panel.

1. **Offsets.** Press New level. The list has two more columns, Top offset and Bottom offset, and the new level has -0.35 and -0.05
   (in the unit of the file). Type -0.5 in the top offset of the new level. Undo gives -0.35 back.
2. **Several levels.** Select the building, press Add levels (or right-click it, Add levels). The window shows Floor 2 and so on
   in a list that changes while you type. Put 3 in the number, 3 in the start elevation. OK. One undo takes all three away. Type
   the start elevation 0: the first elevation is red, as Floor 1 is there. Choose Down: the names count down.
3. **Add levels with a bad value.** Type `x` in the number: the window says why, and OK does nothing.
4. **Duplicate.** Select a level, Duplicate: the copy is called `... - Copy 01` at the same elevation. For a building the copy gets
   its levels and a number. One undo each.
5. **Sub-level.** Select a level, Sub-level: a row set in further, 1 m above its level, with no offsets. Delete the level: its
   sub-level goes too.
6. **Boundary.** Select a building, press Boundary. Choose Rectangle and two corners; or FromCurve and a closed polyline with 3 to 8
   straight, convex sides; None removes it; Extract draws it in the model. A curve with a dent is refused with a message.
7. **Show one building.** Make two buildings with boundaries and some boxes inside and outside. Select one, Isolate building: only
   its boxes show. Show building shows its levels again. Hide outside hides what is not in any boundary.
8. **Right click.** On a building: Show all, Show building, Add level, Add levels, Duplicate, Isolate building, Delete. On a level:
   Show all, Isolate, Add sub-level, Duplicate, Delete.
9. **Command line.** `-Levels` lists the levels and asks what to do (AddBuilding, AddLevel, AddLevels with every option of the
   window, AddSubLevel, Duplicate, Change, Delete, Boundary, ShowBuilding, IsolateBuilding, Isolate, ShowAll, Environment). Enter
   ends it. Names are `Level` or `Building/Level`.
10. **Toolbar.** The Documentation tab has the button Building boundary after Levels, and the menu has it too.
11. **Links.** A new level has the Linked switch on, as in 0.1.0. Turn it off: walls on that level stay when you change its elevation.

Not built yet: several rows selected at once, elevations from zero, level marks in views (another branch).
