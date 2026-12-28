# Grasshopper styles: everything VisualARQ does

> **Left out by the owner's rule** (`docs/plan.md`, decision 10). Curva Lite has no styles made with Grasshopper. What was built was taken
> out for 0.1.6. A file of 0.1.5 with such a style is refused with the reason and stays as it is: see "Styles made with Grasshopper" in
> `docs/architecture.md`. This page is kept only as a record. Do not build from it.

Read from `docs/behaviour/42-grasshopper-styles.md` (written from VisualARQ's public help). Nothing was tried by hand in VisualARQ yet.
Status: **done** (command and test), **differs**, **missing**, **waits on OPO**. Core: `grasshopper.rs`. Rhino: `rhino/CurvaLite/Grasshopper/`.
Tests: `tests/grasshopper.rs` and `GrasshopperStyleTests.cs`.

## Column style, first version


| Line | Status | Curva Lite |
|---|---|---|
| Command `GrasshopperStyle` opens the wizard; no other Rhino command has the name | **done** | `TheHyphenatedCommandMakesTheStyleWithoutWindows` runs it |
| Hyphenated `-GrasshopperStyle`: file, name, who changes each input, where each piece shows | **done** | `TheHyphenatedCommandMakesTheStyleWithoutWindows` |
| Button and menu entry (Column menu, Objects tab) | **done** | `ToolbarTests.EveryCommandHasAButtonAndAMenuEntryOrAReasonWhyNot` |
| Style list: New has Object style and Grasshopper style | **done** | `TheStyleListShowsTheTwoWaysToMakeAStyleAndEditsOne` |
| Right click on the list folder: New > Grasshopper Style | **differs** | The list has no folders: the right click on the list gives New > Object style, Grasshopper style. `TheStyleWindowSetsTheInputsOfTheStyleAndTheListHasARightClickMenu` |
| Wizard step 1: Browse, recent list, preview when the file is read, Next off until read | **done** | `TheWizardGoesThroughItsFourStepsAndRefusesWhatIsMissing` |
| Step 2: name, document unit, insert point None | **differs** | The unit is shown and fixed; the insert point can be chosen. `TheWizardGoesThroughItsFourStepsAndRefusesWhatIsMissing` |
| Insert point taken from a point input | **built** | `TheRowsAreFilteredByGroupAndChangedTogetherAndTheColumnStandsAtItsInsertPoint` |
| Step 3: Model, Plan and Preview for each piece; one for Preview needed | **differs** | For columns and beams Plan is shown and off; for doors and windows it works. `TheWizardGoesThroughItsFourStepsAndRefusesWhatIsMissing` |
| Step 4: Editable by (Definition, Object, Style), default, type; Visibility of outputs | **done** | `TheWizardGoesThroughItsFourStepsAndRefusesWhatIsMissing`, `TheStyleValueChangesAllColumnsAndTheObjectValueOnlyItsOwn` |
| Filter parameters by group; several rows at once | **built** | Rows are ticked, as Editable by is the one choice to change. `TheRowsAreFilteredByGroupAndChangedTogetherAndTheColumnStandsAtItsInsertPoint` |
| Parameters of objects in the file that are not in the model (red rows, pick in Rhino) | **missing** | Geometry inputs are later |
| Refusals: unreadable file, no input or output, no Grasshopper | **done** | `AFileWithoutInputsOrOutputsAndAFileThatIsNotOneAreRefused` |
| Edit a style: wizard with the saved values; new file keeps what still fits | **done** | `TheStyleListShowsTheTwoWaysToMakeAStyleAndEditsOne` (button Edit, not a right click) |
| Delete only a style that no object uses | **done** | The existing rule of `styles.rs` |
| Object: shape from the definition, one run for equal columns | **done** | `AColumnOfTheStyleIsTheShapeThatTheDefinitionMakesAndASecondRunIsNotNeeded`, `tests/grasshopper.rs` |
| Style value changes all objects; object value changes one; one undo step | **done** | `TheStyleValueChangesAllColumnsAndTheObjectValueOnlyItsOwn` |
| Properties page: inputs by Object and read-only outputs | **done** | `ThePropertiesShowTheValuesOfTheObjectAndTheNumbersOfTheDefinition` |
| Style window: the inputs by Style | **done** | Rows in the style window, and in the wizard. `TheStyleWindowSetsTheInputsOfTheStyleAndTheListHasARightClickMenu` |
| The file travels in the style; the object keeps its shape without Grasshopper | **done** | `AFileFromSomebodyElseRunsNothingWhenItOpensAndAsksOnceBeforeTheFirstRun` |
| Scripts: nothing runs when a file opens; one question per file before the first run | **done** | `AFileFromSomebodyElseRunsNothingWhenItOpensAndAsksOnceBeforeTheFirstRun` |
| A failing, slow or stopped definition keeps the last shape and says why | **done** | `ADefinitionThatFailsOrTakesTooLongLeavesTheShapeAndTellsTheUser` (Esc and a failing component: by hand, G10) |
| Parameters in tables and tags | **missing** | Later |
| Plan geometry (cut at the level) | **missing** | Later |
| Beams | **done** | `ABeamStyleGetsTheLengthOfEachBeamAndEqualBeamsShareARun`; the input Length gets the length of each beam (our choice, to confirm in VisualARQ) |
| Doors and windows | **differs** | Built as description 46 says; Rhino tests written and not run. Openings have none, as in VisualARQ (04-openings) |
| Walls and the other kinds | **missing** | Later |
| Value lists | **done** | `AValueListIsADropDownOfItsItemsAndTheObjectChoosesOne`; the value is the item number |
| Trust by the SHA-256 of the definition; not even a preview runs before | **done** | `ATrustBelongsToTheDefinitionByItsHashAndNotToAPath` |
| Esc counts only when Rhino is in front | **done** | `EscCountsOnlyWhenRhinoIsTheProgramInFront` (the stop itself: by hand, G10) |
| Digital scrollers, geometry inputs, host reads, text and hatch outputs | **missing** | Later |

## Why the other kinds, groups and the later inputs are not built (21 Dec)

Status of the lines above that say **missing** and "Later": all of them are ours to build and none is started. What each needs:

- **Another kind (stairs, curtain walls, slabs, annotations):** a Grasshopper style is part of the column, beam, door, window and railing styles today (`profile.rs`, `member.rs`, `member_view.rs`, `rebuild.rs`). A kind needs its own place in its style, a run link in its view, a rebuild path that leaves the shape to Rhino, its inputs from the host (the thickness of a wall for a door, the text height for an annotation), the same steps in its styles window, and a test that runs Grasshopper in Rhino. The description (42) gives the host inputs for a door and an annotation only as examples, so the others are our choice. Kinds whose host inputs are named in the description should go first: annotations (the text height, alignment and font).
- **Geometry inputs, host reads, text and hatch outputs, digital scrollers:** each needs its input kind in `grasshopper.rs` (`InputKind`) and in the runner; a style that holds one is a record that an older Curva Lite cannot read, so it takes record version 8 like the rest of what is new.
- **Parameters in tables and tags, and the plan geometry:** the plan geometry needs the cut of a shape that Rhino made, which the core does not see.

A style says that it needs a version higher than 0.1.2 reads with `Style::LATEST`: see `railing.rs` and `curtain_wall.rs`, where it is the VERSION of 0.1.2 plus one.
