# Grasshopper styles for doors and windows (plan, not built)

> **Left out by the owner's rule** (`docs/plan.md`, decision 10). Curva Lite has no styles made with Grasshopper. What was built was taken
> out for 0.1.6. A file of 0.1.5 with such a style is refused with the reason and stays as it is: see "Styles made with Grasshopper" in
> `docs/architecture.md`. This page is kept only as a record. Do not build from it.

Source: `docs/behaviour/42-grasshopper-styles.md` (the first version covers columns and beams only). What stands
under "What we choose" is **our choice**. What VisualARQ does stands under "What VisualARQ does", with its source or "to try". Nothing here
is built yet.

## What 42 says that carries over

- A style of a kind can be a Grasshopper style: a `.gh` file is read, its inputs become values of the style, its outputs become the
  shape. The wizard, the trust question, the picture, undo steps and the file keeping its own copy work as for columns.
- Doors and windows are among the kinds with a Grasshopper style (help).
- The inputs that read the host (for example the wall thickness of a door) are not in the first version (42, line 51).

## What we choose (the simplest that works)

1. A door or window style may be a Grasshopper style. It holds the file and the values of the inputs, as a column style does.
2. Size comes from the object, not the file. The inputs named `Width` and `Height` (any case) take the width and height of the door
   or window and are not shown as values of the style. Other number and toggle inputs are values of the style, and an object can
   override them as in columns.
3. The shape is what the file outputs, in the frame of the door: x along the wall, y through the wall, z up, the origin at the middle
   of the bottom edge on the wall's axis. The first geometry output is the shape. A second output named `Opening` (a closed curve in
   x and z, or a box) is the hole cut in the wall; without it the hole is the box of the width, the height and the wall's thickness.
4. The plan symbol is what the shape gives (its cut at the cut plane and what lies below), as for a column. No swing is drawn from the
   file; swing, hinge and opening side stay settings of the object, and a Grasshopper style does not read them.
5. Hosting stays ours: the door sits in a wall, moves with it, cuts it, and has the same settings as a door of any other style.
6. Sharing and undo: as for columns (42, line 167).

## What VisualARQ does

Read on 21 December 2026, in our own words. What was tried on 22 December follows the reading, under "Tried in VisualARQ 3.2".

- **From the help:** VisualARQ's public help. "(tutorial)" means its public tutorial for that kind on its web site, "(forum)" an answer
  of its makers on the public McNeel forum. The help was written for 3.0 and forum answers are older or newer, so they weigh less.
- **To try:** the sources do not say it, or contradict each other.

### The open questions of doors and windows

| Question | Answer | Where from |
|---|---|---|
| How are width and height bound? | Not at all. They are plain inputs like any other: a decimal number of the type Length, with "Editable by" Definition, Style or Object. No name is special | From the help (tutorial) |
| Does the size in Properties, or the named sizes of the style, still count for such a door? | | To try |
| How is the thickness of the wall bound? | By the name of the input. An input named `%<this.host.thickness>%` takes the thickness of what the door sits in. `%<this.host.height>%` takes its height | From the help |
| Which other values of the host can be read? | The makers point to a component that lists the names of an object's properties. The style of the host was asked for as a wish, so it may not work | From the help (forum); to try for others |
| In which order do host values arrive? | Order plays no part, as each goes by its name | From the help |
| What if there is no host, or the name is not found? | The value that is set in the definition itself is used | From the help |
| Does it follow at once when the wall gets another thickness? | | To try |
| What makes the hole in the wall? | A closed curve, chosen as `Profile` among the linked properties in step 2. With the choice `Auto`, the box around the whole shape cuts the hole | From the help |
| Is that curve an input or an output of the definition? | The tutorial says both: an output in its preparation, an input in the wizard | To try |
| Can a solid make the hole? | No, only a curve or the box (forum, 2018 and 2020) | From the help (forum); to try in 3.2 |
| Can a door have separate parts, such as frame and leaf? | Yes. Each geometry output is a part with a name of its own, that of the output. The example has a panel and a guide rail | From the help (tutorial) |
| Does each part have its own colour, layer and hatch? | The other kinds say that styles made this way have components, as many as the definition gives | From the help for beams, furniture, elements and annotations; to try for doors |
| Where does the plan symbol come from? | From the parts ticked for `Plan`. A solid is cut at the cut plane of the level. It shows only from above, with the cut on. Without a ticked part nothing shows in plan (forum) | From the help |
| Can a flat curve be a part for `Plan` only? | Curves are allowed outputs, and each part has its own ticks. One answer (forum) describes drawing the swing that way | From the help; to try |
| Is a swing drawn by itself? | Nothing says so | To try |
| Do aperture and opening side come from the object? | In the example they are inputs of the definition: a number from 0 to 1 of the type Percentage, and a list with 0 and 1. The makers said that the standard properties cannot be read, as these styles have parameters of their own (forum, 2022). `%<this.openingSide>%` was tried by a user and did not work then | From the help (tutorial, forum); to try in 3.2 |
| What do the buttons that turn a door round do then? | | To try |
| Windows: are sill and glazing separate outputs? | There is no fixed list of parts for any kind. Whoever makes the definition decides which outputs there are | From the help |
| Which kinds of host can it go in? | The choice of host kinds in a normal door style is not there for these (forum) | From the help (forum); to try |

### Position and direction

- The front of the door lies in the plane of x and z of the definition, and its place is measured from the origin (help, tutorial).
- The middle of the bottom edge of the hole curve lies on the origin. With `Auto` it is the middle of the bottom of the box around the
  shape (help, tutorial).
- Which side of the wall y points to, and whether y = 0 is the middle of the wall **(to try)**.

### The wizard, for all kinds

- Four steps, as in 42: file, configuration, geometry, parameters (help).
- An input is a first component with nothing connected to it. An output is a last component with nothing behind it (help).
- An input called Height is found by itself for the height of a wall (tutorial). Whether a curve called Profile is, for a door **(to
  try)**.
- Types can be changed in step 4: Length, Percentage, Angle, Integer and others. A percentage shows 0 to 1 as 0 to 100%, an angle
  shows radians as degrees (tutorial).
- Named groups in the definition sort the parameters in the wizard and later in Properties. A group with the name of a group that
  Properties already has joins it (tutorial).
- The outputs that are numbers, texts or yes and no can show in Properties, tables and tags (help).
- Geometry that an input needs is best kept inside the definition. Else it is red in step 4 and has to be picked (help).

### Linked properties for each kind

| Kind | What is linked in step 2 | More | Where from |
|---|---|---|---|
| Door, window | The curve of the hole, or `Auto` | See above | From the help |
| Opening | Not said; in the list of kinds | | To try |
| Wall, curtain wall | The path curve, and the height | The height has to be a decimal number; a whole number is not taken. Linking it is what makes joints and extending work | From the help (tutorial for the last) |
| Beam | The path curve | A turned profile is an input of the type Angle | From the help |
| Railing | The path curve | Slopes are not mentioned | From the help |
| Slab, roof | The boundary: a flat closed curve, or a surface | The surface is advised, as adding and subtracting a boundary then work | From the help (tutorial) |
| Column | A point | Without one, the origin | From the help |
| Furniture, element | A plane or a point | With a plane it can lie on any plane, with a point it always stands upright | From the help (tutorial) |
| Annotation | A plane or a point | No own plan: it shows alike in model and plan. Its inputs can read the height, alignment and font of the text style, by name: `%<component.textHeight>%`, `%<component.textAlignment>%`, `%<component.fontFamily>%` | From the help |
| Stair | Nothing. It stands on its insert point | Alignment, steps and sizes are plain inputs | From the help (tutorial) |

Only doors and windows of this sort cut a wall. Elements and furniture do not (forum, 2023).
Openings, doors and windows in a wall made this way, and how such walls join, are not described **(to try)**.

### Tried in VisualARQ 3.2 (22 December 2026)

One turn of about 20 minutes with our own definition (the one described under "Steps for the turn"). VisualARQ puts a door where the
real mouse is, so the door went into the wall near its end. That changes where it sits, not what it is made of.

| Question | What was seen |
|---|---|
| A Grasshopper style that comes with VisualARQ? | None in the list of door styles of a new model: only `Default` |
| Width and height | Plain inputs. Step 4 lists `Aperture`, `Height` and `Width`, each of the type Length and editable by Style. They show again as rows under Geometry on the tab Parameters of the style. The door took 1000 by 2100 from them. The size rows of a normal door style are not there |
| Inputs with a host name | `%<this.host.thickness>%`, `%<this.host.height>%` and `%<this.openingSide>%` are not in the list of step 4: they are taken by their name and hidden |
| Host values | In a wall 250 thick and 2700 high, `Seen thickness` showed 250 and `Seen height` 2700, not the 77 and 2222 of the file. The frame was 250 deep |
| A wall that changes | The height of the wall set to 3300 in Properties: `Seen height` became 3300 at once. Thickness was not tried, as it belongs to the wall style |
| Curve of the hole: input or output | An output. The list `Opening profile` in step 2 starts at `<auto>` and offers every output by name: solids, curves and numbers alike. It does not pick `Profile` by itself |
| The hole | With `Profile` chosen, the hole was that curve: 1200 wide and 2100 high (the wall lost 0.36 m³ over the 686 mm of it that lay in the wall) |
| Parts | Step 3 lists the other outputs, `Leaf`, `Frame` and `Symbol`, as Geometry, with Model, Plan and Preview all ticked at the start. The curve chosen for the hole is not a part |
| Number outputs | Listed apart in step 4, as Length, visible by Object. In Properties they are rows with the unit, such as `250.000 mm` |
| Direction of y | For a door in a wall along x, plus y of the definition went to plus y of the world: the 800 long `Symbol` line reached y 925 (125 + 800). y = 0 is the middle of the wall: the frame ran from −125 to 125 |
| Opening side | A Left/Right row in Properties was changed from Right to Left: the shape stayed and `Seen side` stayed 0. Which property that row is was not settled **(to try again)** |
| Tabs of the style | Only Attributes and Parameters. No Host page, and no Sizes or Geometry page as normal door styles have |

## What this means for our choices

1. **Choice 2, `Width` and `Height` by name, is ours only.** In VisualARQ all sizes are parameters of the style. Keep ours: the size
   handles, the named sizes and the tables of our doors then keep working. A file without inputs of these names has a fixed size, and
   its width and height come from the hole.
2. **Choice 3 fits:** the same origin and planes. Let the user also pick the hole curve in step 2, with `Auto` as the start; an output
   called `Opening` is then the choice made beforehand.
3. **Host values: take over the names.** Read an input named `%<this.host.thickness>%` or `%<this.host.height>%`, with the value of the
   file when there is no host. This is what definitions that people already have use. It moves these two into the first version of
   doors.
4. **Choice 4 needs one more tick:** each part for model, plan and preview, curves too. That is how a definition brings its own swing.
5. **Aperture and opening side:** plain inputs in VisualARQ. Ours may offer the names `Aperture` (0 to 1) and `Opening side` (0 or 1) as a
   reading of the object's own settings, beside plain inputs. Wait with this for the turn.

## Steps for the turn in VisualARQ

At most 40 minutes, after the 0.1.3 candidate has been checked. All in a new model, with definitions of our own that hold simple boxes.
The definition of a style that comes with VisualARQ or from its web site is not opened, saved or copied.

Made before the turn, by a script of our own in the same Rhino: one definition with the number inputs `Width` 1000, `Height` 2100,
`%<this.host.thickness>%` 77, `%<this.host.height>%` 2222, `Aperture` 0.25, `%<this.openingSide>%` 0; the solids `Frame` and `Leaf`, with the
leaf off the middle and to one side in y; the curve `Profile`, 200 wider than the frame; the flat curve `Symbol`; the number outputs
`Seen thickness`, `Seen height`, `Seen side`. The odd numbers 77 and 2222 show when a value of the file is used.

| # | Minutes | Do | Look at |
|---|---|---|---|
| 1 | 4 | Start, a wall 300 thick and 3000 high, one 150 thick. Make the definition | It is saved and opens in the wizard |
| 2 | 3 | Door styles: is there a style made with Grasshopper among those that come with it? If so, look at its pages and tabs as a user does, then `Edit` and `Cancel`. The same list for windows, furniture and elements | Which tabs it has, its components, the linked properties, who edits what. If none comes with it, write that down |
| 3 | 5 | New, Grasshopper door style, our definition. Stop at each step | Step 2: the list for Profile, its start, whether `Profile` is offered as an output, whether it is chosen by itself. Step 3: parts, ticks at the start, curves. Step 4: types at the start for each input |
| 4 | 4 | Finish with `Profile`. Insert the door in the 300 wall | Size of the hole: 1200 wide, or 1000. `Seen thickness` 300 or 77, `Seen height` 3000 or 2222. The side of y and the place of y = 0 |
| 5 | 3 | Edit, `Auto`, finish | The hole is now the box around all parts, or the frame only |
| 6 | 4 | Properties of the door | Which standard rows are there: Profile, width, height, alignment, aperture, maximum aperture, opening side, elevation. Change width there and as a parameter: which one counts |
| 7 | 3 | Turn the door round and swap its opening side with the control points or in Properties | `Seen side` 0 or 1, or a mirrored shape |
| 8 | 3 | Change the thickness of the wall. Move the door to the 150 wall, then off all walls | The values follow at once; 77 comes back without a wall |
| 9 | 4 | Top view, cut on. Tick `Symbol` for plan only, `Leaf` for model only | The flat curve shows in plan and not in 3D. Whether a swing is drawn as well |
| 10 | 3 | The style's window | Each part has its own attributes. Whether the page Host is there |
| 11 | 3 | *If time is left:* the same definition as a window and as an opening | Only what differs |
| 12 | 1 | Close without saving. No autosave left, the lock given back | |

When time runs out, 3, 4, 6 and 7 count most.

## Next kinds (not described yet)

Furniture, elements and annotations stand on a point or a plane and have no host, so a file there needs only a size and a shape: they
come after doors and windows. Beams and railings need only a path curve, and stairs only a place, so these are next. Walls, curtain
walls, slabs and roofs also have joints, openings or boundaries that change, which the help does not explain for these styles.

## What is built (21 and 22 December, branch agents/starting-styles)

Built from "from the help" and then set beside "Tried in VisualARQ 3.2" above:

- A door and window style can hold a Grasshopper definition (`grasshopper` in the style, written only when there is one). Older
  Curva Lite refuses such a list and such records. Openings have no such style, as VisualARQ has none for them (tried, parity 04).
- Width, height and every other input are plain inputs, shown as rows of values. The size of such a door is that of the box of its
  hole. The Properties page and the command line hide Profile, Width and Height, and it has no size handles.
- Inputs by name: `%<this.host.thickness>%` and `%<this.host.height>%` get the thickness and the height of the wall the door stands
  in (without a wall, the value of the file counts), and `%<this.openingSide>%` gets 0 for a door that opens to the left and 1 for one
  that opens to the right. All three follow the object, are part of the run's key, and are in no list of inputs.
- Own values (`SetDoorValues`) and their checks are those of columns (`grasshopper::Programmed`, written once for all kinds).
- The hole (`Opening profile`, step 2): `Auto` (the start: the box around the parts ticked for model) or any output, solids, curves and
  numbers alike. Nothing is picked by itself. The chosen output is no part. A closed flat curve that stands
  upright across the door cuts the wall in its own shape, with curved sides followed by short straight ones. A solid cuts the box around
  it, and a number, which has no box, that of `Auto`. Rhino gives the box and the shape to the core (`set_hole_box`).
- One named part for each other geometry output, each with model, plan and preview ticked at the start.
  A part not ticked for plan shows in no floor plan and in no plan drawing. A part ticked for plan but not
  for model shows in floor plans only, in no other view or drawing, and is picked there only; its block keeps it. Snapping in other views can still find it.
- Number outputs show in Properties as read-only rows with the unit of the document, as lengths. A new door or window style shows
  them from the start.
- The frame of the definition is that of the door: x along the wall, y to the wall's left, y = 0 in the middle of the wall (with the
  alignment in the middle), z up.
- The styles window shows the attributes and the inputs that the style sets, with a picture from the preview parts: no sizes, no
  geometry and nothing about hosts.

Where ours still differs, or is still to try:

- **Opening side (to try).** Which number VisualARQ gives which side, and whether changing the side should also mirror the shape, was
  not settled. Ours does not mirror: the definition reads the number. `OPENING_SIDE` and `Door::run` are the places to change.
- **Aperture and swing** are not given to the definition. Nothing is drawn by itself for the swing; a definition brings its own with
  parts for plan only.
- **Types of values.** There is no choice of the type of an input or output, so every number output of a door or window is a length.
- **A wall that changes:** a new height or thickness runs the definition again; in Rhino this is not tried.
- **Not tried in Rhino yet:** a window of such a style, and a wall that changes. The tests of doors pass.
