# Behaviour checklist: doors (public help, corrected 22 Dec after the site-index check)

Source: help.visualarq.com/architectural-objects/door/, door/door-styles/, door/door-from-curves/ (addresses from the site index). The index lists no separate page for sliding, double, folding or pocket doors. Door-from-curves returns the same text as the door page. **To watch** = the help does not answer it.

## 1. Ways to create (from help)
- [ ] Command vaDoor; Objects toolbar; VisualARQ > Door > Door.
- [ ] Insert dialog: style and basic options, then an insertion point. Near a wall path it snaps into the wall. Orientation asked only when no host is detected; then click the opening side.
- [ ] From curves: vaDoor, style, FromCurves, then select one or more closed, planar curves. Goes into a host only if close enough.
- [ ] Hosts: wall, curtain wall, slab, roof; or floating (no host). Placement in a wall makes the opening automatically.

## 2. Insertion options (from help)
- [ ] General: Type, Name, Description, Style, Tag. Display: isocurves and plan visibility.
- [ ] Geometry: Profile (list, or Other); Cut depth (default Auto).
- [ ] Location: Position; Alignment Interior, Center, Exterior; alignment offset; horizontal Left, Center, Right; vertical Bottom, Top; Elevation (default 0).
- [ ] Opening: Opening side; Max Aperture (%); Aperture (%), default 50, range 0 to 100.
- [ ] **to watch:** defaults for alignment, horizontal and vertical alignment, Max Aperture.

## 3. Style options (door-styles, from help)
- [ ] Aperture Type: **Sliding** or **Swing** (two choices only on the door page). "Sliding leaves" (aligned leaves) is enabled only for Sliding.
- [ ] Shape profile: library (Rectangular, Circular, 90 degree arc, Gothic, others); custom via vaProfileFromCurve. Leaves alignment Interior, Center, Exterior.
- [ ] Sizes: named list.
- [ ] Host: wall, curtain wall, slab, roof.
- [ ] Frame (one at most): Width, Depth, "Adjust depth to wall thickness" (200 mm when not anchored).
- [ ] Stop (optional): Width, Depth.
- [ ] Leaves: invert opening side; fixed leaf; width Auto, Size (%), or Width; Thickness.
- [ ] Handle (per side): Lever, Knob, Embedded; escutcheon Rectangle, Circle, Square; orientation; side; vertical and horizontal alignment with offsets.
- [ ] Glass (none by default): Frame and Muntins (count and width).
- [ ] Custom blocks: 2D plan block and 3D model block; not parametric. Grasshopper styles available.
- [ ] **to watch:** leaf count default; every other default.

## 4. Edits (from help)
- [ ] Style: vaDoorStyles, vaStyleProperties then select, or Alt/Shift/Ctrl double-click. Applies to all doors with that style.
- [ ] Object: vaProperties then select, vaProperties icon, right-click > Door > Properties, double-click. Object Properties dialog and Rhino Properties panel.
- [ ] Control points: four (Opening side; Left, Center, Right insert points). Drag the door from any point to move it.

## 5. Plan and section display (from help)
- [ ] Display settings control 3D and plan visibility. With VisualARQ Plan view mode on, Max Aperture shows in the Top viewport as a line and an arch. Aperture shows in perspective and plan. Custom styles use a 2D block in plan.
- [ ] **to watch:** section display of a door.

## 6. To watch: door types not in the help index
- [ ] **Sliding door as its own object or as the Sliding aperture type:** the help treats it as a style setting. Check in VisualARQ what the insert dialog offers for Sliding and for Swing: leaf count, which side the leaf moves to, plan and section.
- [ ] **Double door, folding door, pocket door:** no page; check whether they are style setups (leaves, leaf count) or separate choices. Plan and section.
