using Rhino.Display;
using Rhino.FileIO;

namespace CurvaLite.Dwg;

/// <summary>What the user chose in the export window, or what a script gave: the layouts, the folder and how the files are written.</summary>
internal sealed record DwgChoice(List<RhinoPageView> Layouts, string Folder, DwgSettings Settings);

/// <summary>
/// How Rhino writes the DWG files. These are the settings of Rhino's own DWG export that matter for flat drawings; they stay
/// from one export to the next, as Rhino's own scheme does.
/// </summary>
/// <param name="Version">The AutoCAD version of the file.</param>
/// <param name="LightweightPolylines">Whether polylines become light polylines, which AutoCAD edits more easily.</param>
/// <param name="FullLayerPath">Whether a layer in a layer is written as Parent$Child, or only as Child.</param>
/// <param name="TrueColour">Whether colours are written as RGB, or as the nearest of AutoCAD's 255 colours.</param>
internal sealed record DwgSettings(FileDwgWriteOptions.AutocadVersion Version, bool LightweightPolylines, bool FullLayerPath, bool TrueColour)
{
    /// <summary>The settings of the last export. A new one starts with these.</summary>
    internal static DwgSettings Last { get; set; } = new(FileDwgWriteOptions.AutocadVersion.Acad2018, true, true, true);

    /// <summary>The same settings in the form that Rhino writes with.</summary>
    internal FileDwgWriteOptions ToRhino() => new()
    {
        Version = Version,
        UseLWPolylines = LightweightPolylines,
        FullLayerPath = FullLayerPath,
        ColorMethod = TrueColour ? FileDwgWriteOptions.ColorMethodType.RGB : FileDwgWriteOptions.ColorMethodType.ACI,
    };
}

/// <summary>File names for the layouts, and the versions that can be chosen.</summary>
internal static class DwgNames
{
    /// <summary>What Windows refuses in a file name. A Mac takes most of it, but the files also go to people with Windows.</summary>
    private static readonly char[] Refused = [.. "\"<>|:*?\\/", .. Enumerable.Range(0, 32).Select(i => (char)i)];

    /// <summary>One file per layout, named after it, with characters that Windows refuses taken out.</summary>
    internal static string FileFor(string folder, RhinoPageView layout)
    {
        string name = string.Concat((layout.PageName ?? "Layout").Select(c => Refused.Contains(c) ? '_' : c)).Trim();
        return Path.Combine(folder, (name.Length == 0 ? "Layout" : name) + ".dwg");
    }

    /// <summary>The versions that can be written, with the names that the window and the command line show.</summary>
    internal static readonly (FileDwgWriteOptions.AutocadVersion Version, string Name)[] Versions =
    [
        (FileDwgWriteOptions.AutocadVersion.Acad2018, "AutoCAD 2018"),
        (FileDwgWriteOptions.AutocadVersion.Acad2013, "AutoCAD 2013"),
        (FileDwgWriteOptions.AutocadVersion.Acad2010, "AutoCAD 2010"),
        (FileDwgWriteOptions.AutocadVersion.Acad2007, "AutoCAD 2007"),
        (FileDwgWriteOptions.AutocadVersion.Acad2004, "AutoCAD 2004"),
        (FileDwgWriteOptions.AutocadVersion.Acad2000, "AutoCAD 2000"),
        (FileDwgWriteOptions.AutocadVersion.Release14, "AutoCAD R14"),
        (FileDwgWriteOptions.AutocadVersion.Release12, "AutoCAD R12"),
    ];
}
