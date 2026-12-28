# Rules for agents

These rules apply to every AI agent and human contributor. They follow
[Curva's rules](https://github.com/curva3d/curva/blob/main/AGENTS.md), shortened.

## The owner

The owner is an architect and expert Rhino user, not a programmer.

- Use plain language. Never ask the owner to read code or judge a technical detail.
- Bring decisions as a short choice with a recommendation.
- The owner has the last word on how Curva Lite behaves, and approves releases. You decide the
  technical details.
- Say clearly what failed or was not tested.
- **Do what VisualARQ does** (owner's rule, 13 December 2026). Behaviour, starting sizes and options
  match VisualARQ. When you don't know, find out how VisualARQ does it, from the sources allowed
  below. Ask the owner only when that does not answer the question.
- **Always keep working** (owner's rule, 13 December 2026, repeated on 14 December). Stop only for a decision
  that is the owner's to make. Then hold only that piece and carry on with everything that does not depend
  on it. Pick the held piece up again once the owner replies. When a feature is finished, start the next one
  in `docs/plan.md` without waiting for a go-ahead or for feedback.
- **Everything works on Mac too** (owner's rule, 21 December 2026). Rhino 8 for Mac gets the same functions as Windows. Use only
  what both have: RhinoCommon, Eto and .NET itself. Code that calls Windows needs a Mac way beside it in the same change. Say what
  was not tried on a Mac.
- **No Grasshopper** (owner's rule, 21 December 2026: "I don't want curva lite dependent on grasshopper as it's slow and buggy").
  Curva Lite does not depend on Grasshopper. Build no styles made with Grasshopper and no Grasshopper components, even where
  VisualARQ has them: this rule comes before "Do what VisualARQ does". What was built has been taken out (owner's decision,
  27 December 2026).

## Clean room

- Allowed sources: VisualARQ's public help, public forum posts, and using the installed program and
  watching what it does. The owner agreed to the last one on 13 December 2026. Its licence has not
  been read yet; if it turns out to forbid this, stop and tell the owner.
- Test in Rhino and VisualARQ on the owner's PC (DESKTOP-DACHCMF) without asking, for Curva Lite work
  only. Use new, unsaved models, and never the owner's own files. Leave the owner's other machine,
  System32, alone.
- Check the screen now and then during tests, and deal with pop-up windows that block the work (owner's
  rule, 13 December 2026). Never leave them for the owner to click away. Only touch windows of programs
  you started.
- Never open, decompile, disassemble or copy VisualARQ's program files, icons, templates or text.
- Never decode VisualARQ's saved data.
- One agent writes the behaviour description in its own words, in `docs/behaviour/`. A different
  agent writes the code from that description only.

## Structure

- **Rust core:** every building rule and calculation. It knows nothing about Rhino.
- **Rhino layer (C#):** commands, panels, dragging, drawing and saving. It never calculates a
  building shape.
- **OPO** supplies object definitions and wall corners. When OPO is missing something, open an issue
  in the right repository at `github.com/opo-format` without asking the owner first (owner's rule,
  13 December 2026). Search for an existing issue before opening one. Do not work around the gap here.
- Each object is a Rhino block that carries its own data, so files open without the plug-in.

## Code

- One command per file. One job per module.
- Files stay under 800 lines and functions under 80, not counting tests.
- The same logic three times becomes one shared function.
- Check for a library before writing something general. A new one needs a reason and a licence that
  fits GPL-3.0.
- Never crash on a file or on user input. Show an error the user can understand.
- `unsafe` Rust appears only in the one module that connects to C#.
- Comments explain why, not what.
- Formatting and lint checks pass with no warnings.

## Commands

- Use plain names: `Wall`, `Door`. If Rhino already has the name, add a second word: `FloorSlab`.
- Every command that changes the model shows a live preview and undoes in one step.
- Every command can be reached from the Curva Lite toolbar and menu, laid out as VisualARQ's are, with one
  button for each way of making an object.

## Full VisualARQ parity for each feature

The owner's rule, 15 December 2026: every object has all the ways of making it that VisualARQ has, and every
command does everything VisualARQ's does. A feature is not done when its main path works.

- Before building a feature, its checklist in `docs/parity/` lists everything VisualARQ does for it: each
  command and toolbar button, each way of making the object, each command-line option and starting value,
  each setting in the panel and in the style, each control point and edit, and how it meets other objects.
- Each line is marked done (with the test that shows it), missing, or waiting on OPO (with the issue).
- A feature ships only when no line is missing without a reason the owner has seen, and after someone has
  tried every line by hand in Rhino with the mouse, next to VisualARQ where it is installed.
- The message that delivers a package lists what is still missing.
- The checklists are written by the agent that writes the behaviour descriptions. The code agent reads them,
  as they are in our own words.

## Tests

- Nothing merges until all tests pass.
- A fix starts with a test that shows the bug.
- Never delete, loosen or skip a test to make it pass.
- Rust tests run on GitHub. Tests inside Rhino run on a PC that has Rhino.

## Versions

The owner's rules, 14 and 21 December 2026:

- The version was 0.1.0. On 21 December 2026 the owner said each new release may go up by 0.0.1, so the
  release of that day is 0.1.1, the next one 0.1.2, and so on. Raise it only for a release, never by more
  than 0.0.1, and never 0.2.0 or higher without the owner.
- 1.0.0 is for when Curva Lite does everything VisualARQ does.

## When stuck

After three real attempts, stop, write down what was tried, and tell the owner.
