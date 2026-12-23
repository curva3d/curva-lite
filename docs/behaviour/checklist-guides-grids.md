# Behaviour checklist: guides and grids (public help, and Curva Lite today)

Source: help.visualarq.com/documentation-tools/guide/ and children guide-from-curves/, guide-grid/, guide-styles/ (read 22 Dec 2026). **To watch** = the help does not answer it.

## 1. Ways to create (from help)
- [ ] Command vaGuide; VisualARQ > Guide > Guide. Prompts: insert point (the help says Top or Perspective viewports only), then end point. Type L or click Label to set the text. Repeated use continues a sequence (1, 2, 3, A, B, G3).
- [ ] From curves: vaGuide, then F. Select one or more flat curves of any type; then the label name. Several curves get a label sequence.
- [ ] Grid: vaGuideGrid; VisualARQ > Guide > Guide Grid. Prompts: first corner, grid settings, other corner. Settings: Rows (guides in Y), Columns (guides in X), LabelU (first name for columns), LabelV (first name for rows). Corner direction sets the name order. The resulting guides behave as individual guides.
- [ ] **to watch:** grid spacing and defaults (not stated).

## 2. Options and defaults (from help)
- [ ] Type, Name, Description, Enabled ("objects snapping on that guide will move along with the guide"), Style, Text alignment (Horizontal, Vertical, Aligned), Text location (At both ends, At curve start, At curve end).
- [ ] Top elevation default: highest level + 4 m. Bottom elevation default: lowest level - 1 m.
- [ ] **to watch:** defaults for alignment and text location; snap radius default.

## 3. Style options (vaGuideStyles)
- [ ] Geometry: Snap radius ("minimum distance by which objects will snap"); View: Invisible, On every level's elevation, On CPlane's elevation; Draw on top of objects.
- [ ] Label: Alignment; Text location; Shape (None, Rounded, Rectangular, Hexagonal).
- [ ] Type: the object types that can snap to the style.
- [ ] Delete only when unused.

## 4. Edits
- [ ] Control points: two edge points, a top and a bottom control arrow (arrows not editable in Top).
- [ ] Object properties and VisualARQ Properties panel. Detach from guides in the Constraints section of the Rhino Properties panel.
- [ ] Moving a guide moves or stretches the VisualARQ objects linked to it.

## 5. Display
- [ ] 2D labelled lines on the current CPlane of each viewport; Top and Perspective use the horizontal CPlane (current level or all levels, per style); elevation views show vertical lines when the path is perpendicular to the view.
- [ ] **to watch:** guides in sections and plan drawings (help does not say).

## Curva Lite today (from docs/parity/18-guides.md; rechecked against code 22 Dec)

Missing or open lines, most visible to an architect first:
1. **Moving a guide along itself moves nothing** — status: **differs** (help: moving a guide moves or stretches the linked objects). Possible now.
2. **Objects snap to a guide while drawing** — status: **to watch**. The help says snapping is on by the style's Snap radius and the Enabled switch; ours relies on Rhino's snaps. Check which one a snap to a guide uses in VisualARQ, then compare. Our code has a snap radius field (GuidesDialog) — check that it does the same job.
3. **Only in Top and Perspective views** — status: **differs from help, to watch**. The help says insert point in Top or Perspective only; our earlier try in VisualARQ showed Front also starts and asks for its point. Our code has no view limit. Settle this in VisualARQ.
4. **Link to levels for plain Rhino objects** — status: **to watch** (ours only for our own objects).
5. **Section drawings of guides** — status: **to watch** (help silent).
6. **First label is 1, VisualARQ G1** — status: **differs**. Possible now, if the owner agrees.
7. **Panel while drawing** — status: **differs** (VisualARQ puts the options on the command line). Our choice; ask the owner.
8. **Grid** — status: **to check**. The help has a grid command with Rows, Columns and label names; check that our guide grid has the same settings.

Nothing here waits on OPO.
