# Curva Lite

A free, open-source plug-in that adds architecture tools to Rhino: walls, doors, windows, levels,
plans, sections and schedules.

**Status:** planning. There is nothing to install yet.

- **For Rhino 8 and 9 on Windows.** Mac comes later.
- **Installs from Rhino's Package Manager** once the first version is out.
- **Built on [OPO](https://github.com/opo-format/opo)**, the open format for architectural objects
  that [Curva](https://github.com/curva3d/curva) also uses.

## Documents

- [Plan](docs/plan.md): what gets built, in what order, and the decisions behind it.
- [What VisualARQ does](docs/visualarq-capabilities.md): the list Curva Lite works from.
- [Architecture](docs/architecture.md): how the Rust core is built and how to call it.
- [Rules for agents](AGENTS.md): how the code is written. AI agents write and maintain it.

Curva Lite is an independent project. It is not connected to or endorsed by Asuni (VisualARQ) or
Robert McNeel & Associates (Rhino). It needs Rhino, which is not free software.

## Licence

[GPL-3.0-or-later](LICENSE), with a [permission to run inside Rhino](RHINO-EXCEPTION.md).
