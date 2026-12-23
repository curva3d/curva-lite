# Work list: Complete door and window options

Source: docs/parity/production-list.md (lines marked missing or waiting on OPO). Missing lines come first, then waiting lines in file order. Each line: parity file and line, what it needs, and the OPO part it uses (from the production list). Check each line against its behaviour note in docs/behaviour before building.

Lines: 43

- [ ] `02-doors.md:34` (missing) In a curtain wall — missing. Listed under "Later" in description 15. *no OPO part named*
- [ ] `02-doors.md:49` (missing) All of it — missing. Not in description. *no OPO part named*
- [ ] `02-doors.md:130` (missing) New asks in steps for the parts and sizes — missing. *no OPO part named*
- [ ] `02-doors.md:132` (missing) Parts are added and deleted in a tree with a right-click menu or buttons — missing. *no OPO part named*
- [ ] `02-doors.md:134` (missing) Open it from an object: command, right-click menu, or a double click with Alt, Shift or Ctrl — missing: there is nothing to open *no OPO part named*
- [ ] `02-doors.md:158` (missing) Width and depth; add or delete — missing. It is a part of its own for attributes (door_parts.rs). *no OPO part named*
- [ ] `02-doors.md:201` (missing) The hole in a curtain wall — missing. *no OPO part named*
- [ ] `03-windows.md:33` (missing) In a curtain wall — missing. Listed under "Later". *no OPO part named*
- [ ] `03-windows.md:124` (missing) New asks in steps for the parts and sizes — missing. *no OPO part named*
- [ ] `03-windows.md:126` (missing) Parts are added and deleted in a tree with a right-click menu or buttons — missing. *no OPO part named*
- [ ] `03-windows.md:143` (missing) List of named sizes: add, delete, rename, edit — missing: ours has one width and height for each style. Tried as for doors. Desc *no OPO part named*
- [ ] `03-windows.md:204` (missing) The hole in a roof — done; in a slab done; in a curtain wall missing. *no OPO part named*
- [ ] `04-openings.md:88` (missing) Opening side — missing on purpose: nothing shows it, also in VisualARQ. The owner has not seen this reason yet. *no OPO part named*
- [ ] `02-doors.md:141` (waits on OPO) Kind of opening: swing or sliding — waits on OPO (library 147). *OPO: library 147*
- [ ] `02-doors.md:142` (waits on OPO) Sliding leaves in one line — waits on OPO (library 147). *OPO: library 147*
- [ ] `02-doors.md:143` (waits on OPO) Shape of the hole: rectangle, circle, quarter arc, pointed arch, round arch (the five that were seen) — waits on OPO (library 15 *OPO: library 151*
- [ ] `02-doors.md:144` (waits on OPO) Shape from a curve of one's own — waits on OPO (library 151) for doors; openings: see 04-openings.md. *OPO: library 151*
- [ ] `02-doors.md:162` (waits on OPO) One or more leaves — waits on OPO (library 147): always one. *OPO: library 147*
- [ ] `02-doors.md:164` (waits on OPO) Fixed leaf, which does not open — waits on OPO (library 151). *OPO: library 151*
- [ ] `02-doors.md:165` (waits on OPO) Width: automatic, a percentage, or a fixed width — automatic done (the leaf fills the frame); a percentage or a fixed width —  *OPO: library 151*
- [ ] `02-doors.md:178` (waits on OPO) A glass in a leaf (a new leaf has none) — waits on OPO (library 147). *OPO: library 147*
- [ ] `02-doors.md:179` (waits on OPO) Frame around the glass, with a width; can be left out — waits on OPO (library 147). *OPO: library 147*
- [ ] `02-doors.md:180` (waits on OPO) Muntins: how many, and their width — waits on OPO (library 147). *OPO: library 147*
- [ ] `03-windows.md:61` (waits on OPO) Maximum aperture  50% (tried)  50%, 0 to 100  done as a setting (leaf_place.rs a_window_has_apertures_that_are_not_drawn_yet);  *OPO: library 133*
- [ ] `03-windows.md:108` (waits on OPO) Maximum aperture — waits on OPO (library 133: no value for it in window-casement; request text in targetopo-request-doors.md). *OPO: library 133*
- [ ] `03-windows.md:109` (waits on OPO) Aperture — waits on OPO (library 133): no leaf that is open in 3D. In plan it could be there without it. *OPO: library 133*
- [ ] `03-windows.md:136` (waits on OPO) Sliding leaves in one line — waits on OPO. Library issue 158. *OPO part not named*
- [ ] `03-windows.md:137` (waits on OPO) Hung: sliding up and down — waits on OPO (library 148). *OPO: library 148*
- [ ] `03-windows.md:140` (waits on OPO) Shape: any outline with straight sides — done: a_style_with_a_shape_gives_every_window_of_it_that_shape_at_its_own_size. Circle, *OPO: library 153*
- [ ] `03-windows.md:141` (waits on OPO) Shape from a curve of one's own, with straight sides — done: an_upright_curve_in_a_wall_gives_a_window_with_its_shape_and_its_ho *OPO part not named*
- [ ] `03-windows.md:155` (waits on OPO) Width and depth; add or delete — waits on OPO (library 151). Not in description. *OPO: library 151*
- [ ] `03-windows.md:159` (waits on OPO) One or more — waits on OPO (library 151): at most three. *OPO: library 151*
- [ ] `03-windows.md:162` (waits on OPO) Width of a leaf: automatic, a percentage, or fixed — waits on OPO (library 151): ours are always equal. Not in description. *OPO: library 151*
- [ ] `03-windows.md:181` (waits on OPO) Depth, inside and outside apart — waits on OPO (library 151): ours has one value for both. *OPO: library 151*
- [ ] `03-windows.md:182` (waits on OPO) Thickness — waits on OPO (library 151). *OPO: library 151*
- [ ] `03-windows.md:183` (waits on OPO) Extension past the sides, inside and outside apart — waits on OPO (library 151): OPO's are 10 and 20 mm. Not in description. *OPO: library 151*
- [ ] `03-windows.md:184` (waits on OPO) Sill cut out of the wall — waits on OPO (library 137): it lies in the wall (docs/architecture.md). *OPO: library 137*
- [ ] `03-windows.md:211` (waits on OPO) Swing at its maximum aperture — waits on OPO (library 133). Ours has one swing, as nine straight lines (library 137). *OPO: library 133, library 137*
- [ ] `04-openings.md:45` (waits on OPO) All of it — done for upright and level closed curves with straight sides (HoleStyleTests, core hole_styles.rs an_upright_curve_i *OPO part not named*
- [ ] `04-openings.md:99` (waits on OPO) Attributes of the style — done (HoleStyleTests.DoorAndOpeningStylesHaveAnAttributesTab). Of its frame: waits on OPO, an opening  *OPO: library 151*
- [ ] `04-openings.md:103` (waits on OPO) Frame: add or delete, width and depth — waits on OPO: OPO's opening has no frame (library 151). *OPO: library 151*
- [ ] `04-openings.md:104` (waits on OPO) Frame depth that follows the wall — waits on OPO, with the frame. *OPO part not named*
- [ ] `04-openings.md:147` (waits on OPO) 1. Openings in curtain walls: waits on OPO, which can give whole cells another object but cannot cut a hole of any size or place ( *OPO part not named*
