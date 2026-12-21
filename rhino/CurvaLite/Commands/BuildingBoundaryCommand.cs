using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.Geometry;

namespace CurvaLite.Commands;

/// <summary>
/// Sets the outline of a building, which views use to show one building and nothing around it. Two corners make a rectangle,
/// a closed curve with straight sides makes any outline with three to eight convex corners, and None takes it away.
/// Extract draws it in the model as a curve.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7d11")]
public sealed class BuildingBoundaryCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "BuildingBoundary";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        Guid? building = LevelActions.PendingBuilding;
        LevelActions.PendingBuilding = null;
        Result result = Result.Failure;
        bool isDone = Guard.Run(() => result = Run(doc, building ?? AskBuilding(doc)));
        return isDone ? result : Result.Failure;
    }

    private static Guid AskBuilding(RhinoDoc doc)
    {
        FileLevels levels = LevelStore.Of(doc);
        if (levels.List.Buildings.Length == 0)
        {
            throw new CoreException("There is no building.");
        }
        if (levels.List.Buildings.Length == 1)
        {
            return levels.List.Buildings[0].Id;
        }
        string text = levels.List.Buildings[0].Name;
        if (RhinoGet.GetString("Building", false, ref text) != Result.Success)
        {
            throw new CoreException("Nothing was chosen.");
        }
        return LevelActions.Named(doc, text) is { Level: null } found ? found.Building.Id : throw new CoreException($"â€œ{text}â€ is not a building.");
    }

    private static Result Run(RhinoDoc doc, Guid building)
    {
        GetOption go = new();
        go.SetCommandPrompt("Boundary of the building");
        go.AddOption("Rectangle");
        go.AddOption("FromCurve");
        go.AddOption("None");
        go.AddOption("Extract");
        if (go.Get() != GetResult.Option)
        {
            return Result.Cancel;
        }
        switch (go.Option().EnglishName)
        {
            case "Rectangle":
                return Rectangle(doc, building);
            case "FromCurve":
                GetObject pick = new() { GeometryFilter = ObjectType.Curve };
                pick.SetCommandPrompt("Closed curve with straight sides");
                if (pick.Get() != GetResult.Object)
                {
                    return Result.Cancel;
                }
                LevelActions.SetFromCurve(doc, building, pick.Object(0).Curve()!);
                return Result.Success;
            case "None":
                LevelActions.SetBoundary(doc, building, null);
                return Result.Success;
            default:
                if (LevelActions.ExtractBoundary(doc, building) is null)
                {
                    RhinoApp.WriteLine("This building has no boundary.");
                    return Result.Failure;
                }
                doc.Views.Redraw();
                return Result.Success;
        }
    }

    private static Result Rectangle(RhinoDoc doc, Guid building)
    {
        if (RhinoGet.GetPoint("First corner", false, out Point3d a) != Result.Success)
        {
            return Result.Cancel;
        }
        GetPoint second = new();
        second.SetCommandPrompt("Opposite corner");
        second.SetBasePoint(a, true);
        if (second.Get() != GetResult.Point)
        {
            return Result.Cancel;
        }
        LevelActions.SetRectangle(doc, building, a, second.Point());
        return Result.Success;
    }
}
