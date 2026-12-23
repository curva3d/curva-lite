# Split of the 149 lines waiting on OPO, 22 December 2026

Source: the verdict files in `opo-verdicts/`, joined to the waiting lines in `production-list.md` by file and line number.

## Counts

| Bucket | Lines | Meaning |
|---|---|---|
| Comes with the newest OPO (BUILT) | 70 | opo-rs main 50844f8 and library main b0312fa already have it; Curva Lite needs wiring |
| Partly built (PARTLY) | 45 | the built part comes with OPO; the rest still waits (the verdict file names the missing part) |
| Really waiting (MISSING or REJECTED, plus one line with no verdict) | 33 | 32 verdicts plus `01-walls.md` 262 (joints look only at the core) |
| Not an OPO wait (N/A) | 1 | a Curva UI item (`14-roofs.md` 191) |
| **Total** | **149** | |

Caveat from the doors verdict file: library objects are `status: draft` specs. "BUILT" means the spec defines it, not that the engine renders it.

## Owners for the lines that Curva Lite has to build

Owner names are the ones given by the coordinator on 22 Dec.

- Items 1 and 2 of the production list (doors and windows in a curtain wall; curtain wall Supports): **Finish stairs and curtain walls**.
- Items 3 and 7 (window and door size lists; opening properties from the object): **Complete door and window options**.
- Items 4, 5, 6 and 8 (column to stair; parts in a tree; rails, posts and balusters; steps for parts and sizes): **Complete railings, columns and beams** (a new thread).
- Item 9 (slab layers cut the same way): **Build sloped slabs and curved walls**.
- The 17 Grasshopper lines: **Finish Grasshopper styles and style windows**.

## Not yet done

- The issue search and the new issues for the 33 really-waiting lines and the missing parts of the 45 partly-built lines. Existing open issues already cover many of them (for example library #488 to #500, opo-rs #242 and #118, opo #155, #136, #147, #151, #153, #207, #133), but the line-by-line match is not finished.
