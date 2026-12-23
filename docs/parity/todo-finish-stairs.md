# Work list: Finish stairs

Source: docs/parity/production-list.md (lines marked missing or waiting on OPO). Missing lines come first, then waiting lines in file order. Each line: parity file and line, what it needs, and the OPO part it uses (from the production list). Check each line against its behaviour note in docs/behaviour before building.

Lines: 30

- [ ] `11-stairs.md:85` (missing) A style made by Grasshopper. Only column and beam styles. docs/parity/20-grasshopper-styles.md *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `11-stairs.md:170` (missing) Parts of a style in a tree, with arrows to move them up and down. One page of values. Not in description *no OPO part named*
- [ ] `11-stairs.md:171` (missing) Style made from a Grasshopper definition, with a wizard of 4 steps, and editing it again. Only column and beam styles.  *Grasshopper styles (agents/style-parts), not confirmed by a running thread*
- [ ] `11-stairs.md:249` (missing) A column can be extended to a stair. See 09-columns.md *no OPO part named*
- [ ] `11-stairs.md:24` (waits on OPO) Button Spiral Stair  waits on OPO  OPO makes no spiral stair: library issue 146 *OPO: library issue 146*
- [ ] `11-stairs.md:49` (waits on OPO) Two flights in one line with a landing between them  waits on OPO  OPO makes no landing in a straight line. Library issue 138, p *OPO part not named*
- [ ] `11-stairs.md:50` (waits on OPO) A turn of 120 degrees or more at one landing  waits on OPO  Refused with a message. OPO cannot make it (docs/architecture.md). L *OPO part not named*
- [ ] `11-stairs.md:66` (waits on OPO) Spiral stair from a button or an option  waits on OPO  OPO's stair-spiral is only planned. Library issue 146. docs/behaviour/34  *OPO part not named*
- [ ] `11-stairs.md:67` (waits on OPO) Turning angle, at most 360 degrees  waits on OPO  Library issue 146. Starting value: to try in VisualARQ *OPO part not named*
- [ ] `11-stairs.md:68` (waits on OPO) Radius  waits on OPO  Library issue 146. Starting value: to try in VisualARQ *OPO part not named*
- [ ] `11-stairs.md:69` (waits on OPO) Clockwise, yes or no  waits on OPO  Library issue 146. Starting value: to try in VisualARQ *OPO part not named*
- [ ] `11-stairs.md:70` (waits on OPO) More than one full turn needs a second spiral on top  waits on OPO  Library issue 146 *OPO part not named*
- [ ] `11-stairs.md:79` (waits on OPO) Type Balanced: no landing at a turn, the steps turn with it  waits on OPO  Tried: with the pinned OPO, an object with corners=wi *OPO: library issue 146*
- [ ] `11-stairs.md:91` (waits on OPO) Spiral  waits on OPO  Library issue 146 *OPO part not named*
- [ ] `11-stairs.md:113` (waits on OPO) It changes to other fields for a spiral stair  waits on OPO  OPO makes no spiral stair: library issue 146 *OPO: library issue 146*
- [ ] `11-stairs.md:134` (waits on OPO) Slab thickness at the top, to meet the floor there  waits on OPO  OPO's stair has one waist thickness. Request in opo-missing-2. *OPO part not named*
- [ ] `11-stairs.md:135` (waits on OPO) Slab thickness at the bottom, to meet the floor there  waits on OPO  The same *OPO part not named*
- [ ] `11-stairs.md:136` (waits on OPO) Landing thickness  waits on OPO  Ours is thicker than the slab by a riser and the slope: 384 mm for a 150 mm slab. Library issue *OPO part not named*
- [ ] `11-stairs.md:153` (waits on OPO) A flight can be steps or a flat landing  waits on OPO  OPO makes no landing in a straight line: library issue 138, point 3 *OPO: library issue 138*
- [ ] `11-stairs.md:154` (waits on OPO) A landing can be flat or made of steps  waits on OPO  Winders fail in the pinned OPO: library issue 146 *OPO: library issue 146*
- [ ] `11-stairs.md:155` (waits on OPO) A landing with a straight or a curved inner edge  waits on OPO  Library issue 150. The description has curved landings under Lat *OPO part not named*
- [ ] `11-stairs.md:156` (waits on OPO) A landing with a straight or a curved outer edge  waits on OPO  The same *OPO part not named*
- [ ] `11-stairs.md:179` (waits on OPO) Slab: leave it out, or add it again  waits on OPO  OPO's stair always has a slab. Library issue 138, point 2 *OPO part not named*
- [ ] `11-stairs.md:180` (waits on OPO) Type: Default (landings) or Balanced (winders)  waits on OPO  Landings only. Winders fail in the pinned OPO ("winder_soffits has *OPO: library issue 146*
- [ ] `11-stairs.md:181` (waits on OPO) Tread board: on or off, thickness  waits on OPO  Library issue 138, point 2 *OPO part not named*
- [ ] `11-stairs.md:182` (waits on OPO) Tread board: nosing, how far it sticks out  waits on OPO  Library issue 138, point 2. The nosing that OPO has is only a line in  *OPO part not named*
- [ ] `11-stairs.md:183` (waits on OPO) Riser board: on or off, thickness  waits on OPO  Library issue 138, point 2 *OPO part not named*
- [ ] `11-stairs.md:188` (waits on OPO) Material, layer, colours and fill for the slab, treads and risers apart  waits on OPO  OPO makes the stair as one solid, so ther *OPO part not named*
- [ ] `11-stairs.md:199` (waits on OPO) Points of a spiral stair  waits on OPO  Library issue 146. To try in VisualARQ *OPO part not named*
- [ ] `11-stairs.md:258` (waits on OPO) Treads and risers show in 3D, elevation and section, not in plan  waits on OPO  Library issue 138, point 2 *OPO part not named*
