# Behaviour checklist: windows (public help, corrected 22 Dec after the site-index check)

Source: help.visualarq.com/architectural-objects/window/, window/window-styles/, window/window-from-curves/ (addresses from the site index). Window-from-curves returns the same text as the window page. The index lists no separate page for sliding or hung windows; the aperture types are described inside the window styles page. **To watch** = the help does not answer it.

## 1. Ways to create (from help)
- [ ] Command vaWindow; Objects toolbar; VisualARQ > Window > Window.
- [ ] Insert dialog: style and options, then an insertion point. Near a wall or curtain wall path it snaps in. Orientation not needed when a host is detected; opening side not needed when the offset option is used. Repeats until Enter or Esc.
- [ ] From curves: FromCurves, then select closed curves. The help's window page says "vertical" (the door page says "planar"). Goes into a host (wall, curtain wall, slab, roof) only if close enough; curves need not be parallel to the host.
- [ ] Placed in a host or floating; moving it off the host detaches it.

## 2. Insertion options (from help)
- [ ] General: Type, Name, Description, Style, Tag. Display: isocurves and plan visibility.
- [ ] Geometry: Profile (list, or Other); Cut depth default Auto (through the wall).
- [ ] Location: Position; Alignment Interior, Center, Exterior; offset; horizontal Left, Center, Right; vertical Bottom, Top; Elevation default 0 (after insertion it is world Z).
- [ ] Opening: Opening side; Max Aperture (%); Aperture (%), default 50, range 0 to 100.
- [ ] **to watch:** defaults for alignment and Max Aperture.

## 3. Style options (window-styles, from help)
- [ ] Aperture Type, six choices: **Swing**, **Sliding** (runs or slides on a rail or slot), **Hung** (runs or slides on a vertical rail or slot), **Awning** (opens to one side on horizontal hinges, down to up), **Hopper** (horizontal hinges, up to down), **Fixed** (set per leaf).
- [ ] "Sliding leaves" (aligned leaves) enabled only for Sliding.
- [ ] Shape profile library or custom; Leaves alignment Interior, Center, Exterior. Sizes: named list.
- [ ] Frame (one at most): Width, Depth, "Adjust depth to wall thickness" (200 mm when not anchored). Stop (optional).
- [ ] Leaves: invert opening side; fixed leaf; width Auto, Size (%), Width; Thickness.
- [ ] Handle (per side): Lever, Knob, Embedded; escutcheon shapes; orientation; alignment and offsets.
- [ ] Glass (on by default per leaf): Frame (Width, Thickness) and Muntins (amount, Width).
- [ ] Sill: Thickness; Interior and Exterior Extension; Interior and Exterior Depth. The sill is a style setting.
- [ ] Components: Frame, Stop, Leaf (with Glass and Handle), Sill; each added or deleted. Custom blocks; Grasshopper styles. A style cannot be deleted if used or if it is the last one.
- [ ] **to watch:** every default except the 200 mm frame depth.

## 4. Edits (from help)
- [ ] vaProperties then select, Enter; vaStyleProperties (click) then select; right-click > Window > Properties; double-click; Rhino Properties panel.
- [ ] Control points: four (Opening side, drag to flip; Left, Center, Right insert points). Drag to move, possibly into another host.
- [ ] Style: vaWindowStyles, or Alt/Shift/Ctrl double-click; applies to all windows with that style.

## 5. Plan and section (from help)
- [ ] Isocurves and plan visibility in 3D and plan views. Max Aperture shows in the Top viewport only with VisualARQ Plan view mode on (line and arch). Aperture shows in perspective and plan.
- [ ] **to watch:** section display of a window.
- [ ] **to watch:** the sill of a new window: the help says it is a style setting; check whether a new window takes it at once.

## 6. To watch: window types not in the help index
- [ ] **Sliding window and hung window:** the help has them as aperture types on the style page only. Check in VisualARQ: create steps, sash count, which way each moves, rail or slot display, plan and section.
