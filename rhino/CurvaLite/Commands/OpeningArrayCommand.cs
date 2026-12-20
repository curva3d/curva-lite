using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Copies doors, windows or openings of one wall in rows and columns: some along the wall, some above each other. The first
/// number counts the ones that are there, so three along and two above makes five copies. The copies are made as Rhino's Copy
/// makes them, so each goes into the wall on its own and the whole array is one undo step.
/// </summary>
[System.Runtime.InteropServices.Guid("c7a35b41-0d6f-4e2b-9b88-3a1f6e0d5c23")]
public sealed class OpeningArrayCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "OpeningArray";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() => Run(doc));

    private static Result Run(RhinoDoc doc)
    {
        using GetObject pick = new();
        pick.SetCommandPrompt("Select the doors, windows or openings to copy");
        pick.GeometryFilter = ObjectType.InstanceReference;
        pick.SubObjectSelect = false;
        pick.EnablePreSelect(true, true);
        if (pick.GetMultiple(1, 0) != GetResult.Object)
        {
            return Result.Cancel;
        }
        InstanceObject[] openings = [.. pick.Objects().Select(o => o.Object()).OfType<InstanceObject>().Where(IsOpening)];
        if (openings.Length == 0)
        {
            RhinoApp.WriteLine("Only doors, windows and openings can be copied in an array.");
            return Result.Failure;
        }
        if (openings.Select(o => ObjectRecord.Read(o)?.Host()).Distinct().Count() > 1 || ObjectRecord.Read(openings[0])?.Host() is null)
        {
            RhinoApp.WriteLine("The openings of an array must all be in the same wall.");
            return Result.Failure;
        }
        if (Count(doc, "Number of openings along the wall, with the first") is not { } along
            || Count(doc, "Number of openings above each other, with the first") is not { } above)
        {
            return Result.Cancel;
        }
        Vector3d alongStep = Vector3d.Zero, aboveStep = Vector3d.Zero;
        if (along > 1)
        {
            if (Step("along the wall", false) is not { } horizontal)
            {
                return Result.Cancel;
            }
            alongStep = horizontal;
        }
        if (above > 1)
        {
            if (Step("above each other", true) is not { } vertical)
            {
                return Result.Cancel;
            }
            aboveStep = vertical;
        }
        return Copy(doc, openings, along, above, alongStep, aboveStep);
    }

    private static bool IsOpening(InstanceObject item) => ObjectRecord.Read(item)?.Kind is ObjectKind.Door or ObjectKind.Opening or ObjectKind.Window;

    private static int? Count(RhinoDoc doc, string prompt)
    {
        using GetInteger get = new();
        get.SetCommandPrompt(prompt);
        get.SetLowerLimit(1, false);
        get.SetDefaultInteger(1);
        return get.Get() == GetResult.Number ? get.Number() : null;
    }

    /// <summary>The distance between two copies: a base point and a point or a typed distance from it.</summary>
    private static Vector3d? Step(string where, bool isUp)
    {
        using GetPoint start = new();
        start.SetCommandPrompt($"Base point of the copies {where}");
        if (start.Get() != GetResult.Point)
        {
            return null;
        }
        using GetPoint end = new();
        end.SetCommandPrompt($"Distance between the copies {where}");
        end.SetBasePoint(start.Point(), true);
        end.DrawLineFromPoint(start.Point(), true);
        if (end.Get() != GetResult.Point)
        {
            return null;
        }
        Vector3d step = end.Point() - start.Point();
        return isUp ? new Vector3d(0, 0, step.Z) : new Vector3d(step.X, step.Y, 0);
    }

    private static Result Copy(RhinoDoc doc, InstanceObject[] openings, int along, int above, Vector3d alongStep, Vector3d aboveStep)
    {
        for (int row = 0; row < above; row++)
        {
            for (int column = 0; column < along; column++)
            {
                if (row == 0 && column == 0)
                {
                    continue;
                }
                Transform move = Transform.Translation((alongStep * column) + (aboveStep * row));
                foreach (InstanceObject opening in openings)
                {
                    doc.Objects.Transform(opening, move, false);
                }
            }
        }
        doc.Views.Redraw();
        return Result.Success;
    }
}
