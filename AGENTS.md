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
- **Always keep working** (owner's rule, 13 December 2026). When something needs the owner's decision,
  hold only that piece and carry on with everything that does not depend on it. Pick the held piece
  up again once the owner replies.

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

## Tests

- Nothing merges until all tests pass.
- A fix starts with a test that shows the bug.
- Never delete, loosen or skip a test to make it pass.
- Rust tests run on GitHub. Tests inside Rhino run on a PC that has Rhino.

## Versions

The owner's rule, 14 December 2026: version numbers go up slowly.

- 1.0.0 is for when Curva Lite does everything VisualARQ does. Until then every version is 0.x.
- A new feature does not get a new number by itself. Features gather in the code, and the number goes up only
  when a package is given to the owner to try.
- Fixes and small additions raise the last number: 0.2.1 to 0.2.2. The middle number goes up only when a step
  of `docs/plan.md` is finished.
- A number that was given to the owner is never used again for other contents.

## When stuck

After three real attempts, stop, write down what was tried, and tell the owner.
