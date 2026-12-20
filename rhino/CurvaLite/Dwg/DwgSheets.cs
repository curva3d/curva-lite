using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;

namespace CurvaLite.Dwg;

/// <summary>
/// Writes one layout as a DWG file. Rhino writes only the model space of a document: paper space, and the viewports of a layout,
/// are not written by <see cref="FileDwg"/> from any document, a headless one or the open one (tried in Rhino 8). So the sheet is
/// drawn in the model space: its own drawing at the size of the page, with a frame around the page and around each detail, and
/// beside it the flat lines of each detail, at true size. The open model is only read; the file is first made as a 3dm file
/// in memory, because Rhino writes nothing for a headless document that was made empty and filled with objects.
/// </summary>
internal static class DwgSheets
{
    /// <summary>A gap of one metre, in the units of the model, between the sheet and the flat lines of each detail.</summary>
    private const double GapMetres = 1.0;

    /// <summary>What the last detail was made of, for tests.</summary>
    internal static string Report { get; private set; } = "";

    /// <summary>The layouts of a file, in the order that they have in it.</summary>
    internal static RhinoPageView[] Layouts(RhinoDoc doc) => doc.Views.GetPageViews() ?? [];

    /// <summary>
    /// Writes one layout. Returns what was left out and why, one line each. When Esc is pressed nothing is written: the file is
    /// made under another name first, and only a whole file gets the real name.
    /// </summary>
    /// <exception cref="OperationCanceledException">Esc was pressed.</exception>
    /// <exception cref="IOException">Rhino could not write the file.</exception>
    internal static List<string> Write(RhinoDoc source, RhinoPageView page, string path, FileDwgWriteOptions options, EscapeWatch? watch = null)
    {
        List<string> notes = [];
        string middle = Path.Combine(Path.GetTempPath(), "curvalite-" + Guid.NewGuid().ToString("N") + ".3dm");
        // Rhino chooses the format by the ending of the name, so the unfinished file keeps .dwg.
        string part = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + ".part.dwg");
        try
        {
            using (File3dm file = Build(source, page, watch, notes))
            {
                if (!file.Write(middle, 8))
                {
                    throw new IOException("Rhino could not make the drawing of " + path + ".");
                }
            }
            watch?.Throw();
            using RhinoDoc target = RhinoDoc.OpenHeadless(middle) ?? throw new IOException("Rhino could not open the drawing of " + path + ".");
            if (!FileDwg.Write(part, target, options) || !System.IO.File.Exists(part) || new FileInfo(part).Length == 0)
            {
                throw new IOException($"Rhino could not write {path}.");
            }
            watch?.Throw();
            System.IO.File.Move(part, path, true);
        }
        finally
        {
            System.IO.File.Delete(middle);
            System.IO.File.Delete(part);
        }
        return notes;
    }

    private static File3dm Build(RhinoDoc source, RhinoPageView page, EscapeWatch? watch, List<string> notes)
    {
        File3dm file = new();
        file.Settings.ModelUnitSystem = source.ModelUnitSystem;
        file.Settings.PageUnitSystem = source.PageUnitSystem;
        file.Settings.ModelAbsoluteTolerance = source.ModelAbsoluteTolerance;
        DwgTable table = new(source, file);
        double pageScale = RhinoMath.UnitScale(source.PageUnitSystem, source.ModelUnitSystem);
        double gap = GapMetres * RhinoMath.UnitScale(UnitSystem.Meters, source.ModelUnitSystem);
        Transform toModel = Transform.Scale(Point3d.Origin, pageScale);
        double sheetWidth = page.PageWidth * pageScale;
        table.Add(Frame(0, 0, sheetWidth, page.PageHeight * pageScale), "Sheet " + (page.PageName ?? "Layout"));
        foreach (RhinoObject item in SheetObjects(source, page))
        {
            GeometryBase copy = item.Geometry.Duplicate();
            copy.Transform(toModel);
            table.Add(copy, item.Attributes);
        }
        double next = sheetWidth + gap;
        foreach (DetailViewObject detail in page.GetDetailViews())
        {
            watch?.Throw();
            string name = "Detail " + (detail.Viewport.Name ?? "");
            BoundingBox place = detail.Geometry.GetBoundingBox(true);
            Curve onSheet = Frame(place.Min.X * pageScale, place.Min.Y * pageScale, place.Max.X * pageScale, place.Max.Y * pageScale);
            table.Add(onSheet, name);
            DwgDetail content = DwgDetailLines.Of(source, detail, watch);
            Report = name + ": " + content.Info;
            if (content.Pieces.Count == 0)
            {
                notes.Add($"The detail {detail.Viewport.Name} shows nothing, so it has no lines.");
                continue;
            }
            BoundingBox box = content.Window ?? content.Pieces.Select(p => p.Geometry.GetBoundingBox(true)).Aggregate(BoundingBox.Unset, BoundingBox.Union);
            Transform move = Transform.Translation(next - box.Min.X, -box.Min.Y, 0);
            foreach (DwgPiece piece in content.Pieces)
            {
                piece.Geometry.Transform(move);
                table.Add(piece);
            }
            if (content.Window is { } window)
            {
                table.Add(Frame(next, 0, next + window.Max.X - window.Min.X, window.Max.Y - window.Min.Y), name + " edge");
            }
            next += box.Max.X - box.Min.X + gap;
        }
        return file;
    }

    private static Curve Frame(double x1, double y1, double x2, double y2) => new PolylineCurve(
        [new Point3d(x1, y1, 0), new Point3d(x2, y1, 0), new Point3d(x2, y2, 0), new Point3d(x1, y2, 0), new Point3d(x1, y1, 0)]);

    /// <summary>The drawing on the sheet itself, which is in the paper space of the page.</summary>
    private static IEnumerable<RhinoObject> SheetObjects(RhinoDoc source, RhinoPageView page)
    {
        Guid viewport = page.MainViewport.Id;
        foreach (RhinoObject item in source.Objects.GetObjectList(new ObjectEnumeratorSettings { NormalObjects = true, LockedObjects = true }))
        {
            if (item is not DetailViewObject && item.Attributes.Space == ActiveSpace.PageSpace && item.Attributes.ViewportId == viewport && item.Geometry is not null)
            {
                yield return item;
            }
        }
    }
}
