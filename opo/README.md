# OPO objects used by Curva Lite

Curva Lite reads these files at run time. The plug-in ships this whole folder next to its DLL.

| Folder | Object | Used for |
|---|---|---|
| `library/templates/IfcWall` | Wall (class template) | Every wall |
| `examples/door/single-swing-door` | Single swing door | Every door |
| `library/objects/window-casement` | Casement window | Every window |
| `library/objects/stair-walkline` | Stair on a walkline | Every stair |
| `library/objects/railing-guard` | Guard railing | Every railing |
| `library/objects/curtain-wall-stick` | Stick curtain wall | Every curtain wall |
| `library/objects/curtain-wall-mullion` | Curtain wall mullion | The members in a curtain wall |
| `library/objects/curtain-wall-panel` | Curtain wall panel | The panels in a curtain wall |
| `library/templates/IfcOpeningElement` | Opening (class template) | Every opening |
| `library/templates/IfcSlab` | Slab (class template) | Every slab |
| `library/objects/roof-pitched` | Pitched roof | Every roof |
| `library/templates/IfcBeam` | Beam (class template) | Every beam |
| `library/templates/IfcColumn` | Column (class template) | Every column |

All but the column, the slab, the roof, the window, the stair, the railing and the three of a curtain wall are unchanged copies from `conformance/fixtures` in
[opo-format/opo](https://github.com/opo-format/opo) at revision
`f585c3e07868abda21498774683ec54ebe50eee3`, the one that
[opo-rs](https://github.com/opo-format/opo-rs) `f730a50c9e7f413354b6a2d200812200697993fd` uses (its spec is now `3e25dbf`; the copies here are from `f585c3e` and load and evaluate as before: `old_files` passes).

OPO has no ready copy of the column. Its own tool made this one, and nothing in it was changed by hand. It is what
`opo generate` gives for `IfcColumn` from `templates/classes.yaml` in
[opo-format/library](https://github.com/opo-format/library) at `a97f75c2a1477afae447ce94888e167df2ac68d4`, with:

- the tool of opo-rs at `d409ffbf0792dff781675089ce0df03616541908`;
- the IFC definitions of [IFC4.x-development](https://github.com/buildingSMART/IFC4.x-development) at
  `0f1c7acb287740d7d40e2d0021c216a9cdf638ab`.

The same run gave files equal to the copies of the beam and the opening, apart from what names the tool and the date.

These are made in the same way, by `opo build` of `objects/window-casement`, `objects/stair-walkline`, `objects/railing-guard`,
`objects/curtain-wall-stick`, `objects/curtain-wall-mullion` and `objects/curtain-wall-panel` in the library at
`2f3ecc7a53219fa2d3c45b1f9c193bafcecbfea7`, with the tool of opo-rs at `bee4e4b1726cb35fddbd24bccc0ee04b37dab050`
and the same IFC definitions. Nothing in them was changed by hand.

The slab (`library/templates/IfcSlab`) is newer: `opo generate` of `IfcSlab` from the library at
`03b50de156c09c8769930a732f6958788c75c90d` (20 December 2026), with the tool of opo-rs at
`4025b649699eb60b0d1137a3bc883b6b19315c4d` (the engine is now `f730a50c`) and the same IFC definitions. It has the reference `centre` (library 135). Nothing
in it was changed by hand.

The roof (`library/objects/roof-pitched`, v0.3.0) is made by `opo build objects/roof-pitched/` in the library at
`3238721b` (21 December 2026), with the tool of opo-rs at `f730a50c9e7f413354b6a2d200812200697993fd` (the engine in use). It makes
shed, gable and hip roofs over a rectangle with one slope angle or ridge height. Nothing in it was changed by hand.

The window and the railing of that library were built too, and not taken: they change the look of the windows and railings of
files of an earlier version (a glazing bar and a bar of a railing move or are added), which the test `old_files` forbids. They wait
until that change is accepted.

Do not edit any of them here: change them in OPO and copy or generate them again.

## Licences

- The object files: Copyright OPO format contributors, CC0-1.0 (`LICENSES/CC0-1.0.txt`). Each file also
  names its own licence, author and sources in its `opo::object` block.
- The OPO engine compiled into the DLL: Copyright OPO format contributors, MIT OR Apache-2.0. Curva Lite
  uses it under MIT (`LICENSES/MIT.txt`).
