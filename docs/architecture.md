# How Curva Lite is built

```
Rhino  <->  C# layer  <->  curvalite.dll (Rust)  <->  OPO engine + opo/ object files
            commands        rules and shapes          wall corners, door shapes
            dragging
            drawing, saving
```

| Part | Where | Job |
|---|---|---|
| Core | `crates/curvalite-core` | Every building rule and calculation. Knows nothing about Rhino. |
| C interface | `crates/curvalite-ffi` | Builds `curvalite.dll`, and `libcurvalite.dylib` for [Mac](mac.md). Two functions, JSON in and JSON out. |
| OPO objects | `opo/` | The definitions of walls, doors, windows and everything else that OPO shapes, with their licences. Ships next to the DLL as a folder. |
| Rhino layer | `rhino/CurvaLite` | The plug-in (`.rhp`). Builds Rhino objects from what the core says. |
| Check of the core | `rhino/CoreCheck` | A small program that loads the core as the plug-in does, for a computer without Rhino. Not shipped. |
| Rhino tests | `rhino/CurvaLite.Tests` | A second plug-in that runs the tests inside Rhino. Not shipped. |

## Inside the core

| File | Job |
|---|---|
| `model.rs` | What is saved for a wall, a door and an opening, and the starting values |
| `order.rs` | The order in which walls were drawn |
| `window.rs` | The window styles, and what windows have that doors do not |
| `opo_window.rs` | Windows in OPO: the sizes that it would get wrong, the sills, and the shape |
| `attributes.rs` | How the objects of a style and their parts look: layer, material, colours, lines and section style |
| `layer_solids.rs` | A solid for each layer of a wall whose layers look different |
| `slab.rs` | The same for a slab, and the changes that only slabs have |
| `member.rs` | The same for a column and a beam. Both are a `Member`: a straight piece with a profile |
| `profile.rs` | The styles of columns and beams: a profile with its sizes, a material, and for columns a height |
| `member_size.rs` | Which size of its style a column or beam has, or `Other` with its own |
| `opo_profile.rs` | Columns and beams in OPO: which profiles there are, the sizes each uses, and their shapes |
| `member_view.rs` | What a user sees of them: what changed, the preview, and the beams above a cut |
| `stair.rs` | The same for a stair: its settings and styles, how many steps it gets, the comfort rule, and the hole it needs in a slab |
| `stair_layout.rs` | Where the flights, the landings and the control points of a stair are |
| `opo_stair.rs` | Stairs in OPO: the shape, and what a plan shows of it |
| `stair_view.rs` | What a user sees of stairs: what changed, the preview, and the steps below and above a cut |
| `railing.rs` | The same for a railing: its settings, its styles and its changes |
| `railing_path.rs` | Which paths can carry a railing, and the middle of a railing that lies beside its path |
| `opo_railing.rs` | Railings in OPO: the sizes and slopes that it would get wrong, and the shape |
| `railing_view.rs` | What a user sees of railings: what changed and the preview |
| `curtain_wall.rs` | The same for a curtain wall: its settings, its styles and its changes |
| `curtain_wall_corner.rs` | Which two curtain walls share a corner |
| `opo_curtain_wall.rs` | Curtain walls in OPO: the sizes that it would get wrong, and the shape |
| `curtain_wall_view.rs` | What a user sees of curtain walls: what changed and the preview |
| `space.rs` | The same for a space: its settings, its styles, its changes, and the values that its label can show |
| `room.rs` | Finding a room: the area around a point that is closed off on all sides |
| `space_room.rs` | Which objects close off the rooms on a floor, and the room that each space gets |
| `space_view.rs` | What a user sees of spaces: what changed and the preview |
| `table.rs` | Tables and table styles: their settings, the starting styles and their changes |
| `table_rows.rs` | What a table shows: rows, shared rows, sorting and totals, from the values of tags |
| `table_export.rs` | Writing a table to an Excel or CSV file |
| `tag.rs` | The same for a tag: its settings, its styles and its changes |
| `tag_clear.rs` | Keeping a new tag clear of the tags around it |
| `tag_follow.rs` | Where a new tag goes, and how it goes along with its object |
| `tag_values.rs` | What a tag can show of each kind of object |
| `tag_view.rs` | What a user sees of tags: what changed and the preview |
| `guide.rs` | Guides and guide styles: their settings, labels that count on, grids and their changes |
| `guide_edit.rs` | The edits of guides, kept out of `edit.rs` so that it stays short |
| `guide_follow.rs` | What lies on a guide, and moving or stretching it when the guide moves |
| `guide_view.rs` | What a user sees of guides: flat in plans, upright from aside, what changed and the preview |
| `door.rs` | The settings of doors, openings and windows |
| `saved.rs` | Everything that a file has of Curva Lite, and putting it in a model: for `load` and `restore` |
| `placeholder.rs` | Texts with values in them, such as `Area: %<area>% m²`. One function for every kind of text. |
| `label.rs` | The lines of a text below each other, and about how large it is |
| `wall_view.rs` | What a user sees of walls and doors: what changed and the preview |
| `joints.rs` | Where walls or beams of the same style join |
| `slab_view.rs` | What a user sees of slabs: what changed and the preview |
| `area.rs` | Areas in plan with holes: checking, adding and subtracting them |
| `styles.rs` | Wall styles and slab styles: the ones every file starts with, editing them, and styles from another file |
| `levels.rs` | The list of buildings and levels, and every change to it. It is not part of a session. |
| `follow.rs` | What goes along when levels move |
| `level_view.rs` | What one view does with the levels: which are hidden and current, and which heights are left to see |
| `plan_visibility.rs` | How an object shows in a floor plan: hidden, as far as it is cut or lower, or also above the cut |
| `cut.rs` | What a floor plan shows besides the cut solids: lines between layers, the swing of doors, and the cut line, the arrow and the numbers of stairs |
| `section.rs` | Section lines: what limits the view (cut, depth and ends), which way it looks, references, and how the line is drawn |
| `drawing.rs` | Plan and section drawings: what they show by depth and area, when they are out of date, and what happens without their level or section line |
| `stamp.rs` | The short text that says whether a drawing is out of date |
| `opening_elevation.rs` | Opening elevations: which doors and windows share one, their references, where they go side by side, and when one is out of date |
| `opening_drawing.rs` | What an opening elevation draws: the frame, the leaves and how they open, the sizes and the reference |
| `rules.rs` | Choices that may change: joining distance, snapping, alignment, aperture |
| `cleanup.rs` | Which wall ends meet, and where |
| `attached.rs` | Solids that an object carries: added, subtracted, cutting from outside, or the whole shape of a wall. The core keeps them as text and the rules; Rhino builds and cuts them (`SolidsOnShape.cs`). They are in the record, so version 100 refuses it in older Curva Lite |
| `hosting.rs` | Which wall a door is in, and where |
| `edit.rs`, `apply.rs`, `transform.rs` | Every change a user can make, and how it is applied |
| `opo.rs` | The only file that talks to OPO |
| `layers.rs` | The lines between the layers of a wall, from the areas that OPO gives |
| `tidy.rs` | Takes what is thinner than 0.01 mm out of the outlines of joined walls, and parts outlines that touch themselves: Rhino cannot build those |
| `rebuild.rs` | Makes new shapes for what changed and keeps the rest |
| `preview.rs` | Turns solids into lines |
| `session.rs` | One open model: apply, preview, report |

An edit runs in this order: change the saved objects, find the corners of all walls, compare what each
shape depends on with last time, and rebuild only the ones that differ. If any step fails, nothing
changes.

## Which wall runs through

Each wall saves its place in the drawing order (`order`). The core always goes through the walls in this
order, and OPO gets them in it. It decides two things:

- Where walls cross, the earlier one runs through.
- Where three or more ends nearly meet but their lines do not cross in one point, the two earliest walls
  that can make the corner do so. The others run against them.

It does not matter for a mitre of two walls, for an end against the side of another wall, or for ends that
all meet in one point: there the lines alone decide.

- A new wall gets the highest number plus one. Deleting leaves a gap, so undo can put the wall back.
- Copies, pastes and imports come after every wall that is there, because two files can use the same numbers.
  Among themselves they keep their order. An import into an empty file does too.
- Walls from before 0.1.2 have no number. They count as 0: before all numbered walls, and among themselves by
  id, as those versions did. So such a file always looks as it did. Opening it changes no record.

## Wall styles and layers

A style has a name, a height and layers, each with a `name`, a `thickness` and a `kind`: `core` or `finish`. The
first layer is the inside, on the right of the wall seen from its start to its end, and the last one is the outside. Every file starts with `Generic 300 mm` (one layer), `Outside wall 350 mm`
and `Partition 100 mm`.

- **Where styles are saved.** The list is a text of the document (`CurvaLite`, `WallStyles`), written when a style
  changes. Each wall also has its whole style in its record (`style`), so the style comes along to another file
  and undo brings both back. A wall without `style` in its record has the first style as every file starts with it.
  That is how walls from before there were styles read, and they are still written like that.
- **Walls from another file.** `load` and `restore` make the styles of the walls styles of the model. Where one
  has the same name but other layers, theirs gets a number after its name. Rhino takes over the texts of an
  imported file where this file has none; `StyleStore` puts that back, so only the styles of walls come along.
- `Generic 300 mm` can get other layers, but no other name, and it cannot be deleted: new walls start with it.
- **Walls of different heights.** Two walls join where both are, so a wall that goes on above or below another has a square end
  there. OPO makes one piece for each range of heights, and the plug-in joins the pieces without a line between them.
- **A wall is one solid, unless its layers look different.** See "Attributes of styles". `layer_lines` are the edges of OPO's layers that are not edges of the wall: lines
  on top of it. They are left out where an opening goes through the top. A wall of one layer has none, so its block
  is the same as before. In Rhino they are ordinary curves in the wall's block, so they also show without
  Curva Lite. The solid of a layered wall hides Rhino's own line through the middle of each face, as it would look
  like one more layer.
- **Mirroring** a wall whose layers are not the same from both sides turns its line round: start and end change
  places, because the first layer is always on the right. Its doors are turned with it and stay where they are.
- To add something to styles later, add a field with a default to `Layer` or `WallStyle`, and a new record version.

`styles.rs` does all of this once for every kind of style. A kind says what it is with the trait `Style` (its starting
list and its limits), and an object that has one with the trait `Styled`.

### Attributes of styles

Every style has `attributes`: `own` for the whole object and `parts` for each part by its name, as
`docs/behaviour/31-style-attributes.md` describes. The layers of a wall and a slab have theirs in the layer itself. `attributes.rs` checks them
and works out what each part gets; Rhino's layers, materials, line types and hatch patterns are only names to the core.

- **Only what differs from the start is saved.** At the start the whole is "by object" and a part is "by parent". So a style that nobody
  gave attributes is written as before.
- **`looks` in the answers** has, for each part that has any, what it ends up with: that of the part, else that of the style. The empty name
  is every other part. The parts of a wall or slab are `Layer 1`, `Layer 2` and so on, in the order of the style.
- **A wall or slab whose layers do not all look the same is made in pieces**, one for each layer (`parts`, besides `solid`). Volumes, joints, tags
  and spaces still use the one solid. The openings are cut from each piece.
- `shape_changed` is also true when only the looks changed, so the plug-in makes the block again.
- **Versions.** A model with a wall, door, opening or window in it whose style has attributes has `version` 7. Slabs and stairs then have version 3,
  and the other kinds version 2. A list of styles gets the next version too, only when one of its styles has attributes.

### Own fields

`fields.rs`, `field_edit.rs` and `field_view.rs` hold the user's own fields, as `docs/behaviour/32-own-fields.md` describes.

- **Three places.** The file (`Model::document_fields`: the fields, and their starting values), a style (`attributes.fields` of any style: its own fields,
  and the values it gives to its own fields and to the fields of the file that are meant for its kind) and an object (`fields` in its record: its own
  values by name). The nearest value counts: object, then style, then file (`fields::resolve`). A field only counts where its kind of object and its
  layer fit. Rhino's layer of an object is only known to Rhino. The plug-in tells it (`Session::set_object_layers`, `Model::object_layers`, not saved),
  and the core makes the tags, labels and table cells again when it changes. An object whose layer was not told shows every field, as it did before.
  A plain Rhino object has the kind "rhino object" and keeps its values itself, as a user string `CurvaLiteFieldValues` (`PlainValues.cs`): only the page
  Properties shows them, tags and tables do not take plain objects.
- **Values are kept in metres, square metres and cubic metres** whatever the unit of the file. `Fields` answers them in the unit of the file, and `TypeValue`
  reads typed text in it. `field_value` (in the plug-in's requests) reads what was typed in a style window.
- **Saving.** The file's fields are a text of the document (`CurvaLite`, `Fields`), written when they change, as for tables, and part of `Saved`
  (`document_fields`). Records have `fields` only when the object has a value, so a record without values is written as before.
- **Versions.** Everything new since 0.1.0 shares one version for each kind of record: walls, openings and windows 7; slabs and stairs 3; sections 2; the
  others 2. An object with an own value, or with a style that has fields or values of them, has that version, so an older Curva Lite refuses it with a message
  instead of dropping the values when it changes the object. A list of styles gets it when one of its styles has fields. Taking the last value away gives the
  old version back. The fields of the file need no version: an older Curva Lite does not read that text, and keeps it.
- **Pasting.** `Saved::source_fields` says that objects come from another place. `fields::adopt` brings each value over, and makes the fields of the file
  that are missing there, with a message (`Model::field_notes`). A value is dropped, again with a message, when the file has a field of that name with a kind that
  does not hold it. The plug-in writes the definitions of the fields that an object has values of next to its record, as a user string `CurvaLiteFields`
  (`FieldCarry.cs`): Rhino keeps it through copy and paste. Fields of styles are not carried: a style is not pasted with the object.
- **Removing a field of the file** takes its values out of the objects and out of every style that holds one, also the copy that each object keeps
  (`field_strip.rs`), in one step. The question names how many objects and styles have a value.
- **Texts.** `parameters["Name"]` is the object's value and `style.parameters["Name"]` its style's. Tags, labels of spaces and table columns read them
  through `placeholder::parameter_value`. A field that is not there or empty shows nothing. A table column that names a field can be typed in: the row says so
  with its key, and the plug-in changes the objects' own value.

### Older versions and files with styles

Versions before 0.3 know one style. They would make every wall 300 mm thick. So every record in a model with a wall
of another style has `version` 3, which they refuse, as explained below for openings. A style that no wall has does
not matter to them: they do not read the list.

**The side of the first layer.** Until `version` 5 of walls and version 3 of the list, the first layer was on the left. What
such a record or list has is turned round when it is read (`updated` in `model.rs` and `styles.rs`), so a wall looks as before.

- Each record and each list counts by its own version, so it does not matter which of them were written since, or what undo
  brings back. A model with a wall whose sides differ has `version` 6; the list always has.
- When a file opens, the plug-in writes the turned records and the list, without an undo step. The file then counts as changed.
- The starting styles run from the inside to the outside, so the outside of a new wall is on the left, as before. A wall with a
  starting style from an older file has the same style as a new one, so nothing gets a number after its name.
- OPO takes the layers from left to right, so `rebuild.rs` gives it the list the other way round.
- `exterior` of a door is still the left of the wall.
- `tests/layer_sides.rs` opens a file that the package of 15 December 2026 saved, with most kinds of objects, and compares
  every shape with what that version made.

### Files of earlier versions

`crates/curvalite-ffi/tests/old_files.rs` opens files that earlier versions wrote, and compares shapes, plans, joints, tables and
guides with what those versions showed. It opens each file as it is, saved again by this version, without lists of styles as
when objects are pasted, and with the starting styles of now. A folder of `tests/old_files` has the name of the commit that wrote it. `4baa579`
wrote records as the package of 15 December 2026, 08:52, does. Of the older ones, only files are there whose records or styles differ
from those of a later folder. A file here never changes, and one is never taken out because it fails.

**One exception: the swing of doors.** Up to 0.1.0 a plan showed how far a door stood open. Now it shows the swing up to the maximum
aperture, as VisualARQ does (`docs/behaviour/29-door-and-opening-styles.md`), because a new door is closed and then had no swing at all. So
the floor plans of older files change in this one point, for doors that are not open as far as they can be. The test works out that
swing from the old one: the same hinge, the same leaf, turned to the maximum. Anything else that differs still fails. A plan drawing that
is already placed stays as it is until the user updates it, and says that it is out of date.

**For each package that the owner gets:**

1. Make a folder outside the repository, and run `OLD_FILES=<that folder> cargo test -p curvalite-ffi --test old_files -- --ignored` on the
   commit of the package. It prints what it left out, which must be nothing.
2. Copy the files whose records or styles are written in another way than before into `tests/old_files/<commit>`. All of them are about
   1.2 MB, so leave out the rest.
3. Run the test. A new kind of object or setting needs a case in `cases` first. `ba6643d`, the first published package, is the
   first with guides, tables, and slabs with layers and pieces of their own.

## Buildings and levels

A building has a name, an elevation and levels. A level has a name, an elevation from its building, and a
`cut_plane_height` from itself. Its height is not saved: it is the distance to the next level.

- **The list stands alone.** Walls and doors do not name a level: their height says on which one they are. So `levels` takes the saved list and an edit, and
  answers the new list. C# keeps it as a text of the document (`CurvaLite`, `Levels`), written with the first change.
  A file without that text has the starting list, so opening and looking changes nothing.
- **Older versions** do not know the text. They keep it, and can still change the walls. The build of 14 December knows it but not `linked` and
  `link_to_level`: what it writes again is without them, so those switches are on again. A list of a newer version is
  left alone, with a message. A damaged one counts as none.
- Two levels of one building are at least 1 mm apart. The last building and the last level of a building stay. A cut
  plane is above its level.
- **Another unit.** Lengths are in metres, and `unit` in the list says how many of the file's units were in a metre when
  it was written, like `CurvaLiteUnit` on a block. When the file has another unit, the numbers stay, so every length
  becomes `unit` / now times larger. Nothing is written for that, so undo works past it. The first lists had no `unit`,
  and a file without a list has none either: C# then gives the unit the file had when it was opened (`written`), and
  writes the list when the file is saved. Where the records of walls say that unit already, it does not need to. An
  empty file keeps the starting list in real sizes.
- When Rhino scales the model (`UnitsChangedWithScaling`), the list is written in the new unit, in the undo step of
  Rhino's command. Without a command Rhino forgets all earlier steps, and then those of the list go too. When a model was
  scaled without Curva Lite, the size of its walls shows that. Without walls it cannot be seen, and the numbers stay.
- **Past the limits.** Another unit can bring levels closer together than 1 mm or further away than 100 km. `note` says so,
  no level is lost, and changes to such a list get wider limits: ten times past where the list is.
- The starting building and level have the same ids in every file, so that a view can name them before the list is saved.
- **What follows.** After a change of the list that moves levels, C# sends `follow_levels` with the list before and after,
  in the same undo step. When that is refused, the list does not change either. An object is on the level whose elevation
  is at or below its base, and below that of the next level, in the list before the change. The base of a free door is its
  bottom. It goes along when the level has `linked` and the object has `link_to_level`. With several buildings, only the
  first one where it fits counts, also when its level is not linked.
- A wall that stands on its level and is exactly as high gets the new height, also when its height came from its style: then
  it has one of its own. It keeps its height when the level above was deleted. A door or opening in a wall only goes
  along with that wall, whatever its own switch says. Adding, deleting and renaming move nothing.
- OPO has no object for a building or a storey: `ifc-coverage.md` leaves them to the application. Where its objects ask
  for the storey, they call it `level`, with `height`, and those are the names here.

## Plan and section drawings

A drawing (`drawing.rs`) is not part of a session and nothing in a session depends on it. Its record has a `version`, its
`kind` (`plan`, `section` or `opening_elevation`), the `area` of a plan (two corners, in metres), its `settings` and `made_from`.

- **The core decides, Rhino draws.** The `drawing` request gets every object that can be drawn (a box and a text for its
  shape). It answers how the drawing looks at the model (`view`: where its zero and axes are, the cut, the depth), which
  objects it shows and cuts, and the lines that are in no solid: between the layers of walls, and the swing of doors.
- **What is shown.** Something must be in the area and behind the cut for more than its edge, and not past the depth.
  Something flat that lies on the depth belongs to the drawing, as it does to its level. `level_below` under the lowest level
  is the same as `level`. A new plan drawing starts with `unlimited`, so it has the floor slab whose top is the level, as the live floor plan
  does. A section has no depth of its own: the section line has it.
- **Out of date.** `made_from` is a short text (64 bit FNV-1a) of the view, the objects that are shown and the lines, rounded
  to a thousandth of a millimetre. When it differs from that of now, the drawing is out of date. So changes outside the area
  do not count, and a level that moves does.
- **Without its level or section line** the answer has no `view` but a text in `lost`. The record stays as it was.
- The title starts as the name of the level or the reference of the section. It goes along with another level or section as
  long as the user did not change it.
- Dragging the first corner, or one beside it, moves the zero of the drawing. The answer says how far (`shift`), so that
  everything else stays in its place on the sheet.

### The Rhino side of styles, jogs and updating

- **Styles of section lines, plans and section drawings** are lists kept by the core and stored by Rhino as document text, one
  entry for each kind (`StyleLists`). One window (`DrawingStylesWindow`) and one command (`DrawingStylesCommand`) serve all three
  kinds; the small window to choose a style before drawing (`StyleChoiceWindow`) is left out in a script and when there is one style.
- **A section line draws its style** through `SectionLooks` (colour, line type, print colour and width, layer, visible), and its
  jogs and texts have handles (`HandleKind.SectionJog`, `SectionStartText`, `SectionEndText`).
- **A drawing's style** is applied by `DrawingLook` when the parts are given their attributes: what is seen, what is cut, title and
  boundary. A plan drawing that was made from a curve is trimmed by that curve (`AreaTrim` with a region). The scale is applied by
  `DrawingMaker` about the zero of the drawing; the ceiling plan is the same view mirrored in z.
- **Update by itself** (`AutoUpdate`) marks a document as changed on any object event and, when Rhino is idle outside a command,
  makes the drawings that ask for it again, in one undo step.
- **A section line takes its drawings along** when it is deleted (`SectionDeleting`), in the same undo step.

## Opening elevations

An opening elevation is a drawing of the kind `opening_elevation`, with the doors and windows it is of in `settings.openings`.
It shows the first of them that is still in the model; without any, `lost` says so.

- **The core draws it** (`opening_drawing.rs`), in the drawing's plane with the bottom middle of the door or window at zero:
  the outside of the frame (`cut`), the edges inside it (`beyond`), how each leaf opens (`symbol`: two lines that meet on the
  side of the hinges, or at the bottom for a leaf that tilts), the width above and the height on the left (`dimension`, with
  their values as texts), and the reference under it as a tag of the starting tag style. It is seen from the side that it
  opens to. A door has a frame face of 5 cm and a handle; a window shows its frame, posts, leaves and glazing bars from its style.
  So it needs no objects of the model, and the answer has `elevation` instead of `view` and `content`.
- **The same** are doors and windows with the same kind, style, width, height, height above the floor and hinge side, and for
  a window the same leaves and frame. Openings are left out: nothing of them shows from the front.
- **References** (`opening_groups`). A tag that is there stays: same doors with other tags get a drawing each, and those
  without one join the first tag. Others get the first free `D1`, `D2`, ... or `W1`, ... that no door or window has. The
  answer says which get it as their tag, which have no tag object yet, and where each drawing goes along the line, 0.5 m apart.
- **Out of date** as other drawings: `made_from` is the stamp of the lines, texts and reference, not of which door is drawn.

## Joints between walls

Joined walls stay separate solids, so a cut and the edges of their tops have a line where they meet. Between walls of the same
style it is left out in plan and section drawings, floor plan fills and live sections.

- The core decides which walls join (`joints`): a pair has the same style, and `near` says how far apart the edges can be that
  they share. Two walls that only lie beside each other are no pair.
- In a drawing, `WallJoints` makes one outline of the cut walls that join, and takes away the edges they share behind the cut.
  When their edges do not make closed outlines, the walls stay as they are. In a view, `Joints` leaves the shared edges out of
  the outline of each fill and covers the line that Rhino draws.
- The lines between layers run on, as OPO already gives them.

## Edit tools

The edit tools are one request each, in `edit_tools.rs` (`ToolEdit`, a second untagged part of `Edit`): `flip.rs`, `split.rs`, `set_path.rs`, `fillet.rs`. All move doors with `hosting` and `rules::turn_door`, so a door keeps its place.

`extend.rs` keeps what a wall, column or curtain wall reaches in its `extended` field: the slabs above and below, and its own elevation and height. After every edit `extend::follow` writes the elevation and height that the slabs give; if a user typed other ones, those become its own. Only Curva Lite slabs can be reached for now. A door over a cut between two collinear walls cuts both (`door_reach.rs`).

**Versions.** A wall that reaches something has `version` 7, the whole model of walls and doors with it (an older version would build it at its old height, and lose the link when it saved it). A column, beam or curtain wall that does has version 2 of its own, and any other 1. Letting go gives the old versions back. Version 0.1.0 reads 6, 1 and 1, so it leaves these alone, with a message (`extend.rs older_versions_leave_what_reaches_a_slab_alone`).

**What is reached.** Slabs, by id, and level faces (`extend::Face`) of plain Rhino surfaces and solids: the underside of a solid for a top, its top for a bottom. The core cannot see Rhino, so the caller finds the faces and says again (`update_reach`) when an object moves, changes or goes; `ReachFaces.Refresh` does that at the end of every command, in the undo step of that command. A face that slopes or is curved waits on OPO, as does reaching a wall, stair or roof.

**Own thickness of a layer** (`wall_layer.rs`). The wall keeps what was typed in `own_thickness` and its copy of the style has it in already, so a version that does not know the field still draws the wall as it is. Another style keeps what fits by place and name.

**Splitting a slab** goes along the whole line, which goes on past both ends. A line that bends back on itself is refused. A curve is refused by the caller.

## Slabs

A `Slab` has an `area` (a `boundary`, and `holes`), all with straight edges, its settings and its style. A slab that was cut in
pieces has the others in `more`. OPO makes its shape from
the class template `IfcSlab`: layers from the top down, a reference face with an offset, and a boundary with holes.

- **What lies on the boundary.** `top` and `bottom` are reference faces of OPO. The copy that we ship has none in the middle,
  so `centre` is `top` with an offset of half the thickness. OPO's newer one has it.
- **Areas.** `area.rs` adds and subtracts with [geo](https://crates.io/crates/geo) (MIT or Apache-2.0), which OPO's engine
  already brings along. Everything within 0.1 mm is the same place, so that edges that nearly meet leave no sliver. Corners on
  a straight line disappear. The smallest area is 1 cm².
- **Refused**, with a message: an edge that crosses itself or another one, a hole outside the boundary, and pieces that cross.
  OPO does not refuse an outline that crosses itself, so the core does.
- **Pieces.** OPO knows slabs of one piece, so it gets each piece apart, and the results go together. A change can leave loose
  pieces, and a slab with nothing left is deleted with its tags. An added area that touches no slab is left out. `untouched` in the answer
  says how many areas changed nothing.
- **An area that cannot be used** is left out too, and so is a slab that could not be made any more. `problems` says how many and
  why, without an id. Only when nothing is left to do, the edit is refused.
- **Shapes that meet in a point.** No solid can be made there. So a hole that meets the outer edge or another hole in a point
  stays 0.2 mm away from it, or at a sharp angle up to 3.2 mm (`apart` in `area.rs`).
- **Own thicknesses.** `own_thickness` has a number or nothing for each layer, in the units of the style. With another style, a
  layer keeps its own thickness when that style has a layer of the same name.
- **Its solid** is one solid, like that of a wall. `layer_lines` go around its sides and its holes between two layers.
- A slab is on the level whose elevation is at or below its boundary, whatever its alignment.
- Scaling changes its boundary and never its thickness.
- Slabs and walls do not cut each other, and there are no joints between slabs.
- Every record has the whole style of the slab. Its `version` is its own, so a slab changes nothing in the records of walls.
  Versions without slabs do not read it: to them it is an ordinary block. A slab with pieces, own thicknesses or no load bearing has
  version 2, and any other has version 1, so that an older Curva Lite can still change those.

## Columns and beams

A `Member` has a `kind`, a `start`, for a beam also an `end` and the `rise` between them, its settings and its style. OPO makes
its shape from the class templates `IfcColumn` and `IfcBeam`. Both have the same profiles, so one part of the core does both.

- **Which sizes a kind of profile uses**, and which kinds and materials there are, the core reads from the templates
  (`profiles`). The window with the styles shows only those.
- **Named sizes.** Each size keeps the name of the steel section that it was taken from, and the style has that of the first one. A style has a list of `sizes`, and its `profile` always has the numbers of the first one. A style without a list has one
  size, `Default`, as every style of an older file. The setting `profile` of a column or beam is the name of its size. Without a name it is
  `Other`, and then `width`, `depth` and the three thicknesses are its own; one that is empty is that of the first size.
  A changed size changes all that have it, also when only its name changes. One that is deleted leaves them as `Other` with the same numbers.
  A typed size makes an object `Other`. `MemberSizes` does the same in the insert window, before the object is there.
- A style with a list of sizes, and what has it, is saved with the newest version, as an older Curva Lite would use the first size for all.
- **The place of the profile.** OPO has an insertion point and no nine places, so the core moves the solid by the size of the
  profile. The frame of a beam that slopes does not stand upright, so a frame can have `axes`: the directions of x and y.
- **Moves.** Columns and beams are moved, turned, mirrored and scaled as walls are. Scaling makes a beam longer and keeps its profile.
- **Beams end square.** Where beams meet, they overlap. OPO has no cut ends yet (opo issue 55).
- **Above a cut.** `overhead` gives the part of each beam's line between the cut and the next level. A beam that the cut goes through
  has none.
- Older versions do not know the record of a column or beam. They show it as an ordinary block and leave it alone.

## Stairs

A `Stair` has a `start` at its foot, a direction for each flight (`directions`), after how many treads each flight but the last
one stops (`stops`), its settings and its style. OPO makes its shape from `stair-walkline` of its library, one recipe for one
flight and for several.

- **The length follows from the steps.** A stair of 15 steps has 14 treads, as its last step is the floor it goes to. A
  landing is one of them. A click (`turns`) is rounded to whole treads, at least as many as OPO needs under a landing.
- **Number of steps.** `null`, which a new stair has, is 15. When that would make risers lower than 50 mm or higher than 300 mm, which OPO
  refuses, it is the fewest steps with risers of at most 300 mm. It follows the height for as long as the user types no number.
  In version 1 of a stair it was the fewest that are comfortable. Such a record gets that number when it is read, so the stair
  stays as it was.
- **Height.** `null` only exists while drawing: up to the next level, or 3 m without one. A stair that stands on its level and
  ends at the next one gets the new height when that level moves, as a wall does.
- **Points.** They are where the lines of the flights meet, and lie on the left side, the middle or the right side of
  the stair, as `alignment` says. Point 0 and point 1 both turn the first flight, each around the other. Every other point turns
  the flight that ends there, and what comes after it moves along.
- **Landings** are as long and wide as the turn needs, so a turn that becomes sharper moves the point a little.
- **Refused**, with a message: a turn of less than 15° or of 120° and more at one landing, a first flight that is lower than its
  slab needs, and what OPO does not allow: a width under 0.4 m or over 4 m, a riser under 50 mm or over 300 mm, a slab under
  40 mm or over 500 mm, a height under 0.1 m or over 10 m. While drawing, a turn under 15° goes on in the same flight.
- **The comfort rule** is only a `note`. It never stops a change.
- **In a plan** OPO gives the cut line, the arrow and the outline of each step above the cut. It also says where each step is, and
  Curva Lite writes the numbers there, as the engine leaves out OPO's own texts.
- **The hole in a slab** (`subtract_stair`) has every tread and landing that has less than the free height above it, up to the bottom of
  the slab. Each is cut out whole. It is an ordinary hole afterwards.
- Scaling changes only the height.
- Older versions do not know the record of a stair. They show it as an ordinary block and leave it alone.

## Railings

A `Railing` has a `path` of points, its settings and its style. The heights of the points are measured from the `elevation`, so the
lowest one is 0. OPO makes its shape from `railing-guard` of its library: posts, a top rail, and balusters or horizontal bars.

- **Infill** is saved as a name: `balusters` or `bars`. A file of a later version can have another one, such as glass. Its name is kept,
  and the shape is refused with a message, so a new kind needs no new version of the saved data.
- **Balusters** hang from the top rail, so only a railing with bars can go without one.
- **Beside the path.** `alignment` and `alignment_offset` move the middle line aside in plan, with a mitre at each corner. OPO gets that
  line. The points that a user drags stay on the path.
- **Refused**, with a message, at values that were measured with OPO:

  | What | Limit | Why |
  |---|---|---|
  | A stretch that goes straight up, or two points in a row at the same place | | OPO makes something else of it without a word |
  | A corner that turns back | Less than 10° between the two stretches | Below 8.3° the balusters beside it touch |
  | A stretch that is too short | Shorter than the size of a post, also after it moved aside | Its two posts are in each other |
  | A slope that is too steep | With the starting sizes 82° for balusters and 83° for bars | They go through each other |

- **The length** is that of the path, along its slope. **The volume** is the sum of the parts. Where parts overlap, it counts twice.
- **The preview** has one line for each baluster or bar, so that it keeps up with the cursor.
- Scaling changes only the heights: that of the railing and those of its points.
- Older versions do not know the record of a railing. They show it as an ordinary block and leave it alone.

## Curtain walls

A `CurtainWall` has a `start`, an `end`, its settings and its style, as a wall does, but it is an object of its own. Walls, doors and
windows do not know about it. OPO makes its shape from `curtain-wall-stick` of its library, which nests `curtain-wall-mullion` and
`curtain-wall-panel`: mullions, transoms, their caps, panes, and a panel behind the glass of a spandrel.

- **Grid.** OPO divides the length into equal cells, as near to the width of the style as they can be: 3.5 m gives two cells of 1.5 m, and
  3.7 m gives three. Storeys have their own height, and what is left over is a lower one at the top.
- **Sizes.** OPO measures from the middle of the outer members. Curva Lite makes its line half a mullion shorter at both ends, so the
  outside is as long and as high as the user says. Each floor lies at the bottom of its transom.
- **Sides.** The front is to the right of the line. Alignment needs the front and the back of what OPO makes, so `curtain_wall_sides`
  asks it once for each style. A mirror image swaps start and end, as its front is then to the left.
- **Corners.** Two curtain walls share a corner post when one starts where the other ends, nothing else of their kind ends there, and
  they have the same style, height, elevation, alignment and offset. The turn must be 1° to 90°. Otherwise both keep their own last
  mullion, and these overlap.
- **Refused**, with a message, at values that were measured with OPO:

  | What | Limit | Why |
  |---|---|---|
  | Too short | Two mullions and 10.1 mm | There is no room for a panel |
  | The top storey is too low | Its members, its spandrel and 10.1 mm. The message has both heights that do fit. | Members go through each other, or the engine gives an error |
  | A low spandrel | A transom and 10.1 mm, or 0 for none | The same |
  | More than 5,000 panels | | It would keep Rhino busy for minutes |

- **Materials.** OPO gives the nested parts none. Curva Lite says aluminium for members, glass for panes and mineral wool for the panel
  behind a spandrel.
- **The preview** of more than 40 panels is a box while its size changes, as OPO needs 0.3 seconds for 30 x 12 m. A move shows all parts.
- The caps of a style are there or not. OPO calls that pressure cap and butt joint, for mullions and transoms apart.

## Spaces

OPO has no space, so a `Space` is a record of Curva Lite itself: the `point` in the room that it fills or `null`, its outline (`area`), the
middle of its `label`, its settings and its style. The outline is saved, so a file shows the same without finding the rooms again. To move
to an object of OPO later, only `space_view.rs` has to ask for its shape there. Finding the room stays here.

- **Finding a room** (`room.rs`). The outlines in plan of everything that closes off rooms on that floor are made 10 mm larger
  and joined with the `geo` library. The hole around the point is the room, and its edges go back by 10 mm. So a gap of up to 20 mm counts as closed, and a
  column or a wall that stands free in a room is a hole in it. A point inside a wall is refused, and one outside every room gives a
  space without an area: it has only a label, and its values are 0.
- **What closes off rooms** (`space_room.rs`): walls, curtain walls and columns that reach more than 1 mm into the floor. The floor goes from the elevation of the space
  to the next level, or 3 m up. A wall counts with its whole body, so a door or a window in it does not
  open a room. The caller gives everything else as `around.barriers`, with its heights, closed edges (`rings`, even-odd, so a ring has a room in it) and
  open `lines`.
- **Built area** goes on to the outer side of the walls around the room, through layers of objects that touch each other.
- **Rooms do not follow by themselves.** Only `add_space`, `move_space_point`, `set_space_outline` and `update_spaces` look for them.
  `update_spaces` leaves an outline that the user gave alone, and a space that a wall now stands on becomes one without an area.
- **Labels.** `placeholder::fill` puts the values in. A name that it does not know stays as typed. Lengths are in the unit of the
  file. Areas and volumes are in m² and m³. Where the text names that unit right after the value, as in `<area> m²`, a file in feet, inches or
  the like gets ft² or ft³, both the number and the unit. Tables do the same in their texts and columns. Without a unit after it, the number stays in metres. The `format` request says how many decimals; a space whose text changes by that is in its answer.

## Tags

OPO has no tag, so a `Tag` is a record of Curva Lite itself: the id of its object (`element`), its `point` in the model and its settings.

- **Following** (`tag_follow.rs`). Before each edit the core notes where the objects of tags are (`Place`: a point, a direction and the host), and
  after it the tags of those that moved move too. With a move, turn or mirror a tag gets the same change. In all other cases it keeps its
  distance: a door that gets another place in its wall, or a wall whose end moves. The height is that of the floor where the object is.
  `restore` and `change_unit` move nothing, as everything they put back has its right place already.
- **A fixed tag** does not follow anything. The user can still move it.
- **Deleting** an object deletes its tags, and with a wall also those of its doors. **A copy** belongs to the copy of its object when both are in
  the same `copy`, and else to the same object.
- **What it shows** is made after every edit with `placeholder::fill`, from the values of its object (`tag_values.rs`). A value that the object does
  not have shows nothing. A tag whose text changes by that is in the answer, also when only its object was edited.
- **A tag without its object**, as after pasting only the tag in another file, stays and shows no values.

## Guides

OPO has no guide, so a `Guide` is a record of Curva Lite itself: two points in plan, its settings (label, description, style, enabled,
text direction and place, which can be `by_style`, elevation, top and bottom) and a copy of its style.

- **What lies on it** is worked out when it moves (`guide_follow.rs`), so it does not matter which was drawn first. A point lies on a guide
  when it is within 1 mm of it in plan; height does not count. A wall lies on it with its path or a side, a curtain wall, beam, stair
  or railing with its path, a slab with an edge, a column with its point, and a plain Rhino object (from C#) with an edge or a corner.
- **Moving** a guide with `move_with_guides` moves what lies on it wholly and stretches objects of Curva Lite that have only an end or a
  corner on it: the ends of walls, curtain walls and beams, points of railings and corners of slabs. A stair always moves whole.
  Objects that move with the edit themselves, objects in `free` (let go by the user, as a user text in C#), disabled guides and kinds
  that the style does not hold are left out. Tags follow as for any other edit.
- **Dragging an end** or copying a guide moves nothing. A copy gets the next free label, like a copied section line.
- **Top and bottom** start 4 m above the highest level and 1 m below the lowest. Labels are filled letters in real metres, like tags.
- **Seen from aside** only a guide that runs straight away from the viewer shows, as an upright line from bottom to top with its label
  above. A section drawing shows those between its ends and within its depth; a plan drawing shows the guides flat.
- **A grid** (`add_guide_grid`) makes the columns and then the rows between two corners, a metre longer at both ends so that the labels do
  not meet. Their labels count on in the direction from the first corner to the other.

## Tables

OPO has no table, so a `Table` is a record of Curva Lite itself: its name, its style, whether it is `dynamic`, its filters and, when it is
not dynamic, its `objects`. It has no shape. The model keeps the tables in a list, and C# saves them as a text of the document
("Tables"), like the styles, so undo and saving need nothing else.

- **Styles** say the kinds of objects, the columns (title, value, another value per kind, unit, decimal comma, total and its text), the
  sort, the columns that rows are shared by, the text height on paper and the colour of the lines. Doors, Windows and Rooms come with
  the plug-in.
- **Values** are those of tags (`tag_values.rs`), and `quantity` counts the objects of a row. In a shared row, `length`, `area`,
  `volume` and `perimeter` are added up; any other value shows only when it is the same for all. Sorting reads texts as people do:
  D2 before D10.
- **Filters** leave out objects by level, style or layer. The core knows no layers, and only C# knows the levels, so the `table` request
  gets them in its `view`, only when a filter needs them.
- **In the model and on layouts** a table is a block of lines and filled letters that C# makes from what the core answers, with the
  table and its scale on it (`CurvaLitePlacedTable`). Its text height is on paper: at 1:100 by default in the model, and 1:1 on a
  layout. It changes only with `UpdateTables`.
- **Export** writes Excel with [rust_xlsxwriter](https://crates.io/crates/rust_xlsxwriter) (MIT or Apache-2.0), with numbers as numbers
  and their unit as their format, or CSV in UTF-8 with a mark that tells Excel so. A CSV with decimal commas separates its values with
  semicolons, as Excel reads it where a comma is the decimal separator.

## Section lines

OPO has no section line, so a `Section` is a drawing object of Curva Lite itself: `start`, `end`, the side it `looks_to`,
and its settings. Walls and doors do not know about it.

- **What it shows** are four upright planes (`limits`): the cut itself first, then the depth and the two ends. Each has a
  point and the direction that it `keeps`. The elevation of the line does not change them.
- **References.** The next free one is the lowest S1, S2 … that no line has, without looking at capitals or spaces. `copy`
  gives every copy a new one when its own is taken, and so does `renumber_sections` for a paste or an import. A user can
  type a reference that another line has.
- Mirroring keeps it looking at the same things. A stretch along the viewing direction changes the depth too.
- It does not follow levels.
- Its record has a `version` of its own. A newer one is left alone, with a message. Versions without sections do not read
  it: to them it is an ordinary block.

## Openings are doors without a frame and a leaf

In the core, an opening is a `Door` with `kind` `opening`. So finding its wall, moving, copying, mirroring,
units and undo are the same code, and the interface lists both as `doors`. The differences:

- OPO makes its hole from the class template `IfcOpeningElement`: a rectangle, right through the wall.
- It has no solids. `outline` has the edges of the hole on both faces of the wall, as closed lines, so that an
  empty hole can be seen and selected.
- It does not have the settings of a leaf or a style: `style`, `opens_to`, `hinge`, `maximum_aperture` and
  `aperture`. Its record leaves them out, and changing them is an error.
- A `cut_depth` less than the wall is cut from the exterior or interior face, as `alignment` says. With
  `centre` the hole would touch neither face, so it goes right through and `not_shown` names `cut_depth`.
  Rhino's command line then says so, once.
- Its sides can be dragged (`move_door_side`).

### Older versions and files with openings

Curva Lite 0.1 does not know openings. It would fill the hole as soon as it made the wall again. So every
record in a model with an opening has `version` 2, which 0.1 refuses: it says that the object was made by a
newer version, changes nothing, and the blocks stay as they are. It is the whole model, because a version that
refuses only some walls still changes their neighbours. Without openings every record has `version` 1 and
opens in 0.1. An opening has a user string of its own, as 0.1 would read it as a door otherwise.

A block that was moved in 0.1 is seen when the file is opened again, as after any change without the plug-in.

## Windows are doors with a style

In the core, a window is a `Door` with `kind` `window`, so everything about its wall, its place and its side is the code of
doors, and the interface lists it in `doors`. OPO makes its shape from `window-casement` of its library. The differences:

- **Size.** `width` and `height` can be `null`, which is that of the style. Scaling a window gives it a size of its own and
  keeps the sizes of its frame. A file in another unit makes everything larger.
- **Leaves.** A style lists them from the start of the wall to its end: `fixed`, `side_start` and `side_end` (hinges at that
  end) or `tilt`. The setting `hinge` says at which end the first one is, so `end` is the mirror image. OPO's window opens to
  one side only. For the other one it is turned half round, with its leaves in opposite order.
- **What does not do anything is not there.** Its record has no `cut_depth`, `maximum_aperture` and `aperture`.
- **Refused sizes.** OPO has limits of its own. Where it makes a wrong shape without an error, `FITS` in `opo_window.rs`
  refuses it: too low, glass thicker than what holds it, glazing bars too close, and bars that are not on both sides of the glass.
- **Sills.** `interior_sill` is on the side it opens to. One that would have no depth is left out, as where the frame lies on
  the face of the wall. For a window that stands free, the wall is as thick as its frame.
- The frame is 10 mm smaller than the hole on every side. That joint is OPO's.

A model with a window has `version` 5 in every record, so older versions leave it alone, for the same reason as with openings.
A window has a user string of its own, as they would read it as a door otherwise.

## Units and frames

- **Everything is in metres and degrees.** The C# layer multiplies by the document's scale. Percentages
  are 0 to 100.
- **A shape is in its object's own frame**, so it can go straight into a Rhino block definition. `frame`
  gives the block's place: `origin` and `x_axis` (in plan). The z axis is up, and the y axis is to the
  left of x. Block transform = plane at the world origin to this plane, then the unit scale.
- A wall's frame is at the start of its line. A door's is at the middle of its opening, at the bottom.
- When `shape_changed` is false, only the place or the settings changed. Keep the block's geometry.
- **A shape is in the sizes of its style.** `scale` says how many times larger the object really is. It is 1,
  except after a file got another unit and kept its numbers.

## The C interface

```c
typedef struct { uint8_t* data; size_t length; } CurvaliteText;

CurvaliteText curvalite_call(const uint8_t* request, size_t length);
void          curvalite_free(CurvaliteText text);
```

- Requests and answers are UTF-8 JSON, with no zero at the end. Free every answer once.
- An answer is `{"ok": ...}` or `{"error": "a sentence for the user"}`.
- It can be called from any thread. A crash in Rust becomes an error, and the model stays as it was.

### Requests

| `do` | Other fields | `ok` |
|---|---|---|
| `open` | `objects`: path of the `opo` folder | Session number. One per Rhino document. |
| `close` | `session` | `null` |
| `load` | `session`, `file` with optional `walls`, `doors`, `slabs`, `sections`, `members`, `stairs`, `railings`, `curtain_walls`, `spaces`, `tags`, `styles`, `slab_styles`, `column_styles`, `beam_styles`, `window_styles`, `stair_styles`, `railing_styles`, `curtain_wall_styles`, `space_styles`, `tag_styles`, `table_styles`, `tables`, `guides`, `guide_styles` | Changes, for the whole model |
| `save` | `session` | The same lists, and all eleven lists of styles |
| `apply` | `session`, `edits` | Changes |
| `preview` | `session`, `edits` | Preview. The model does not change. |
| `example` | `session`, `edits` | The same in a model with only the styles of this one, for a picture of one object. It is as fast in a large model. |
| `shapes` | `session`, `ids` | Changes, as if these objects were new |
| `format` | `session`, `format`: `{"decimals", "unit"}`, the units of the file in a metre | Changes: the objects whose texts look different now |
| `find_wall` | `session`, `point` [x,y,z], optional `settings`, `snap`, `seen`, `hidden` | `{"wall", "at", "distance"}` or `null` |
| `cut_lines` | `session`, `z` | `[{"id", "frame", "lines", "texts"}]`: what to draw in a plan cut at this height, besides the solids. A text has a `text`, a `height`, and its middle `at` in the model. |
| `overhead` | `session`, `z`, optional `top` | `[{"id", "lines"}]`: the lines of beams, the steps of stairs and the outlines of other objects that show above a cut at this height, up to `top`, in the model |
| `wall_layers` | `session`, `start` [x,y], `looks` [x,y] | `[{"id", "lines"}]`: the upright lines between the layers of walls on the upright plane through `start` across `looks`, in the model. Openings do not interrupt them. |
| `profiles` | `session`, `of` (`column` or `beam`) | `{"kinds", "materials"}`: each with a `key`, a `label` and the `sizes` that it uses |
| `window_choices` | `session` | `{"materials"}`: what the frame of a window can be made of, as in `profiles` |
| `stair_facts` | `session`, `settings`, `start` [x,y,z], `turns`, `levels` | `{"height", "steps", "riser", "note", "is_full"}`: what follows for a stair that is being drawn. `is_full` says that the turns use all of its steps. |
| `joints` | `session` | `[{"walls": [id, id], "near"}]`: walls or beams of the same style that join |
| `levels` | `saved` (the list or `null`), `unit`, `written` (units in a metre: of the file now, and for a list that does not say its own), optional `edit` | `{"list": {...}, "places": [{"id", "height", "z", "cut_z"}], "note": null}`. `note` is a sentence for the user. Save `list` unchanged. `z` and `cut_z` are from zero in the model. |
| `level_view` | `saved`, `unit`, `written` as for `levels`, `view` (`hidden`: ids, `current`, `cut`: an id or `null`), optional `edit` | `{"view": {...}, "bands": [{"low", "high"}]}`: the heights to show, from zero in the model. `null` is no limit. Without bands nothing shows. |
| `sections` | `session` | `{"order": [ids], "next": "S3"}`: the section lines by reference (S2 before S10), and the next free one |
| `drawing` | `session`, `saved`, `unit` and `written` as for `levels`, `drawing` (`null` for a new one), optional `factor` (how many times larger another unit made it), `edit`, `objects` (`[{"id", "low", "high", "shape"}]`) and `make` (it is made from them now) | `{"drawing": {}, "shift": [x, y], "view": {}, "lost": null, "content": {"shown": [ids], "cut": [ids], "lines": [], "overhead": [], "texts": [], "joints": [], "spaces": [{"id", "frame", "drawn"}], "tags": [{"id", "frame", "drawn"}], "guides": [{"id", "lines", "labels", "in_front"}], "is_current": true}}`. An opening elevation answers `"elevation": {"lines": [{"kind", "points"}], "texts", "reference": {"id", "frame", "drawn"}, "is_current"}` instead of `view` and `content`. The edits are `new_plan` (`level`, `corners`), `new_section` (`section`), `new_opening_elevation` (`openings`), `change` (`settings`) and `move_corner` (`corner`, `to`). |
| `materials` | `session` | `[{"key", "label", "colour"}]` |
| `opening_groups` | `session`, `ids` | `{"groups": [{"openings", "reference", "untagged", "at"}], "without_tag": [ids]}`: how doors and windows share opening elevations, doors first and each kind by reference. Other objects are left out |
| `table` | `session`, `id` or, for a new table, `settings`, optional `view` (`levels`, `layers` by object id, `sort` as `{"column", "descending"}`) | `{"name", "titles", "rows": [{"ids", "cells", "keys"}], "total", "text_height", "line_colour"}`. A key is the setting that typing in that cell changes, or `null` for a value that is worked out. |
| `table_export` | `session`, `id`, optional `view`, `path` (`.xlsx` for Excel, else CSV), `units`, `comma` | `null` |
| `guide_label` | `session`, optional `after` | The label for a new guide: the next free one after `after` (A to B, 9 to 10, G3 to G4), or the first free number |
| `seen_guides` | `session`, `looks` [x,y], optional `cut` [x,y,z] | `[{"id", "lines", "labels", "in_front"}]`: the guides that a view from aside shows, upright, in the model. Only those that run straight away from the viewer, and behind `cut` |
| `plain_on_guides` | `session`, `guides`, `objects` (`[{"id", "points"}]`, corners in metres), optional `free` | `[ids]`: the plain Rhino objects that move with these guides |
| `defaults` | | Starting settings: `wall`, `door`, `opening`, `window`, `slab`, `section`, `column`, `beam`, `stair`, `railing`, `curtain_wall`, `space`, `tag`, `guide`, `drawing`, the lists of a new file `wall_styles`, `slab_styles`, `column_styles`, `beam_styles`, `window_styles`, `stair_styles`, `railing_styles`, `curtain_wall_styles`, `space_styles`, `tag_styles`, `table_styles` and `guide_styles`, the starting `table` settings, and `shortest_wall` |

### Saved objects

Store each object's `record` on its block, unchanged.

```json
{"version": 1, "id": "…", "start": [0, 0], "end": [4, 0], "order": 1,
 "settings": {"name": "", "description": "", "tag": "", "style": "Generic 300 mm",
  "load_bearing": true, "height": null, "elevation": 0, "alignment": "centre",
  "alignment_offset": 0, "cleanup_radius": null, "maximum_extension": 1, "link_to_level": true}}

{"version": 1, "id": "…", "point": [2, 0, 0], "direction": [1, 0],
 "host": {"wall": "…", "at": 2},
 "settings": {"name": "", "description": "", "tag": "", "style": "Hinged",
  "width": 0.7, "height": 2, "cut_depth": null, "alignment": "centre", "alignment_offset": 0,
  "horizontal_alignment": "centre", "vertical_alignment": "bottom", "elevation": 0,
  "opens_to": "left", "hinge": "start", "maximum_aperture": 50, "aperture": 50, "link_to_level": true}}

{"version": 1, "id": "…", "area": {"boundary": [[0, 0], [6, 0], [6, 4], [0, 4]], "holes": [[[1, 1], [1, 2], [2, 2], [2, 1]]]},
 "scale": 1, "style": {"name": "Concrete 200 mm", "layers": [{"name": "Concrete", "thickness": 0.2, "kind": "core"}]},
 "settings": {"name": "", "description": "", "tag": "", "style": "Concrete 200 mm", "alignment": "top",
  "elevation": 0, "link_to_level": true}}

{"version": 1, "id": "…", "start": [0, 0], "end": [4, 0], "looks_to": "left",
 "settings": {"reference": "S1", "name": "", "description": "", "elevation": 0, "depth": 5}}

{"version": 1, "id": "…", "kind": "beam", "start": [0, 0], "end": [4, 0], "rise": 0, "scale": 1,
 "settings": {"name": "", "description": "", "tag": "", "style": "Concrete 250 x 500 mm", "load_bearing": true,
  "profile": "Default", "width": null, "depth": null, "web_thickness": null, "flange_thickness": null, "wall_thickness": null,
  "height": null, "plan_visibility": "overhead", "alignment": "top_centre", "horizontal_offset": 0, "vertical_offset": 0,
  "rotation": 0, "mirrored": false, "elevation": 3, "link_to_level": true},
 "style": {"of": "beam", "name": "Concrete 250 x 500 mm", "material": "reinforced_concrete",
  "profile": {"kind": "rect", "width": 0.25, "depth": 0.5, "web_thickness": 0.008, "flange_thickness": 0.012,
   "wall_thickness": 0.008}}}

{"version": 1, "id": "…", "start": [0, 0], "directions": [[1, 0], [0, 1]], "stops": [9], "scale": 1,
 "settings": {"name": "", "description": "", "tag": "", "style": "Concrete 150 mm", "height": 3, "width": 1,
  "alignment": "centre", "steps": null, "tread": 0.25, "elevation": 0, "link_to_level": true},
 "style": {"name": "Concrete 150 mm", "slab_thickness": 0.15, "shows_arrow": true, "shows_numbers": true, "comfort_rule": true}}
```

- `null` means automatic: the style's height, half the thickness, right through the wall.
- A column has no `end`. Its `rotation` is in plan and that of a beam around its line. The `elevation` of a beam is that of its
  lower end. A profile keeps every size, also those that its kind does not use.
- `link_to_level` is `true` where it is missing, as in files from before it existed.
- `alignment` of a wall is `left`, `centre` or `right`: which face is on the line.
  Of a door it is `exterior`, `centre` or `interior`. The left of the wall is the exterior.
- `order` is the wall's place in the drawing order; see "Which wall runs through". Files from before 0.1.2
  do not have it.
- `version` is 1, 2 for everything in a model with an opening, 3 in a model with a wall of another style, 4 in a model with
  a door that is a mirror image of OPO's, 5 in a model with a window, 6 in a model with a wall whose two
  sides differ, or 7 in a model with a wall or window whose style has attributes. A mirrored door opens left with its hinges at the end, or
  right with them at the start. Until version 3 the shape ignored that.
- **Files with older shapes.** A block definition is named after its content. When a file opens, the plug-in compares the
  name of each block's definition with the one for the shape that the core makes now, and makes blocks that differ
  again, without an undo step. So a better joint in a new OPO also reaches older files. The file then counts as changed.
- A wall of another style than the first one as every file starts with it also has that style:
  `"style": {"name": "A", "height": 2.7, "layers": [{"name": "Board", "thickness": 0.015, "kind": "finish"}]}`.
- The list of styles is `{"version": 6, "styles": [...]}`, with 7 when a style in it has attributes.
- Attributes are like this: `"attributes": {"own": {"layer": {"own": "Walls::Old"}, "print_width": "hairline"}, "parts": {"Frame": {"colour": "by_layer"}}}`.
  Those of a layer of a wall or slab are in the layer: `"attributes": {"colour": {"own": "#c04020"}}`.
- An opening is like a door, with `"kind": "opening"` and without the settings of a leaf.
- A window is like a door, with `"kind": "window"`, with `width` and `height` that can be `null`, and with its style:
  `"style": {"name": "One leaf", "width": 1.2, "height": 1.35, "leaves": ["side_start"], "frame_width": 0.07, "frame_depth": 0.08,
  "frame_material": "painted_timber", "leaf_width": 0.06, "leaf_depth": 0.07, "glass_thickness": 0.024, "bar_rows": 0,
  "bar_columns": 0, "bar_width": 0.025, "interior_sill": true, "exterior_sill": true, "sill_projection": 0.04}`.
- `host` is `null` for a door that stands free. A door whose wall is missing from the model is drawn free
  at `point`, and goes back into the wall when the wall returns.

### Edits

`edits` is a list. It succeeds or fails as a whole.

| `do` | Fields | Used for |
|---|---|---|
| `add_wall` | `id`, `start`, `end`, `settings`, optional `refuse_double` (a wall that would be the same solid as another one is refused; `Wall` sets it for a wall that is drawn, not for walls from curves) | `Wall` |
| `add_door` | `id`, `kind` (`door`, `opening` or `window`), `at` [x,y,z], `direction`, `opens_towards`, `snap`, `settings` (all of them, from `defaults`), optional `seen`, `hidden` | `Door`, `Opening`, `Window` |
| `change_walls`, `change_doors` | `ids`, `settings` (only the changed ones) | Properties panel |
| `move_wall_end` | `id`, `end` (`start` or `end`), `to` | End points |
| `stretch_wall` | `id`, `end`, `to` | Side arrows |
| `move_wall_top`, `move_wall_bottom` | `id`, `z` | Top and bottom arrows |
| `move_door` | `id`, `to` [x,y,z], `snap`, optional `seen`, `hidden`, `grip` (`left`, `centre` or `right`: the part of its base that goes there) | Dragging a door or a window by its base, and an opening by its point |
| `move_door_side` | `id`, `side` (`start`, `end`, `top` or `bottom`), `to` [x,y,z] | Sides of an opening. The opposite side stays. |
| `open_door` | `id`, `towards` | Opening-side point |
| `turn_door` | `id`, `towards` | Direction of a free door |
| `transform` | `ids`, `by` | Move, rotate, mirror, scale |
| `copy` | `ids`: pairs `[old, new]`, `by` | Copies |
| `delete` | `ids` | Delete. A wall takes its doors; they are in `removed`. |
| `change_unit` | `ids`, `factor` | The file got another unit and kept its numbers: everything becomes `factor` times larger, also what comes from the style |
| `follow_levels` | `before`, `after`: two lists of levels, with real lengths | What stands on levels that moved goes along |
| `add_slab` | `id`, `outline`, `settings`. The outline has a `kind`: `rectangle` (`from`, `to`, `along`: the direction of a side), `edge` (`start`, `end`, `width`: a point on the opposite side) or `area` (`area`) | `FloorSlab` |
| `change_slabs` | `ids`, `settings` (only the changed ones) | Properties panel |
| `move_slab_corner` | `id`, `ring` (0 for the boundary, from 1 for the holes), `corner`, `to` | Corners |
| `add_to_slabs`, `subtract_from_slabs` | `ids`, `areas` | `SlabAdd`, `SlabSubtract` |
| `set_slab_layer` | `ids`, `layer` (from 0 at the top), `thickness`, or `null` for that of the style | Properties panel |
| `add_member` | `id`, `kind` (`column` or `beam`), `start` [x,y,z], `end` for a beam, `settings` | `Column`, `Beam` |
| `change_members` | `ids`, `settings` (only the changed ones) | Properties panel |
| `move_member_end` | `id`, `end`, `to` [x,y,z] | The ends of a beam, the point of a column (its `start`) |
| `stretch_member` | `id`, `end`, `to` [x,y,z] | The arrows. The top of a column is its `end`. |
| `add_stair` | `id`, `start` [x,y,z], `turns` (where each flight stops), `towards` (where the last one goes, or `null`), `levels`, `settings`. The `elevation` is measured from `start`. | `Stair` |
| `change_stairs` | `ids`, `settings` (only the changed ones) | Properties panel |
| `move_stair_point` | `id`, `point` (0 is the foot), `to` | The points of a stair |
| `add_railing` | `id`, `points` (each [x,y,z]), `settings`. The `elevation` is measured from the lowest point. | `Railing` |
| `change_railings` | `ids`, `settings` (only the changed ones) | Properties panel |
| `move_railing_point` | `id`, `point` (0 is the start), `to` [x,y,z] | The points of a railing |
| `add_curtain_wall` | `id`, `start`, `end`, `settings` | `CurtainWall` |
| `change_curtain_walls` | `ids`, `settings` (only the changed ones) | Properties panel |
| `move_curtain_wall_end`, `stretch_curtain_wall`, `move_curtain_wall_top`, `move_curtain_wall_bottom` | As for walls | The points and arrows of a curtain wall |
| `add_space` | `id`, `place` (`{"kind": "room", "at"}` or `{"kind": "outline", "area"}`), `z`, `around` (`levels`, `barriers`), `settings`. The `elevation` is measured from `z`. | `Space` |
| `change_spaces` | `ids`, `settings` (only the changed ones, and never `area_type`), optional `around`. With `height` `null` a space goes up to the next of its `levels`, or is 3 m high without one. | Properties panel |
| `move_space_point`, `move_space_label`, `move_space_corner` | `id`, `to`. The point also has `around`, and a corner its `ring` (0 is the boundary) and `corner` | The points of a space |
| `set_space_outline` | `id`, `place`, `around` | `SpaceSetOutline` |
| `update_spaces` | `ids`, `around` | `UpdateSpaces`, and spaces that were moved or copied |
| `add_tag` | `id`, `element` (its object), optional `at` (in plan; without it, beside the object), `levels`, `settings` | `Tag` |
| `change_tags` | `ids`, `settings` (only the changed ones; also `position`, the place itself) | Properties panel |
| `subtract_stair` | `id` of the slab, `stair`, `free_height` | `SlabSubtractStair` |
| `add_section` | `id`, `start`, `end`, optional `towards` (a point on the side to look to, as far away as the depth), `settings` | `SectionLine`. Without a reference it gets the next free one. |
| `change_sections` | `ids`, `settings` (only the changed ones) | Properties panel |
| `move_section_end` | `id`, `end`, `to` | End points |
| `move_section_depth` | `id`, `to` | The depth. On the other side of the line, it looks to that side. |
| `reverse_sections` | `ids` | `ReverseSection`, and the point on the arrow |
| `renumber_sections` | `ids` | After `restore`, for a copy, paste or import |
| `add_style` | `style` | A new wall style |
| `change_style` | `name`, `style` | Other layers or another name, for the style and every wall that has it |
| `delete_style` | `name` | Refused while a wall has the style |
| `add_slab_style`, `change_slab_style`, `delete_slab_style` | As for wall styles | The same for slabs |
| `add_profile_style`, `change_profile_style`, `delete_profile_style` | The same. The style says what it is `of`; for `delete` it is a field. | The same for columns and beams |
| `add_window_style`, `change_window_style`, `delete_window_style` | As for wall styles | The same for windows |
| `add_stair_style`, `change_stair_style`, `delete_stair_style` | As for wall styles | The same for stairs |
| `add_railing_style`, `change_railing_style`, `delete_railing_style` | As for wall styles | The same for railings |
| `add_curtain_wall_style`, `change_curtain_wall_style`, `delete_curtain_wall_style` | As for wall styles | The same for curtain walls |
| `add_space_style`, `change_space_style`, `delete_space_style` | As for wall styles | The same for spaces |
| `add_tag_style`, `change_tag_style`, `delete_tag_style` | As for wall styles | The same for tags |
| `add_table` | `id`, `settings` | Tables panel, `Table` |
| `change_tables` | `ids`, `settings` (only the changed ones) | Tables panel |
| `delete_tables` | `ids` | Tables panel |
| `add_table_style`, `change_table_style`, `delete_table_style` | As for wall styles | The same for tables |
| `restore` | `walls`, `doors`, `slabs`, `sections`, `members`, `stairs`, `railings`, `curtain_walls`, `spaces`, `tags`, `removed`, the lists of styles and `tables` (only for undo and redo) | Undo, redo, paste: puts saved objects back exactly |
| `draw_last` | `ids`: pairs `[original, new]` | After `restore`, for a copy, paste or import: these walls are now drawn after all others |

The `edit` of `levels` is one of these. It changes no session.

| `do` | Fields |
|---|---|
| `add_building` | `id`, `level`: the id of its first level |
| `add_level` | `id`, `building` |
| `change_building` | `id`, and `name` or `elevation` |
| `change_level` | `id`, and `name`, `elevation`, `height` (moves the levels above), `cut_plane_height` or `linked` |
| `delete_building`, `delete_level` | `id` |

That of `level_view` is `hide`, `show`, `make_current` or `isolate`, each with the `id` of a level, or `show_all`.

`by` in `transform` is one of:

```json
{"kind": "move", "by": [1, 0, 0]}
{"kind": "rotate", "centre": [0, 0], "angle": 90}
{"kind": "mirror", "point": [0, 0], "direction": [1, 0]}
{"kind": "scale", "centre": [0, 0, 0], "direction": [0, 0, 1], "factor": 1.5}
```

- The C# layer makes the ids (GUIDs). The core checks that new ones are new.
- A scale has one level or upright direction. For `Scale`, send one edit per direction.
- `snap` is a distance. Leave it out for one wall thickness.
- Pass all selected ids in one `transform`, so walls and doors that move together stay together.
- One undo takes back a whole run of walls. Put the run in one Rhino undo record; the core does not count
  undo steps. After undo, send `restore` with the records Rhino brought back.

### Changes

```json
{"walls": [{"record": {}, "frame": {"origin": [0, 0, 0], "x_axis": [1, 0]},
   "shape_changed": true, "scale": 1, "solid": {}, "layer_lines": [],
   "material": "concrete_block", "length": 4,
   "handles": {"start": [0, 0, 0], "end": [4, 0, 0], "top": [2, 0, 2.7], "bottom": [2, 0, 0]}}],
 "doors": [{"record": {}, "frame": {}, "shape_changed": true, "scale": 1,
   "parts": [{"body": {}, "material": "painted_timber", "part": "Frame", "category": null}],
   "outline": [], "in_wall": true,
   "handles": {"point": [2, 0, 0], "opening_side": [2, 0.7, 0], "base": [[1.65, 0, 0], [2, 0, 0], [2.35, 0, 0]], "sides": null},
   "not_shown": ["aperture"]}],
 "slabs": [{"record": {}, "frame": {}, "shape_changed": true, "scale": 1, "solid": {}, "layer_lines": [],
   "material": "reinforced_concrete", "thickness": 0.2, "area": 23, "volume": 4.6, "corners": [[[0, 0, 0]]],
   "holes": [0], "layers": [{"name": "Concrete", "thickness": 0.2, "is_own": false}]}],
 "sections": [{"record": {}, "frame": {}, "shape_changed": true, "scale": 1, "lines": [],
   "texts": [{"text": "S1", "at": [0, -0.3, 0], "height": 0.25, "turned": false}],
   "handles": {"start": [0, 0, 0], "end": [4, 0, 0], "depth": [2, 5, 0], "turn": [0, 0.6, 0]},
   "looks": [0, 1], "limits": [{"point": [0, 0], "keeps": [0, 1]}]}],
 "members": [{"record": {}, "frame": {}, "shape_changed": true, "scale": 1, "solid": {},
   "material": "reinforced_concrete", "length": 4, "volume": 0.5, "ends": [[0, 0, 3], [4, 0, 3]]}],
 "stairs": [{"record": {}, "frame": {}, "shape_changed": true, "scale": 1, "solid": {}, "steps": 15, "riser": 0.2,
   "volume": 1.1, "note": null, "points": [[0, 0, 0], [3.02, 0, 0], [3.02, 1.62, 0]]}],
 "railings": [{"record": {}, "frame": {}, "shape_changed": true, "scale": 1,
   "parts": [{"part": "Posts", "material": "steel", "body": {}}], "length": 5, "volume": 0.03,
   "points": [[0, 0, 0], [3, 0, 0], [3, 2, 0]]}],
 "curtain_walls": [{"record": {}, "frame": {}, "shape_changed": true, "scale": 1,
   "parts": [{"part": "Panels", "material": "glass", "body": {}}], "length": 6, "area": 18, "thickness": 0.202, "volume": 0.7,
   "handles": {"start": [0, 0, 0], "end": [6, 0, 0], "top": [3, 0, 3], "bottom": [3, 0, 0]}}],
 "spaces": [{"record": {}, "frame": {}, "shape_changed": true, "area": 12, "perimeter": 14, "volume": 36,
   "drawn": {"rings": [], "hatch": {"pattern": "Solid", "scale": 1, "rotation": 0, "colour": "#e6ebf0"}, "outline_in_plan": true,
    "outline_elsewhere": false, "texts": [], "border": false, "hatch_below_label": true},
   "handles": {"point": [2, 2, 0], "label": [2, 1.7, 0], "corners": []}}],
 "tags": [{"record": {}, "frame": {}, "shape_changed": true, "drawn": {"texts": [], "frame": "rounded", "height": 0.15}, "base": 0}],
 "removed": ["…"], "untouched": 0,
 "styles": null, "slab_styles": null, "column_styles": null, "beam_styles": null, "window_styles": null, "stair_styles": null,
 "railing_styles": null, "curtain_wall_styles": null, "space_styles": null, "tag_styles": null, "table_styles": null,
 "tables": null,
 "problems": [{"id": "…", "message": "…"}]}
```

- Everything also has `looks`, and walls and slabs have `parts`, when their style has attributes: see "Attributes of styles".
- Neighbours that changed are in the list too. Save and redraw everything in it.
- `solid` is `null`, or `parts` is empty, when a shape could not be made; `problems` says why. This
  happens only after `load` and `restore`. Other edits are refused instead.
- `styles` and the other eight are the whole list when a style changed, and after `load`. Save it.
- `frame` has `axes` when it does not stand upright: the directions of its x and y axes. `x_axis` does not count then.
- `corners` of a slab are those of its boundary and then those of each hole, and so on for each piece. `holes` says how many
  holes each piece has. The corners, `thickness`, `area` and `volume` are real sizes.
- `not_shown` names settings the solid does not show yet: `opens_to`, `aperture`, `cut_depth`.
- An opening has an `outline` instead of `parts`, and `sides` (`start`, `end`, `top`, `bottom`) instead of
  `opening_side` and `base`. The `base` has the left, the centre and the right of a door or a window, along the wall.
  `move_door` takes it by one of them.

The request `trial` takes edits as `apply` does and gives the same answer, but changes nothing. The style window shows colours and
materials with it while it is open.

### Solids

A solid (`solid`, `body`) is one of:

```json
{"kind": "extrusion", "outer": [], "holes": [[]], "direction": [0, 0, 2.7]}
{"kind": "union", "of": []}
{"kind": "difference", "from": {}, "minus": []}
```

- `outer` and each hole are closed loops: lists of curves that follow each other.
- A curve is an exact NURBS curve:
  `{"degree": 1, "knots": [0,0,4,4], "points": [[0,0,0],[4,0,0]], "weights": [1,1]}`.
  OPO writes one more knot at each end than Rhino uses: leave out the first and the last. Points are not
  multiplied by their weights.
- An empty `union` is no solid at all: a wall that is completely inside another.
- An opening starts exactly at the wall's bottom, so the two have faces in one plane. Test Rhino's
  Boolean on this case first.

### Preview

```json
{"objects": [{"id": "…", "frame": {}, "lines": [[[0,0,0],[4,0,0]]], "details": [], "length": 4}],
 "styles": null,
 "removed": []}
```

- `lines` are the edges, as points to connect. `details` are a wall's openings (10 mm deeper than the wall
  on each side) and the lines between its layers, or a door's open leaf and swing in plan, or the edge of what a section line sees. `length` is for the live dimension.
- A space also has `space` and a tag or a guide `labels`, as in the changes. Then `details` are only the rough edges of the texts:
  the plug-in draws the real ones and the fill (`PreviewShapes`), except for more than 200 objects at a time.
- Draw these instead of the listed and removed objects, and draw nothing else differently.
- The `add_wall` and `add_door` edits work in a preview too, for the drawing commands.
- `seen` is a list of `{"low", "high"}`, as the `bands` of `level_view` but in metres. Only walls with a part at one of these
  heights can take the door. Without it every wall can. `hidden` is a list of walls that cannot
  take it at any height. A door that is moved can always stay in its own wall.

## The Rhino layer

| Folder | Job |
|---|---|
| `Core/` | Calls the Rust core: requests, answers and edits |
| `Model/` | Blocks, records, and finding out what Rhino's own commands did |
| `Commands/` | `Wall`, `Door`, `Opening`, `FloorSlab`, `SlabAdd`, `SlabSubtract`, `Column`, `Beam`, `Window`, `Stair`, `SlabSubtractStair`, `Railing`, `CurtainWall`, `Space`, `SpaceSetOutline`, `UpdateSpaces`, `SpatialElementSet`, `SpatialElementUnset`, `Tag`, `Tables`, `Table`, `UpdateTables`, `TableExport`, `WallStyles`, `SlabStyles`, `ColumnStyles`, `BeamStyles`, `WindowStyles`, `StairStyles`, `RailingStyles`, `CurtainWallStyles`, `SpaceStyles`, `TagStyles`, `TableStyles`, `Levels`, `SectionLine`, `ReverseSection`, `Sections`, `PlanDrawing`, `SectionDrawing`, `UpdateDrawings`, `ObjectProperties`, `StyleProperties`, the hidden `MoveObjectPoint` that moves a control point, and the hidden, unfinished `OpeningElevation`. `ObjectPrompt` asks for points with the settings, the panel and the preview, for every command that draws an object. `DrawingPrompts.FromStarts` is what `Wall`, `Beam` and `CurtainWall` share. A value typed with an option, as in `_Height=3`, is read at once; an option without one asks for it. |
| `Display/` | The live preview, the control points, the cut of a view and what the mouse can pick in it |
| `Drawings/` | Plan and section drawings: what can be drawn, the linework, and the blocks they are saved as |
| `UI/` | The list of settings, used before drawing, on the command line and in the Properties panel, and the windows with styles. `StylesWindow` is what they share: it only collects changes and previews them, and OK makes them as one undo step. `StylesDialog` shows layers. `ProfilesDialog`, `WindowsDialog`, `StairsDialog`, `RailingsDialog`, `CurtainWallsDialog`, `SpacesDialog` and `TagsDialog` show a list of values, which `ValuesWindow` makes; `TablesDialog` has a list of columns too. The panels with the levels, the sections and the tables change things at once. |

### The active view

When Curva Lite loads together with Rhino, Rhino has no active view after a layout closes. A test copy that did nothing on loading
gave the same, so it does not come from what the plug-in does then. The reason is not known. Questions for a point then stop at once,
and Rhino's own `Line`, run by a script, waits for ever. `ActiveViews` makes a view of the model active again, when Rhino is idle
and before each question of ours. A Rhino without the plug-in, or where it loads later, does this itself.

### Toolbars and the menu

`rhino/toolbar/toolbar.json` lists the macros, the buttons, the rows behind them and the menu. `rhino/toolbar/icons` has the
icons, drawn on 24 x 24 in a fixed set of light colours (see `docs/icons.md`). `tools/toolbar.ps1` makes `CurvaLite.rui` from them, with the dark icons, and
every build runs it. Rhino loads that file by itself, because it stands beside the plug-in and has its name.

- A button for one way of making an object runs the command with that option, such as `_FloorSlab _FromCurves`.
- Rhino keeps what a user changed in a toolbar by the IDs in the file. They follow from the names in `toolbar.json`, so a
  macro, a row or a tab there never gets another name.
- A long right click does nothing of ours. Only Rhino's C++ SDK can add to that menu (`CRhinoContextMenuExtension`), and this
  plug-in is in C#.
- A command needs a button and a menu entry. `ToolbarTests.WithoutButton` lists the ones without, with the reason.

### The insert window

`InsertWindow` shows the settings of the next object while a command runs: in the panel `InsertPanel` when that is in sight, else
in the window `SettingsForm`. Both show an `InsertView`, with the settings in groups (`SettingGroups`) and a picture of an
example object from above and in 3D. The core makes the example with its `example` request, without the objects of the model. The
same answer is the check of a new value and the picture. `LastSettings` keeps the values for the next object of that kind until the document closes,
except the elevation: the next command starts at the construction plane or the level again. A script
always starts from the same values. A value that the core refuses for the example goes back to what it was, and one that cannot be
used is not kept for the next object.

- **Ways of making.** `MakingWay.Of` lists them for each kind with more than one. `WayRow` shows them as buttons at the top. A
  command runs them with `ObjectPrompt.InWays`: a click ends the question on the command line and starts the other way. Points
  given for an object that is not finished are dropped. The options on the command line do the same.
- **Messages.** The question on the command line shows the settings too, and Rhino cannot change a question that is open. So the window
  posts a custom message (`GetBaseClass.PostCustomMessage`), and the command asks again with the new values.
- **Place.** `Places` remembers where the user left the window. The first time it is at the right edge of the Rhino window. A panel opens beside
  the Properties panel the first time, as Rhino would make it 200 points wide and floating.
- **Narrow panels.** `FittingPage` makes every page exactly as wide as its panel, and scrolls. Below 280 points `SettingRows` puts the
  names above the boxes, and `ButtonFlow` puts buttons in more rows. Every part that has to know the width is an `IFitting`.

A double-click on an object opens its properties, and with Alt, Shift or Ctrl its style (`DoubleClicks`). Without that, Rhino
would open its block editor, which breaks the object.

### Errors, and what is kept of a file

- `Guard.Run` is around everything that Rhino or a window calls outside of a command: events, pages, panels, double-clicks. It says what went
  wrong, and Rhino goes on. Commands have `DrawingPrompts.Guarded`, and Rhino catches the rest there.
- When a file closes, everything goes that was kept of it. Rhino can report its objects as deleted afterwards, so `Models.IsClosed` knows
  the closed files, and they get no new model.
- A box remembers the text that was put in it. While it has that text nobody typed, and the value stays, as the box can show fewer digits.
- A panel that starts a command for a table tells it which one (`TablesPanel.RunFor`), only while no command runs, and takes that back afterwards.

### How an object is stored

- A wall, door, window, slab, column, beam, stair, railing, curtain wall, space or tag is a block instance. Its Rhino id is the core's id. Its record is a user string on the
  block: `CurvaLiteWall`, `CurvaLiteDoor`, `CurvaLiteOpening`, `CurvaLiteWindow`, `CurvaLiteSlab`, `CurvaLiteSection`, `CurvaLiteColumn`, `CurvaLiteBeam`, `CurvaLiteStair`, `CurvaLiteRailing`, `CurvaLiteCurtainWall`, `CurvaLiteSpace` or `CurvaLiteTag`. The records are the truth; the core is loaded from them.
- A block definition is named after its kind and its content (`Wall - Curva Lite 16245CBA…`) and never changes. The kind comes first, as
  Rhino's menu of objects under the cursor shows only the start. Names of earlier versions (`Curva Lite Wall …`) still count as ours. Objects of
  the same shape share one. A new shape uses another definition, and one that nothing uses is deleted in
  the same undo step.
- A new wall goes on the layer Walls, a door on Doors, an opening on Openings, a window on Windows, a slab on Slabs, a column on Columns, a beam on Beams, a stair on Stairs, a railing on Railings, a curtain wall on Curtain walls, a space on Spaces, a tag on Tags, a guide on Guides and a section line on Sections (`HomeLayers`), made in the same undo step when
  the document does not have it. Only new objects: what is there stays on the layer the user gave it.
- The parts of a definition are on the layer of their block. Rhino hides a block when the layer of its parts
  is off, so another layer means another definition. A part whose style names another layer is on that one, and keeps the layer of its
  block as a text (`CurvaLiteHome`), because that tells the plug-in when the user moved the block to another layer.
- `PartLooks` gives the parts their attributes. Without any, they are Rhino's "by parent", so they look as the block does. Layers that
  a style names are made when an object needs them. Other names that the document does not have count as not given.
  What the document has of them is in the name of the definition, so the block is made again when that changes.
- A part on another layer that looks like the layer of its object has a copy of that look, as Rhino has no such source. `Watcher` notes
  when the look of a layer changes, and `DocumentModel.FollowLayers` makes those blocks again when Rhino is idle. That is no undo
  step: undo of the layer is a change of the layer too.
- Rhino shows every part of a block whose layer is on, whatever the part itself says. So hidden parts are left out of the block. A block cannot be?
  empty: when all are hidden, they go on the layer `Curva Lite hidden`, which is off. Plans, sections and cut faces skip parts whose layer is off.

### How Rhino's own commands are followed

1. While a command runs, `Watcher` only notes which walls and doors were touched.
2. At `Command.EndCommand` the undo record is still open. `RhinoChanges` compares each block with what was
   written last: moved, new, gone or on another layer. A new block whose record has another id is a copy.
3. `Movement` writes the difference as the core's moves, turns, mirrors and scales. Objects that moved in the
   same way go in one edit, so a wall and its door stay together.
4. `BlockWriter` writes what the core answers, neighbours included, into the same undo step.

- After undo and redo, Rhino has put the blocks and definitions back. The core only gets the records.
- A change without a command (a panel, the gumball, a script) is picked up when Rhino is idle. Rhino has then
  closed its undo record, so `UndoChain` undoes and redoes the two records together.
- A refused change, and one that tilts a wall or door, is put back with a message.
- Rhino's deforming commands (`Bend`, `Twist`, `Flow` and the like) move and turn a block a little. That is put
  back too.
- Exploding a wall deletes its doors, as deleting it does. Its solids keep their openings.
- `Definitions` builds the parts of a new definition side by side, each with its shading meshes. Left to Rhino, the next shaded view
  waits for those, and it makes them one part after the other: about 110 ms for the 286 parts of a railing of 30 m.
- **Free what is made for Rhino and copied by it.** `Definitions.Add` disposes the attributes of the parts at once. Left to .NET, they are
  freed on its own thread while Rhino works. That crashed Rhino after about ten changes to one railing or curtain wall with hundreds
  of parts. `ManyChangesInARowDoNotCrashRhino` is the test for it.

### Drawing the views

One change draws each view once. Rhino draws by itself after a command, so `Watcher` asks for nothing then. `EditAsAction` switches redraw off
while it writes, because Rhino draws again for definitions that come and go, and draws once at the end. `EnableRedraw` with the list of
layers draws everything twice, so that list is only included when the edit made a layer.

`RedrawTests` counts the draws and compares with plain blocks of the same geometry, which the plug-in knows nothing of. Medians on the
development PC on 20 December 2026, with the window shown, four views, 100 walls and 50 doors:

| One wall of one layer | Curva Lite | Plain block | Our share | Draws of each view, ours and plain |
|---|---|---|---|---|
| Dragging an end point | 31 ms | 16 ms | 15 ms | 1 and 1 |
| `Move` | 50 ms | 33 ms | 17 ms | 2 and 2 |
| `Undo` | 40 ms | 32 ms | 7 ms | 2 and 2 |

With a minimised window the limit of 50 ms is for the whole change. With the window shown Rhino's drawing alone can come near that, so there
`SpeedTests` takes off what the same change of plain blocks, or drawing the views, takes in the same run.

### The file's unit

- Each block also says which unit the file had when its record was written (`CurvaLiteUnit`, as units in a
  metre). So the record can always be read, also after undo, in another file, or when the unit was changed
  without the plug-in.
- When the user lets Rhino scale the model, the real sizes stay and every block is made again. Rhino forgets
  all earlier undo steps itself.
- When the user does not, no block changes. The core gets `change_unit`, and undo still works past the change.
- A door whose new size OPO does not allow keeps its last shape, also when it is moved or its wall changes, and
  a message says so. A new width or height for it must be one that OPO allows: its `scale` is then 1 again.
- This waits until Rhino is idle. While Rhino scales a model, it ends a hidden command after every block.

### Walls, beams, railings and curtain walls from curves

The FromCurves option of `Wall`, `Beam`, `Railing` and `CurtainWall` is `ObjectsFromCurves`. It takes the curves apart into straight pieces and sends one
`add_wall`, `add_member` or `add_curtain_wall` for each, all in one call, so the core needs nothing new. The height of a curve is added to the elevation,
as that of a construction plane is when drawing. A curve is level when its heights differ by no more than the
document's tolerance. Of a polycurve only the curved pieces are skipped.

A railing takes a whole curve, so a curve with a curved piece is skipped. So is a closed one, as a railing has two ends, and one that
the core refuses, with its reason.
A curtain wall is made from each straight piece of a level curve, as a wall
is, and a piece that the core refuses is skipped in the same way.

### Slabs from curves and surfaces

`CurvePicking` and `Skipped` are what `Wall` and the slab commands share: picking with a preview, the straight pieces of a curve,
and one message for what was skipped. `FlatAreas` reads closed curves and level surfaces as areas. `ObjectsFromAreas`, which spaces use too, asks the core
about each slab by itself, so that one outline that cannot be a slab does not keep the others from becoming one. For `SlabAdd`
and `SlabSubtract` a curve counts as it is seen from above, so it can be at any height and can slope.

`SelectedBefore` holds what was selected when a command started. The first question for curves or surfaces uses it and does not
ask, and the next question is a real one.

### Spaces in Rhino

- **The block** (`SpaceShape`) has the hatch 1 mm above its floor, the outline and the border 2 mm, and the label 3 mm, so that a slab
  at that height does not flicker through. The label is filled letters, as it must keep its size on layouts. A solid fill is a hatch of
  Rhino. Another pattern is made of its lines, up to 3,000 for each part of a floor: with hatch scaling on, Rhino shows the pattern of a hatch far too small on layouts. Without a pattern that the file or Rhino has, there is none.
- **An outline that only plans show, or only other views,** is drawn by `SpaceOutlines`, as a block looks the same in every view. Without the
  plug-in it is not there. One that all views show is a curve in the block. The outline of a selected space is drawn last, on top of cut walls.
- **Spatial elements** (`SpatialElements`) are objects with the text `CurvaLiteSpatialElement`. A solid or a mesh counts with its outline from
  above, an open surface where it is cut halfway up, and a curve as a line. These are kept until the object changes.
- **Moved or copied spaces** find their room again in the same undo step.
- **Numbers.** The decimals of labels are those that the document shows. `Watcher` sees another setting when Rhino is idle. It is not an undo step, as that setting
  is none either.
- A live section does not show spaces, and a floor plan with a cut only those of its level. In a plan drawing their hatch lies behind everything
  else and keeps its own colour.

### Tags in Rhino

- **The block** (`TagShape`) has the letters, filled, and the frame around them, 4 mm above the floor so that they also show on a space. They are in
  the size of the model, so on a layout and in a plan drawing they are as large as everything else. A tag without text and without a frame has a
  point that does not print, so that it can be selected.
- **Moved together with its object.** Rhino changes each block by itself, and the core moves a tag along with its object. When both moved
  in different edits, as a door that slides in its wall, `MoveGroups` puts the tag last where the user left it.
- **Which views show it.** A floor plan with a cut shows the tags of the objects on its level, whatever the height of the tag itself. Live sections and views
  from aside show none. `SectionViews.Hides` decides, and `HiddenTags` leaves them out in views that have no cut. In a plan drawing
  (`PlanTags`) a tag is there as a whole when its middle is in the area.

### Guides in Rhino

- **The block** has the line and the labels (`TagShape` in the frame of each label), in real metres like a tag. `Guide` draws guides
  one after another, each label counting on from the last; `FromCurves` makes one for each straight piece of level curves; `GuideGrid`
  draws a grid; `GuideStyles` opens the styles.
- **Moving.** When a group of moved blocks holds a guide, `MoveGroups` sends `move_with_guides` with the objects that the command moved
  and those let go (`GuideMoves`, user text `CurvaLiteFreeOfGuides`, set on the Guides page of the Properties panel) as `free`. Before
  that, `RhinoChanges` asks `plain_on_guides` about the plain Rhino objects (corners of curves, surfaces, meshes and points; not blocks or
  locked objects), and moves those in the same undo step.
- **Which views show it.** `SectionViews.Hides` leaves out guides in views from aside and live sections, those whose style shows nowhere,
  and those whose style shows only on the current plane when they are elsewhere: in a floor plan with a cut, off its level, and else
  off the height of the construction plane. `UprightGuides` draws the guides that the core sees from aside, and the guides that are
  drawn over what is in front of them. The arrows for top and bottom are seen end on from above, so they do not show there.
- **Drawings.** `PlanGuides` puts the guides of a plan or section drawing in, with dash-dot lines, as `GuideLine`, `GuideFrame` and
  `GuideLabel`.

### Dragging the end of a beam or a point of a railing

A beam or a railing can slope, but a cursor only gives a point in a plane. In a view from above or in perspective the point keeps its height.
In a view from aside it moves in the upright plane that the view looks at, through the point itself. An object snap gives a point
with its own height in neither.

### Columns and beams in plans

- **Columns in walls.** `ColumnCover` has the outlines of the columns that a plan cuts. `CutConduit` and `Linework` leave out what
  a wall has inside them: its edges and the lines between its layers. The solids stay as they are, so in 3D a column and a
  wall share space. A column is filled just in front of the wall, and what is inside a hollow column is left out too.
- **Beams above the cut.** `PlanLines` asks the core for them, and again only when the model or the cut is another one. `Dashes` draws the
  dashes, as Rhino's pens with a pattern drew a full line. In a plan drawing they are parts named `Above` with the linetype DashDot
  of the document, which is made when it is missing. On paper its dashes are 8 mm long. In a model view they are as small as
  that in the model, unless the user sets a linetype scale, as for every linetype. In a view they are 16 pixels
  at every scale. Rhino cannot pick such a beam, as its solid is above the cut, so `PickOnlyVisible` selects the beam whose line
  is clicked. A command that asks for objects does not find it, and a window or a crossing leaves it out. Its control points show
  as those of everything else in the view.

### Plan visibility

Each object of the building has `plan_visibility`: `hidden`, `projection` or `overhead` (`docs/behaviour/31-style-attributes.md`). It counts in a
floor plan with its cut on, and in plan drawings.

- **Hidden.** `PlanHidden` knows the hidden objects, and reads them again only after a change of the model. `SeenSpace` and `CutConduit` ask it, so
  such an object is also not picked there. A plan drawing leaves it out in the core. A wall keeps the hole of a hidden door.
- **Overhead.** `overhead` in the core also gives the outline of whatever is wholly above the cut and starts below the next level, as seen from above, each line once
  (`plan_visibility.rs`). Beams keep their one line and stairs their upper steps. In a drawing these outlines are parts named `OutlineAbove`.
- **Starting values.** Beams, slabs and stairs start with `overhead`, the others with `projection`. Records of older files do not have the setting. While they are
  read, a slab gets `projection` and a beam `overhead`, so their plans stay as they were. Only new slabs show above the cut by themselves.
- **One look for the file.** `OverheadLook` is a text of the document: colour, line type, print colour and print width, on the page Curva Lite of the Document
  Properties. Without it, lines have the colour of their object and the dashes of Curva Lite. A placed drawing gets another look when it is updated.
- **Plan cut elevation.** Doors, windows and openings have `plan_cut`: `level`, `middle` or `height` with `plan_cut_height`, a height in the model. A height that
  does not go through the object counts as that of the level, and so does any for a hidden one. It shows on the level that its cut is on. `plan_cut.rs` gives how far such an
  object has to be moved to be cut with the others, its swing and the rectangle of its hole. Rhino moves its solids by that (`Linework`) or its cut faces (`CutConduit`), and
  takes the hole out of the cut face of the wall (`PlanHoles`). The solids of the model stay as they are.

### Stairs in plans

- A plan does not fill the cut of a stair, as the line across it shows where it is cut. Sections fill it as everything else.
- The part below the cut is the solid itself. The steps above it come from `overhead`, as beams do: dashed, in a drawing as parts
  named `StepsAbove` with the linetype Dashed, and picked by `PickOnlyVisible`.
- With the starting sizes, the top of step 7 is exactly at the cut of 1.4 m. `Linework` puts the stairs of a plan five tolerances lower,
  so that such a step is drawn whole.
- The numbers are `Draw3dText` in a view and parts named `Number`, as filled letters, in a drawing. `LevelText` makes every text of Curva Lite in
  blocks.

### Levels in views

`LevelViews` keeps three texts on a viewport: the current level (`CurvaLiteLevel`), the level whose cut plane it has
(`CurvaLiteCut`) and the hidden levels (`CurvaLiteHidden`, ids with commas). Rhino saves them with the view in the file. They are not part of undo, like everything about a view.

- The current level is the one that the construction plane of the view is at. When its elevation changes, also by undo,
  the plane goes along. It also does when Rhino scales the model, as Rhino leaves construction planes where they are.
- `CutConduit` adds the clipping plane when Rhino starts to draw the objects of that view, and removes it when they are
  drawn. Rendered and Arctic views do this more than once, and draw curves and hatches in a last pass that does not say that it starts. So
  planes are also added when an object is drawn without them, until `DrawForeground`. So the document and the file have no object for it, and other views are not cut. Solids that are cut are
  filled, as in a live section (see below).
- A view that looks straight down also gets the `cut_lines` of what is visible: the lines between layers are on
  top of a wall, where the cut takes them away, and the swing of a door is in no solid. They are drawn in the colour of
  their object, after the fills, and are not in the model.
- **Hidden levels.** The core gives the heights that are left to see, the cut included. What any hidden level covers is
  hidden, except that a building without a visible level does not hide heights of the others. A hidden level that was
  deleted stays in the text, so undo hides it again.
- All clipping planes of a view together leave one piece of the heights. So `CutConduit` looks at each object in
  `PreDrawObject`: outside the visible heights it is not drawn, and one that crosses a hidden level is drawn once for each
  piece, with planes of its own. Rhino sets `DrawObject` back while it draws a piece, so that is turned off last.
- Rhino also calls `PreDrawObject` for the parts of a block, at the heights of the definition. Those are skipped.
- Rhino does not show the selection on an object that is drawn in pieces, so the conduit draws its edges in that colour.
  That does not show in a Rendered view. In a Ghosted view a wall in pieces has its edges but no fill. Drawing the parts of
  the block one by one gives the fill, but loses the colour of the wall and the selection in every mode.
- **Picking.** `PickOnlyVisible` keeps the mouse off what a view hides. Nothing in the document changes for it. Rhino has no
  documented way to leave an object out of a click: an object that a conduit culls is still picked. So Rhino picks as usual, and
  while it handles the press, the view only reaches from the nearest to the furthest point under the cursor that is at
  visible heights. When nothing can be picked there, the selection filter lets nothing through for that moment, so a
  window can start there. Both are put back when Rhino has handled the press.
- Where something visible and something hidden have an edge in the same place, the plug-in selects the visible one itself.
- **Shaded views on the screen.** There Rhino also selects an object by its face, and compares the place with the picture that it drew last. A
  picture of other depths hides what should be found. A minimised Rhino has no such picture, so this only shows with `-Shown`. Three
  things follow. While Rhino handles a press, the view is in Wireframe, where it only looks at edges. `FaceUnder` finds the first face
  that can be seen, also the filled face of a cut, and the plug-in selects its object. And the view is drawn again after the press, with its own depths.
- When something hidden is in front of the face and a command asks for objects, the plug-in types `SelID` for it, as nothing else adds to the
  list of a command. A selected object cannot be dragged by such a face, only by its edges. Where nothing hidden is under the cursor, Rhino picks as usual.
- What a window or a crossing changed is put right afterwards: an object stays selected only if its visible part
  (`VisiblePart`) is in the rectangle. A window needs the whole object, as with a clipping plane of Rhino.
- While a command asks for objects, clicks work in the same way, except on such a shared edge, where nothing is picked.
  A window or a crossing is different: the command has its own list, and nothing can be taken out of it. In a view from above
  it only reaches from the highest to the lowest visible height. Otherwise it can take hidden objects too, and a message says how many.
- A door only goes into a wall that the active view shows. The core knows the heights of walls (`seen`). What a live section
  hides is worked out in `SeenSpace.Walls` and goes to the core as `hidden`. A wall that shows in part can take a door anywhere.
- An object that a view hides wholly has no control points there, and `MoveObjectPoint` says so. One that shows in part keeps all.
- Selecting in another way (`SelAll`, a script, another view) stays as it is in Rhino.
- `LevelStore` puts back the list when an import took over that of the other file.

### Plan and section drawings

A drawing is an ordinary block with lines and fills. Its record is a text on the block (`CurvaLiteDrawing`, with
`CurvaLiteUnit`). It is not in the `DocumentModel`: where it lies is the place of the block, so Rhino's own move, copy, undo
and saving are enough.

- **Where the lines come from.** `Linework` places copies of the objects as the drawing sees them, so that a section also
  looks straight down. What is cut comes from `CutFaces`, as in the views. What lies behind comes from Rhino's own
  `HiddenLineDrawing`, which leaves out what is hidden. It sees through solids that are cut open, so `CutCover` takes away what lies behind a cut face. Lines under the outline of the cut are taken away, and `AreaTrim`
  cuts everything off at the edge of the area. Rhino cannot do that last part itself without drawing the edge as a cut.
- **What can be drawn** (`DrawingSources`): solids, surfaces, meshes and curves, also in blocks and linked models. Not what is
  hidden, on a layer that is off or does not print, and not drawings, section lines, openings, texts, hatches and points.
- **Texts are filled letters** (`FilledText`): the title and the step numbers, and the names of section lines in the model. With "layout space scaling" on, as it is in a new
  file, Rhino shows a real text in a layout at its height on paper, so 0.25 m became 0.25 mm. RhinoCommon has no switch for
  one text. Each letter is a part of its own, and the title cannot be edited as a text: it is a setting of the drawing. A
  drawing with real texts gets letters when it is updated or changed, and a section line when its file is opened.
- **The parts** are named `Cut`, `Fill`, `Hatch`, `Beyond`, `Layer`, `Symbol`, `Above`, `StepsAbove`, `OutlineAbove`, `Number`, `TagFrame`, `TagLabel`, `Dimension`, `DimensionText`, `Boundary` and `Title`, and have their own print width:
  0.5 mm for the cut, 0.13 mm for what is behind it, the layers and the lines of sizes, 0.18 mm for the rest. Their colour is that of the block; the
  fill is grey. They are on the layer of the block, so another layer for the drawing makes its block again
  (`DrawingLayers`), in the same undo step.
- **Each time a drawing is made it gets a new definition** ("Curva Lite Drawing …"), and the old one is deleted when nothing
  uses it. So copies share one until one of them is updated. Another title, name, description or boundary keeps the lines.
- **Esc.** Copying is done first. The rest runs beside Rhino under `GetCancel`, which listens to Esc. Nothing is written before
  everything is ready, so after Esc nothing has changed. While one drawing is made, a second one is refused.
- The tolerance is never more than 1 mm. Rhino keeps the number when a file gets another unit, and 0.01 m is too coarse.
- **Opening elevations** (`OpeningElevationCommand`, `ElevationParts`) get their lines from the core as they are, as parts of
  the same kinds, so that they print as plans do. The command first gives doors and windows their tags (on the layer
  Documentation, through `HomeLayers.Using`), then makes the drawings on that layer, all in one undo step. Their one control
  point moves the block (`BlockMove`, also the corner of a table).
- The Properties panel asks the core each time whether the drawing is out of date. The text for the shape of an object is made
  from points on it and kept until the object changes.
- In a section, the core gives the lines between the layers of a slab where it is cut (`lines`). A plan has none, and leaves out
  those around the sides, as they lie under its edges.
- **Limits.** The edges where walls join are still there in the solids, so they can be snapped to and picked. A door shows its
  closed leaf where it is cut, and its open leaf and swing from OPO. Changes of colour or material do not make a drawing out of date.
  A drawing that the user scales stays scaled when it is updated.

### Section styles where things are cut

Rhino's section styles say how a cut looks: hatch, background and outline. `CutLook` reads that of each part of an object, from the part, its layer
or its object, as the part says. Without one the cut stays as it was: a light fill in a view and a grey one in a drawing.

- A cut face knows its solids (`CutPart`). Each has its own hatch, so a wall shows one for each layer. The look is read when the cut is drawn,
  as the style of a layer can change while the object stays the same.
- The hatch is made flat, as who looks at the cut sees it, and starts at the origin of the model (`CutPart.FrameOf`). So it runs on from one object
  to the next, and lies the same in a drawing (`CutStyles`, parts named `Hatch`).
- **No line between equal hatches** (`SameHatch`). Where a wall, slab, column or beam meets one of another kind with the same pattern, scale and
  turn, the line between them goes, and also between the cores of two walls. The colour does not count. The lines between the layers of one wall
  stay. Two parts without a hatch keep their line, which differs from description 27: otherwise plans of files without section styles would change.
- The outline goes around all layers together, so it only takes a colour and a width that they have in common. Its line type is not used yet.
- No background is the colour of the view's background, as Rhino's solids are hollow and one would look into them.
- A hatch with more than 3000 lines in one face stays a hatch of Rhino.
- Another hatch makes a drawing out of date. Another colour does not.

### Live sections

`SectionViews` keeps the id of a section line in a text on the viewport (`CurvaLiteSection`). It is saved with the view, and
it is not part of undo. When the line is deleted the text stays, so undo turns the section on again.

- **One description of what a view shows.** `SeenSpace` makes a list of pieces of space from the heights of the levels and
  the cut, and the limits of the section. Drawing, picking and filling all use it, so a floor plan cut and a section work
  together in one view.
- **Filled cuts.** Rhino only fills the cuts of its own clipping plane objects, and those would be in the document. So
  `CutFaces` cuts every closed solid itself, with public functions of RhinoCommon, also inside blocks, and `CutConduit`
  draws the faces. Open surfaces and open meshes have no fill. The faces are kept until the object or the plane changes. They
  are made one by one: side by side, Rhino's cutting is about 40 times slower.
  A floor plan cut and the borders of hidden levels are filled in the same way, one piece of space after the other.
- The lines between the layers of a slab are drawn in its fill. They are found where the plane crosses the lines around its
  sides. Those of a wall come from `wall_layers`, and only their parts inside the cut are drawn, so not in an opening.
- A solid with only flat sides is cut by its mesh, which is exact there and takes half the time. Where a side lies in the plane,
  such as the edge of an opening, Rhino leaves gaps. Then the cut is made three tolerances inside what stays visible.
- The first picture after a new cut height makes every face again: about a third of a second for 100 walls and 50 doors.
- The fill is halfway between the colour of the object and white, without light, and has an edge in the colour of the
  object. Solids are also filled where the depth and the ends cut them, but only on faces that look towards the viewer (`Limit.IsFacing`).
- A line between layers ends where it crosses the edges of the cut. How far along an edge is, is measured in the level direction of the
  cut and not in that of the edge: an upright edge only has a rounding error there, and lines came and went by chance.
- Rhino draws what is selected after `DrawForeground`, so its faces are drawn together with that object.
- Section lines are not drawn and not picked in a live section, and their control points are not there.
- `Align` and `Set` put the camera in front of the whole model and tell the view how deep it is. Otherwise Rhino picks
  nothing until it has drawn the view again.
- **Picking** works as for levels. Rhino does not know the edges of the faces, so the plug-in picks those itself. Limits that stay:
  - In a floor plan or at a hidden level only the object's own edges can be clicked, not the edge of its filled face.
  - While a command asks for objects, a click on the edge of a cut finds nothing. The object's own edges can be clicked.
  - A window or crossing in a command only keeps to the limits that the view looks straight at: the cut and the depth when it
    is aligned. It can take what is past the ends and the section lines, and in a slanted view everything. A message says how many.
  - A selected object is dragged by its own edges, not by the edge of its cut.

### Construction planes

The height of a construction plane is that of its origin. It is added to the elevation of a new wall, and a
new free door stands on it. That is also so on a tilted plane: walls and doors stay upright and level, and the
points only give their place in plan. A run of walls keeps the height it started at.

### Solids

`SolidBuilder` builds the core's solids with a tolerance of 0.01 mm. Where an opening ends exactly at the
bottom or top of the wall, it is stretched 10 mm past it before cutting. The wall has nothing there, so the
solid is the same, but Rhino does not have to cut two faces in one plane.

### Furniture, elements and annotations

One record kind (`CurvaLiteFurniture`, `CurvaLiteElement`, `CurvaLiteAnnotation`) for the three; the core answer is `ChangedFurniture` with the frame at the base point of the block, the scale of the block in x, y and z, and the box around the outline.

- The style keeps the size and the corner of the outline, measured from the base point of the block at scale 1, so that the nine alignments count from the outline (`BlockLibrary.Measure`).
- The block of the object holds the block of the file for the model, nested, with the scale as its own transform. A mirror is a negative scale in y inside the block, because a frame with a mirror would turn the object upside down. A block of the file that is gone is replaced by the box lines. A column or a window whose block is gone is drawn as an ordinary one: `Shape.Plain` holds that, `Definitions.Resolve` chooses it by the file as it is, the name of the definition says which, and the command line says so once for each block.
- The block for plans is never in the object. `PlanBlocks` hides the block of the model in floor plans and draws the plan block, and `DrawingSources.Leaves` takes it for plan drawings. A section shows the block for the model only. An annotation holds its plan block in all views, and no section drawing shows it.
- A column or a window drawn from a block: `ChangedMember.blocks` and `ChangedDoor.blocks` say which; the block stands at the point of the column or at the insertion point of the window, unstretched. The hole of a window is the wall's, so it stays. Doors and openings are left out.
- Record versions: a style with a block counts as having attributes (`attributes::is_plain`), so such a list of columns or windows and the objects with it are not of the plain version, and the model of a file with a window from a block is version 7. Without a block everything keeps its version, so older Curva Lite opens those files (`tests/old_files.rs`). Furniture has no older record: its styles hold attributes from the first version, and nothing is converted.
- Link to levels: `link_to_level` of the settings; `follow.rs` moves the position in Z with the level, as for railings. The control point (`HandleKind.FurniturePoint`) sits at the position and sets `position`.
- Tests: `FurnitureTests` in Rhino hold the plan block in a floor plan (`PlanBlocks.For`), a live section, a plan drawing, the missing block, and the control point. `tests/follow.rs` holds the link to levels.

### Own profiles

`own_profile.rs` holds `OwnProfile` (outline and holes, in metres) as a list of styles of its own (`own_profile_styles`, key `own_profile`, so export, import, scale and the templates take it from `style_kinds.rs`). A column or beam style and a member carry a copy in `ProfileStyle.own`; a change of the list follows into styles and members. A style with `own` needs the newest version, so older files stay as they were. `opo_profile.rs` makes the solid of an own profile by extruding the outline with the engine's `Body::Extrusion`, not by an OPO object: OPO's columns, beams, door and window frames and railing parts take only their fixed kinds and sizes, so the core refuses an own profile for doors, windows and railing parts. `ProfileFromCurve` and `Profiles` are in `Commands`; 

### Building and packaging

- `tools/build.ps1` builds the core and the plug-in.
- `tools/package.ps1` makes `dist/curvalite-<version>-rh8-win.yak`. It publishes nothing.
- `tools/licences.ps1` lists every library in the plug-in with its licence text, for
  `THIRD-PARTY-LICENCES.txt` in the package. It stops when a licence does not fit GPL-3.0-or-later, or when a
  library has no text of its own. `about.toml` says which licences fit. It uses
  [cargo-about](https://github.com/EmbarkStudios/cargo-about), which it installs in `target/tools`, and adds
  Rust's standard library, which cargo-about does not see.

## What OPO cannot do yet

Checked on 15 December 2026 against the main branches: opo `22e89de`, opo-rs `4025b64`, library `234b696`. The core does not hide
these. Gaps of railings are in library issue 139, of curtain walls in 140, of stairs in 138.

| Gap | What happens |
|---|---|
| There is no space, so no `IfcSpace` either | A space is a record of Curva Lite with its outline (library issue 141) |
| Paths and boundaries are straight | No curved slabs, beams, railings and curtain walls (opo issue 65). Curved walls are not asked for yet. |
| Slabs are level | No slope and no edge cut (library issue 145) |
| There is no pitched roof | Curva Lite has no roofs yet (library issue 136) |
| A door has one leaf, hinged and without glass | Curva Lite has no settings for others (library issue 147) |
| Columns and beams take no outline of one's own as their profile, and columns no channel or angle | Curva Lite has no settings for them (library issue 149). |
| A beam has no cut ends | Every beam ends square, and beams that meet overlap (opo issue 55) |
| A window has no leaf that is open in 3D, and no leaf that slides up and down | Curva Lite has no settings for them (library issues 133 and 148) |
| The sills of a window lie in the wall | Their tops are level with the bottom of the hole, and OPO does not cut them out of the wall. They are 10 mm (inside) and 20 mm (outside) longer than the hole at each end. A section shows the lines of both (library issue 137). |
| Glazing bars run on through the edge of a leaf | They are as long as the leaf, not as its glass, and at the middle of the frame. A section along the wall shows them over the edge of the leaf (library issue 137). |
| A stair always has a slab, and no treads, nosings or risers of their own | Curva Lite has no settings for them (library issue 138) |
| There is no spiral stair, no curved one, and no winders with steps of equal depth on the middle line | Curva Lite has no settings for them (library issue 146) |
| The IFC writer takes only walls and the doors, windows and openings in them, for one storey | Curva Lite writes only these (`ExportToIFC`) and says in a message what it left out. Types, plans, materials and quantities: opo-rs issue 101. The rest: opo-rs issue 118. |
| A stair cannot turn 120° or more at one landing, or have a landing in a straight line | The first is refused with a message. Two turns of 90° go back, with at least one step between the landings (library issues 150 and 138). |
| A curtain wall cannot lean, and its outline is a rectangle | No curtain walls from leaning surfaces or gables (opo issue 67) |
| The landing of a stair is thicker than its slab | By one riser and what the slope adds: 384 mm with a slab of 150 mm, a riser of 200 mm and a tread of 280 mm |
| The engine leaves out the numbers of the steps | Curva Lite writes them itself |
| A plan view in wireframe has an extra line in a stair | Near the edge between steps 1 and 2. It is the bottom edge of the slab, seen through the step. Plan drawings do not have it. |
| Posts stand square to the first stretch of a railing | With the path (0, 0), (0.6, 0) and then 0.6 m at 45°, the last post is 0.9993 to 1.0493 by 0.3993 to 0.4493 m: square to the axes, not to its own stretch. |
| A baluster stands inside the post at the start of each stretch | With the path (0, 0), (3, 0), (3, 2) at (0, 0) and (3, 0), and one more in the post at (3, 1). There is none in the last post. |
| Balusters do not look at the posts between the ends | They can overlap. On a straight path of 4 m there is a post from x = 0.975 to 1.025 and a baluster from 1.0206 to 1.0366, and a post from 2.975 to 3.025 and a baluster from 2.9634 to 2.9794. |
| The top rail and the bars have no mitre | Each piece ends square at the corner point. Outside a corner of 90° a notch of 25 x 25 mm stays open with a rail of 50 mm. |
| The posts of a railing are level on a slope | Their tops do not follow the rail |
| A railing has no rail in the middle or at the bottom, no other profiles, and no offset, turn or distance from the ends for each part | Curva Lite has no settings for them |
| The balusters of a railing have no gap to the posts or at the top, and always spread evenly over a stretch | Curva Lite has no settings for them |
| A curtain wall has no fixed number of columns or rows, no cells of a fixed size with a smaller or larger last one, and no single cell | The cells are always equal, between 0.6 and 4 m wide. Curva Lite has no settings for the others. |
| A curtain wall has no empty panels, no gap between panels, no other place for them, no one material for all of them, no own profile for the frame around it, and no other profiles than boxes. Leaving out the frame, the mullions or the panels gives an error. | Curva Lite has no settings for them |
| At an inner corner of two curtain walls the transoms run into the post | With the starting style, for one storey of 3 m: 2,131 cm³ at a right turn of 90°, 1,747 cm³ at 45° |
| A corner of more than 90° overlaps, and so does one where the transoms run through | At a left turn of 92° 142 cm³, at 120° 3,196 cm³. With transoms running through, 1,440 cm³ at 90°. Curva Lite makes no corner over 90°. |
| A low top storey of a curtain wall goes wrong | Not higher than the spandrel: "grid: the layout is invalid (no division fits)". Just above it, at 0.91 m with a spandrel of 0.9 m, members share 8,120 cm³ without an error. Refused with a message. |
| The checks of the nested objects of a curtain wall are not reported | A panel without room or a member that is too short gives a wrong shape without a word |
| The nested parts of a curtain wall have no material | Curva Lite gives them one |
| The swing of a window is 9 straight lines | One for each 10° (library issue 137) |
| Several walls that nearly meet, or lie nearly along each other, can keep some overlap | Of walls that lie nearly on top of each other, OPO does not cut one from the other. Near one point, the joint of a wall with two others can have a piece that the third wall has too. About one of 10,000 random plans has some overlap. Of the two looked at, one was 2 mm². The other is 490 cm² between the last two of these walls of 300 mm: (0, 0) to (6, 4.0784), (6, 6) to (6, 4), (8, 0) to (6, 4) and (0, 6) to (8, 4). The commit after the pin makes that one right. It gets a test with the next OPO. |

### What OPO can do, and Curva Lite does not use yet

This is work of our own. "Newer" means a newer engine than the pin (`4025b64`), or a newer copy of the object than the one in `opo/`.

| What | In OPO | Needs | Today in Curva Lite |
|---|---|---|---|
| A door's leaf open in 3D | `leaf_angle` of `door-single-swing` 0.3.0 | Newer object | `aperture` is saved and shows nowhere yet. A plan shows the closed leaf, and the swing up to `maximum_aperture`. |
| Cut depth of a door | `cut_depth` of the same object | Newer object | `cut_depth` is saved and not used |
| Leaves of a window that slide sideways, or hang from the top | `panel_1_operation` to `panel_3_operation`: `sliding_left`, `sliding_right`, `top_hung` | Nothing | No settings for them. How far they are open waits: library issue 133. |
| Handles, and their height | `handle_height` of the door and the window | Nothing | Not drawn: the core leaves the handles out |
| A slab whose middle lies on its boundary | `reference`: `centre` | Used since the slab object of library `03b50de` | Before it, `centre` was the top with an offset of half the thickness. The shape is the same |
| Material, colour and hatch of each layer | The layer names a material. That has a colour and a hatch where it is cut. | Nothing | Layers show as lines. Two layers that should look different need two materials. |
| Joints that look at the core, and corners of two thicknesses | `opo_recipe::joins` since opo-rs 89, filled where three walls meet since 117 | Used since the pin `4025b64` | See Layers below |
| Railings with glass or mesh | `infill`, exact since opo-rs 103 | Nothing, since the pin `4025b64` | Curva Lite does not offer them |
| Bars of a railing with no gap too large | `railing-guard` since library 144 | Newer object, built and tried; not taken, because it changes old files | With a gap of 100 mm, the one under the top rail is 188 mm for a railing of 1 m, 204 mm for 0.9 m, 172 mm for 1.1 m and 156 mm for 1.2 m |
| The largest gap of a railing | `gap`, since library 142 | Newer object | Curva Lite does not show it |
| Winders at the turns of a stair | `corners`, `corner_1` to `corner_4`, `winders` | Nothing | Landings only |
| Another material for the panel of one cell of a curtain wall | `overrides`, with `glass_material` and `back_material` | Nothing | No setting for it |
| IFC files of walls, doors and windows | `opo-ifc`, since opo-rs 102 | Used since the pin `4025b64` | `ExportToIFC`: walls, doors and windows of one level. See `docs/behaviour/33-export.md` |

### Layers

The lines of the layers are as OPO gives them (`docs/behaviour/03-layered-walls.md`). By its decision 0028 a wall is
one solid, and its layers are areas to hatch in plan. OPO makes no solids of them. Wrapping waits for OPO (opo issue 66).
`crates/curvalite-core/tests/layers.rs` compares the two: layers fill the wall, run round a corner and join core to
core, and the tests whose names start with `gap` show what is still different.

| Gap | What OPO does |
|---|---|
| Nothing wraps round the ends of a wall | Every layer runs to the end. A layer cannot say that it wraps (opo issue 66). |
| Nothing wraps round openings | Every layer is cut square (opo issue 66) |
| At a corner of walls with their layers in opposite order, the cores meet in a mitre | The finishes run round outside the cores as described. The core drawn first does not run through. No line shows there between walls of one style. |
| Which of two styles runs through at a butt, and the sort order | Done by us in `meetings.rs` with the list order of OPO (opo issue 69, closed) |
| Layers are areas for the whole wall, joined with every wall that it meets at any height | Where the walls that join a wall are not all as high, the core asks once for each range of heights, with only the walls that are there |

Since the pin `4025b64` OPO joins layers core to core (its #89) and fills the hole where three or more walls with
uneven layers meet (its #117). At a T joint the core of the side wall goes on to the core of the other wall; at a
crossing the core of the first wall runs through; at a corner of two thicknesses the outer faces meet in one point.
Layers share no space at a joint: the 0.01 mm that they overlapped is gone, so lines between layers at a joint are
0.014 mm shorter than before. A wall of layers can now be given as two pieces that touch, one of them for the layers
on one side of the core. `layers.rs` leaves the seam between them out of the lines.

## Pin of OPO

The engine (`opo-rs`) is at `d2b2aefee763312178d995e67ac7383f45408565`, the newest commit of its main branch on 22 December 2026 (opo spec
`c1e03b82`). The stair, the roof and the three objects of a curtain wall are of the library at `0cde363c`; the slab, the column, the window
and the guard railing stay older, and `opo/README.md` says why. The moves in our code are small: `Body::Loft` is a new kind of solid. The glass
of a curtain wall panel is a loft in its recipe, which the engine turns into an extrusion, so no solid that we get is a loft;
`preview.rs` draws one, and `SolidBuilder.cs` would refuse it. `Placement` has a `from`, which is the start of the path. One shape changed: the round top rail and bars of a railing are now mitred at a corner, where the two pieces overlapped before.

### The pin before

The engine (`opo-rs`) is at `f730a50c9e7f413354b6a2d200812200697993fd`, the newest commit of its main branch on 21 December
2026 (opo spec `3e25dbf`). It follows `4025b649` (joins core to core #89, exact IFC 4.3 files #102, `Evaluated::frame` #106, refused
choice values #108, sharp-angle fixes #100 and #107, three or more walls with uneven layers #117) and adds, all of 20 December: the choice of how walls
meet (#126, `build_scene_with_joins`), layers that wrap round openings and ends (#128, #133, #141), cuts between walls, slabs and columns (#130, #135, #137, `build_scene_with_elements`), walls along arcs (#131 to #142), exact sweeps along arcs and revolutions
(#144, `Body::Revolution`), exact solid difference (#143), grids on a polygon and on a leaning surface (#127) and a writer of IFC with storeys, types, quantities and
parts (#119 to #125, #150 to #154). The moves of this pin in our code are small: `Body::Revolution` is a new kind of solid, which the plan, the preview
and `tidy` do not draw yet (no object that we take makes one); `Placement` has a `width`, which is `None`; `opo_ifc::Options` has a site, a building and storeys, for which we take its defaults.
A column with a round hole is now one extrusion with a hole, where it was a difference. The same space, so `old_files` takes that as the same.

What we use from the new engine: `build_scene_with_joins` for butts between walls of different styles (`meetings.rs`). Everything else
in the list above is not used yet; `opo-now-possible.md` in the folder next to `copies` says what it unlocks. The library objects of `opo/` stay (see below), and the newer
window and railing (library 144, 155 and the objects of 20 December) still change windows and railings of old files, so they are not taken. They are the first thing to take once the owner
accepts that change; their build is described in `opo/README.md`. The spec that the objects use is the same as before (`f585c3e`), so the copies in `opo/` that
come from it did not change.

`properties.rs walls_of_any_height_never_overlap` is random and failed once in about 5000 plans. With `PROPTEST_CASES=20000` it was found and shrunk (case `52aefe49`): six walls of different heights, and walls 4 and 6 shared 0.0008 m² between 2.15 m and 3.58 m. The fault was ours, not OPO's: walls 4 and 5 meet in a corner of 27 degrees, whose mitre tip reaches 0.07 m past the end of the wall, into wall 6, and the cleanup did not give wall 6 to the engine together with the two that form the corner. Given all three, the engine leaves no overlap (`tests/wall_overlap.rs`). `cleanup::neighbours` now counts a wall in the way of the tip of a sharp corner as near. An empty outline from OPO is dropped by `tidy`.

### The choice of a joint

Each wall holds `settings.joints`: for each corner that the user chose something for, the set of wall ids, the kind (`automatic`, `none`, `mitre`, `butt`) and the sort order (from 1). The list is left out of a record while it is empty, so old files do not change; `edit::changed` takes `joints` as a setting that may be missing. The choice names walls, not places, so it is still there when the walls are moved apart and come back. `rebuild.rs wall_plan` gives it to OPO's join with the wall (`WallPlan::meets`), and `meetings.rs arrange` turns it into the order of the list (the sort order is the n-th order of the walls of the corner, in the order of a dictionary) and into the `JoinOverride` of each end that comes to another wall of the corner. Automatic keeps the rule of docs/behaviour/03. The command is `WallJoint`; the edits are made by `JointEdits.cs`.

### Layers that wrap

Each layer of a wall style has `wrap` (`none`, `openings`, `ends`, `both`; left out of the file while `none`, so old files do not change). `rebuild.rs wall_plan` gives it to OPO's join with the wall (`WallPlan::wraps`, in the order of `layers`), and `opo.rs layer_values` says it in the `wrap` of each layer that OPO evaluates, which is how OPO draws what wraps round the free ends of a wall. A wall with a wrapping layer is split into layer solids, as one whose layers look different is. OPO does not cut our holes, so `wrap_openings.rs` does the strips round the openings: for each hole that is a straight box, a strip of the layer's thickness round it, taken from the layers inside it and given to the wrapping layer (boxes are cut exactly; other layer solids are cut with nested differences).

### Walls and slabs that cut each other

`rebuild.rs wall_inputs` finds which slabs touch each wall and which walls and slabs touch each slab, by boxes in the model, and gives each as seen in the frame of the object (`cuts.rs SlabCut`, `Near`). Only objects of the size of their style take part. `Engine::wall_cut` and `slab_cut` then ask OPO for one scene with the walls (joined as before) and the slab pieces (`build_scene_with_elements`) and take the layers of the object back: a wall's `parts` and `solid`, a slab's `parts` and `solid`. Where nothing is cut, nothing changes, so old files stay as they were, and a wall or slab that fails to cut stays whole. A slab does not hold the walls that join those near it, only those that touch it. A wall or a slab counts as changed only where its shape changed (`same_shape` compares the shapes).

### The order of slabs

A slab made by `add_slab` that lies over a slab that was there before gets `order`, one more than the highest in the model, the same for all slabs of one `apply`; one that lies over nothing gets none, so that an older Curva Lite reads it. Of two slabs, the one with the lower order keeps the space (`cuts.rs whole_slabs`, and `rebuild.rs wall_inputs` sorts slabs by order and id); equal orders stay whole against each other. Old slabs have none (0), are not written with one, and keep their version: a file of 0.1.2 opens cut where walls and slabs cross, with its records unchanged. A slab that has an order is slab version 4, so that 0.1.2 refuses it and does not drop the order; the model and its walls keep their version.

### Columns in walls

A column takes its space from every layer of a wall, core too (docs/behaviour/27). OPO's table has this row, but a column of ours is not an element in the scene of `cuts.rs`: its solid is made by `Engine::member_shape` in its own frame, with any profile, own outline or mirror. `rebuild.rs columns_in` therefore maps the solid of each column that may reach a wall into the frame of the wall, and `wall_shape` takes it from every part and from the solid, where `wrap_openings::reaches` says that it touches them. The columns are in `WallInput`, so a wall is made again when a column comes, goes or moves. Members are now built before walls. Only objects of the size of their style cut.

### Two versions of one object, side by side

The old window and railing for records of earlier versions, the new ones for new objects: it is not small. (1) A record names no version of the OPO object, only of its own data, so every old file would need a new field, or every record before the change would count as old. (2) `Engine` holds one object for each kind, so it would hold two, with a folder for each in `opo/` and two loads. (3) Every place that makes a window or a railing would take the version from the record, also the cache of shapes and the tests of `old_files`. (4) A style that is copied to another file must take its version along. (5) Two copies of an object that OPO changes in every release grow with each one. So it waits until the owner accepts the new look of old windows and railings.

### Save As with the type IFC

Rhino adds a file type with a `FileExportPlugIn`. A plug-in has one base class, and Curva Lite is a `PlugIn`. A second plug-in (another `.rhp` in the package, with its own ID) is needed. Not done; `ExportToIFC` is the way until then.

## Tests

- `cargo test --workspace`: units, every row of the behaviour description that the core decides, and
  properties of random plans.
- `cargo test --release --test speed -- --nocapture`: the 0.05 second limit. Debug builds do not check it.
- `.github/workflows/checks.yml` runs formatting, lint, `cargo test`, the licence check and a build of the
  plug-in and its tests on GitHub, for every push and pull request.
- `tools/test-rhino.ps1`: the tests inside a real Rhino 8. Each step waits until Rhino is idle, because undo
  and object updates only happen between commands. That is why they do not use Rhino.Testing, which runs
  Rhino without its window. `-Packaged` tests the files of the package, `-Pictures <folder>` saves what the
  views show, `-Shown` keeps the window of the test Rhino on the screen, without taking the focus, and `-Clipboard` also tests copy and paste, which replaces what you have copied.
  A minimised Rhino does not draw its views, and clicks and times are different there. So the click tests (`PickVisibleTests`,
  `LiveSectionTests`) and the speed tests (`SpeedTests`, `RedrawTests`) have to pass with `-Shown` too, before each package.
  A test that fails can leave a command waiting for a point, so every new model first cancels it. A program that
  replaces the model under a waiting command can crash Rhino: that happened with our commands, and also with a command
  of a few lines that only asks for a point and has one option. A user cannot get there with `New`: while a command
  waits, it reads what is typed, so `New` runs after the command was cancelled, and that works.
  It works beside an installed Curva Lite, and leaves that alone. The test Rhino has an empty user folder, so
  it does not find installed packages. Only the folder with the Rhino licence is linked into it, and Rhino
  refreshes `cloudzoo.json` and `cloudzoo_avatar_version.txt` there. The plug-in it tests is a copy with
  another ID, because Rhino registers plug-ins by ID for every profile. The script takes the registrations of
  the tests away as soon as they appear.

## Styles from Grasshopper files

`docs/behaviour/42-grasshopper-styles.md` says what the user sees. How it is built:

1. **The file is in the style.** `ProfileStyle.grasshopper` (`grasshopper.rs`) holds the `.gh` as base64, with the inputs, pieces and number outputs that the wizard read. Each record of a column or beam carries its style (as for every kind), so the file travels with the object, and a record that is copied to another file brings its style along. This costs one copy of the file in each record: base64 is a third larger than the file, so ten columns of a definition of 30 KB hold about 400 KB of records. To keep the file once for the whole document, records would have to name their style instead of holding it. That is a change to every kind, so it was not done here. The shape is an ordinary block, so it stays without a definition that can run, and without Curva Lite.
2. **The core keeps the data, Rhino makes the shape.** Input values live in the style (`value`) and in the object (`Member.values`, set by `set_member_values`). `Member::run` works out each input's value from `editable` and gives it a `key`. The answer has `grasshopper` and no `solid`.
3. **Running.** `rhino/CurvaLite/Grasshopper/` is the only code that names Grasshopper's types, in classes that are only entered when a style needs it (the package `Grasshopper` is referenced with `ExcludeAssets="runtime"`). `GhRunner` runs a definition once for each `key` and keeps the result, so a hundred equal columns run it once.
4. **Scripts.** A definition can hold C# or Python. Opening a file runs nothing and asks nothing: blocks keep their shapes (`FindOutdated` skips them). Before the first run in a file, `GhTrust` asks once, in words that say a script runs on this PC. The answer belongs to the SHA-256 of the definition, not to a path or a document: another definition, or a changed one, asks again. A yes is kept in the plug-in settings, a no for the session, and neither is ever in the file, so a sender cannot grant it. `GhRunner.Run` refuses a definition that was not allowed, so not even a preview runs before.
5. **Failing.** A run that throws, passes 60 seconds, is stopped with Esc (only while a window of Rhino is the one in front, so keys in another program do not count), or gives no geometry leaves the block as it was (a new object gets a line) and says why in the command line.
6. **Code that makes shapes** is `GhShapes` (geometry to `Shape.Ready` parts). A style from a block, made by another part, can fill `Shape.Ready` the same way.
7. **Versions.** A column whose style is from Grasshopper has version 2, and the list of column styles version 2 (`Style::is_extended`); these are the versions that everything new since 0.1.0 shares. Columns of other styles are written as before.
8. **Beams** share ProfileStyle. A beam style's definition is made with its start at the origin and the beam along the x axis. An input called Length gets the length of each beam in the document's unit (Member::run), so nobody else can change it, and beams of one length share one run.
9. **Value lists** are inputs of kind list: the value is the number of the chosen item, the style keeps the item names, and the properties show a drop-down.

## Styles between files, templates and units

- **One list of kinds.** `style_kinds.rs` is the one list of the kinds of styles in the core: for each kind its name in a file, its list in the
  model and what to do with it. Writing and taking styles (`style_transfer.rs`), the template and scaling for a change of unit (`style_scale.rs`) all
  go through it, so a kind of style that is added to that list is carried without any other code. Its saved list keeps its own version: the file
  of styles has none for the kinds.
- **The file of styles** is JSON text: `format` (`curvalite-styles`), `version` (1 until the shape of the file changes), `kinds` (the saved
  list of each kind, as the document keeps it), and the `layers` and `materials` that the attributes of those styles name, with what Rhino
  needs to make them (name, colour, visibility, colour and width on paper; colour and transparency). The core parses and checks all of it: a file that is
  not ours, damaged, or of a newer version (its own or that of a list) is refused with a message and changes nothing. A kind that the core does not know
  is left out and named in the answer.
- **Taking styles** is the edit `import_styles` (`text`, `only`): one edit, so one undo step with the usual lists of styles in the answer. Per
  style it uses what the styles of objects from another file use: the same style is not doubled and another one with a taken name gets a number.
  The request `styles_plan` answers what it would do, with the layers and materials to make; the plug-in makes those after the edit, in the same step.
  `only` is `{"kinds": [...], "styles": {"wall": ["name", ...]}}`; nothing means all.
- **Writing** is the request `styles_export`; `styles_from_lists` makes a file from the texts of a Rhino file; `styles_starting` is the file of a new
  file, for the template. The plug-in writes the template (`.3dm`, millimetres, tolerance 1 mm) only when the user runs `StylesTemplate`.
- **Scaling** is the edit `scale_styles` (`factor`): a number in a style is a length when the name of its field ends with thickness, height,
  width, depth, spacing, size, gap, diameter, projection or rail, and the attributes are left alone. A style that cannot have the new size refuses it.
