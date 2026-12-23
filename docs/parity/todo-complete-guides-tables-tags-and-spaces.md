# Work list: Complete guides, tables, tags and spaces (also curtain walls, doors and windows in them, IFC)

Source: docs/parity/production-list.md (lines marked missing or waiting on OPO). Missing lines come first, then waiting lines in file order. Each line: parity file and line, what it needs, and the OPO part it uses (from the production list). Check each line against its behaviour note in docs/behaviour before building.

Lines: 54

- [ ] `08-common.md:89` (missing) New style from a Grasshopper definition: choose the file, general values, geometry, parameters — done for columns and beams (the *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `13-curtain-walls.md:156` (missing) Parts of a style in a tree, with arrows to move them up and down. One page of values. Not in description *no OPO part named*
- [ ] `15-spaces.md:125` (missing) Attributes: model scale of the text. Not in description *Spaces, guides, tags and tables thread (new)*
- [ ] `16-tags.md:107` (missing) Parameters of Grasshopper styles. Not in description. Rechecked at ec3c69e: no Grasshopper reference in tag*.rs, Tag*.c *Spaces, guides, tags and tables thread (new)*
- [ ] `19-not-started.md:114` (missing) Style made from a Grasshopper definition, which can have parts. Ours: Grasshopper styles exist for columns and beams on *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `19-not-started.md:157` (missing) Style made from a Grasshopper definition, with text that follows the model. Ours: Grasshopper styles exist for columns  *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `19-not-started.md:178` (missing) New style from a Grasshopper file, with the wizard of 4 steps. GrasshopperStyleTests.TheWizardGoesTh *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `19-not-started.md:183` (missing) Inputs that read the text height, alignment and font of the style. Annotations have no Grasshopper style yet *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `19-not-started.md:184` (missing) Profile on Auto: the box around a door or window cuts the wall. Doors and windows have no Grasshopper style yet *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `19-not-started.md:185` (missing) Named groups in the file sort the parameters in the wizard. 20-grasshopper-styles.md: no groups in this version *no OPO part named*
- [ ] `00-toolbar-and-menu.md:85` (waits on OPO) Spiral stair  nothing: Stair has no such option, and the engine has no spiral stair. A request for OPO (re-read on 21 December 20 *OPO part not named*
- [ ] `00-toolbar-and-menu.md:111` (waits on OPO) From curve  nothing: OPO's roof is a rectangle  waits on OPO (14-roofs.md) *OPO part not named*
- [ ] `00-toolbar-and-menu.md:115` (waits on OPO) Explode into slabs  nothing: needs a sloped slab  waits on OPO (14-roofs.md) *OPO part not named*
- [ ] `08-common.md:23` (waits on OPO) Profile from curve, profile manager  ProfileFromCurve, Profiles, OwnProfileTests  done for columns and beams. For doors, windows *OPO: library#207*
- [ ] `08-common.md:66` (waits on OPO) Page with the IFC tag: type and values — waits on OPO: the writer takes no plain Rhino geometry with a type (opo-rs#118). *OPO: opo-rs#118*
- [ ] `08-common.md:216` (waits on OPO) With an arc between the two: for walls it waits on OPO (no issue for a corner with an arc; opo#70 is the nearest, target/opo-missi *OPO: opo#70, opo#65*
- [ ] `13-curtain-walls.md:65` (waits on OPO) Arcs and free curves, flat  waits on OPO  Ours skips them with a message. OPO issue 65. docs/behaviour/34 *OPO part not named*
- [ ] `13-curtain-walls.md:83` (waits on OPO) A leaning one, or with an outline that is not a rectangle  waits on OPO  OPO has upright rectangles. Opo issue 67 *OPO part not named*
- [ ] `13-curtain-walls.md:165` (waits on OPO) Panels curved or flat on a curved path  waits on OPO  OPO issue 65 asks for flat panels first. Not in description *OPO part not named*
- [ ] `13-curtain-walls.md:166` (waits on OPO) Place of the panels in the frame: interior, centre, exterior  waits on OPO  Gap behind glass only. OPO's glass_plane moves the f *OPO part not named*
- [ ] `13-curtain-walls.md:172` (waits on OPO) Type 1, a fixed number of columns and rows  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:173` (waits on OPO) Type 1: keep the number when the wall is extended to a surface  waits on OPO  Type 1 itself waits (library issue 140). Ours keep *OPO: library issue 140*
- [ ] `13-curtain-walls.md:176` (waits on OPO) Type 2: switch the width or the height off, for one cell in that direction  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:177` (waits on OPO) Type 2: last cell of a row stretched to fit, or cut  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:179` (waits on OPO) Type 2: grid counted from the start, the middle or the end  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:184` (waits on OPO) Type 5, one panel without division  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:191` (waits on OPO) Empty cell  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:192` (waits on OPO) Another curtain wall style inside a cell  waits on OPO  OPO makes one grid; its overrides change a cell's panel, not its frame.  *OPO part not named*
- [ ] `13-curtain-walls.md:194` (waits on OPO) Panel thickness 0, drawn as one surface  waits on OPO  The panel thickness is glass_thickness, at least 6 mm in OPO, and OPO has *OPO part not named*
- [ ] `13-curtain-walls.md:195` (waits on OPO) Gap between panels  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:202` (waits on OPO) A frame of its own, with one profile for top and bottom and another for the sides  waits on OPO  Ours uses the mullions and tran *OPO part not named*
- [ ] `13-curtain-walls.md:203` (waits on OPO) Leave the frame out  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:204` (waits on OPO) Profile from the list, or your own, with its sizes  waits on OPO  Boxes only. Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:205` (waits on OPO) Turn of the profile  waits on OPO  Library issue 157 *OPO part not named*
- [ ] `13-curtain-walls.md:212` (waits on OPO) Leave the mullions out  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:213` (waits on OPO) Profile of your own  waits on OPO  Library issue 140 *OPO part not named*
- [ ] `13-curtain-walls.md:214` (waits on OPO) Turn of the profile  waits on OPO  Library issue 157 *OPO part not named*
- [ ] `13-curtain-walls.md:220` (waits on OPO) Supports, any number, upright or level  waits on OPO  The curtain wall objects of OPO have no supports. Request in opo-missing-2 *OPO part not named*
- [ ] `13-curtain-walls.md:221` (waits on OPO) Where they stand: at the start, at the end, in between  waits on OPO  The same *OPO part not named*
- [ ] `13-curtain-walls.md:222` (waits on OPO) Distance from the panels, along and across  waits on OPO  The same *OPO part not named*
- [ ] `13-curtain-walls.md:223` (waits on OPO) Profile, its sizes and its turn  waits on OPO  The same *OPO part not named*
- [ ] `13-curtain-walls.md:241` (waits on OPO) Top point: lean the curtain wall to one side  waits on OPO  The curtain wall of our OPO has no value for it; that of the newer l *OPO part not named*
- [ ] `13-curtain-walls.md:242` (waits on OPO) A curtain wall from a curve has the points of that curve  waits on OPO  Needs curved ones: OPO issue 65 *OPO part not named*
- [ ] `13-curtain-walls.md:260` (waits on OPO) Extend up to what is above, and take its shape  waits on OPO  A level top reaches a slab or surface. A sloped one needs an outli *OPO: opo issue 67*
- [ ] `13-curtain-walls.md:262` (waits on OPO) Only the covered part extends (tried)  waits on OPO  Needs a step in OPO. No open issue: in opo-missing-2.md *OPO part not named*
- [ ] `13-curtain-walls.md:291` (waits on OPO) Transoms run into the post at an inner corner  waits on OPO  Library issue 140, point 1 *OPO part not named*
- [ ] `19-not-started.md:116` (waits on OPO) Styles ready in a new file  waits on OPO  The description takes them from OPO's library, which has no furniture, tree or person  *OPO part not named*
- [ ] `19-not-started.md:199` (waits on OPO) Curves written as polylines  waits on OPO (opo-rs 118)  Starting value: to try in VisualARQ *OPO: opo-rs 118*
- [ ] `19-not-started.md:200` (waits on OPO) Surfaces written as meshes  waits on OPO (opo-rs 118)  Starting value: to try in VisualARQ *OPO: opo-rs 118*
- [ ] `19-not-started.md:201` (waits on OPO) Objects with their data, or geometry only  waits on OPO (opo-rs 118)  Starting value: to try in VisualARQ *OPO: opo-rs 118*
- [ ] `19-not-started.md:202` (waits on OPO) An IFC type for each layer, and layers left out by a tick  waits on OPO  The writer takes no plain Rhino geometry with a type (o *OPO: opo-rs#118*
- [ ] `19-not-started.md:204` (waits on OPO) The page IFC Tag for plain Rhino objects: type by layer, not exported, proxy, or one of about 40 types  waits on OPO  The same:  *OPO: opo-rs#118*
- [ ] `19-not-started.md:205` (waits on OPO) Its fields name, description and tag  waits on OPO (opo-rs 118)  *OPO: opo-rs 118*
- [ ] `19-not-started.md:244` (waits on OPO) Furniture, elements, annotations. FurnitureTests.TheSelectCommandsOfFurnitureElementsAndAnnotationsTakeOnlyTheirOwnKind. R *OPO: library#136*
