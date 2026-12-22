# Parity: where we stand

Counted on 22 December 2026 from the lists 00 to 20, on the code of join4 (f61542e) with the corrections of this branch. Each
line of a list that begins with a dash or a bar counts once, for the status in bold or in its status column. A line that says
"done except" counts as done, a line that is done for one kind and missing for another counts as the first. The counts are of
lines, and the lines are not all the same size, so read them as a guide. Only lists 07 and 14 were read again against the
code on 22 December; the others were counted as they stand.

| List | Done | Differs | Missing | Waits on OPO | Unsure |
|---|---|---|---|---|---|
| [00-toolbar-and-menu](00-toolbar-and-menu.md) | 129 | 17 | 0 | 4 | 0 |
| [01-walls](01-walls.md) | 113 | 22 | 2 | 7 | 0 |
| [02-doors](02-doors.md) | 67 | 15 | 13 | 9 | 2 |
| [03-windows](03-windows.md) | 74 | 13 | 12 | 12 | 0 |
| [04-openings](04-openings.md) | 49 | 10 | 1 | 2 | 0 |
| [05-levels](05-levels.md) | 70 | 12 | 0 | 0 | 1 |
| [06-sections-and-drawings](06-sections-and-drawings.md) | 104 | 12 | 0 | 0 | 4 |
| [07-slabs](07-slabs.md) | 93 | 8 | 3 | 11 | 0 |
| [08-common](08-common.md) | 110 | 19 | 0 | 2 | 2 |
| [09-columns](09-columns.md) | 104 | 18 | 1 | 5 | 5 |
| [10-beams](10-beams.md) | 82 | 15 | 1 | 13 | 7 |
| [11-stairs](11-stairs.md) | 85 | 13 | 4 | 26 | 11 |
| [12-railings](12-railings.md) | 81 | 17 | 4 | 27 | 8 |
| [13-curtain-walls](13-curtain-walls.md) | 92 | 21 | 4 | 29 | 2 |
| [14-roofs](14-roofs.md) | 62 | 14 | 6 | 18 | 2 |
| [15-spaces](15-spaces.md) | 84 | 13 | 1 | 1 | 2 |
| [16-tags](16-tags.md) | 73 | 9 | 1 | 0 | 1 |
| [17-tables](17-tables.md) | 88 | 22 | 0 | 0 | 3 |
| [18-guides](18-guides.md) | 95 | 10 | 0 | 0 | 3 |
| [19-not-started](19-not-started.md) | 110 | 11 | 5 | 7 | 10 |
| [20-grasshopper-styles](20-grasshopper-styles.md) | 20 | 4 | 7 | 0 | 0 |

## The ten missing things that an architect would miss most

In this order. "OPO" says that the engine must give it first (`target/opo-roofs.md`, `target/opo-openings.md` and the library issues named in the lists).

1. **Roofs of any outline**, from curves or surfaces, with a slope and an edge cut for each edge (`14-roofs.md`). Waits on OPO: its roof is a rectangle, or a hip over an L with two equal arms.
2. **Curved walls and slabs**: arcs, circles and free curves (`01-walls.md`, opo 70; `07-slabs.md`, opo 65). Skipped with a message today.
3. **Sloped slabs, walls with a sloped or stepped top, and exploding a roof into slabs** (`07-slabs.md`, `01-walls.md`, `14-roofs.md`). The newer OPO has the first two (library 145, 152, 165 and 191, closed); it is not taken in yet.
4. **Spiral stairs** and the stairs that wait on OPO (`11-stairs.md`, library issue 146).
5. **Top and bottom offsets of the layers of a wall** (`01-walls.md`, library 154), and the bottom offset of a level (`05-levels.md`).
6. **Openings in curtain walls** (`04-openings.md`, `13-curtain-walls.md`). Ours to build.
7. **Roofs and slabs that cut each other, and normal layers that join** (`14-roofs.md`, `07-slabs.md`, `01-walls.md`).
8. **Styles from a Grasshopper definition for walls, slabs, stairs, railings, curtain walls, tags and tables** (`20-grasshopper-styles.md`). Columns, beams, doors and windows have them.
9. **The cut depth of a door** (`02-doors.md`): the setting is saved and does nothing. OPO can do it.
10. **The IFC tag of plain Rhino objects, and own fields in IFC** (`01-walls.md`, `33-export.md`).
