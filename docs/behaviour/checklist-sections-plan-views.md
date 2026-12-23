# Behaviour checklist: sections and plan views (public help, and Curva Lite today)

Source: help.visualarq.com pages read 22 Dec 2026: section, section view, plan view, section and plan view styles, Section Manager, viewports. Facts below are from those pages; quotes are short phrases only. Items marked **to watch** are not answered there.

## Sections (section line and section view)

### 1. Ways to create
- [ ] `vaSection`: section style, first point, next points (right-click ends), viewer position and depth, then reference text.
- [ ] `vaSectionView`: section view style, select the section line, insertion point.
- [ ] Section line helpers: `vaSectionAddJog`, `vaSectionRemoveJog`, `vaSectionReverse`.
- [ ] Section Manager: `vaSections`; "New Section".

### 2. Options and defaults
- [ ] Section view title: reference text plus a prime (A gives A-A').
- [ ] Options: Name, Description, Style, Reference text, Elevation.
- [ ] View options: Section (change the line), Auto Update, Absolute and Angle Tolerance (default from document units), Show projection (off shows only the cut contour and hatches).
- [ ] Section depth sets which objects are included.
- [ ] **to watch:** default section depth; default elevation.

### 3. Styles
- [ ] `vaSectionStyles` and `vaSectionViewStyles`, edited in the Style Manager.
- [ ] Arrow types: None, Triangular, Arrow, Ribbon, Line, Circle, Block.
- [ ] Mark tab: start and end text (default reference text).
- [ ] Section View styles have View Overrides ("No override" keeps the object or style attributes).

### 4. Edits
- [ ] VisualARQ Properties panel or Object Properties dialog.
- [ ] Section line has five control points; the Update icon applies changes.
- [ ] Section Manager: Dynamic Section, Align Section, Set Section (hides the model, turns off level cut planes, zooms to fit).

### 5. Results
- [ ] The section view is a 2D drawing attached to its line; deleted with the line unless exploded.
- [ ] Hidden faces not shown; only objects inside the section area are shown.
- [ ] Layers with "No Print" not generated.
- [ ] Dynamic Section caps sectioned areas in 3D.
- [ ] **to watch:** section of multiple buildings and storeys (the help says nothing).

## Plan views

### 1. Ways to create
- [ ] `vaPlanView`: plan view style, then plan type and level, then boundary (rectangle, or `FromCurve` with a closed planar curve), then insertion point.
- [ ] Level Manager "Insert Floor Plan View" runs the same command. The help says the ceiling shortcut is not in VisualARQ 3 for Rhino 7.

### 2. Options and defaults
- [ ] Plan type: Floor or Reflected ceiling.
- [ ] View depth: Level, Level below, Unlimited, or No projection.
- [ ] Cut plane elevation: the level's cut plane, or a global Z value.
- [ ] Title default `%<level.name>%`; Scale; Auto update (on level name, elevation or cut plane change); Show boundary; tolerances from document units.

### 3. Styles
- [ ] `vaPlanViewStyles`, Style Manager, with View Overrides and Parameters tabs.

### 4. Edits
- [ ] VisualARQ Properties panel, Style Manager, or Alt/Shift/Ctrl plus double-click.
- [ ] Control points on the boundary.

### 5. Results
- [ ] A 2D floor-plan drawing: walls show components, doors show swing, stairs numbered.
- [ ] "No Print" layers not generated.

### 6. Multiple buildings
- [ ] A plan view uses one level. "Set Floor Plan" zooms to the building boundary.

## Curva Lite today (from `docs/parity/06-sections-and-drawings.md`, checked 15 Dec and rechecked at ec3c69e)

Missing or open lines, most useful to an architect first:
1. **One switch for each object: cut or not** — status: **unsure** (the description does not know which switch VisualARQ means; needs VisualARQ). To watch.
2. **View depth of a new plan drawing** — status: **unsure** (VisualARQ's starting value needs the mouse; since the 15 Dec hand test a new plan drawing starts at Unlimited). To watch.
3. **Cut plane of a plan drawing** — status: **differs** (VisualARQ takes a height from zero in the model; ours from the level). Our choice; ask the owner.
4. **Reference starts at S1, S2 in ours** — status: **differs** (VisualARQ shows no starting value). Our choice.
5. **Add jog, remove jog, reverse in the right-click menu** — status: **differs** (Rhino has no way to add to that menu; commands and toolbar buttons exist). Rhino limit.
6. **By clipping plane** — status: **differs** (our cuts are no Rhino objects). Rhino limit.
7. **Click beside the rows of the Sections panel** — status: **unsure** (needs the mouse). To watch.
8. **Objects keep their layer, colour, linetype and print width in a drawing** — status: **differs** (ours: the whole drawing on the current layer, with two line weights). Possible now, if the owner asks.
9. **Plan view: level chosen before OK** — status: **differs** (ours uses the current level). Our choice.

Status key used: possible now, waiting on OPO, to watch. Nothing here waits on OPO.
