using CurvaLite.Core;
using CurvaLite.Model;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Makes an own profile from a flat closed curve: columns and beams can take it as their profile. The profile keeps the size
/// that it was drawn at. A name that is taken asks whether to replace it.
/// </summary>
[System.Runtime.InteropServices.Guid("c7a35b41-0d6f-4e2b-9b88-3a1f6e0d5c21")]
public sealed class ProfileFromCurveCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "ProfileFromCurve";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() => Run(doc));

    private static Result Run(RhinoDoc doc)
    {
        using GetObject pick = new();
        pick.SetCommandPrompt("Select a flat closed curve for the profile");
        pick.GeometryFilter = ObjectType.Curve;
        pick.SubObjectSelect = false;
        pick.EnablePreSelect(true, true);
        if (pick.Get() != GetResult.Object)
        {
            return Result.Cancel;
        }
        using GetString ask = new();
        ask.SetCommandPrompt("Name of the profile");
        if (ask.Get() != GetResult.String || ask.StringResult().Trim() is not { Length: > 0 } name)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        bool exists = model.StylesOf(ObjectKind.OwnProfile).Styles.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (exists && !Replace(name))
        {
            return Result.Cancel;
        }
        (OwnProfile? profile, string? problem) = OwnProfiles.FromCurve(doc, pick.Object(0).Curve()!, name);
        if (profile is null)
        {
            RhinoApp.WriteLine(problem);
            return Result.Failure;
        }
        model.EditAsAction("Own profile", exists ? Edits.ChangeStyle(model.StylesOf(ObjectKind.OwnProfile).Styles.First(
            s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Name, profile, ObjectKind.OwnProfile) : Edits.AddStyle(profile, ObjectKind.OwnProfile));
        (double width, double depth) = profile.Size();
        RhinoApp.WriteLine($"The profile \"{name}\" is made. Column and beam styles can take it. Door and window frames and railing parts cannot: " +
            "OPO only draws its own kinds of profile for them.");
        return Result.Success;
    }

    /// <summary>Whether the name that is taken is to be replaced. A script says yes by typing Yes.</summary>
    private static bool Replace(string name)
    {
        using GetOption get = new();
        get.SetCommandPrompt($"A profile named \"{name}\" is there. Replace it");
        int yes = get.AddOption("Yes"), no = get.AddOption("No");
        get.AcceptNothing(false);
        return get.Get() == GetResult.Option && get.OptionIndex() == yes && yes != no;
    }
}
