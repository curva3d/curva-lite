# Behaviour note: doors and windows in a curtain wall (from public help, 22 Dec)

Source: help.visualarq.com/architectural-objects/door/ and /door/door-from-curves/, and /architectural-objects/window/ and /window/window-from-curves/ (read 22 Dec 2026). The curtain wall page does not name doors or windows, so the host rules below come from the door and window pages, where the host list is: wall, curtain wall, slab, roof, or floating.

## What the help says
- [ ] A door or window is inserted with its insert dialog and an insertion point. Near a host path (including a curtain wall path) it snaps into that host. Orientation and opening side are asked only when no host is detected.
- [ ] Placed in a host, it cuts an opening in that host. Placement in a wall creates the opening automatically.
- [ ] Moving it off the host surface or path detaches it. Dragging it into another host moves it there (window control points: drag to move, possibly into another host).
- [ ] Alignment: Interior, Center or Exterior; alignment offset; horizontal Left, Center or Right; vertical Bottom or Top. Elevation default 0 (for a window, after insertion it is world Z).
- [ ] Opening side: a control point flips it. With the offset option, the opening side is not asked.
- [ ] From curves: FromCurves, then closed curves. The door page says "planar", the window page says "vertical". Goes into a host only if placed close enough; curves need not be parallel to the host.
- [ ] Cut depth default Auto (cuts through the host).
- [ ] Max Aperture (%) and Aperture (%, default 50, range 0 to 100) are shown in the Top viewport in plan view mode as a line and an arch.

## Not in the help
- [ ] How the curtain wall's mullions and panels end at the opening.
- [ ] Whether an opening in a curtain wall needs extra mullions.

## To check in VisualARQ (new unsaved model, on the PC)
- [ ] How mullions and panels end at a door's or window's outline. Working rule until then: cut at the door's outline, no extra mullions. To check in VisualARQ.
- [ ] Placement in a curtain wall: which curtain wall cells the opening takes.
