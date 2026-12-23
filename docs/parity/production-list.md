# Production list, 22 December 2026

The one list for production. Every line still open in the parity files is here once, with who owns it. Generated from `docs/parity/*.md` (lines with **missing**, **waits on OPO** or **unsure**), then checked by hand for the code questions below. The help-index verdicts are in `help-index-recheck-22-dec.md`.

## Counts

| Owner group | Lines |
|---|---|
| OPO (waiting; 149 lines, 85 of them without an issue number yet) | 149 |
| To watch (VisualARQ trial, `docs/behaviour/trial-plan-22-dec.md`) | 72 |
| Nobody (missing, no thread named) | 22 |
| Grasshopper styles (agents/style-parts; not confirmed by a running thread) | 17 |
| Roofs thread (Build roofs of any shape) | 2 |
| Spaces, guides, tags and tables thread (new) | 2 |
| **Total open** (parity-file lines) | **264** |
| Plus one line the code check found and the parity files do not have yet: curtain wall Supports, counted under Nobody | 1 |

Missing: 43 (22 nobody, 17 Grasshopper, 2 roofs, 2 spaces/tags/tables). Waiting on OPO: 149. To watch: 72.

## Code checks done for this list (22 Dec)

- **Plan-only block** (`19-not-started.md`, line 113): the rule is in the code and tested. `FurnitureTests.AFloorPlanShowsTheBlockForPlansAndEveryOtherViewTheBlockForTheModel` shows the plan block in Top and not in Front or Perspective, which matches the help. The case of a block with no model block at all has no test. Status: to watch / test.
- **Curtain wall Supports component**: not in the code. No support code in the curtain wall files. Status: missing, nobody. It was not in our parity list before; it is now in the list below.
- **Wall and edit-tool lines the help confirms**: each command exists in the code: `WallSolidCommands` (wall from solid), `SetPathCommand` (set path), `ExtendCommand` (wall extend), `FlipDirectionCommand`, `SplitObjectsCommand`, `FilletObjectsCommand`, `TakeSolidsCommand` (add and subtract solids), `ExtractSolidsCommand`, `InterferenceCommands`. Joint "auto" is `JointChoice.Automatic` (mitre for the same style, butt for different styles). Behaviour was checked by name only, not by running it.
- **Roof explode** is owned by the roofs thread, not checked here.

## Nobody owns it, and it is possible now (architect first)

1. **Doors and windows in a curtain wall**: the hole and the placing (`02-doors` 201 and 34; `03-windows` 33 and 204). The help says curtain walls are hosts for doors and windows. Check first whether OPO is needed for the hole; if not, it is possible now.
2. **Curtain wall Supports** (new from the help): vertical or horizontal supports, at start, end or middle, with placement offsets. Not in the parity lists before this recheck.
3. **Named size list for windows** (`03-windows` 143): add, delete, rename and edit sizes; ours has one width and height per style. Doors (`02-doors` 158) have the same gap for frame and stop width and depth.
4. **A column extended to a stair** (`11-stairs` 249): the help lists stairs as covering objects for column extend, and our column extend exists (`09-columns`).
5. **Parts of a style in a tree, with arrows to move them up and down**: one shared gap across seven objects (`02-doors` 132, `03-windows` 126, `09-columns` 155, `10-beams` 152, `11-stairs` 170, `12-railings` 148, `13-curtain-walls` 156).
6. **Rails, posts and balusters added and deleted freely** (`12-railings` 157): ours fixes the parts; the help says each kind can be left out.
7. **Opening a door's or window's properties from the object** (`02-doors` 134): the command, the right-click menu, or a double-click with Alt, Shift or Ctrl. There is nothing to open for doors yet.
8. **New asks in steps for parts and sizes** (`02-doors` 130, `03-windows` 124): the wizard-like flow.
9. **Layers cut the same way have no line between them** (`07-slabs` 224): to check; described for walls, slabs and beams.

Items 1 to 8 are the list to build. Item 9 needs a look first.

## Full list

Format: file | line | status | owner. "OPO: no issue cited" means the line names OPO but gives no number; find the issue before the next recheck.

| File | Line | Status | Owner |
|---|---|---|---|
| 00-toolbar-and-menu.md | 85 | waits | OPO: no issue cited |
| 00-toolbar-and-menu.md | 111 | waits | OPO: no issue cited |
| 00-toolbar-and-menu.md | 112 | waits | OPO: no issue cited |
| 00-toolbar-and-menu.md | 115 | waits | OPO: no issue cited |
| 01-walls.md | 55 | waits | OPO: opo 70 |
| 01-walls.md | 56 | waits | OPO: opo 70 |
| 01-walls.md | 134 | waits | OPO: library 154 |
| 01-walls.md | 173 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 01-walls.md | 196 | waits | OPO: library 154 |
| 01-walls.md | 197 | waits | OPO: library 154 |
| 01-walls.md | 207 | waits | OPO: opo 70 |
| 01-walls.md | 229 | waits | OPO: library 152 |
| 01-walls.md | 249 | waits | OPO: no issue cited |
| 01-walls.md | 262 | waits | OPO: joints look only at the core (no issue cited) |
| 01-walls.md | 269 | waits | OPO: opo 70 |
| 02-doors.md | 32 | unsure | To watch (VisualARQ trial) |
| 02-doors.md | 34 | missing | Nobody |
| 02-doors.md | 37 | unsure | To watch (VisualARQ trial) |
| 02-doors.md | 49 | missing | Nobody |
| 02-doors.md | 130 | missing | Nobody |
| 02-doors.md | 132 | missing | Nobody |
| 02-doors.md | 134 | missing | Nobody |
| 02-doors.md | 141 | waits | OPO: library 147 |
| 02-doors.md | 142 | waits | OPO: library 147 |
| 02-doors.md | 143 | waits | OPO: library 151 |
| 02-doors.md | 144 | waits | OPO: library 151 |
| 02-doors.md | 158 | missing | Nobody |
| 02-doors.md | 162 | waits | OPO: library 147 |
| 02-doors.md | 164 | waits | OPO: library 151 |
| 02-doors.md | 165 | waits | OPO: library 151 |
| 02-doors.md | 178 | waits | OPO: library 147 |
| 02-doors.md | 179 | waits | OPO: library 147 |
| 02-doors.md | 180 | waits | OPO: library 147 |
| 02-doors.md | 201 | missing | Nobody |
| 03-windows.md | 33 | missing | Nobody |
| 03-windows.md | 61 | waits | OPO: library 133 |
| 03-windows.md | 108 | waits | OPO: library 133 |
| 03-windows.md | 109 | waits | OPO: library 133 |
| 03-windows.md | 124 | missing | Nobody |
| 03-windows.md | 126 | missing | Nobody |
| 03-windows.md | 136 | waits | OPO: no issue cited |
| 03-windows.md | 137 | waits | OPO: library 148 |
| 03-windows.md | 140 | waits | OPO: library 153 |
| 03-windows.md | 141 | waits | OPO: no issue cited |
| 03-windows.md | 143 | missing | Nobody |
| 03-windows.md | 155 | waits | OPO: library 151 |
| 03-windows.md | 159 | waits | OPO: library 151 |
| 03-windows.md | 162 | waits | OPO: library 151 |
| 03-windows.md | 181 | waits | OPO: library 151 |
| 03-windows.md | 182 | waits | OPO: library 151 |
| 03-windows.md | 183 | waits | OPO: library 151 |
| 03-windows.md | 184 | waits | OPO: library 137 |
| 03-windows.md | 204 | missing | Nobody |
| 03-windows.md | 211 | waits | OPO: library 133, library 137 |
| 04-openings.md | 45 | waits | OPO: no issue cited |
| 04-openings.md | 88 | missing | Nobody |
| 04-openings.md | 99 | waits | OPO: library 151 |
| 04-openings.md | 103 | waits | OPO: library 151 |
| 04-openings.md | 104 | waits | OPO: no issue cited |
| 04-openings.md | 147 | waits | OPO: no issue cited |
| 06-sections-and-drawings.md | 115 | unsure | To watch (VisualARQ trial) |
| 06-sections-and-drawings.md | 133 | unsure | To watch (VisualARQ trial) |
| 06-sections-and-drawings.md | 177 | unsure | To watch (VisualARQ trial) |
| 06-sections-and-drawings.md | 275 | unsure | To watch (VisualARQ trial) |
| 07-slabs.md | 60 | waits | OPO: opo 65 |
| 07-slabs.md | 62 | waits | OPO: library 145 |
| 07-slabs.md | 73 | waits | OPO: opo 65 |
| 07-slabs.md | 74 | waits | OPO: library 145 |
| 07-slabs.md | 86 | waits | OPO: library 145 |
| 07-slabs.md | 120 | waits | OPO: library 145 |
| 07-slabs.md | 147 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 07-slabs.md | 167 | waits | OPO: opo 65 |
| 07-slabs.md | 181 | waits | OPO: opo 65 |
| 07-slabs.md | 196 | waits | OPO: opo 65 |
| 07-slabs.md | 198 | waits | OPO: library 145 |
| 07-slabs.md | 214 | waits | OPO: library 145 |
| 07-slabs.md | 224 | missing | Nobody |
| 08-common.md | 23 | waits | OPO: library#207 |
| 08-common.md | 66 | waits | OPO: opo-rs#118 |
| 08-common.md | 68 | unsure | To watch (VisualARQ trial) |
| 08-common.md | 89 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 08-common.md | 216 | waits | OPO: opo#70, opo#65 |
| 08-common.md | 279 | unsure | To watch (VisualARQ trial) |
| 09-columns.md | 76 | unsure | To watch (VisualARQ trial) |
| 09-columns.md | 77 | unsure | To watch (VisualARQ trial) |
| 09-columns.md | 91 | unsure | To watch (VisualARQ trial) |
| 09-columns.md | 139 | unsure | To watch (VisualARQ trial) |
| 09-columns.md | 155 | missing | Nobody |
| 09-columns.md | 165 | unsure | To watch (VisualARQ trial) |
| 09-columns.md | 197 | unsure | To watch (VisualARQ trial) |
| 09-columns.md | 199 | waits | OPO: no issue cited |
| 09-columns.md | 225 | waits | OPO: no issue cited |
| 10-beams.md | 46 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 62 | waits | OPO: no issue cited |
| 10-beams.md | 63 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 86 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 88 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 89 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 90 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 91 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 117 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 120 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 121 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 122 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 129 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 136 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 152 | missing | Nobody |
| 10-beams.md | 162 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 173 | waits | OPO: no issue cited |
| 10-beams.md | 193 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 200 | unsure | To watch (VisualARQ trial) |
| 10-beams.md | 211 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 24 | waits | OPO: library issue 146 |
| 11-stairs.md | 49 | waits | OPO: no issue cited |
| 11-stairs.md | 50 | waits | OPO: no issue cited |
| 11-stairs.md | 52 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 66 | waits | OPO: no issue cited |
| 11-stairs.md | 67 | waits | OPO: no issue cited |
| 11-stairs.md | 68 | waits | OPO: no issue cited |
| 11-stairs.md | 69 | waits | OPO: no issue cited |
| 11-stairs.md | 70 | waits | OPO: no issue cited |
| 11-stairs.md | 79 | waits | OPO: library issue 146 |
| 11-stairs.md | 85 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 11-stairs.md | 91 | waits | OPO: no issue cited |
| 11-stairs.md | 92 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 93 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 100 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 113 | waits | OPO: library issue 146 |
| 11-stairs.md | 134 | waits | OPO: no issue cited |
| 11-stairs.md | 135 | waits | OPO: no issue cited |
| 11-stairs.md | 136 | waits | OPO: no issue cited |
| 11-stairs.md | 143 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 153 | waits | OPO: library issue 138 |
| 11-stairs.md | 154 | waits | OPO: library issue 146 |
| 11-stairs.md | 155 | waits | OPO: no issue cited |
| 11-stairs.md | 156 | waits | OPO: no issue cited |
| 11-stairs.md | 170 | missing | Nobody |
| 11-stairs.md | 171 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 11-stairs.md | 179 | waits | OPO: no issue cited |
| 11-stairs.md | 180 | waits | OPO: library issue 146 |
| 11-stairs.md | 181 | waits | OPO: no issue cited |
| 11-stairs.md | 182 | waits | OPO: no issue cited |
| 11-stairs.md | 183 | waits | OPO: no issue cited |
| 11-stairs.md | 188 | waits | OPO: no issue cited |
| 11-stairs.md | 197 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 198 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 199 | waits | OPO: no issue cited |
| 11-stairs.md | 214 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 215 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 248 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 249 | missing | Nobody |
| 11-stairs.md | 257 | unsure | To watch (VisualARQ trial) |
| 11-stairs.md | 258 | waits | OPO: no issue cited |
| 12-railings.md | 44 | unsure | To watch (VisualARQ trial) |
| 12-railings.md | 45 | unsure | To watch (VisualARQ trial) |
| 12-railings.md | 46 | unsure | To watch (VisualARQ trial) |
| 12-railings.md | 64 | waits | OPO: no issue cited |
| 12-railings.md | 66 | unsure | To watch (VisualARQ trial) |
| 12-railings.md | 91 | unsure | To watch (VisualARQ trial) |
| 12-railings.md | 92 | unsure | To watch (VisualARQ trial) |
| 12-railings.md | 129 | unsure | To watch (VisualARQ trial) |
| 12-railings.md | 148 | missing | Nobody |
| 12-railings.md | 157 | missing | Nobody |
| 12-railings.md | 169 | waits | OPO: no issue cited |
| 12-railings.md | 170 | waits | OPO: no issue cited |
| 12-railings.md | 173 | waits | OPO: no issue cited |
| 12-railings.md | 221 | waits | OPO: no issue cited |
| 12-railings.md | 247 | unsure | To watch (VisualARQ trial) |
| 13-curtain-walls.md | 65 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 83 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 137 | unsure | To watch (VisualARQ trial) |
| 13-curtain-walls.md | 156 | missing | Nobody |
| 13-curtain-walls.md | 165 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 166 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 172 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 173 | waits | OPO: library issue 140 |
| 13-curtain-walls.md | 176 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 177 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 179 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 184 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 191 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 192 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 194 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 195 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 202 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 203 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 204 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 205 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 212 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 213 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 214 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 220 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 221 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 222 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 223 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 241 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 242 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 260 | waits | OPO: opo issue 67 |
| 13-curtain-walls.md | 262 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 291 | waits | OPO: no issue cited |
| 13-curtain-walls.md | 292 | unsure | To watch (VisualARQ trial) |
| 14-roofs.md | 55 | waits | OPO: no issue cited |
| 14-roofs.md | 56 | waits | OPO: no issue cited |
| 14-roofs.md | 57 | waits | OPO: no issue cited |
| 14-roofs.md | 64 | waits | OPO: no issue cited |
| 14-roofs.md | 65 | waits | OPO: no issue cited |
| 14-roofs.md | 74 | waits | OPO: no issue cited |
| 14-roofs.md | 85 | unsure | To watch (VisualARQ trial) |
| 14-roofs.md | 96 | missing | Roofs thread (Build roofs of any shape) |
| 14-roofs.md | 109 | waits | OPO: no issue cited |
| 14-roofs.md | 110 | waits | OPO: no issue cited |
| 14-roofs.md | 113 | waits | OPO: no issue cited |
| 14-roofs.md | 114 | waits | OPO: no issue cited |
| 14-roofs.md | 142 | waits | OPO: no issue cited |
| 14-roofs.md | 144 | missing | Roofs thread (Build roofs of any shape) |
| 14-roofs.md | 146 | unsure | To watch (VisualARQ trial) |
| 14-roofs.md | 154 | waits | OPO: no issue cited |
| 14-roofs.md | 157 | waits | OPO: no issue cited |
| 14-roofs.md | 190 | waits | OPO: library 145 |
| 14-roofs.md | 191 | waits | OPO: no issue cited |
| 14-roofs.md | 204 | waits | OPO: no issue cited |
| 14-roofs.md | 205 | waits | OPO: no issue cited |
| 14-roofs.md | 206 | waits | OPO: no issue cited |
| 15-spaces.md | 111 | unsure | To watch (VisualARQ trial) |
| 15-spaces.md | 125 | missing | Spaces, guides, tags and tables thread (new) |
| 15-spaces.md | 205 | unsure | To watch (VisualARQ trial) |
| 15-spaces.md | 213 | unsure | To watch (VisualARQ trial) |
| 16-tags.md | 40 | unsure | To watch (VisualARQ trial) |
| 16-tags.md | 107 | missing | Spaces, guides, tags and tables thread (new) |
| 17-tables.md | 96 | unsure | To watch (VisualARQ trial) |
| 17-tables.md | 253 | unsure | To watch (VisualARQ trial) |
| 18-guides.md | 44 | unsure | To watch (VisualARQ trial) |
| 18-guides.md | 189 | unsure | To watch (VisualARQ trial) |
| 18-guides.md | 199 | unsure | To watch (VisualARQ trial) |
| 18-guides.md | 210 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 36 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 38 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 49 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 112 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 113 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 114 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 19-not-started.md | 116 | waits | OPO: no issue cited |
| 19-not-started.md | 157 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 19-not-started.md | 160 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 178 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 19-not-started.md | 183 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 19-not-started.md | 184 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 19-not-started.md | 185 | missing | Nobody |
| 19-not-started.md | 187 | unsure | To watch (VisualARQ trial) |
| 19-not-started.md | 199 | waits | OPO: opo-rs 118 |
| 19-not-started.md | 200 | waits | OPO: opo-rs 118 |
| 19-not-started.md | 201 | waits | OPO: opo-rs 118 |
| 19-not-started.md | 202 | waits | OPO: opo-rs#118 |
| 19-not-started.md | 204 | waits | OPO: opo-rs#118 |
| 19-not-started.md | 205 | waits | OPO: opo-rs 118 |
| 19-not-started.md | 244 | waits | OPO: library#136 |
| 19-not-started.md | 246 | unsure | To watch (VisualARQ trial) |
| 20-grasshopper-styles.md | 19 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 20-grasshopper-styles.md | 22 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 20-grasshopper-styles.md | 23 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 20-grasshopper-styles.md | 34 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 20-grasshopper-styles.md | 35 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 20-grasshopper-styles.md | 38 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
| 20-grasshopper-styles.md | 42 | missing | Grasshopper styles (agents/style-parts), not confirmed by a running thread |
