using CurvaLite.Commands;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace CurvaLite.Selection;

/// <summary>
/// `SelWalls` and its options. `All` selects every wall. The other options take the walls picked first, and the
/// selected ones when there are some, and select what joins them or what is in them.
/// </summary>
internal static class WallSelection
{
    /// <summary>How close two wall ends must be to count as joined, in metres: one millimetre, or the file's own tolerance when that is larger.</summary>
    private const double JoinMetres = 0.001;

    public static Result Run(RhinoDoc doc, RunMode mode)
    {
        string[] options = ["All", "ConnectedWalls", "ContainedDoors", "ContainedWindows"];
        using GetOption get = new();
        get.SetCommandPrompt("Select walls, or choose an option");
        int[] indexes = [.. options.Select(option => get.AddOption(option))];
        get.AcceptNothing(true);
        GetResult result = get.Get();
        if (result == GetResult.Cancel)
        {
            return Result.Cancel;
        }
        string chosen = result == GetResult.Option ? options[Array.IndexOf(indexes, get.OptionIndex())] : options[0];
        if (chosen == "All")
        {
            return Selecting.OfKind(doc, SelectionKind.Wall);
        }
        Guid[] picked = PickedWalls(doc);
        if (picked.Length == 0)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        IEnumerable<RhinoObject> candidates = Selecting.Candidates(doc);
        IEnumerable<RhinoObject> found = chosen switch
        {
            "ConnectedWalls" => candidates.Where(item => SelectionKind.Wall.Is(model, item) && Joins(doc, model, item.Id, picked)),
            "ContainedDoors" => candidates.Where(item => SelectionKind.Door.Is(model, item) && InPicked(model, item.Id, picked)),
            _ => candidates.Where(item => SelectionKind.Window.Is(model, item) && InPicked(model, item.Id, picked)),
        };
        return Selecting.Select(doc, found, chosen switch
        {
            "ConnectedWalls" => "wall",
            "ContainedDoors" => "door",
            _ => "window",
        }, chosen switch
        {
            "ConnectedWalls" => "walls",
            "ContainedDoors" => "doors",
            _ => "windows",
        });
    }

    /// <summary>The walls selected already, or the ones the user picks now.</summary>
    private static Guid[] PickedWalls(RhinoDoc doc)
    {
        DocumentModel model = Models.For(doc);
        Guid[] selected = [.. doc.Objects.GetSelectedObjects(false, false).Where(item => SelectionKind.Wall.Is(model, item)).Select(item => item.Id)];
        return selected.Length > 0 ? selected : ObjectPicking.Several(doc, ObjectKind.Wall);
    }

    /// <summary>Whether a wall has an end on the same point as an end of a picked wall, or is one of them.</summary>
    private static bool Joins(RhinoDoc doc, DocumentModel model, Guid id, Guid[] picked)
    {
        double tolerance = Math.Max(JoinMetres, doc.ModelAbsoluteTolerance * RhinoMath.UnitScale(doc.ModelUnitSystem, UnitSystem.Meters));
        if (picked.Contains(id))
        {
            return true;
        }
        if (model.Get(id)?.WallHandles is not { } ends)
        {
            return false;
        }
        return picked.Any(other => model.Get(other)?.WallHandles is { } them
            && new[] { ends.Start, ends.End }.Any(end => new[] { them.Start, them.End }.Any(at => Near(end, at, tolerance))));
    }

    private static bool Near(double[] a, double[] b, double tolerance) =>
        Math.Abs(a[0] - b[0]) <= tolerance && Math.Abs(a[1] - b[1]) <= tolerance && Math.Abs(a[2] - b[2]) <= tolerance;

    /// <summary>Whether an opening is in one of the picked walls.</summary>
    private static bool InPicked(DocumentModel model, Guid id, Guid[] picked) =>
        model.Get(id)?.Record.Host() is { } host && picked.Contains(host);
}
