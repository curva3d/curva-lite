# OPO objects used by Curva Lite

Curva Lite reads these files at run time. The plug-in ships this whole folder next to its DLL.

| Folder | Object | Used for |
|---|---|---|
| `library/templates/IfcWall` | Wall (class template) | Every wall |
| `library/templates/IfcWallCurved` | Wall (curved class template, arc path) | Every curved wall; beside `IfcWall`, see its SOURCE.md |
| `examples/door/single-swing-door` | Single swing door | Every door |
| `library/objects/window-casement` | Casement window | Every window |
| `library/objects/stair-walkline` | Stair on a walkline | Every stair |
| `library/objects/stair-curved` | Curved stair | Every spiral stair |
| `library/objects/railing-guard` | Guard railing | Every railing |
| `library/objects/curtain-wall-stick` | Stick curtain wall | Every curtain wall |
| `library/objects/curtain-wall-mullion` | Curtain wall mullion | The members in a curtain wall |
| `library/objects/curtain-wall-panel` | Curtain wall panel | The panels in a curtain wall |
| `library/templates/IfcOpeningElement` | Opening (class template) | Every opening |
| `library/templates/IfcSlab` | Slab (class template) | Every level slab |
| `library/templates/IfcSlabSloped` | Slab (class template), newer | Every sloped slab |
| `library/objects/roof-pitched` | Pitched roof | Every roof (built from opo-format/library b0312fa with `opo build`) |
| `library/objects/roof-pitched-013` | Pitched roof, 0.13.1 | Only a roof with a square cut at the eaves or a flat cut-off (built from opo-format/library 8cd5c66 with opo-rs 3b07de4) |
| `library/templates/IfcBeam` | Beam (class template) | Every beam |
| `library/templates/IfcColumn` | Column (class template) | Every column |

The wall, the opening, the beam and the door are unchanged copies from `conformance/fixtures` in
[opo-format/opo](https://github.com/opo-format/opo) at revision
`c1e03b824e4540f0ed809d9563d9d32cfb8f1eaa`, the one that
[opo-rs](https://github.com/opo-format/opo-rs) `d2b2aefee763312178d995e67ac7383f45408565` (the engine in use) uses. The door is as it was.

OPO has no ready copy of the column. Its own tool made this one, and nothing in it was changed by hand. It is what
`opo generate` gives for `IfcColumn` from `templates/classes.yaml` in
[opo-format/library](https://github.com/opo-format/library) at `a97f75c2a1477afae447ce94888e167df2ac68d4`, with:

- the tool of opo-rs at `d409ffbf0792dff781675089ce0df03616541908`;
- the IFC definitions of [IFC4.x-development](https://github.com/buildingSMART/IFC4.x-development) at
  `0f1c7acb287740d7d40e2d0021c216a9cdf638ab`.

The same run gave files equal to the copies of the beam and the opening, apart from what names the tool and the date.

The window (`objects/window-casement`) and the guard railing (`objects/railing-guard`) are older: `opo build` in the library at
`2f3ecc7a53219fa2d3c45b1f9c193bafcecbfea7`, with the tool of opo-rs at `bee4e4b1726cb35fddbd24bccc0ee04b37dab050` and the same IFC
definitions. The newer ones of the library change the look of the windows and railings of files of an earlier version, which the test
`old_files` forbids. They wait until that change is accepted.

The stair, the three of a curtain wall and the roof are of the library at `0cde363ca6af2731f48d06940eabb7120cddd8c0` (22 December 2026),
made by `opo build` with the tool of opo-rs at `d2b2aefee763312178d995e67ac7383f45408565`. Records of earlier files give the same shapes
with them. Nothing in them was changed by hand.

The slab (`library/templates/IfcSlab`) is newer: `opo generate` of `IfcSlab` from the library at
`03b50de156c09c8769930a732f6958788c75c90d` (20 December 2026), with the tool of opo-rs at
`4025b649699eb60b0d1137a3bc883b6b19315c4d` and the same IFC definitions. It has the reference `centre` (library 135). Nothing
in it was changed by hand. The newer slab of the library refuses holes that touch in a point, which a slab of an earlier file
can have, and the newer column offers profile kinds that Curva Lite cannot make yet: both templates stay as they are.

`library/templates/IfcSlabSloped` is that newer slab, under another folder name: `opo generate` of `IfcSlab` from the library at
`0cde363ca6af2731f48d06940eabb7120cddd8c0` with the tool of opo-rs at `d2b2aefee763312178d995e67ac7383f45408565`. No record of
an earlier file uses it. Nothing in it was changed by hand.

Do not edit any of them here: change them in OPO and copy or generate them again.

## Licences

- The object files: Copyright OPO format contributors, CC0-1.0 (`LICENSES/CC0-1.0.txt`). Each file also
  names its own licence, author and sources in its `opo::object` block.
- The OPO engine compiled into the DLL: Copyright OPO format contributors, MIT OR Apache-2.0. Curva Lite
  uses it under MIT (`LICENSES/MIT.txt`).

## Guard railing with a list of parts (`railing-guard-parts`)

`library/objects/railing-guard-parts` is `objects/railing-guard` in [opo-format/library](https://github.com/opo-format/library) at
`b0312fa85ee0de87f908ab7c7bbcd471aead2b3e`, built by `opo build` (opo-rs `d2b2aefee763312178d995e67ac7383f45408565`, tool built from
that checkout) and checked by `opo check` (33 cases OK). Its licence is CC0-1.0 (`LICENSES/CC0-1.0.txt` of the library). It has the
switches that a railing with a list of parts needs: the place of rails, posts and balusters, and posts left out.

Both objects exist because the newer one changes the look of the railings of earlier files, which the test `old_files` forbids.
`library/objects/railing-guard` draws every railing, including a style with a list of parts (`RailingStyle::parts`, railing versions
5 and 6): the list is drawn part by part through it, keeping each part by name. `railing-guard-parts` is not used by the plug-in at
the moment. It is kept because the newer object for per-part place, profile, turn and height will grow from it. Do not edit either
here: change them in OPO and build them again.

## Sliding door (draft, not yet used by the plug-in)

`library/objects/door-sliding` is built by `opo build` (opo-rs `d2b2aefee763312178d995e67ac7383f45408565`, tool built from that
checkout) from `objects/door-sliding` in [opo-format/library](https://github.com/opo-format/library) at `b0312fa`. The object is a
draft there. `opo check` passes its 3 cases. Its settings that VisualARQ's public help does not give use OPO's defaults; see
`docs/behaviour/49-sliding-doors-settings.md`. The library's licence is `opo/LICENSES`, as for the other objects.

## Sliding window (draft, not yet used by the plug-in)

`library/objects/window-sliding` is built by `opo build` (opo-rs `d2b2aefee763312178d995e67ac7383f45408565`) from
`objects/window-sliding` in [opo-format/library](https://github.com/opo-format/library) at `b0312fa`. Draft there. `opo check`
against this folder (which has the beam template it needs) gives 21 cases OK.

## Beam with cut ends (`library/templates/IfcBeamCut`)

The newer beam class, with start and end cuts (square, plumb, level or a plane), beside the shipped `IfcBeam`, which is unchanged.
It is `opo generate --library` on `templates/classes.yaml` in [opo-format/library](https://github.com/opo-format/library) at
`3e9b1b1408c88891a3c5fb1ec6581791ff513e71`, with the tool of opo-rs at `3b07de4e9f7bf2ef1f886c8f7c85b69c1c6343ad`, and the IFC
element table from `opo ifc` on the `schemas` folder of [IFC4.x-development](https://github.com/buildingSMART/IFC4.x-development) at
`0f1c7acb287740d7d40e2d0021c216a9cdf638ab`. `opo check` gives 36 cases OK. A style uses it only when it has a cut or a maximum
extension (new save number, see HANDOVER.md).
