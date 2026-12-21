using CurvaLite.Core;
using CurvaLite.Model;
using Rhino;
using Rhino.DocObjects;

namespace CurvaLite.UI;

/// <summary>
/// The window with the own profiles. It renames them, deletes one that no column or beam style uses, and gives one the curve that is
/// selected in the model.
/// </summary>
internal sealed class OwnProfilesDialog : ValuesWindow<OwnProfile>
{
    private readonly RhinoDoc doc;

    public OwnProfilesDialog(RhinoDoc doc, StyleDraft draft)
        : base(doc, draft)
    {
        this.doc = doc;
        Fill(Table(), new Eto.Forms.TableRow(ButtonRow.Of(ButtonRow.Button("Take the selected curve", TakeCurve, "Gives the profile the flat closed curve that is selected"))));
    }

    /// <inheritdoc/>
    protected override void ShowParts()
    {
        base.ShowParts();
        if (Chosen is { } profile)
        {
            (double width, double depth) = profile.Size();
            Say($"{profile.Outer.Length} corners, {SettingField.ShowExactly(width, doc)} x {SettingField.ShowExactly(depth, doc)}.");
        }
    }

    /// <summary>Give the chosen profile the selected curve, as the command does, for tests too.</summary>
    internal void TakeCurve()
    {
        if (Chosen is not { } old)
        {
            return;
        }
        RhinoObject[] selected = [.. doc.Objects.GetSelectedObjects(false, false)];
        if (selected is not [{ Geometry: Rhino.Geometry.Curve curve }])
        {
            Say("Select one flat closed curve first.");
            return;
        }
        (OwnProfile? profile, string? problem) = OwnProfiles.FromCurve(doc, curve, old.Name);
        if (profile is null)
        {
            Say(problem ?? "");
            return;
        }
        TryChange(old, profile with { Attributes = old.Attributes });
        ShowStyle();
    }

    /// <inheritdoc/>
    protected override IStyle? Blank() => Rectangle(Draft.FreeName("New profile"));

    /// <inheritdoc/>
    protected override IStyle Started(IStyle copy) => Rectangle(copy.Name);

    /// <summary>A new profile starts as a rectangle of 300 x 300 mm.</summary>
    private static OwnProfile Rectangle(string name) => new(name, [[0, 0], [0.3, 0], [0.3, 0.3], [0, 0.3]]);
}
