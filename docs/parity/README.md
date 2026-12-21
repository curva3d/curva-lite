# Parity: where we stand

Counted on 21 December 2026 from the lists 00 to 20, on the code of join3 (774a91d) with the corrections of this branch. Each line of a list that
begins with a dash or a bar counts once, for the first status it names. A line that says "done except" counts as done, a line that is done for one
kind and missing for another counts as the first. The counts are of lines, and the lines are not all the same size, so read them as a guide.
Lists 02 and 03 (doors and windows) are being worked on by someone else and were not corrected here. Lists 06 to 20 were not read line by line in
this pass; only the lines named in the commit message were checked against code and tests.

| List | Done | Differs | Missing | Waits on OPO | Unsure |
|---|---|---|---|---|---|
| [00-toolbar-and-menu](00-toolbar-and-menu.md) | 129 | 15 | 2 | 4 | 0 |
| [01-walls](01-walls.md) | 111 | 22 | 6 | 7 | 0 |
| [02-doors](02-doors.md) | 64 | 12 | 17 | 9 | 2 |
| [03-windows](03-windows.md) | 71 | 10 | 17 | 12 | 0 |
| [04-openings](04-openings.md) | 48 | 9 | 2 | 2 | 0 |
| [05-levels](05-levels.md) | 63 | 10 | 4 | 0 | 3 |
| [06-sections-and-drawings](06-sections-and-drawings.md) | 94 | 11 | 7 | 0 | 5 |
| [07-slabs](07-slabs.md) | 91 | 9 | 4 | 13 | 0 |
| [08-common](08-common.md) | 110 | 19 | 0 | 2 | 2 |
| [09-columns](09-columns.md) | 103 | 17 | 1 | 6 | 5 |
| [10-beams](10-beams.md) | 81 | 15 | 2 | 14 | 7 |
| [11-stairs](11-stairs.md) | 84 | 12 | 4 | 27 | 11 |
| [12-railings](12-railings.md) | 80 | 16 | 4 | 28 | 8 |
| [13-curtain-walls](13-curtain-walls.md) | 92 | 19 | 4 | 30 | 2 |
| [14-roofs](14-roofs.md) | 56 | 8 | 7 | 23 | 3 |
| [15-spaces](15-spaces.md) | 80 | 16 | 2 | 1 | 2 |
| [16-tags](16-tags.md) | 72 | 9 | 1 | 0 | 1 |
| [17-tables](17-tables.md) | 85 | 24 | 1 | 0 | 3 |
| [18-guides](18-guides.md) | 95 | 10 | 0 | 0 | 3 |
| [19-not-started](19-not-started.md) | 84 | 8 | 5 | 7 | 8 |
| [20-grasshopper-styles](20-grasshopper-styles.md) | 20 | 3 | 7 | 0 | 0 |

## The ten missing things that an architect would miss most

In this order. "OPO" says that the engine must give it first (`target/opo-roofs.md`, `target/opo-openings.md` and the library issues named in the lists).

1. **Roofs of any outline**, from curves, surfaces or a boundary with Add and Subtract boundary, and a slope for each edge (`14-roofs.md`, `00-toolbar-and-menu.md`). Waits on OPO: its roof is one rectangle.
2. **Curved walls**: arcs, circles and free curves (`01-walls.md`, opo 70). Skipped with a message today.
3. **Clean section lines**: no line between layers of walls, slabs and beams that are cut the same (`01-walls.md`, `07-slabs.md`, `10-beams.md`). Ours draws them.
4. **Openings and skylights in roofs**, and openings of any size in curtain walls (`04-openings.md`, `14-roofs.md`, `13-curtain-walls.md`).
5. **Spiral stairs** and the stairs that wait on OPO (`11-stairs.md`, `00-toolbar-and-menu.md`).
6. **Top and bottom offsets of the layers of a wall** (`01-walls.md`, library 154), and the bottom offset of a level (`05-levels.md`).
7. **Styles from a Grasshopper definition for walls, doors, windows, slabs, stairs, railings, curtain walls, tags and tables** (`20-grasshopper-styles.md`). Columns and beams have them.
8. **Roofs and slabs with a slope, and exploding a roof into slabs** (`14-roofs.md`, library issues 145, 165 and 191; `07-slabs.md`).
9. **The IFC tag and the function of a layer** (none, structure, insulation, finish, decoration) (`01-walls.md`).
10. **Tables of plain Rhino objects** by their own parameters (`17-tables.md`).
