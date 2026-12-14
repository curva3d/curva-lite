# OPO objects used by Curva Lite

Curva Lite reads these files at run time. The plug-in ships this whole folder next to its DLL.

| Folder | Object | Used for |
|---|---|---|
| `library/templates/IfcWall` | Wall (class template) | Every wall |
| `examples/door/single-swing-door` | Single swing door | Every door |
| `library/templates/IfcOpeningElement` | Opening (class template) | Every opening |
| `library/templates/IfcSlab` | Slab (class template) | Every slab |
| `library/templates/IfcBeam` | Beam (class template) | Every beam |
| `library/templates/IfcColumn` | Column (class template) | Every column |

All but the column are unchanged copies from `conformance/fixtures` in
[opo-format/opo](https://github.com/opo-format/opo) at revision
`f585c3e07868abda21498774683ec54ebe50eee3`, the one that
[opo-rs](https://github.com/opo-format/opo-rs) `bee4e4b1726cb35fddbd24bccc0ee04b37dab050` uses.

OPO has no ready copy of the column. Its own tool made this one, and nothing in it was changed by hand. It is what
`opo generate` gives for `IfcColumn` from `templates/classes.yaml` in
[opo-format/library](https://github.com/opo-format/library) at `a97f75c2a1477afae447ce94888e167df2ac68d4`, with:

- the tool of opo-rs at `d409ffbf0792dff781675089ce0df03616541908`;
- the IFC definitions of [IFC4.x-development](https://github.com/buildingSMART/IFC4.x-development) at
  `0f1c7acb287740d7d40e2d0021c216a9cdf638ab`.

The same run gave files equal to the copies of the beam, the slab and the opening.

Do not edit any of them here: change them in OPO and copy or generate them again.

## Licences

- The object files: Copyright OPO format contributors, CC0-1.0 (`LICENSES/CC0-1.0.txt`). Each file also
  names its own licence, author and sources in its `opo::object` block.
- The OPO engine compiled into the DLL: Copyright OPO format contributors, MIT OR Apache-2.0. Curva Lite
  uses it under MIT (`LICENSES/MIT.txt`).
