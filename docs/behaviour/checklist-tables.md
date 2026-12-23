# Behaviour checklist: tables and schedules (public help, and Curva Lite today)

Source: help.visualarq.com/documentation-tools/table-report/ with table/, table-styles/, table-export/, and /interface/panels/table-report/ (read 22 Dec 2026). **To watch** = the help does not answer it.

## 1. Ways to create (from help)
- [ ] Panel: vaTables opens the Table Report panel. New table adds one, named after the style by default.
- [ ] Command vaTable: select a table style; choose Dynamic table, or select objects individually (it filters by type); click the insertion point.
- [ ] Include and Exclude objects (non-dynamic tables only); Dynamic toggle; filters by Level, Style, Layer (Apply, OK).
- [ ] **to watch:** defaults for Dynamic and filters.

## 2. Table styles (from help)
- [ ] Created in the Style Manager by a wizard: Style name, object types (several), table fields, quantity field.
- [ ] Options: Attributes (Layer, Visibility, Text style, Dimension style, Color, Linetype, Line print width and colour); Types; Sort (Ascending, Descending); Total (Sum, Average, Count; Show border); Grouping (needs a quantity field); Units; Decimal separator (dot or comma). Decimal places from Rhino document units precision.
- [ ] Field sources: object parameters (Name, Volume, Area, Length), document parameters, Grasshopper style parameters.
- [ ] Edit: vaTableStyles, vaStyleProperties, right-click, Alt/Shift/Ctrl double-click. Delete only when unused.
- [ ] **to watch:** defaults for each style option.

## 3. Panel edits and update (from help)
- [ ] Click cells to edit Style, Name, Height, Tag. Calculated values (Area, Volume, Thickness) are not editable.
- [ ] Context menu: Insert table, Export to Excel, Add or remove objects, Zoom, Select, Unselect, Clear selection, Edit table style.
- [ ] Click highlights; double-click zooms; header click sorts.
- [ ] Dynamic table shows objects dynamically; an inserted 2D table needs vaUpdate after its objects change.
- [ ] Control point: top-left corner.

## 4. Export (from help)
- [ ] Command vaTableExport, from the panel, from a 2D table, or from the context menu. Options: Units (show or not); Decimal separator (comma or dot). Defaults: not in help.
- [ ] Export does not update by itself; export again to overwrite.
- [ ] Help discrepancy: the export page lists .xls and .csv; the panel and its menu list .csv or .xml. Check in VisualARQ which is true.

## 5. Plan and section display
- [ ] **to watch:** not in help.

## Curva Lite today (from docs/parity/17-tables.md; rechecked against code 22 Dec)

Missing or open lines, most visible to an architect first:
1. **Plain Rhino objects by their parameters** — status: **differs (partly built)**. A style lists points, curves, surfaces, polysurfaces, extrusions, meshes and blocks; the objects' own parameters are still missing (reviewed 22 Dec). Possible now.
2. **Grouping by a quantity field** — status: **to check**. Help has Grouping, which needs a quantity field; check our table grouping against it.
3. **Link of a table to levels or guides** — status: **to watch** (help lists no link).
4. **Total row on or off for the whole table** — status: **differs** (ours per column). Help: Total is a style option with Show border. Possible now if the owner wants the switch.
5. **Only the style's object types can be picked** — status: **differs** (ours: any object, lists the right ones). Our choice.
6. **Export format** — status: **differs**. Ours writes .xlsx; the help's export page says .xls and .csv. Check the help discrepancy in VisualARQ first, then decide.
7. **Export window with units and separator** — status: **differs**. Ours asks on the command line. Our choice.
8. **Scale in the model** — status: **differs** (ours 100 on purpose; doc 45).

Nothing here waits on OPO.
