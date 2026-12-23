# Behaviour checklist: walls, slabs and roofs (public help, site-index check 22 Dec)

Source: help.visualarq.com/architectural-objects/wall/ (with wall-styles, wall-set-path, wall-extend, wall-from-solid; wall-from-curves is the same text as the wall page), slab/ (slab-styles, slab-from-curves and slab-from-surface are the same text as the slab page; slab-add-boundary, slab-subtract-boundary, slab-subtract-stair-clearance), roof/ (roof-styles, roof-from-curves and roof-from-surface are the same text as the roof page; roof-add-boundary, roof-subtract-boundary, roof-explode-to-roofs-slabs, roof-change-slope-angle). Addresses from the site index. Not fetched: wall-unextend, wall-set-custom-solid, wall-split, wall-select, wall-extract-path (named in the index only). **To watch** = the help does not answer it.

## Walls
### Ways to create (help)
- [ ] vaWall: insert dialog, start point, then end point; repeats until Enter, Esc or right-click. New walls do not link to the previous one by default.
- [ ] From curves: vaWall then F; one or more flat curves; a polyline gives one wall per segment.
- [ ] Set path: vaWallSetPath; select the wall, then a planar open curve.
- [ ] From solid: vaWallFromSolid; select a closed extrusion or polysurface, then a flat open base curve. Not parametric.
### Options (help)
- [ ] Alignment Center, Right, Left; alignment offset; Elevation; Height; Layer Thickness; Layer Top and Bottom Offset; Path Curve; Load bearing; Tag; Cleanup radius and Maximum extension for intersections.
- [ ] Joint "auto": same style gives Miter, different styles give Butt.
- [ ] **to watch:** default alignment; other defaults.
### Style (help)
- [ ] Layers, each Core or Normal; Function None, Structure, Isolation, Finish, Decoration (information only); wrapping per layer None, Ends, Openings, Ends and Openings; style wrapping None, Exterior, Interior; Height, Thickness; wall or Grasshopper style. Core layers cannot wrap.
### Edits (help)
- [ ] Control points: start, end, vertical height arrow, horizontal arrows, path points, path-position arrow.
- [ ] Object Properties, VisualARQ Properties, double-click; Wall Joint editing after selecting walls; Sort order; Extend and Unextend.
- [ ] vaWallExtend: select walls, Top or Bottom, then the covering surface, polysurface, wall, stair, slab or roof. Unextend: the Unextend option.
### Plan and section (help)
- [ ] Isocurves and Plan visibility under Display; wall wrapping visible from Top in plan view mode.
- [ ] Openings: doors, windows and openings cut a void when close to the path; layers wrap at openings (style option); Set Path moves doors and windows with the wall.
- [ ] **to watch:** section display of walls.

## Slabs
### Ways to create (help)
- [ ] vaSlab: default rectangular, two opposite corners. 3Point option: start edge, end edge, width. FromCurves: planar closed curves. FromSurface: planar surfaces.
- [ ] Add boundary: vaSlabAdd (a planar closed curve; need not lie in the slab plane). Subtract boundary: vaSlabSubtract (vertical projection onto the top). Stair clearance: vaSlabSubtractStairClearance (slab, stair, clearance height).
### Options and style (help)
- [ ] Elevation; Alignment Top, Center, Bottom; Edge cut Flat, Plumb, Square (Plumb is the stated default); per-object thickness.
- [ ] Style (vaSlabStyles): layers (at least one), thickness, Core or Normal, attributes, parameters; Grasshopper style option.
- [ ] Edit: boundary control points (count follows the source curve); added and subtracted boundary points; Object Properties; VisualARQ Slabs toolbar. Stair clearance keeps the stated minimum clearance.
- [ ] Openings: holes only by subtract boundary and stair clearance (help). Plan: Isocurves and Plan visibility. Section: not in help.
- [ ] **to watch:** alignment default; section display.

## Roofs
### Ways to create (help)
- [ ] vaRoof: insert dialog (Style, Slope angle, Edge cut). Two opposite corners (for shed, the first corner is the lowest); 3Point option.
- [ ] Four types: Gable (two flights), Hip (three or more), Shed (one), Composite (from surface). FromCurves: planar closed curves. FromSurface: any shape, always Composite, cannot be converted.
- [ ] Add boundary: vaRoofAdd (closed planar curve). Subtract boundary: vaRoofSubtract.
- [ ] Explode: vaRoofExplode. Help: "A copy of the original roof is created in the same place." (Split into roof slabs.)
- [ ] Change slope angle: vaRoofChangeSlopeAngle (select the roof, enter an angle).
### Options and style (help)
- [ ] Edge cut Flat, Plumb, Square (default not stated); Height (gable and shed only); Axis angle (gable only); Top cut height (hip only); Slopes (global or per flight, degrees); Alignment Top, Center, Bottom.
- [ ] Style (vaRoofStyles): uses a slab style; roof components are the slab style's layers; Grasshopper option.
- [ ] Edit: boundary points; gable ridge position and axis; hole contour point; height arrow (front and side views only); slopes regenerate keeping angle and thickness.
- [ ] Openings: hole contour control point and Subtract boundary. Other openings: not in help.
- [ ] **to watch:** composite roof openings by windows or doors; guides and tags on a roof; default slope angle.

## Curva Lite today
The corrections are in `docs/parity/help-index-recheck-22-dec.md`.
