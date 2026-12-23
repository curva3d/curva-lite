# Behaviour checklist: tags and annotations (public help, and Curva Lite today)

Source: help.visualarq.com/documentation-tools/tag/ and tag-styles/; documentation-tools/annotation/ and annotation-styles/ (read 22 Dec 2026). Flat tag-styles and annotation-styles addresses returned 404; the nested ones work. **To watch** = the help does not answer it.

## Tags (from help)
- [ ] Command vaTag. Insert dialog, then a tag style. Either multi-select objects first (tags placed automatically), or use the Point option, select an object, specify the insert point, repeat.
- [ ] Options: Orientation (Vertical, Horizontal, Aligned); Fixed position (on or off). Defaults: not in help.
- [ ] Style (vaTagStyles): Attributes; Geometry (Rounded, Rectangular, Hexagonal, From block); Label Contents; Parameters.
- [ ] Contents syntax: %<element.tag>%, %<element.parameters["Name"]>%, and common properties (height, width, area, volume, length).
- [ ] Edit: vaProperties, vaStyleProperties, right-click > Tag > Properties, double-click. Tags move with their object unless Fixed position is on.
- [ ] Plan: tags sit on the World Top construction plane; they cannot show in elevation views. In plan, with a level cut plane active, only tags on that level show.
- [ ] **to watch:** whether the tag text updates when a property changes (help does not say); tags in section views.

## Annotations (from help)
- [ ] Command vaAnnotation. Insert dialog, style and options, left-click insertion point, orientation by cursor, click again. ENTER or ESC cancels.
- [ ] Options: Alignment (base point; Top, Middle, Bottom with Left, Center, Right); Rotation (angle). Defaults: not in help.
- [ ] Style (vaAnnotationStyles): new style from blocks ("Annotation style") or a Grasshopper style. Attributes, Blocks (2D; Import button), Parameters.
- [ ] Edit: vaAnnotationStyles, vaStyleProperties, right-click, Alt/Shift/Ctrl double-click. Delete only when unused.
- [ ] One control point at the insertion position. Blocks define the plan and model representation.
- [ ] **to watch:** whether annotations update; section display; dimensions and text tools (the help has no separate page for them in the list we read).

## Curva Lite today (from docs/parity/16-tags.md; annotation commands exist in code: AnnotationCommand.cs, AnnotationStylesCommand.cs)

Missing or open lines, most visible to an architect first:
1. **Parameters of Grasshopper tag styles** — status: **missing**. The help lists Grasshopper styles for annotations; for tags the help's style tabs list Parameters. Possible now if the owner wants it.
2. **Automatic distance of a tag** — status: **to watch**. Ours places a tag clear of its object; the help gives no number.
3. **Tag link to levels or guides** — status: **to watch**. The help does not say what the link does for a tag.
4. **Start style** — status: **differs**. Ours: a rounded frame showing the Tag field, 150 mm text. Help: the Geometry choices are Rounded, Rectangular, Hexagonal, From block. Check our frame choices against these four.
5. **Tag in plan only on the current level** — status: **to check** against our code.
6. **Model scale of text** — status: **differs** (ours keeps size in the model and on a layout). Not in help.
7. **Right-click menu of a tag** — status: **differs** (Rhino limit; double-click and the Properties panel do the same).
8. **Annotation: Alignment and Rotation options** — status: **to check** against AnnotationCommand.cs.

Nothing here waits on OPO.
