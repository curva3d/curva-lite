# Slab styles from Grasshopper (draft, not built)

> **Left out by the owner's rule** (`docs/plan.md`, decision 10). Curva Lite has no styles made with Grasshopper. What was built was taken
> out for 0.1.6. A file of 0.1.5 with such a style is refused with the reason and stays as it is: see "Styles made with Grasshopper" in
> `docs/architecture.md`. This page is kept only as a record. Do not build from it.

Checked on 22 December 2026 against VisualARQ's public help, its public tutorial pages and the roof help page (sources at the end).
Nothing here was tried by hand in VisualARQ yet.

Marks used:
- **From the help (page name)**: VisualARQ's public help says it.
- **From the tutorial (page name)**: VisualARQ's public tutorial says it.
- **To try in VisualARQ**: the sources are silent, or they differ.
- **Our choice**: a rule we set for Curva Lite.

## What the help says

- A slab style can be made from a Grasshopper file. The Slab Styles page of the help names the two ways to start: a plain slab style, or a Grasshopper style that opens a wizard. **From the help (Slab Styles)**.
- The wizard has four steps: the Grasshopper definition, the configuration, the geometry, and the parameters. **From the help (Slab Styles)**. The tutorial numbers the steps 2.1 to 2.5: create the style with New, open the file, configuration, geometry, parameters. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
- To change a Grasshopper slab style later, right-click its name and choose Edit. This reopens the wizard. **From the help (Slab Styles)** and **From the tutorial (Slab Grasshopper Styles Tutorial)**.
- Changes to a style apply to every slab that uses it. **From the help (Slab Styles)**.
- A style can be deleted only if no slab in the model uses it. **From the help (Slab Styles)**.
- Only output components whose outputs are not connected are read as parts. **From the tutorial (Slab Grasshopper Styles Tutorial)**.

## How the file is chosen

- In the wizard, Browse picks a `.gh` file, or the recent files list picks one already used. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
- Grasshopper is started with its own command in Rhino before the file is picked. **From the tutorial (stg.visualarq.com copy)**.

## The wizard, step by step

1. **Open the definition.** Browse or recent file. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
2. **Configuration.** The style name, the definition units (the tutorial uses millimetres), and the linked property that gets the boundary. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
3. **Geometry.** Each Brep output is a part. For each part, Model, Plan or Preview can be ticked. At least one part must be ticked for Preview. Fewer Preview parts make insertion faster. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
4. **Parameters.** For each input: name, who can edit it (Definition, Style or Object), default, and type. For each output: name and visibility (Object or None). Only inputs set to By Object show in the Properties panel, with the output values. **From the tutorial (Slab Grasshopper Styles Tutorial)**.

The help's own wording is shorter and names the same four steps. Where the two differ on a step's name or order, we follow the tutorial, which is more specific. **To try in VisualARQ.**

## The boundary

- The boundary is a linked property. It is given either as a Curve parameter or as a Surface parameter. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
- The tutorial's example uses a curve. The tutorial recommends a surface, because the commands Slab Add and Slab Subtract work better with it. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
- Whether a flat surface with holes, or a curve, gives the same result in the slab commands: **To try in VisualARQ**.
- **Our choice:** accept a curve or a flat surface as the boundary, and say in the wizard that a surface works better with Add and Subtract. Curva Lite's first slab from curves already takes flat curves, so this is no new kind of input.

## Thickness and level

- The help and the tutorial do not say how thickness is given. The tutorial's example has six number sliders for the slab's size, but does not say which one, if any, is the thickness. **To try in VisualARQ.**
- Neither source says how the level or elevation of a Grasshopper slab is set. The slab's own elevation field is the most likely place. **To try in VisualARQ.**
- **Our choice:** the file gives the solid, and its position comes from the slab's level and elevation as they are for any slab. Thickness is not read from the file in the first version.

## What the plan shows

- The plan of a 3D part is the horizontal cut of that part at the level's cut plane height. **From the tutorial (Slab Grasshopper Styles Tutorial)** and **From the help (Grasshopper Styles)**, the same rule.
- The plan appears only in top views, and only when the level's cut plane is on and crosses the slab. **From the tutorial (Slab Grasshopper Styles Tutorial)**.
- The help does not explain Model, Plan and Preview on the slab page. The tutorial is the only source for them. **From the tutorial (Slab Grasshopper Styles Tutorial)**.

## Roofs

- The help's Roof page says that "roofs are made out of slabs" and that they follow the same rules as slabs where they meet other objects. It also says a roof has its own list of roof styles. **From the help (Roof)**.
- The Grasshopper tutorial page says that "the same steps apply to roof objects". So a roof can be made from a Grasshopper file, by the same wizard. **From the tutorial (www.visualarq.com copy of the slab tutorial)**.
- The help's Grasshopper Styles page lists roofs among the kinds that have a Grasshopper style. **From the help (Grasshopper Styles)**.
- So the sources agree that roofs have a Grasshopper style of their own, and they disagree about how it is built. The Roof page says roofs are built from slabs for intersections only. Whether a roof Grasshopper style makes slab layers or plain solids: **To try in VisualARQ**.
- **Our choice:** a roof style from a Grasshopper file is not in the first version. Roofs keep the cut rules that Curva Lite already has for roofs and slabs (see the parity file for slabs). Roof Grasshopper styles come after slab styles.

## Points only VisualARQ itself can show

- Does a slab Grasshopper style have a thickness input, and which of the six sliders is it in the example?
- How is the level or elevation of a Grasshopper slab set, in the wizard or on the object?
- Does a Surface boundary and a Curve boundary give the same slab with Add and Subtract?
- What does a part set for Plan only draw in plan, and does the real cut still show?
- Is a roof Grasshopper style built from slab layers, or from plain solids?
- Does the object's Properties panel show the output values, and in which group?

## Sources

- "Slab Styles | VisualARQ help", https://help.visualarq.com/architectural-objects/slab/slab-styles/
- "Slab Grasshopper Styles Tutorial", https://stg.visualarq.com/?p=16749 (staging site of VisualARQ's tutorials)
- "Slab Grasshopper Styles Tutorial", https://www.visualarq.com/?p=16749
- "Roof | VisualARQ help", https://help.visualarq.com/architectural-objects/roof/
- "Grasshopper Styles | VisualARQ help", https://help.visualarq.com/architectural-objects/grasshopper-styles/ (read for the list of kinds with a Grasshopper style, as already in `docs/behaviour/42-grasshopper-styles.md`)
