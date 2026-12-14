# OPO objects used by Curva Lite

Curva Lite reads these files at run time. The plug-in ships this whole folder next to its DLL.

| Folder | Object | Used for |
|---|---|---|
| `library/templates/IfcWall` | Wall (class template) | Every wall |
| `examples/door/single-swing-door` | Single swing door | Every door |
| `library/templates/IfcOpeningElement` | Opening (class template) | Every opening |
| `library/templates/IfcSlab` | Slab (class template) | Every slab |

They are unchanged copies from `conformance/fixtures` in
[opo-format/opo](https://github.com/opo-format/opo) at revision
`f585c3e07868abda21498774683ec54ebe50eee3`, the one that
[opo-rs](https://github.com/opo-format/opo-rs) `8de6420ce101787758f6c9753d94548cc229f371` uses.
Do not edit them here: change them in OPO and copy them again.

## Licences

- The object files: Copyright OPO format contributors, CC0-1.0 (`LICENSES/CC0-1.0.txt`). Each file also
  names its own licence, author and sources in its `opo::object` block.
- The OPO engine compiled into the DLL: Copyright OPO format contributors, MIT OR Apache-2.0. Curva Lite
  uses it under MIT (`LICENSES/MIT.txt`).
