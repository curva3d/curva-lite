using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Joins two walls, curtain walls, beams or railings at a corner. With a radius of 0 they meet in a sharp corner.</summary>
[System.Runtime.InteropServices.Guid("4cd721b0-aef6-4d12-ab25-db1fd5f4ffd7")]
public sealed class FilletObjectsCommand : Command
{
    // The options keep their values for the next time, as Rhino's own do.
    private static OptionDouble radius = new(1, 0, double.MaxValue);
    private static OptionToggle join = new(false, "No", "Yes");
    private static OptionToggle trim = new(true, "No", "Yes");
    private static int extendArcsBy;

    /// <inheritdoc/>
    public override string EnglishName => "FilletObjects";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (Models.Find(doc) is not { } model)
        {
            return Result.Cancel;
        }
        if (Pick(doc, "Select the first object near the end to join", null, null) is not { } first
            || Pick(doc, "Select the second object near its end", first.Id, model.Get(first.Id)?.Kind) is not { } second)
        {
            return Result.Cancel;
        }
        (double[] nearFirst, double[] nearSecond) = Ends(model, first, second);
        model.Edit(ToolEdits.Fillet(first.Id, second.Id, nearFirst, nearSecond, radius.CurrentValue / model.Units.Scale, join.CurrentValue, trim.CurrentValue));
        doc.Views.Redraw();
        return Result.Success;
    });

    private static (Guid Id, Point3d? Click)? Pick(RhinoDoc doc, string prompt, Guid? not, ObjectKind? kind)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt(prompt);
        get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item) is { } r && ToolPicking.HasPath(r.Kind)
            && item.Id != not && (kind is null || r.Kind == kind));
        while (true)
        {
            get.ClearCommandOptions();
            get.AddOptionDouble("Radius", ref radius);
            get.AddOptionToggle("Join", ref join);
            get.AddOptionToggle("Trim", ref trim);
            int arcs = get.AddOptionList("ExtendArcsBy", ["Arc", "Line"], extendArcsBy);
            GetResult result = get.Get();
            if (result == GetResult.Option)
            {
                if (get.OptionIndex() == arcs)
                {
                    extendArcsBy = get.Option()!.CurrentListOptionIndex;
                }
                continue;
            }
            if (result != GetResult.Object)
            {
                return null;
            }
            ObjRef picked = get.Object(0);
            doc.Objects.Select(picked.ObjectId, false);
            Point3d click = picked.SelectionPoint();
            return (picked.ObjectId, click.IsValid ? click : null);
        }
    }

    /// <summary>The place near the end of each that is joined, in metres: where it was clicked, or the pair of ends that are nearest.</summary>
    private static (double[], double[]) Ends(DocumentModel model, (Guid Id, Point3d? Click) first, (Guid Id, Point3d? Click) second)
    {
        Units units = model.Units;
        Curve[] paths = [ToolPicking.PathOf(model, first.Id)!, ToolPicking.PathOf(model, second.Id)!];
        Point3d[][] ends = [.. paths.Select(p => new[] { p.PointAtStart, p.PointAtEnd })];
        (Point3d, Point3d) near = ends[0].SelectMany(a => ends[1].Select(b => (A: a, B: b))).MinBy(p => p.A.DistanceTo(p.B));
        Point3d a = first.Click is { } c1 ? c1 : near.Item1, b = second.Click is { } c2 ? c2 : near.Item2;
        return (units.Metres(a), units.Metres(b));
    }
}
