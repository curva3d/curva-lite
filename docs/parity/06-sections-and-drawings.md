# Parity: sections, plan drawings and section drawings

Checked on 15 December 2026 against VisualARQ's public help, descriptions 05, 07 and 08, and the code and tests of
Curva Lite. Curva Lite itself was not tried by hand. VisualARQ calls the drawings plan view and section view. Door and window elevations have
their own description (20) and are not in this file.

Statuses: **done** (with command and test), **differs** (how), **missing**, **waits on OPO**, **unsure** (why).
"Not in description" means `docs/behaviour` leaves it out. "Tried" means tried in VisualARQ 3.2 on 15 December 2026, by script
in a new file with its first styles. "Needs the mouse" means it could not be tried by script.

# Section lines

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Section | `SectionLine`, `SectionTests.DrawingOneIsOneStepAndItIsOnItsOwnLayer` | **done** |
| Section styles | `SectionStyles`, `SectionJogTests.StylesAreMadeChangedAndUsedByNewLines`, `AStyleThatIsUsedOrIsTheFirstCannotBeDeleted`, `TheStyleOfALineCanBeChangedInItsProperties` | **done**: a small window, and a command-line form with every option. Arrows are the lines of the core, not blocks |
| Add jog (right-click menu, or typed) | `SectionAddJog`, `SectionJogTests.MorePointsMakeJogsThatCanBeAddedAndRemoved` | **differs**: a command, a toolbar button and a button in the Sections panel. RhinoCommon has no way for a plug-in to add to the right-click menu of an object. It repeats until Enter |
| Remove jog (right-click menu, or typed) | `SectionRemoveJog`, `SectionJogTests.MorePointsMakeJogsThatCanBeAddedAndRemoved` | **differs**: as Add jog |
| Reverse (right-click menu, or typed) | `ReverseSection`, typed only, `SectionTests.ReverseSectionTurnsItAround` | **differs**: not in the right-click menu |
| Section manager | `Sections`, `LiveSectionTests.ThePanelAndTheModelShowTheSameSection` | **done** |
| Toolbar buttons and menu entries | `toolbar.json`, `ToolbarTests` | **done** |

## Ways of making it

1. The insert dialog opens. Choose the style.
2. Pick the first point.
3. Pick the next points. Right click or Enter ends the line.
4. Move the cursor across the line and click. This gives the viewing direction and the depth.
5. Type the reference text.

- Two points — **done** (`SectionLine`; `sections.rs the_side_and_the_depth_come_from_a_point`)
- More points, for a section with jogs, at any angle (tried) — **done** (`SectionJogTests.MorePointsMakeJogsThatCanBeAddedAndRemoved`). Enter ends the points
- Side and depth with a preview — **done** (`sections.rs a_preview_shows_what_it_would_see`)
- Which side is meant: it looks towards the click (tried twice; the help says the opposite) — **done** (`sections.rs the_side_and_the_depth_come_from_a_point`)
- Reference with the next free one offered — **done** (`sections.rs a_new_one_gets_the_next_free_reference`)

## Command-line options and starting values

- Reference: the prompt shows no starting value (tried). Ours offers S1, S2, ... — **differs**
- Style: one called Default (tried). Ours has none — **missing**
- Elevation: ours is that of the construction plane — **unsure**, only tried at 0

## The insert dialog

- A window with the style first (tried) — **missing** for the style: ours has name, description and elevation while drawing (`InsertWindowTests`)

## Settings in the properties panel

Test: `SectionTests.ItsSettingsAreInTheProperties`.

- Reference, name, description — **done**
- Style — **missing**
- Elevation — **done** (`sections.rs the_elevation_does_not_change_the_cut`)
- Depth — extra in Curva Lite, done in the same test
- Own parameters — **missing**. Not in description

## Style settings

- List of styles; new, duplicate, rename, delete only when unused — **missing**. Listed under "Later", without the parts
- Attributes: layer, visible or not, text style, text height and alignment, color, linetype, print color and width — **missing**. Not in description
- Arrow: none, triangle (the start), arrow, two kinds of ribbon, line, circle, or a block — **missing**
- Size and offset of the arrow, both starting at 500 in the units of the file (tried); filled or not; mirrored only for a block. The offset counts for the triangle, the arrow and the ribbons — **missing**
- Text at the start and at the end, each with the reference in it — **missing**: ours always shows the reference at both. Tried: the end starts as A'
- Own parameters — **missing**. Not in description

## Control points and arrows

- Both ends — **done** (`SectionTests.Dragged`)
- Depth — **done** (same)
- Jogs — **missing**
- Viewing direction, on the arrow — **done** (same)
- Place of the reference text — **missing**. Not in description

## Edits

### Add a jog

1. Select the section line.
2. Click near the line. The jog comes at the nearest point of it.

- All of it — **missing**. Not in description

### Remove a jog

1. Select the section line.
2. Click near a jog. The nearest one goes.

- All of it — **missing**. Not in description

### Reverse

1. Select a section line. Ours takes several.

- The command — **done** (`SectionTests.ReverseSectionTurnsItAround`)
- The control point on the arrow — **done** (`SectionTests.Dragged`)

### Shared

- Move, rotate, copy, scale, explode — **done** (`SectionTests.RhinosCommandsWorkAndACopyGetsTheNextReference`, `ExplodingLeavesLinesAndTexts`)
- Select all section lines, same style — **missing**

## The section panel

- New — **done**
- Delete — **done**
- Deleting a section line deletes its drawings too (tried once) — **done** (`SectionDrawingTests.ADrawingGoesWhenItsSectionLineIsDeleted`, `DrawingStyleTests.DeletingASectionLineDeletesItsDrawingsInOneStep`): one undo step, the command line says how many
- Live section on or off, also with a double click, in one view — **done** (`LiveSectionTests.OneViewHasASectionAndAnotherACut`)
- Align: the view looks at the section, live section on — **done** (`LiveSectionTests.AlignLooksStraightAtIt`)
- With jogs, align looks at the first piece — **done**: the view direction is that of the first piece (not tried by hand)
- Set: align, zoom, floor plan cut off — **differs**: VisualARQ also changes the display to hidden-line. Ours leaves it. Not in description
- List by reference — **done** (`sections.rs the_list_is_by_reference`)
- A row and its line highlight each other — **done** (`LiveSectionTests.ThePanelAndTheModelShowTheSameSection`)
- A click beside the rows lets go of the highlight — **unsure**: no test
- Live sections in the details of layouts — **missing**: the panel refuses on a layout page. Listed under "Later". The help says it can
- In the menu of a viewport title — **missing**. Not in description

## Live section

- Hides what is in front, beyond the depth and past the ends — **done** (`LiveSectionTests.ItHidesWhatIsInFrontTooFarAndPastTheEnds`)
- Cuts fill solids, also closed Rhino polysurfaces — **done** (`LiveSectionTests.WhatItCutsIsFilled`)
- Closed meshes are filled too — **unsure**: no test names them for a live section
- The fill uses the section style of the object: hatch, its scale, angle and color, outline — **missing**: one fill for all. Listed under "Later" as fills by material

## Section styles of objects

This is about what a cut looks like, not about section lines.

- By layer, in Rhino's panel of layers — **missing**. Not in description
- By object: by parent, by layer, by clipping plane, or its own — **missing**. Not in description
- By style of the object, also for each layer of a wall or slab — **missing**. Not in description
- One switch for each object: can be cut or not — **missing**. Not in description

# Drawings

## Commands and buttons

| VisualARQ | Curva Lite | Status |
|---|---|---|
| Plan view | `PlanDrawing`, `PlanDrawingTests.APlanShowsLayeredWallsDoorsOpeningsAndPlainObjects` | **done** |
| Plan view styles | `PlanViewStyles`, `DrawingStyleTests.TheStyleOfADrawingChangesWhatItLooksLike` | **done** |
| Section view | `SectionDrawing`, `SectionDrawingTests.ASectionShowsWhatIsCutAndWhatIsBehindIt` | **done** |
| Section view styles | `SectionViewStyles`, `SectionJogTests.StylesAreMadeChangedAndUsedByNewLines` (window and command) | **done**: the look of a drawing is tested with plan styles only |
| Update | `UpdateDrawings`, `DrawingChangeTests.ADrawingIsOnlyUpdatedWhenAsked` | **done** |
| Toolbar buttons and menu entries | `toolbar.json`, `ToolbarTests` | **done** |

## Ways of making a plan drawing

### 1. With a rectangle

1. First window: choose the style of the drawing.
2. Second window: floor plan or ceiling plan, and the level.
3. Pick two opposite corners of the area.
4. Pick the place of the drawing.

- The steps — **done** for a floor plan, with the level on the command line (`PlanDrawing`; `PlanDrawingTests.ADrawingLiesOnTheConstructionPlaneAndOnTheCurrentLayer`, `DrawingChangeTests.ADrawingIsPlacedWithTheMouse`)
- The two windows — **missing**: ours asks on the command line. Not in description
- Ceiling plan — **missing**. Listed under "Later"

### 2. With a curve

1. As above, up to the area.
2. Choose `FromCurve` on the command line and pick a closed flat curve.
3. Pick the place of the drawing.

- All of it — **missing**. Listed under "Later"

### Options and starting values

| Option | Starting value in VisualARQ | Curva Lite | Status |
|---|---|---|---|
| Style | Default, chosen in a window (tried) | none | **missing** |
| Plan type | floor (tried) | floor only | **missing** |
| Level | none: one has to be chosen before OK (tried) | the current one of the view | **differs** |
| `FromCurve` | off | none | **missing** |
| View depth | needs the mouse | Level | **unsure** |
| Show boundary | on (tried) | off | **differs** |
| Auto update | off: a plan did not follow its wall (tried) | none | **missing** |
| Scale | true size (tried) | true size | **differs**: no setting |
| Tolerances | those of the document | none | **missing** |

## Ways of making a section drawing

1. The insert dialog opens. Choose the style.
2. Select the section line.
3. Pick the place of the drawing.

- The steps — **done** (`SectionDrawing`)
- The section line selected first, or its reference typed — **done** (`SectionDrawingTests.ASectionLineCanBeSelectedFirst`). Typing is extra
- The window with the style — **done** (`StyleChoiceWindow`, small; skipped in a script and with one style). Not tried by hand
- From a section line with jogs — **done** (`DrawingPiecesTests.EachPieceCutsAlongItselfAndTheyStandSideBySide`): each piece cuts along itself, the pieces stand side by side; a piece turned from the first is shortened by its cosine, and one that runs in the viewing direction cuts nothing. Tried: the pieces stand side by side as seen from the front, not unfolded, and no line marks the jog. Rhino crashed the first time and not the second

## Settings in the properties panel

### Both

- Title, name, description — **done** (`PlanFields` and `SectionDrawingFields`)
- Title of a plan starts as the name of its level and follows it — **done** (`drawings.rs the_title_follows_another_level_until_it_is_changed`)
- Title of a section starts as A - A' for the reference A (tried) — **differs**: ours is the reference alone, A (`drawing.rs`, new section)
- Style — **done** (`DrawingPage`, `drawing_style`)
- Update by itself — **done** (`DrawingStyleTests.ADrawingThatUpdatesByItselfDoesSoAndOthersDoNot`): after a command, when Rhino is idle, in one undo step
- Absolute and angle tolerance — **missing**. Not in description
- Elevation of the drawing — **missing**: it can be moved, not typed. Not in description
- Own parameters — **missing**. Not in description
- A note when it is out of date — extra in Curva Lite (`DrawingChangeTests.ADrawingIsOnlyUpdatedWhenAsked`)

### Plans

- Level — **done**
- Cut plane: that of the level, or another — **differs**: VisualARQ takes a height from zero in the model, ours from the level (`PlanDrawingTests.TheCutCanHaveItsOwnHeightAndTheBoundaryCanBeShown`)
- View depth: level, level below, unlimited, no projection — **done** (`PlanDrawingTests.EachViewDepthShowsWhatItSays`)
- Plan type: floor or ceiling — **done** (`DrawingStyleTests.ACeilingPlanAndAScaleAreSettingsOfTheDrawing`). A ceiling plan is the z-mirror of a floor plan, looking up; not tried by hand
- Scale of the drawing — **done** (same test): the drawing is larger, the lines are the model scaled about the corner
- Show boundary — **done** (`PlanDrawingTests.TheCutCanHaveItsOwnHeightAndTheBoundaryCanBeShown`)

### Sections

- Another section line — **done** (`SectionDrawingFields`)
- Show projection: without it only what is cut — **done** (`DrawingStyleTests.WithoutProjectionASectionShowsOnlyWhatIsCut`)

## Style settings

None exist. Listed under "Later" in description 08, without the parts.

- List of styles; new, duplicate, rename, delete only when unused — **missing**
- Attributes of the title and the boundary: layer, text style, height, alignment, color, linetype, print color and width — **missing**. Not in description
- Overrides of what objects look like beyond the cut: color, linetype, print width — **missing**. Not in description
- The same for what is cut: hatch, outline — **missing**. Not in description
- Own parameters — **missing**. Not in description

## Control points

- Corners of the area of a plan — **done** (`DrawingChangeTests.ACornerOfTheAreaCanBeDragged`)
- Points of an area from a curve — **missing**
- Place of a section drawing — **missing**. Ours has one only on opening elevations. Not in description
- Place of the title text — **missing**. Not in description

## Edits

- Move, rotate, copy, save, other units — **done** (`DrawingChangeTests.MovingRotatingAndCopyingWorkAsForAnyObject`, `SavedAndOpenedItIsStillUpToDate`)
- Update the selected ones, or all — **done** (`UpdateDrawings`)
- A section drawing updates by itself when its line moves — **differs**: the help says so in one place and calls it an option in another. Ours never does. Not tried
- Update by selecting the section line — **missing**. Not in description
- Select all plan drawings, all section drawings — **missing**

## What the drawings show

- Cut outlines, fills and layer lines — **done** (`drawings.rs the_layers_of_a_wall_show_in_a_plan_and_in_a_section`)
- Edges beyond the cut, without hidden ones — **done** (`PlanDrawingTests.HiddenEdgesAndWhatIsOutsideTheAreaAreLeftOut`)
- Nothing from layers that do not print — **done** (`PlanDrawingTests.WhatIsHiddenOrDoesNotPrintIsLeftOut`)
- Objects keep their layer, color, linetype and print width in the drawing — **differs**: the whole drawing is on the current layer, with two line weights (`DrawingChangeTests.LinesPrintWithTheirOwnWeight`, `AnotherLayerTakesThePartsAlong`)
- Hatches by section style — **missing**
- Objects above the cut, dashed, where an object asks for it — **missing**. Not in description
- Plain Rhino objects, blocks, meshes and curves — **done** (`PlanDrawingTests.BlocksSurfacesMeshesAndCurvesAreDrawn`). Curves show in VisualARQ too (tried)

## Missing, in order of importance for an architect

1. Hatches and lines by layer, object and style where things are cut.
2. Drawings that keep the layer, color and line weight of each object.
3. Section lines with jogs, and adding and removing them.
4. Drawing styles with overrides, so that one plan can be shown in different ways.
5. Arrows and marks for section lines, with styles.
6. Ceiling plans.
7. Updating by itself, as an option.
8. Objects above the cut, dashed.
9. Areas from a curve.
10. Live sections in layouts.
11. Section drawings without projection, and a movable title.

## Steps 36 and 37 on `agents/levels`: the core is built, the Rhino side is not

Built in the Rust core and tested there (`tests/section_jogs.rs`, `tests/drawing_styles.rs`, `sections.rs`, `drawings.rs`), and **not
marked done above** because nothing has been tried in Rhino or by hand: jogs in section lines (add, remove, drag, no crossing,
version 2 only when there are jogs), section styles with the seven arrow kinds and texts at both ends (files of older versions keep
the style "Original"), lists of styles for sections, plans and section drawings (`drawing_styles` request), drawing settings for
ceiling plans, auto update, scale and projection, drawing styles with overrides (hatches left as room), areas from a curve
(`outline`), a plan border that starts on, and the section title `A - A'`. The Rhino side of these is built and tested in Rhino (see the lines above). Not built: hatches by section style, and refreshing a block arrow
when its block is made or changed after the line was drawn.
