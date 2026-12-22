using CurvaLite.Core;
using CurvaLite.Model;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Puts the curve of an own profile back in the model, so that it can be edited and made a profile again. The corner at the lower left
/// of the profile goes on the point that the user picks, and the curve lies in the construction plane.
/// </summary>
[System.Runtime.InteropServices.Guid("5b8e2d14-7c3a-4f60-a9d1-2e6c0f84b7a3")]
public sealed class ProfileExtractCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ProfileExtract";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() => Run(doc));

    private static Result Run(RhinoDoc doc)
    {
        OwnProfile[] all = [.. Models.For(doc).StylesOf(ObjectKind.OwnProfile).Styles.OfType<OwnProfile>()];
        if (all.Length == 0)
        {
            RhinoApp.WriteLine("There are no own profiles. Make one with ProfileFromCurve.");
            return Result.Cancel;
        }
        using GetString ask = new();
        ask.SetCommandPrompt("Name of the profile");
        ask.SetDefaultString(all[0].Name);
        ask.AcceptNothing(true);
        GetResult got = ask.Get();
        string name = got == GetResult.Nothing ? all[0].Name : got == GetResult.String ? ask.StringResult().Trim() : "";
        if (all.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } profile)
        {
            RhinoApp.WriteLine("No profile has that name.");
            return Result.Cancel;
        }
        using GetPoint at = new();
        at.SetCommandPrompt("Place of the lower left corner of the curve");
        if (at.Get() != GetResult.Point)
        {
            return Result.Cancel;
        }
        doc.Objects.AddCurve(Curve(profile, doc, at.Point(), doc.Views.ActiveView?.ActiveViewport.ConstructionPlane() ?? Plane.WorldXY));
        doc.Views.Redraw();
        return Result.Success;
    }

    /// <summary>The closed outline of the profile, with its lower left corner on the point, in the plane.</summary>
    internal static PolylineCurve Curve(OwnProfile profile, RhinoDoc doc, Point3d at, Plane plane)
    {
        Units units = Units.Of(doc);
        double x = profile.Outer.Min(c => c[0]), y = profile.Outer.Min(c => c[1]);
        List<Point3d> corners = [.. profile.Outer.Select(c => at + (plane.XAxis * (c[0] - x) * units.Scale) + (plane.YAxis * (c[1] - y) * units.Scale))];
        corners.Add(corners[0]);
        return new PolylineCurve(corners);
    }
}
