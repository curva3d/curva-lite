# Work list: Build roofs of any shape

Source: docs/parity/production-list.md (lines marked missing or waiting on OPO). Missing lines come first, then waiting lines in file order. Each line: parity file and line, what it needs, and the OPO part it uses (from the production list). Check each line against its behaviour note in docs/behaviour before building.

Lines: 21

- [ ] `14-roofs.md:96` (missing) Isocurve density, show isocurves. Not in description *Roofs thread (Build roofs of any shape)*
- [ ] `14-roofs.md:144` (missing) Style made from a Grasshopper definition. Not in description *Roofs thread (Build roofs of any shape)*
- [ ] `00-toolbar-and-menu.md:112` (waits on OPO) From surface  nothing: same reason  waits on OPO (14-roofs.md) *OPO part not named*
- [ ] `14-roofs.md:55` (waits on OPO) From closed curves with straight edges, any other outline  waits on OPO  Any outline needs a straight skeleton: target/opo-roofs *OPO part not named*
- [ ] `14-roofs.md:56` (waits on OPO) From closed curves with curved edges  waits on OPO  Item 6 there *OPO part not named*
- [ ] `14-roofs.md:57` (waits on OPO) A type that does not fit the curve  waits on OPO  Roofs from any outline or curve need a straight skeleton in OPO; the three for *OPO part not named*
- [ ] `14-roofs.md:64` (waits on OPO) A roof from surfaces of any shape  waits on OPO  Same reason as curves *OPO part not named*
- [ ] `14-roofs.md:65` (waits on OPO) Type Composite, which stays  waits on OPO  The same *OPO part not named*
- [ ] `14-roofs.md:74` (waits on OPO) Edge cut  waits on OPO  OPO cuts plumb only; flat and square: target/opo-roofs.md item 3 *OPO part not named*
- [ ] `14-roofs.md:109` (waits on OPO) Slope: one for each side  waits on OPO  Item 2 in target/opo-roofs.md *OPO part not named*
- [ ] `14-roofs.md:110` (waits on OPO) Edge cut: flat, plumb or square  waits on OPO  Item 3 *OPO part not named*
- [ ] `14-roofs.md:113` (waits on OPO) Top cut height, where a hip roof ends flat  waits on OPO  Item 3 *OPO part not named*
- [ ] `14-roofs.md:114` (waits on OPO) Place of the ridge, gable  waits on OPO  The ridge is in the middle *OPO part not named*
- [ ] `14-roofs.md:142` (waits on OPO) Edge cut  waits on OPO  Item 3 *OPO part not named*
- [ ] `14-roofs.md:154` (waits on OPO) Points for the place or the direction of the ridge  waits on OPO  Item 2 *OPO part not named*
- [ ] `14-roofs.md:157` (waits on OPO) A roof from a surface has no boundary points  waits on OPO  *OPO part not named*
- [ ] `14-roofs.md:190` (waits on OPO) A slab for each slope  waits on OPO  Sloped slabs are in the newer OPO (library 145, 165 and 191, closed); the pin of this code  *OPO: library 145*
- [ ] `14-roofs.md:191` (waits on OPO) Button and menu  waits on OPO  *OPO part not named*
- [ ] `14-roofs.md:204` (waits on OPO) Roofs that come close to each other are cut where they meet  waits on OPO  Item 5 *OPO part not named*
- [ ] `14-roofs.md:205` (waits on OPO) Layers of roofs and walls meet as slabs and walls do  waits on OPO  Item 5 *OPO part not named*
- [ ] `14-roofs.md:206` (waits on OPO) Walls that reach up to the roof  waits on OPO  WallExtend refuses a roof (extend.rs). Library 152 is closed; needs the newer OPO *OPO part not named*
