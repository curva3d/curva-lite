# Curva Lite on a Mac

**Not tried in Rhino for Mac.** Nobody in the project has a Mac with Rhino. What this page says about Rhino for Mac comes
from McNeel's guides and forum. GitHub's Macs, which have no Rhino, test the core on both processors, build the plug-in, and call the core from C#.

Everything has to work in Rhino 8 for Mac as well as on Windows. Rhino 8 for Mac needs macOS 12.4 or newer, on an Apple or an
Intel processor ([McNeel](https://www.rhino3d.com/8/system-requirements/)). Its .NET is version 8 from Rhino 8.20 on
([McNeel](https://developer.rhino3d.com/guides/rhinocommon/moving-to-dotnet-core/)).

## The same on both

- One plug-in file, `CurvaLite.rhp`, built for plain .NET 8, and the same toolbar file, OPO objects and Rhino files.
- One package, `curvalite-<version>-rh8-any.yak`. "any" is McNeel's word for a package for both systems
  ([guide](https://developer.rhino3d.com/guides/yak/the-anatomy-of-a-package/)). One package cannot get out of step with itself, and
  two would differ only in the core.

## What differs

| | Windows | Mac |
|---|---|---|
| The Rust core | `curvalite.dll` | `libcurvalite.dylib`, one file for both processors. `NativeCore` picks the file. |
| Take away with a click, and a double-click for the style | Ctrl | Command |
| Esc stops a Grasshopper definition | We ask Windows | We ask Grasshopper |
| Icons of the panels | Drawn by Windows | Drawn by Rhino's own copy of System.Drawing. If that fails, the panel has no icon. |
| Panels | Tabs in one window. A new one opens beside Properties. | Each open file has its own copy, and Rhino chooses the place. |
| The menu | In Rhino's window | At the top of the screen |

## Making the package

1. On a Mac: `tools/mac-core.sh`. It makes `target/release/libcurvalite.dylib`.
2. On Windows: `tools\package.ps1 -MacCore <that file>`. Without `-MacCore` the package is for Windows only, as before.

GitHub does both (`.github/workflows/checks.yml`) and keeps the package with the run, to download.

**Signature.** The core has a signature without a name, which a Mac with an Apple processor needs at least. macOS can refuse a
file from the internet that no developer known to Apple signed. McNeel said in 2019 that such files in a plug-in have to be signed
and checked by Apple ([forum](https://discourse.mcneel.com/t/notarize-plugin-for-osx/90753)). A McNeel developer said later that a
sample of theirs does without ([forum](https://discourse.mcneel.com/t/distributing-mac-plugins-with-c-libraries/159015)). Whether the
Package Manager's download gets blocked is not known. A real signature needs a paid Apple developer account.

For a test only, with a package that you made yourself: `xattr -d com.apple.quarantine <path of libcurvalite.dylib>` takes the
mark "from the internet" off that one file.

## Keeping it so

- The build stops at a call that only Windows has (CA1416), unless `OperatingSystem.IsWindows()` stands before it.
- `tools/mac-check.ps1`, which every build runs, stops at a `DllImport` without the mark `SupportedOSPlatform`. With the mark, the
  first check sees it too.
- `UI/Icons.cs` is left out of the first check, because Rhino for Mac brings its own System.Drawing.
- The tests in `rhino/CurvaLite.Tests` run in Rhino for Windows only.

## To try by hand on a Mac

Do these on a Mac with an Apple processor, and at least 1 to 3 on one with an Intel processor.

1. Install the package. No warning of macOS about `libcurvalite.dylib`, and `CurvaLiteAbout` shows the version.
2. The toolbar Curva Lite is there after a restart, with its icons, in light and dark. McNeel says that Rhino opens the file by
   itself ([guide](https://developer.rhino3d.com/guides/general/rhino-ui-system/)), but there are reports of toolbars that stay hidden.
3. The menu Curva Lite is at the top of the screen. Its entries start their commands.
4. Draw two walls that meet, and a door in one. The preview follows the cursor. One undo takes each away.
5. The insert window opens beside the drawing, keeps its settings, and lets you go on drawing.
6. Select a wall: the pages of Curva Lite are in Properties with their icons, and a changed height changes the wall.
7. Drag a control point of a wall and of a slab. Shift picks two points to move together.
8. Click with Shift and with Command in a plan with a cut. Double-click a wall, also with Command.
9. Open the panels Levels, Sections, Tables and Clashes, close them, and open them again. They are not empty.
10. Open two files. Each panel shows the file whose window is in front.
11. Open the windows with wall, window and table styles. Lists, right-click menus and pictures work, and nothing is cut off.
12. A column style from a Grasshopper file: it draws, and Esc stops one that takes long.
13. Export IFC, a table to Excel, clashes to CSV and layouts to DWG. Also leave the ending out of the name.
14. Make a plan and a section drawing with texts, tags and levels. The letters have the right font and size.
15. Save, open on Windows, change something, and open on the Mac again.
