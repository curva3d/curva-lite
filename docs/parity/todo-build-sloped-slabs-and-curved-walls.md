# Work list: Build sloped slabs and curved walls

Source: docs/parity/production-list.md (lines marked missing or waiting on OPO). Missing lines come first, then waiting lines in file order. Each line: parity file and line, what it needs, and the OPO part it uses (from the production list). Check each line against its behaviour note in docs/behaviour before building.

Lines: 24

- [ ] `01-walls.md:173` (missing) New from a Grasshopper definition — missing: not in the first version, which has columns and beams only (docs/behaviour/42). *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `07-slabs.md:147` (missing) New from a Grasshopper definition — missing: not in the first version, which has columns and beams only (docs/behaviour/42). *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `07-slabs.md:224` (missing) Layers that are cut the same way have no line between them — missing: described for walls, slabs and beams, but there are no joi *no OPO part named*
- [ ] `01-walls.md:55` (waits on OPO) Arcs — waits on OPO (opo 70): skipped with a message (CurveTests.OnlyTheArcsOfAPolycurveAreSkipped). Tried: a polyline with arcs *OPO: opo 70*
- [ ] `01-walls.md:56` (waits on OPO) Circles and free curves, as one curved wall — waits on OPO (opo 70): skipped with a message. Tried: a circle gives one closed wa *OPO: opo 70*
- [ ] `01-walls.md:134` (waits on OPO) Top and bottom offset of each layer of this one wall — waits on OPO (library 154). Tried: a positive number goes up and a negati *OPO: library 154*
- [ ] `01-walls.md:196` (waits on OPO) Top offset, so that a layer stops lower or higher — waits on OPO (library 154). Tried: positive is longer, negative shorter. *OPO: library 154*
- [ ] `01-walls.md:197` (waits on OPO) Bottom offset — waits on OPO (library 154). Tried: positive is shorter, negative longer. *OPO: library 154*
- [ ] `01-walls.md:207` (waits on OPO) Points of a curved path — waits on OPO (opo 70), as there are no curved walls. *OPO: opo 70*
- [ ] `01-walls.md:229` (waits on OPO) The edge follows the shape of what is above or below; what is not covered keeps its height (tried, with a step) — done where it  *OPO: library 152*
- [ ] `01-walls.md:249` (waits on OPO) Fillet with radius 0 to join two walls at a corner — done (EditToolTests.TwoWallsMeetInACornerWithAFilletOfNoRadius); with a rad *OPO part not named*
- [ ] `01-walls.md:262` (waits on OPO) Normal layers join normal layers after that — missing: the joints of OPO look only at the core. *OPO: joints look only at the core (no issue cited)*
- [ ] `01-walls.md:269` (waits on OPO) In a curved wall — waits on OPO (opo 70). Tried once: the door stays straight with parallel sides and sits on the chord, so its  *OPO: opo 70*
- [ ] `07-slabs.md:60` (waits on OPO) Curves with arcs, circles and free curves — waits on OPO (opo 65): skipped with a message (FlatAreas). Tried: the edges are true *OPO: opo 65*
- [ ] `07-slabs.md:62` (waits on OPO) Flat curves that are not level, for a sloped slab — waits on OPO (library 145, closed; needs the newer OPO): skipped. Tried: it  *OPO: library 145*
- [ ] `07-slabs.md:73` (waits on OPO) Surfaces with curved edges — waits on OPO (opo 65): skipped with a message. *OPO: opo 65*
- [ ] `07-slabs.md:74` (waits on OPO) Flat surfaces that slope (tried) — waits on OPO (library 145, closed; needs the newer OPO): skipped. *OPO: library 145*
- [ ] `07-slabs.md:86` (waits on OPO) Edge cut  By style, which is Plumb (tried). waits on OPO (library 145, closed; needs the newer OPO) *OPO: library 145*
- [ ] `07-slabs.md:120` (waits on OPO) Edge cut: by style, plumb, square or flat — waits on OPO (library 145, closed; needs the newer OPO). Matters only for a slope. T *OPO: library 145*
- [ ] `07-slabs.md:167` (waits on OPO) The points of a curved boundary — waits on OPO (opo 65), as there are no curved boundaries. *OPO: opo 65*
- [ ] `07-slabs.md:181` (waits on OPO) Curves with arcs — waits on OPO (opo 65): skipped. *OPO: opo 65*
- [ ] `07-slabs.md:196` (waits on OPO) Curves with arcs: round holes — waits on OPO (opo 65). *OPO: opo 65*
- [ ] `07-slabs.md:198` (waits on OPO) In a sloped slab the hole is cut upright — waits on OPO (library 145, closed; needs the newer OPO), as there are no sloped slabs *OPO: library 145*
- [ ] `07-slabs.md:214` (waits on OPO) Tilt a slab — waits on OPO (library 145, closed; needs the newer OPO): it is put back (SlabTests.TiltingIsPutBackAndExplodingLea *OPO: library 145*
