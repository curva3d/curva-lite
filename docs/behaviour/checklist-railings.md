# Behaviour checklist: railings (from public help only)

Source: help.visualarq.com/architectural-objects/railing/ and /railing/railing-styles/ (read 22 Dec 2026). No VisualARQ program was opened. Items marked **to watch** are not answered by the help and must be checked by watching VisualARQ on the PC (new unsaved model only).

## 1. Ways to create
- [ ] Command vaRailing; also Objects and Railings toolbars and VisualARQ > Railing > Railing.
- [ ] Straight railing: insert dialog, then any number of points; Enter or right-click finishes. Enter or Esc cancels.
- [ ] Several railings in one command allowed.
- [ ] From curve: after style choice, type FromCurves, pick one or more open curves (any shape); Enter or right-click finishes.
- [ ] **to watch:** points snap, ortho, what right-click does beyond finishing.
- [ ] **to watch:** Railing placed on a slab edge or a stair (any host behaviour).

## 2. Insertion options
- [ ] Style, Name, Description, Tag, Load bearing.
- [ ] Height (can differ from style height).
- [ ] Elevation: start point relative to world Z, measured at the lowest point of the path.
- [ ] Path Curve (curve, or start/end point icons).
- [ ] Alignment: Center, Right, Left; Alignment offset.
- [ ] Insert dialog shows all parameters with 2D and 3D preview.
- [ ] **to watch:** every default value (alignment, height, elevation).

## 3. Style options (Railing Style Manager)
- [ ] Style is built from Rail, Post, Baluster; each can be added or deleted at any time.
- [ ] Rail location: horizontal alignment Exterior / Center / Interior; horizontal offset; vertical alignment Top / Center / Bottom; vertical offset; orientation Aligned / Vertical.
- [ ] Rail ends: Square / Plumb; Margin.
- [ ] Rail joints: planar None / Break / Miter; non-planar None / Break / Miter / Flat.
- [ ] Rail profile: list (incl. custom), Rotation, Sizes.
- [ ] Post location: horizontal alignment Exterior / Center / Interior; offset; ends margin.
- [ ] Post profile: list, Rotation, Sizes.
- [ ] Baluster location: horizontal alignment Interior / Center / Exterior; offset; path distance (maximum spacing; may not be exact with Justify); path alignment Start / Middle / End / Justify; path margin.
- [ ] Baluster geometry: top margin, bottom margin.
- [ ] Baluster profile: list, Rotation, Sizes.
- [ ] Style Attributes (display and print); Parameters tab (custom parameters).
- [ ] Grasshopper style wizard: Grasshopper definition, global values, geometry, parameters.
- [ ] Style can be deleted only when no railing uses it.
- [ ] **to watch:** every default value for each style option.

## 4. Edits
- [ ] vaProperties, then select railing, Enter; or double-click; or right-click > Railing > Properties.
- [ ] Object Properties dialog and the VisualARQ section of the Rhino Properties panel.
- [ ] Control points: straight railing has 2 (at its edges); railing from curve has one per curve control point; moved like Rhino control points.
- [ ] Change style from the Style list in object properties.
- [ ] Style edit (vaRailingStyles, vaStyleProperties, or Alt/Shift/Ctrl + double-click) applies to all railings with that style.
- [ ] **to watch:** extend or trim of a railing, multi-select editing, grips, edit through Grasshopper.

## 5. Plan and section
- [ ] Isocurves and plan visibility settings in the Display section (3D and plan).
- [ ] Style Attributes control display and print.
- [ ] **to watch:** what a railing looks like in plan (which parts show) and in section (cut or not, which parts).
- [ ] **to watch:** how the rail and balusters show at each alignment choice in plan.
