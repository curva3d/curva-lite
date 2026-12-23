# Behaviour checklist: levels and buildings (public help, and Curva Lite today)

Source: help.visualarq.com Level Manager page (`vaLevels`) and the viewports page, read 22 Dec 2026. The help has no separate Buildings or Project page, and no storey page. Items marked **to watch** are not answered there.

## 1. Ways to create
- [ ] Level Manager: "New building", "New level", "New sub-level".
- [ ] Building context menu: "Add Level", "Add Levels..." (several; direction Up or Down), "Add Sub-level(s)".
- [ ] Defaults: a new level is 3 m above the top level; a sub-level is 1 m above its host with a 10 cm cut plane; a new building gets one level automatically.

## 2. Per-level settings
- [ ] CPlane; On/Off visibility; Elevation; Height (set by the next level's elevation); Cut Plane height; Top and Bottom offset; Constraints toggle (links objects to the level).

## 3. Editing
- [ ] Type in Elevation, Height or Cut Plane fields; double-click a level name (Set Current Floor).
- [ ] Context menu: Isolate, Duplicate, Delete, Show all.
- [ ] Level States save and load configurations.

## 4. Results
- [ ] Cut Plane On hides everything above the plane.
- [ ] In Top views VisualARQ objects draw as 2D plan.
- [ ] Elevation shown relative to the building elevation or the world Z origin.

## 5. Buildings
- [ ] Containers with their own elevation and an optional boundary: rectangle, or closed convex polyline of at most 8 edges.
- [ ] Options: Isolate, Duplicate, Set, Extract and Remove boundary.
- [ ] Deleting a building or level does not delete the objects inside it.

## 6. Views and viewports
- [ ] `vaSetView` sets the viewport to Top and turns on the cut plane of a selected building and level; its Level and Model options work in any view.
- [ ] **to watch:** layout and sheet setup (not in help beyond viewports).
- [ ] **to watch:** a project object, and multi-building section rules (not in help).

## Curva Lite today (from `docs/parity/05-levels.md`, checked 15 Dec)

Differences, in the order an architect would miss them most:
1. **Objects follow the level** — status: **differs** (ours off for a new file and for the level that comes with a building; VisualARQ on). Our choice, kept on purpose; ask the owner.
2. **Plain Rhino solids and curves follow a level** — status: **differs** (ours do not; VisualARQ does, tried in 2 files). Possible now, if the owner asks.
3. **First level in a new file** — status: **differs** (ours Floor 1 at 0; VisualARQ none). Our choice.
4. **Last level and last building cannot be deleted** — status: **differs** (VisualARQ deletes both; ours keeps them). Our choice.
5. **Set floor plan: top view, cut on, hidden-line display, zoom** — status: **differs** (ours uses Hidden or Technical display where Rhino has no Hidden; zooms to the building). Rhino limit, mostly.
6. **Isolate and Show all** — status: **differs** (ours are buttons; Show all also turns the cut off). Our choice.
7. **Right-click menu of a viewport title** — status: **differs** (Rhino has no way to add to that menu). Rhino limit.
8. **Visible switch on a sub-level** — status: **differs** (VisualARQ clicks set sub-levels too; ours per row). Our choice.

Nothing in levels is **missing** or **waits on OPO**. Status key used: possible now, waiting on OPO, to watch.
