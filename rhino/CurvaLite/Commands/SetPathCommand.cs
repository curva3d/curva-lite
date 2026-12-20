using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Gives a wall, curtain wall, beam or railing the shape and place of another curve. The curve stays.</summary>
public abstract class SetPathCommand : Command
{
    private protected abstract ObjectKind Kind { get; }

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        Guid[] picked = ToolPicking.Objects(doc, $"Select a {Kind.Words().ToLowerInvariant()}", k => k == Kind);
        if (picked.Length != 1 || Models.Find(doc) is not { } model)
        {
            if (picked.Length > 1)
            {
                RhinoApp.WriteLine("Select one object at a time: each gets its own path.");
            }
            return Result.Cancel;
        }
        using GetObject get = new() { GeometryFilter = ObjectType.Curve, SubObjectSelect = false };
        get.SetCommandPrompt("Select the curve that is the new path");
        get.EnablePreSelect(false, true);
        if (get.Get() != GetResult.Object || get.Object(0).Curve() is not { } curve)
        {
            return Result.Cancel;
        }
        double[][]? path = ToolPicking.PathFrom(curve, Kind, doc, model.Units, out string? why);
        if (path is null)
        {
            RhinoApp.WriteLine(why);
            return Result.Failure;
        }
        model.Edit(ToolEdits.SetPath(picked[0], path));
        doc.Views.Redraw();
        return Result.Success;
    });
}

/// <summary>Gives a wall another path.</summary>
[System.Runtime.InteropServices.Guid("1c46b0a5-7a88-4ddc-bdff-1044042225f3")]
public sealed class WallSetPathCommand : SetPathCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "WallSetPath";

    private protected override ObjectKind Kind => ObjectKind.Wall;
}

/// <summary>Gives a curtain wall another path.</summary>
[System.Runtime.InteropServices.Guid("2cae8987-4635-42ae-bbe9-209c9fb5c2f6")]
public sealed class CurtainWallSetPathCommand : SetPathCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "CurtainWallSetPath";

    private protected override ObjectKind Kind => ObjectKind.CurtainWall;
}

/// <summary>Gives a beam another path.</summary>
[System.Runtime.InteropServices.Guid("db574fc2-95c8-4c8a-b06f-19744c17a9d2")]
public sealed class BeamSetPathCommand : SetPathCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "BeamSetPath";

    private protected override ObjectKind Kind => ObjectKind.Beam;
}

/// <summary>Gives a railing another path.</summary>
[System.Runtime.InteropServices.Guid("d180b6dc-4256-4707-bc69-b7a200efb757")]
public sealed class RailingSetPathCommand : SetPathCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "RailingSetPath";

    private protected override ObjectKind Kind => ObjectKind.Railing;
}
