# Open lines of doors, spaces, tags, tables and guides

From a try in VisualARQ 3.2 on 21 December 2026, in a new millimetre file, and from its public help. "Tried" means seen there.
Points marked **(to confirm)** are not settled. "Ours" marks a choice of our own.

This file answers the lines that say "unsure" in `docs/parity/02`, `15`, `16`, `17` and `18`. Where it differs from an earlier
description on one of these points, this file counts.

---

## Doors (02)

Neither line is settled. VisualARQ took the place of a door from the real mouse, which these tries do not touch: doors landed far from the
points that were clicked or typed.

- **Does the click on the side also choose the hinge end?** **(to confirm)** The help speaks of the side only. Ours: both, as now.
- **Which of two walls near the cursor is taken?** **(to confirm)** Ours: as now.
- Seen: the command asks for an insert point, again for an insert point, then for the opening side, and then starts over for the next
  door.

## Spaces (15)

| Line | Answer |
|---|---|
| Outline of the room while moving the cursor | None seen, but the cursor was not the real mouse, so **(to confirm)**. Ours keeps its outline: it helps |
| A space with a hole, from one curve in another | No (tried): with a rectangle inside another, both clicked, `FromCurves` gave one space of the outer one, without a hole. It takes one curve. Ours keeps one space for each curve |
| Plan visibility and isocurves | The properties have no page for either (tried). The page of the space itself was not read, so **(to confirm)** for plan visibility. Do not build |
| Link to guides | Yes. The properties have `Link to levels` and `Link to guides`, both on at the start (tried) |
| Label on several lines | Yes: a large box where each line is typed as a line (tried) |
| Start values of a new style | See below |
| Tags on spaces | Not tried **(to confirm)** |
| Sections and section drawings | Not tried **(to confirm)** |

**Start values of the ready style `Default`** (tried):

| Setting | Start |
|---|---|
| Hatch | Two crossing sets of lines, turned 45 degrees, pattern scale 500 |
| Outline | On in plan views and on in model views |
| Label: border | On |
| Label: hatch behind the text | Off |
| Label: contents | Five lines: name, area, perimeter, height, volume, each but the name with its word in front |
| Layer, colours, lines, text style | From the object |

**Placing one:** after the click in a room a window asks for the name (`New space`), usable or built area (usable) and the style. After
`OK` the command asks for the next room, until Enter (tried).

## Tags (16)

| Line | Answer |
|---|---|
| Automatic distance | The tag of a horizontal wall, 250 thick and 9000 long, stood at the middle of its length, about 500 mm from its face (measured once). Whether that is a fixed distance **(to confirm)**. Ours: clear of the object, as now |
| Start fixed position | Off (tried) |
| Start orientation | Horizontal (tried) |
| Contents in a large box | Yes, in the style: several lines (tried). In the properties of one tag the contents start as `By style` (tried) |
| Link to levels or guides | Both are there and on at the start (tried). What they do for a tag was not tried. Ours follows its object, which is enough |
| Ready styles | One, `Default`: a round border, and the tag field of the object as contents (tried). None apart for doors and windows |
| Tags on plain Rhino objects | No for a box (tried): the click was not taken and no tag was made. A box with own parameters was not tried **(to confirm)** |

- The command first asks for the style in a window, also when there is only one. Then it takes objects until Enter. The option
  `Point` is there before the first object (tried).
- Text height, font, alignment and scale come from the annotation style at the start (tried). With Rhino's own style in a millimetre
  file the tag is a few millimetres high in the model.

## Tables (17)

| Line | Answer |
|---|---|
| Start style | `Openings`. VisualARQ has two ready ones: `Openings` and `Spaces` (tried) |
| Start kind | Dynamic: it finds its objects by itself (tried) |
| Scale in the model | That of the annotation style, so 1 with Rhino's own: the table was 43 by 4 mm in the model (tried). Ours keeps 100, as it can be read at once |
| Export: units shown | All off at the start (tried) |
| Export: decimal separator | Point at the start, or comma (tried). Whether it follows the computer **(to confirm)** |
| Units for each type | Yes in the export: four switches, for lengths, areas, volumes and angles (tried). In the table itself: help only |
| Decimals follow the display precision | Yes (help): that of Rhino's document units |
| Sum and average for text | Off (help) |
| Plain Rhino objects | Yes: the kinds a style can list include points, curves, surfaces and polysurfaces, extrusions, meshes, blocks and annotations (tried). That their own parameters show: help only |
| Tag, plan visibility, isocurves | Not seen; the help lists none. Do not build |
| Link to levels or guides | Not read for tables; the help lists none **(to confirm)** |
| Only its own file's objects | Linked blocks not tried **(to confirm)** |
| Opens without the plug-in, as blocks | Not tried **(to confirm)** |

- **The export window comes before the one for the file name**, and has only the units and the separator (tried).
- **`Openings` at the start** (tried): lists doors, windows and openings; sorted by type, width, height, each upwards; total row on;
  objects with the same type, reference, width, height, elevation and opening side share one row.

## Guides (18)

| Line | Answer |
|---|---|
| More guides in one command | Yes: after the second point it asks for the next start, and the label goes on from G1 to G2 (tried) |
| Only in Top and Perspective | The command also starts, and asks for its point, with Front active (tried). The help says that the points go in Top or Perspective. Ours: a clear message in a side view |
| The curves stay in the model | Yes (tried). After Enter the command goes on with a start point, for the next guide |
| Start style | `Default`, the only one (tried); values below |
| Start enabled | On (tried) |
| Panel while drawing, also for the grid | No window came up. The options are in the command line (tried). Whether a docked panel appears **(to confirm)**. Ours keeps its panel |
| Length, shown | Not among the properties (tried). Ours may leave it out |
| Object snaps to the guide while drawing | Not tried: needs the real mouse **(to confirm)** |
| Link to levels for plain Rhino objects | Not tried **(to confirm)** |
| Section drawings | Not tried **(to confirm)** |
| Opens without the plug-in, as blocks | Not tried **(to confirm)** |

**Start values** (tried):

| Setting | Start |
|---|---|
| Snap radius | 0.001 mm |
| Shown in model views | At the height of the construction plane |
| Drawn on top of objects | On |
| Label | Horizontal, at both ends, round border |
| Kinds of objects it can hold | All: also curves, surfaces, meshes, blocks, texts and dimensions |
| Top and bottom elevation | 4000 and −1000 |
| Grid | 4 rows, 6 columns, labels from A and from 1, or from curves |

The help says that the top starts 4 m above the highest level. When tried it was 4000 with a highest level at 3500 and a sub-level at
4500. **(to confirm)** Ours follows the help, as a guide that ends below the top floor is of little use.

---

## Still open

Settle these with the real mouse, or in a later turn: both lines for doors; the outline of a room while moving; the snap to a guide
while drawing; tags on spaces and on boxes with own parameters; spaces and guides in sections; links to levels of plain objects;
tables with linked blocks; tables and guides in a Rhino without the plug-in. None of them stops the building. Keep ours until then.
