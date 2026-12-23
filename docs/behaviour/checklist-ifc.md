# Behaviour checklist: IFC import and export (public help, and Curva Lite today)

Source: help.visualarq.com/visualarq-tools/ifc-translator/ with ifc-export-options-dialog/, ifc-import-options-dialog/, ifc-tag/ (read 22 Dec 2026). **To watch** = the help does not answer it.

## 1. Export (from help)
- [ ] Command: SaveAs (File > Save as...), choose IFC, then Options to open the export dialog (IfcExportOptionsDialog; VisualARQ > IFC Export Options).
- [ ] Options tab: Export NURBS Curves as Polylines (on or off); Export NURBS Surfaces as Meshes; Export Model: "Objects and properties" (keeps data and parametric features) or "Geometry Only".
- [ ] IFC 2x3 converts Brep objects to meshes; mesh quality follows the document's Render Mesh settings; per-object quality in Properties > Render Mesh Settings > Custom Mesh.
- [ ] Layers tab: click the IFC type beside each layer; the checkbox turns the layer's export on or off.
- [ ] Project (ifcProject) and Site (ifcSite) are made automatically. Names come from SetDocumentUserText keys (IfcProject_Name, IfcProject_Description, IfcProject_LongName, IfcProject_Phase, IfcSite_Name, IfcSite_Description, IfcSite_LongName).
- [ ] Building and Levels from the Level Manager are exported with their names. With no Building, geometry goes to the site. Objects go to the level where their insert point is; anything below the lowest level goes to the site.
- [ ] Object properties (Style, Thickness, Height, Volume, etc.) become IFC properties; custom parameters become ifcProperties.
- [ ] Annotation objects (texts, hatches, dimensions) are not exported.
- [ ] Rhino solids, surfaces and meshes export as independent mesh objects unless given an IFC type by object or by layer. Default type for plain Rhino geometry: "By Layer"; other choices "No export" and "Ifc Proxy".

## 2. Default classes (from help, IFC Tag page)
- [ ] Wall: IfcWall; Curtain wall: IfcCurtainWall; Beam: IfcBeam; Column: IfcColumn; Door: IfcDoor; Window: IfcWindow; Stair: IfcStair; Railing: IfcRailing; Slab: IfcSlab; Roof: IfcRoof; Space: IfcSpace.
- [ ] The layer list offers about 40 IFC classes (for example IfcBuildingElementPart, IfcFurnishingElement, IfcProxy-type choices).
- [ ] IFC Tag command (Rhino Properties panel) for plain Rhino objects: Type; Name (optional); Description (optional); Tag (instance identifier).

## 3. Import (from help)
- [ ] Command: Open (File > Open...), choose "IFC 2x3 Building Model (*.ifc)" or all compatible types. Import options: IfcImportOptionsDialog (VisualARQ > IFC Import Options).
- [ ] Options: "Objects and properties" or "Geometry Only".

## 4. Not in help
- [ ] Units and scale rules; how styles are written as IFC style or material data; default values for any option; IFC4 (the pages mention only IFC 2x3); what is not supported beyond the notes above.

## Curva Lite today (from docs/parity/19-not-started.md IFC section and the parity files 00–14; rechecked 22 Dec)

Missing or open lines, most visible to an architect first:
1. **Rooms in IFC (IfcSpace)** — status: **waiting on OPO**. The pinned opo-rs (f730a50) and its newest main (50844f8) know IfcSpace in the schema, but the writer (opo-ifc) has no room code. Our request is opo-rs #242.
2. **Plain Rhino geometry with an IFC type or layer** — status: **waiting on OPO**. Checked 22 Dec: the pinned writer has no type-by-layer, no Ifc Proxy and no "No export" for plain geometry. Our request is opo-rs #118 (open). Check that it covers "By Layer", "No export" and "Ifc Proxy" before reporting it as covered.
3. **Own parameters and IFC tag of doors, windows and openings** — status: **partly**. Name, description and tag are written; own fields are not, as the writer does not take them yet. Waits on OPO for the writer part.
4. **Export options page and mesh quality of Brep objects** — status: **to check**. The help says IFC 2x3 meshes Brep objects with the render mesh quality; check what ours does.
5. **Units and scale on export and import** — status: **to watch** (not in help).

Do not open a new OPO issue without searching first. Status key used: possible now, waiting on OPO, to watch.
