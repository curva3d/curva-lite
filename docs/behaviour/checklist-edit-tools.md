# Behaviour checklist: edit tools (public help, site-index check 22 Dec)

Source: help.visualarq.com/edit-tools/ and its children add-solids/, subtract-solids/, extract-solids/, add-interferences/, remove-interferences/, flip/, split/, fillet/ (read 22 Dec 2026; the children are the ones the index lists in the en-us part, read from the summary of the unread middle of the index). No pages exist in the index for move, copy, explode, extend, trim, join or update under Edit Tools (update is under VisualARQ Tools). Every command starts by its vaXxx keyword, the Edit toolbar, or VisualARQ > Edit tools. Enter or right-click moves to the next step. **To watch** = the help does not answer it.

## Commands (from help)
- [ ] **Add Solids** (vaAddSolids): select VisualARQ objects, then the solids (closed extrusions or polysurfaces that must intersect). The solid volume becomes part of the object; object features stay parametric.
- [ ] **Subtract Solids** (vaSubtractSolids): select the object, then the solids to subtract. Volume removed; features stay parametric.
- [ ] **Extract Solids** (vaExtractSolids): select the object, then the added or subtracted solids (or the All option), Enter. Solids become independent elements again.
- [ ] **Add Interferences** (vaAddInterferences): select the objects, then the objects to interfere with (closed extrusions, polysurfaces, or VisualARQ objects). They cut the volume but are not linked to it.
- [ ] **Remove Interferences** (vaRemoveInterferences): select the objects, then the interfering objects. Removes the ones added with vaAddInterferences.
- [ ] **Flip** (vaFlip): menu Flip direction, or context menu Object > Flip direction. Reverses path direction and sides (start and end swap; inner and outer swap). Only walls, curtain walls, beams, railings, doors and windows. Doors, windows and openings keep their position but may change opening side.
- [ ] **Split** (vaSplit): select objects, then the Point option (points along the baseline) or curves as cutters. Points: walls, curtain walls, beams, railings. Curves: all five (walls, curtain walls, beams, railings, slabs). Each part is then edited on its own. Curve cuts use Apparent Intersections (depends on the active viewport, not true 3D intersection).
- [ ] **Fillet** (vaFillet): select the first object near an end, then the second (its path must be in the same plane). Options: Radius; Join (Yes: one object with one NURBS path; No: a new independent joining object); Trim; ExtendArcsBy (Arc or Line). Only walls, curtain walls, beams and railings made from path curves. The new object takes the first object's properties.

## Not in help (all commands)
- [ ] Default values for every option; effects on styles, links, tags and openings (except the notes above); plan and section display (the help says only "The result can be displayed in any view").

## To watch in VisualARQ
- [ ] Interferences on a beam (the help is generic; our parity says it is unsure for beams).
- [ ] Split on slabs by curves: does the slab keep its style on each part.
- [ ] Fillet with a radius on walls: the radius result, against our "waits on OPO" line.
- [ ] Flip on doors and windows: whether the opening side changes, as the help says it may.

## Curva Lite today
Corrections are in `docs/parity/help-index-recheck-22-dec.md`.
