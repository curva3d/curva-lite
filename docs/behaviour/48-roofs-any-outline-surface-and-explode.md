# Roofs of any outline, roofs from surfaces, and exploding a roof

Written on 22 December 2026 from VisualARQ's public help (help.visualarq.com, roof pages and the roof explode page) and a
Rhino forum thread on roofs from surfaces. Nothing here was tried in VisualARQ yet. Points marked **(to confirm)** are our
reading and must be looked at in Rhino with VisualARQ beside us.

## Roofs from closed curves (any outline)

- The command takes one or more closed curves that are planar. (Public help.)
- Each closed curve becomes one roof; the curve stays in the model. (Our reading, matches `14-roofs.md`.)
- A type that does not fit the curve is refused with a message. (to confirm: the exact wording of VisualARQ's message)
- Outlines with curved edges: the help does not say how they are cut. (to confirm)
- Needs in OPO: a straight-skeleton operation for any outline, curved edges, and an add/subtract of boundaries.
  Opened as OPO issue 155 (opo-format/opo) and linked to library issue 136. Until it ships, Curva Lite offers only rectangles
  and the L-shaped hip with equal arms.

## Roofs from surfaces (Composite)

- A roof made from surfaces gets the type Composite. (Public help.)
- A Composite roof cannot be changed to shed, gable or hip. (Public help.)
- Polysurfaces are not supported by the command: the surfaces are taken one by one. (Public help, forum; to confirm)
- Our plan: one sloped slab for each surface, with the layers of the roof style, once OPO's sloped slab
  (`IfcSlabSloped`, on branch `agents/slopes-2`, not yet in a released library) is available.

## Explode to roof slabs (`RoofExplode`, VisualARQ's `vaRoofExplode`)

- Runs on a roof, then the roof is picked. (Public help.)
- Makes one roof slab for each slope. (Public help: "individual roof slabs".)
- Whether it works on a Composite roof is not stated. (to confirm)
- Tried so far: Rhino's own `Explode` on a roof gives four plain closed polysurfaces with no style and no link. That
  is not `vaRoofExplode`, and the result there is not a yardstick. (to confirm with `vaRoofExplode`)
- Our plan: one sloped slab per slope, from OPO's sloped slab, with the layers of the roof style. Last in the order of work.

## To look at in Rhino, next to VisualARQ

1. A closed planar outline with three corners and with four corners: the form and each slope's angle. (to confirm)
2. An outline with a curved edge: how it is cut and whether the curve stays. (to confirm)
3. A Composite roof from one surface and from two surfaces meeting at an edge. (to confirm)
4. `vaRoofExplode` on a hip roof and on a Composite roof: the slabs, their layers, and whether they keep a link. (to confirm)
