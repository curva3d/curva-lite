# Behaviour checklist: stairs, curtain walls, furniture and elements (public help, site-index check 22 Dec)

Source: help.visualarq.com/architectural-objects/stair/ (stair-styles, spiral-stair, stair-clearance-contour; spiral-stair returns the stair page text), curtain-wall/ (curtain-wall-styles, curtain-wall-from-curves, curtain-wall-from-surfaces, curtain-wall-extend), furniture/ (furniture-styles), element/ (element-styles); selection commands for curtain walls, stairs, furniture and elements are listed in the index but were not read. The index has no straight, L, U or walkline stair pages and no grid or panel object. **To watch** = the help does not answer it.

## Stairs
### Ways to create (help)
- [ ] vaStair; insert dialog, then insertion point and more points; Enter or right-click finishes. Two points at least (insertion and end).
- [ ] Spiral: vaStair then S, or the Spiral option. Options: Turning angle (at most 360 degrees; the spiral type cannot be changed after insert), Radius, Clockwise.
- [ ] Clearance contour: vaStairClearanceContour (stair, clearance height, slab thickness). Menu VisualARQ > Stair > Clearance Contour.
### Options and style (help)
- [ ] Step Starting Number default 1. Other defaults: not in help.
- [ ] Style (vaStairStyles): Stair style or Grasshopper style. Name; Type Default or Balanced; Steps (tread slab thickness and nosing; riser slab thickness); Rules (2 × risers + 1 tread; default range 0.54 to 0.70 m); Attributes; Parameters; Slab component (can be added or deleted); Show arrow; Show step numbers.
### Edits and display (help)
- [ ] Control points move but do not scale. Flight and landing parameters only in Object Properties.
- [ ] Plan visibility under Display. Tread and riser slabs show in 3D, elevation and sections, not in plan. Arrow and step numbers show in plan (style options). Step numbers use the Rhino annotation text style.
- [ ] **to watch:** start height and start style defaults; whether the command ends by itself when all steps are used.

## Curtain walls
### Ways to create (help)
- [ ] vaCurtainWall: start point, end point; length and angle can be typed. Each new one is drawn next to the previous until Enter.
- [ ] From curves: vaCurtainWall then F, FromCurves; flat curves; a polyline gives one wall per segment.
- [ ] From surfaces: vaCurtainWall then R, FromSurfaces; not on the World horizontal planes.
- [ ] Extend: vaCurtainWallExtend (Top or Bottom, then target). Unextend: vaCurtainWallExtend then U. Extends until it reaches the covering surface.
### Options and style (help)
- [ ] Height (style default, overridable per object); Alignment Center, Right, Left; alignment offset; Elevation (measured at the lowest path point). Defaults: not in help.
- [ ] Style (vaCurtainWallStyles): Curtain Wall or Grasshopper style. Components: Cell, Frame, Mullions, Supports.
- [ ] Panel: curved or flat. Location: Interior, Center, Exterior. Cell division: fixed number of cells, fixed cell size, horizontal, vertical, none. Infill: Single Panel, Empty, Curtain Wall; Panel Thickness (0 = single surface); Panel margin.
- [ ] Frame and mullion profile, Rotation, Sizes. Supports: vertical or horizontal; Apply to start, end, middle; placement offsets.
- [ ] Edits: control points (start, end, vertical arrows, path curve, start top point on straight paths); Object Properties; Properties panel.
- [ ] **to watch:** section display; openings in curtain walls (not in help).

## Furniture and elements
### Ways to create (help)
- [ ] vaFurniture (and vaElement for any generic element): style, insertion point, orientation; repeats until Enter or Esc.
- [ ] Options: Position, Rotation, Scale, Alignment (nine points), Vertical Alignment (Top, Middle, Bottom). Defaults: not in help.
### Styles (help)
- [ ] vaFurnitureStyles and vaElementStyles: Furniture or Element style from 2D and 3D blocks, or Grasshopper style.
- [ ] Blocks: Model (3D) and Plan (2D); the Import button adds blocks; block base points must match. Parameters, Attributes.
- [ ] Plan and section: a 3D-only block takes its section from the cut plane; a 2D-only block hides from 3D views (help). Plan representation used when the level's cut plane is on.
- [ ] Edit: one control point; vaProperties; Properties panel; double-click.
- [ ] **to watch:** default values of each option.

## Curva Lite today
Corrections are in `docs/parity/help-index-recheck-22-dec.md`.
