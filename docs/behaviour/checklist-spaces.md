# Behaviour checklist: spaces (public help, and Curva Lite today)

Source: help.visualarq.com/documentation-tools/space/ and its children space-from-curves/, space-from-planar-surface/, space-styles/, set-spatial-element/, unset-spatial-element/ (read 22 Dec 2026, addresses from the site index). Quotes are short phrases only. **To watch** = the help does not answer it.

## 1. Ways to create (from help)
- [ ] Command vaSpace; VisualARQ > Space > Space (From Point), From Curve, From Planar Surface.
- [ ] From points: left-click inside a room. Space Insert dialog (Name, Area type Usable or Built, Style). OK, then pick a new point, or right-click to end.
- [ ] From curve: select a closed, planar curve; same dialog; pick a point.
- [ ] From planar surface: select a planar surface; same dialog; pick a point.
- [ ] Change the boundary: vaSpaceSetContour, select the space, then pick a new point or use FromCurve or FromPlanarSurface.
- [ ] **to watch:** the prompt text exactly as printed, for each way.

## 2. Options and defaults
- [ ] Name, Description, Style, Area type (Usable or Built). Area type cannot be changed later: delete and recreate.
- [ ] Height takes the level height; 3 m when there are only one or no levels. Can be set by level or per object.
- [ ] **to watch:** default Area type; default name.

## 3. Style options (vaSpaceStyles)
- [ ] Tabs: Attributes (display and print); General ("Show boundary in plan view", "Show boundary in model view"); Label (Design: "Show border", "Show pattern below label"; contents such as %<"property name">%); Parameters (custom).
- [ ] Decimals follow the document units precision.
- [ ] New style, or duplicate. Delete only when unused.
- [ ] **to watch:** the default values of each style tab.

## 4. Edits
- [ ] Two kinds of control point: insertion point (detects surrounding spatial elements) and label point (moves the label only). Curve and surface spaces have no insertion point; they have the control points of their input geometry.
- [ ] A points-based space moves when dragged into another room; vaUpdate refreshes it.
- [ ] vaProperties (select, Enter), vaStyleProperties, right-click > Space > Properties, double-click, Object Properties dialog, VisualARQ Properties panel.
- [ ] Spatial elements: vaSpatialElementSet (select objects) and vaSpatialElementUnset. Spaces that are inside or touched by those objects update automatically; curve and surface spaces are not affected.

## 5. Plan and section display
- [ ] From help: the boundary is shown in plan view when the level's cut plane is active and the view is Top.
- [ ] **to watch:** whether spaces show in sections (help does not say).

## Curva Lite today (from docs/parity/15-spaces.md; rechecked against code 22 Dec)

Missing or open lines, most visible to an architect first:
1. **Rooms in IFC (IfcSpace)** — status: **waiting on OPO**. Checked on 22 Dec: the pinned opo-rs (rev f730a50) and its newest main (50844f8) know IfcSpace in the schema (opo-source ifc_uml.rs), but the IFC writer (opo-ifc) has no room code and no test that writes one. The request is opo-rs #242, already opened by us.
2. **Spaces in sections** — status: **to watch**. Ours leaves spaces out on purpose (test ASectionDoesNotShowSpaces); help is silent.
3. **Tags on spaces** — status: **to watch**. Spaces have their own Tag field; the help does not say how a tag sits on a space.
4. **Model scale of the text** — status: **missing** (not in the help either).
5. **Outline of the room while the cursor moves** — status: **differs** (VisualARQ showed none, tried; not with the real mouse).
6. **Start name** — status: **differs** (ours empty; VisualARQ 3.2 gave "New space", tried). Possible now.
7. **One space from a curve with a hole in it** — status: **differs** (VisualARQ gives one space without a hole, tried; ours one per curve).
8. **Boundary shown in plan and model, as style switches** — status: **to check**. The help has the two switches; our code has the boundary only for drawings (show_boundary), not a space style switch as far as the search showed. Check in code before saying more.
9. **Set and unset spatial elements** — status: **done in code** (SpatialElements.Set and ElementSetPoint exist; test ClosingTests). Check the update behaviour against the help's sentence.
