# Parts list for column and beam styles from Grasshopper (draft, not built)

> **Left out by the owner's rule** (`docs/plan.md`, decision 10). Curva Lite has no styles made with Grasshopper. What was built was taken
> out for 0.1.6. A file of 0.1.5 with such a style is refused with the reason and stays as it is: see "Styles made with Grasshopper" in
> `docs/architecture.md`. This page is kept only as a record. Do not build from it.

Checked on 22 December 2026 against VisualARQ's public help, its tutorials and one McNeel forum thread (sources at the end).
Nothing here was tried by hand in VisualARQ yet.

Marks used:
- **From the help (page name)**: VisualARQ's public help or tutorial says it.
- **From the forum (post)**: a public forum post says it. Forum answers are older and weigh less.
- **To try in VisualARQ**: the sources are silent, or they contradict each other.
- **Our choice**: a rule we set for Curva Lite.

## What the help says

- A column or beam style can be made from a Grasshopper file. **From the help (Grasshopper Styles)**.
- Each geometry output of the file is a part, and its name is the name of the output component. **From the help (Grasshopper Styles)**.
- Only ending components whose outputs are not connected are read as parts. **From the help (Column Grasshopper Styles Tutorial)**.
- In the wizard's Geometry step, each part can be set for Model, Plan or Preview. A part can have more than one. **From the help (Grasshopper Styles)**.
- At least one part must be set for Preview. Fewer Preview parts make insertion faster. **From the help (Grasshopper Styles)**.
- Plan shows only in top views, and only when the level's cut plane is on and crosses the object. For 3D geometry, the plan is the real section at the cut plane height. **From the help (Grasshopper Styles; Beam - VisualARQ tutorial)**.
- Edit reopens the wizard. **From the help (Grasshopper Styles)**.

## Corrections to the earlier draft

- The earlier draft said columns and beams get the same list as doors and windows, with Add and Leave out and a fixed order. The help does not say this for columns or beams. It only describes the wizard. **To try in VisualARQ.**
- Leaving a part out and adding it back without losing its ticks: the help is silent. **To try in VisualARQ.**
- Order of parts: the help is silent. **To try in VisualARQ.**
- Add offered only for a left-out row: the help is silent on adding parts after the style is made. Keeping the shape to what the file gives is **our choice**.
- A part set for Plan only: a forum answer says it replaces the real section of the 3D parts, so the cut would not be used. The thread is from January 2022 and VisualARQ 2.12. **From the forum (GH Style 2D Representation on Plan View, 2022)**, but **to try in VisualARQ** for version 3.2.
- Undo, save and the copy of the file: the help is silent. **To try in VisualARQ.**
- Mac: the rule to use only RhinoCommon and Eto is **our choice**, from AGENTS.md.

## Points only VisualARQ itself can show

- Can a part be turned off for Model, Plan or Preview after the style is made, or only in the wizard?
- Can a part be added or removed after the style is made, or only by Edit?
- Do parts have an order, and does the order change the model or the plan?
- What does a part set for Plan only draw in plan, and does the real cut still show?
- Which ticks does a new column or beam part start with?
- Does a Plan-only part show in plan drawings?
- Do the parts of a beam style show one by one in the style window?

## Sources

- "Grasshopper Styles | VisualARQ help", https://help.visualarq.com/architectural-objects/grasshopper-styles/
- "Column Grasshopper Styles Tutorial", https://stg.visualarq.com/?p=16405 (staging site of VisualARQ's tutorials)
- "Beam - VisualARQ" (Beam Grasshopper Styles Tutorial), https://stg.visualarq.com/learn/grasshopper-styles/beams/
- McNeel forum, "GH Style 2D Representation on Plan View", https://discourse.mcneel.com/t/gh-style-2d-representation-on-plan-view/136435
