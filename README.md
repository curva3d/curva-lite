<img src="docs/logo/curva.png" alt="The Curva logo" width="96">

# Curva Lite

A free, open-source plug-in that adds architecture tools to Rhino: walls, doors, windows, levels,
plans, sections and schedules.

**Status:** an early test version, 0.1.5, is on the [releases page](https://github.com/curva3d/curva-lite/releases). Many
functions are still missing and file formats can change, so do not use it for real projects yet.

- **For Rhino 8 on Windows and Mac.** The version for [Mac](docs/mac.md) is new, and nobody has tried it in Rhino for Mac yet. Rhino 9 is
  not tested yet.
- **Easy to install.** See below.
- **Built on [OPO](https://github.com/opo-format/opo)**, the open format for architectural objects
  that [Curva](https://github.com/curva3d/curva) also uses.

## Install

1. Download the `.yak` file of the newest version from the [releases page](https://github.com/curva3d/curva-lite/releases).
2. Drag the file into an open Rhino 8 window.
3. Close Rhino and open it again.

To update, do the same with the newer file.

## Documents

- [Plan](docs/plan.md): what gets built, in what order, and the decisions behind it.
- [What VisualARQ does](docs/visualarq-capabilities.md): the list Curva Lite works from.
- [Architecture](docs/architecture.md): how the Rust core is built and how to call it.
- [Rules for agents](AGENTS.md): how the code is written. AI agents write and maintain it.

Curva Lite is an independent project. It is not connected to or endorsed by Asuni (VisualARQ) or
Robert McNeel & Associates (Rhino). It needs Rhino, which is not free software.

## Licence

[GPL-3.0-or-later](LICENSE), with a [permission to run inside Rhino](RHINO-EXCEPTION.md).
