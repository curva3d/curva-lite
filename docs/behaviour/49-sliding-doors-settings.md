# Sliding doors: settings table

Written 22 December 2026 from VisualARQ's public help (help.visualarq.com, pages Door and Door styles, read by a
reader who writes no code) and from OPO's public library, object `door-sliding` (draft, library commit b0312fa).
Nothing was tried in VisualARQ for this note. Where the public help is silent, the row says so.

## What VisualARQ's public help says about sliding doors

- A door style has an **Aperture type**: `Sliding` (runs or slides on a rail or slot) or `Swing`. No default is given.
- A style's leaves can be **aligned** (Sliding leaves). This option is only enabled for sliding aperture types.
- A style has one or more **leaves**. The help does not say whether a sliding style is limited in leaf count.
- Leaf width: `Auto` (shares the space left by the other leaves equally), `Size (%)`, or `Width`.
- Leaf options: **Invert opening side** and **Fixed leaf** (a fixed leaf ignores the aperture and max aperture of the door).
- Leaves alignment, in the style's Geometry: **Interior**, **Center**, **Exterior**.
- Door object, Opening: **Opening side**, **Max Aperture (%)** (no default given), **Aperture (%)** (default 50%, 0 to 100%).
- Door object, Geometry: **Profile**, **Cut depth** (Auto by default). Location: **Alignment** (Interior, Center, Exterior), **Elevation** (default 0).
- **Not in the public help:** which way sliding leaves move, how many leaves a sliding door has, which side it opens to,
  the sizes of sliding doors, and the leaf's depth or track size.

## Table: sliding door

Status: **done** (in Curva Lite now), **missing** (in VisualARQ, not in Curva Lite), **waits on OPO** (what the draft
object `door-sliding` lacks or leaves open), **not in help** (VisualARQ's public help does not say).

| Setting | VisualARQ (public help) | OPO `door-sliding` (draft) | Status |
|---|---|---|---|
| Aperture type `Sliding` | style setting, default not stated | the object itself is the sliding kind | **missing** as a style setting; kind is `door-sliding` |
| Leaves, count | one or more per style; sliding limit not stated | `leaves`: `one` (one leaf) or `two` (bi-parting, two leaves meet in the middle when closed) | **waits on OPO** for more than two leaves; `one` and `two` available |
| Slides to | not in help | `slide_side`: `left` or `right`, seen from the front | **not in help** for VisualARQ; OPO's two values to be used as they are |
| Sliding leaves aligned | style option, enabled for sliding only | not a parameter | **missing**; it needs a choice for aligning two sliding leaves, so not built yet |
| Leaf width: Auto, Size (%), Width | style leaf setting | `nominal_width` (clear width of opening) | **missing** for leaf sizes per leaf; the overall width is done for doors |
| Invert opening side | style leaf option | not a parameter | **missing** |
| Fixed leaf | style leaf option | not a parameter | **missing** |
| Leaves alignment: Interior, Center, Exterior | style Geometry | `wall_clearance`: gap between wall and leaf | **differs**: OPO's gap is a number, not the three choices |
| Opening side | door Opening setting | the front (`+y`) is the reference | **done** for swing doors; for sliding see the leaves row |
| Max Aperture | door Opening, no default given | not a parameter (a sliding leaf is open by `open_fraction`) | **differs**: `open_fraction` (0 to 1) is the nearest; VisualARQ's percent is not mapped |
| Aperture | door Opening, default 50% | `open_fraction` | **differs** as above; default not given in OPO's draft |
| Profile / size | style sizes | `nominal_width`, `nominal_height` (0.9 m by 2.1 m, limits 0.5 to 3.0 m and up to the height limit) | **done** for the nominal size; VisualARQ's default size list is not in the help |
| Cut depth | door Geometry, Auto by default | `cut_depth` | **done**: cut depth for doors works in core (`leaf_place.rs`) |
| Alignment, offset | door Location | `overlap` (sliding leaves overlap onto the wall), `track_height` | **not in help** for the overlap; track height is OPO only |
| Elevation | door Location, default 0 | `floor_gap` (gap under leaf), `handle_height` | **done** for the elevation; `floor_gap` is OPO only |
| Track and tracks | not in help | `track_height`, `track` and `track_outline` | **not in help** |
| Leaf thickness | not in help | `leaf_thickness` | **not in help** |
| Materials | style Attributes | `frame_material`, `leaf_material`, `hardware_material` | **done** in style attributes; OPO's three materials are a naming difference |
| Handle, pull | door Handles | `pull`, `pull_2`, `pull_profile` | **waits on OPO** for handles of a sliding door (the handles belong to the leaves) |
| Slide arrows in plan and elevation | not in help | `slide_arrow`, `slide_arrow_elev` | **not in help** |

## What is not known yet

- How many leaves a sliding door of VisualARQ can have, and which side each one slides to.
- The sizes of VisualARQ's sliding doors, and whether the `Auto` leaf width rule matches OPO's `overlap`.
- Whether a sliding door's leaves can be aligned to the interior, centre or exterior of the wall.

These need a trial in VisualARQ, written into this note by someone who writes no code.

## Next

Step 2 of the sliding-door plan builds the core door from `door-sliding` with `leaves` `one` and `two`, and the
`slide_side` setting, using the rows marked **done** or **waits on OPO** above. Rows marked **missing** wait for the
engine to build them, or for a trial.
