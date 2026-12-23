# Behaviour checklist: columns and beams (from public help only)

Source: help.visualarq.com/architectural-objects/column/, /column/column-styles/, /beam/, /beam/beam-styles/, and /visualarq-tools/profile-from-curve/ (read 22 Dec 2026). No VisualARQ program was opened. **To watch** = not answered by the help; check by watching VisualARQ on the PC (new unsaved model only). No default values are stated on any of these pages, so every default is **to watch**.

## Columns

### 1. Ways to create
- [ ] Command vaColumn; also Objects and Columns toolbars and VisualARQ > Column > Column. Right-click the icon opens vaColumnStyles.
- [ ] Insert dialog first (style and basic options), then left-click the insertion point, then set orientation with the cursor and click; repeat until Enter or Esc.
- [ ] Placed inside or outside a wall; in a wall the column outline cuts the wall line it crosses (Plan and Perspective views).
- [ ] **to watch:** columns from curves; any placement rule beyond the wall case.

### 2. Insertion options
- [ ] Dialog lists all parameters with 2D and 3D preview.
- [ ] Height can be set per object in the insert dialog (overrides style height).
- [ ] Profile: from the style list, or "Other" to type new sizes.
- [ ] **to watch:** every default value.

### 3. Style options (vaColumnStyles)
- [ ] Name, Attributes (display and print), Shape (profile), Sizes, Height, Parameters (custom, overridable per object).
- [ ] Profiles: European and North American library; custom via vaProfileFromCurve.
- [ ] Sizes vary by profile; "Other" at insert.
- [ ] Coating component: thickness only; a column can be made with or without it.
- [ ] Custom 2D and 3D blocks: 3D block = model; 2D block = plan. With only a 3D block, plan uses the real section at the level cut plane. With only 2D, 3D uses style parameters.
- [ ] Style type: regular or Grasshopper.
- [ ] **to watch:** offsets, alignment and extension as style options (help puts them on the object).

### 4. Edits
- [ ] vaProperties, or Properties icon, or right-click > Column > Properties, or double-click.
- [ ] Style edit applies to all columns with that style.
- [ ] Object properties: General (Name, Description, Style, Tag, Load bearing); Display; Geometry (volume, Height, Profile); Location (Insert point, Insert mark); Profile (Alignment, Alignment offset, Rotation, Mirrored).
- [ ] Control points: insert point at base; vertical arrow changes height.
- [ ] Multi-select editing in the Object Properties dialog.
- [ ] Extend: vaColumnExtend; select columns, then Top or Bottom, then the covering entities (surface, polysurface, wall, stair, slab, roof). Unextend: the Unextend option, or delete the boundary object (help: column-extend page).
- [ ] **to watch:** link to guides for columns; multi-select editing on columns (help states the Object Properties multi-select only in general terms).

### 5. Plan and section
- [ ] Insert marks in plan only: None, Triangular, Axes, Circular.
- [ ] Plan visibility via Display settings.
- [ ] **to watch:** how a column looks in a section cut.

## Beams

### 1. Ways to create
- [ ] Command vaBeam; also Objects and Beams toolbars and VisualARQ > Beam > Beam. Right-click opens vaBeamStyles.
- [ ] Insert dialog, then left-click start point and end point; repeats until Enter, Esc or right-click. Each new beam starts fresh (not linked to the last one by default).
- [ ] From curve: after style choice, type FromCurves, pick a curve; polylines make one beam per segment; Enter or right-click finishes.
- [ ] Beams with a shared end point solve their intersection.
- [ ] **to watch:** wall-relative placement; default insert options.

### 2. Insertion options
- [ ] Dialog lists parameters with 2D and 3D preview.
- [ ] **to watch:** every default value.

### 3. Style options (vaBeamStyles)
- [ ] Name, Attributes, Shape (profile), Sizes, Parameters.
- [ ] Profiles: European and North American library; custom via vaProfileFromCurve.
- [ ] Sizes vary by profile; set via Profile > Other at insert.
- [ ] Plan line type: DashDot by default, editable per style in Attributes.
- [ ] Components only in Grasshopper beam styles.
- [ ] **to watch:** material, height, offsets, extension as style options.

### 4. Edits
- [ ] vaProperties, or Properties icon, or right-click > Beam > Properties, or double-click.
- [ ] Style edit applies to all beams with that style.
- [ ] Object properties: General (Name, Description, Style, Tag, Load bearing; load bearing affects intersections); Display; Geometry (Length, Cut Length, volume, Profile, Start and End Cut Plane: Vertical, Horizontal, Perpendicular, Auto); Location (Path Curve, start and end points); Profile (Alignment, Offset, Roll, Mirrored); Intersections (Maximum extension).
- [ ] Control points: straight beam has two endpoints and two extension arrows; beam from curve has one per curve control point.
- [ ] Beam extension: Maximum extension (Intersections) is a property; the help gives no steps for extend or unextend on beams.
- [ ] **to watch:** multi-select editing on beams; link to guides for beams.

### 5. Plan and section
- [ ] Plan: beam is a curve in DashDot, following the beam alignment.
- [ ] Tangent lines hidden against walls, slabs and roofs when section styles match.
- [ ] **to watch:** section display of a beam.

## Profiles (vaProfileFromCurve)
- [ ] Select a flat, closed curve, then type a name. Existing name: asked to rename or overwrite.
- [ ] Result is not parametric; only usable at its original size and proportions.
- [ ] Appears at the end of the parametric profile list; edited in Profile Manager.
- [ ] Used for columns, beams, doors, windows, openings and railing parts.
