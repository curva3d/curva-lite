# Tags

From VisualARQ's public help, read on 14 December 2026. Not tried out there yet. Points marked
**(to confirm)** are our reading.

A tag is a small label next to an object. It shows something about that object, such as `D3` or its width, and
changes when the object does.

## Making one

Command `Tag`. The panel asks for a style.

- Select objects. Each gets a tag beside it, at a distance that the command picks. Objects selected before the
  command count too.
- **Point.** Pick one object, then click where its tag goes. Repeat for more; Enter finishes.

Every object of Curva Lite can have a tag. An object can have more than one.

## Settings

| Setting | Meaning |
|---|---|
| Name, description, style | As for walls |
| Position | Shown and typed as X, Y and Z |
| Fixed position | Off at the start. When off, the tag moves with its object and keeps its distance. When on, it stays. |
| Orientation | Horizontal, vertical, or aligned with the object's path |
| Text | Starts as the style's text. A tag can have its own. |

## The text

Typed with the values in it, as in the label of a space. In the text of one tag, values of its object start with
`element.`, such as `Door %<element.tag>%`. In the style they are written without it, such as `%<width>%`. Both
forms work in both places. `\n` starts a new line.

| Value | For |
|---|---|
| `name`, `description`, `tag`, `style.name`, `elevation` | Every object |
| `height`, `width`, `length`, `area`, `volume` | Objects that have it |
| `profile.width`, `profile.height` | Columns and beams |
| `layerThicknesses[0]`, `layerTopOffsets[0]`, `layerBottomOffsets[0]` | Walls. The first layer is 0. |

A value that the object does not have, or that is empty, shows nothing.

## Styles

Command `TagStyles` opens the same window as `WallStyles`. A style has a text, a text height and a frame: none
**(to confirm)**, rounded, rectangle or hexagon. A style for doors and windows that shows `tag` comes with the
plug-in.

## Editing

- A tag has no control points. Moving it changes its place beside the object.
- Deleting the object deletes its tags **(to confirm)**. Copying an object together with its tag gives a tag
  that belongs to the copy **(to confirm)**.
- Undo, saving and units work as for walls. Layer: Tags.

## In plans, sections and drawings

- Tags lie flat and can be read from above. Elevations and sections do not show them.
- A plan shows only the tags of objects on its level. So does a plan drawing.

## Later

A frame from the user's own block, and values made by the user.
