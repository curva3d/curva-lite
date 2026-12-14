using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.UI;
using NUnit.Framework;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with columns and beams.</summary>
public abstract class MembersTest : SlabsTest
{
    protected const string ColumnStyle = "Concrete 300 x 300 mm", BeamStyle = "Concrete 250 x 500 mm";

    /// <summary>A column at a point, not turned.</summary>
    private protected Guid Column(double x, double y, string options = "") =>
        Make($"_-Column {options} {Text(x)},{Text(y)} _Enter _Enter", ObjectKind.Column);

    /// <summary>A beam between two points, each written as x,y,z.</summary>
    private protected Guid Beam(string from, string to, string options = "") =>
        Make($"_-Beam {options} {from} {to} _Enter", ObjectKind.Beam);

    private protected static void Change(Guid member, string key, JsonNode? value) =>
        Edit(Edits.Change(Record(member).Kind, [member], key, value));

    /// <summary>Use the window with the styles as the command does, without showing it.</summary>
    private protected static void InWindow(ObjectKind kind, Action<ProfilesDialog, StyleDraft> use) =>
        InWindow(kind, draft => new ProfilesDialog(Doc, draft), use);

    private protected static void InWindow<T>(ObjectKind kind, Func<StyleDraft, T> make, Action<T, StyleDraft> use)
        where T : StylesWindow => OnRhino.Do(() =>
    {
        StyleDraft draft;
        using (PreviewConduit preview = new(Doc))
        {
            draft = new StyleDraft(Models.For(Doc), preview, kind);
            using T dialog = make(draft);
            use(dialog, draft);
        }
        if (draft.Edits.Count > 0)
        {
            Models.For(Doc).EditAsAction("Styles", [.. draft.Edits]);
        }
    });

    private protected static string[] StyleNames(ObjectKind kind) =>
        OnRhino.Get(() => StyleStore.AllOf(Doc, kind).Select(s => s.Name).ToArray());

    /// <summary>Rhino moves ordinary points with the same command, and every corner must be where those are.</summary>
    private protected void AssertMovesLikePoints(string command, Guid[] all)
    {
        double[] volumes = [.. all.Select(Volume)];
        Point3d[] corners = OnRhino.Get(() => all.SelectMany(Corners3d).ToArray());
        Select(all);
        OneAction(() => Type(command));
        Assert.That(all.Select(Volume), Is.EqualTo(volumes).Within(1e-6));
        Point3d[] now = OnRhino.Get(() => all.SelectMany(Corners3d).ToArray());
        Guid[] plain = OnRhino.Get(() => corners.Select(c => Doc.Objects.AddPoint(c)).ToArray());
        Select(plain);
        Type(command);
        Point3d[] expected = OnRhino.Get(() => plain.Select(p => ((Rhino.Geometry.Point)Doc.Objects.FindId(p).Geometry).Location).ToArray());
        Assert.That(now, Has.Length.EqualTo(expected.Length));
        Assert.That(expected.Select(e => now.Min(n => n.DistanceTo(e))), Is.All.LessThan(1e-6));
    }

    /// <summary>Only of the parts with flat sides. A round one has its corners at its seam, which can be anywhere around it.</summary>
    private static Point3d[] Corners3d(Guid id)
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(id);
        IEnumerable<Brep> solids = block.InstanceDefinition.GetObjects().Select(p => (Brep)p.Geometry).Where(b => b.Faces.All(f => f.IsPlanar()));
        return [.. solids.SelectMany(s => s.Vertices).Select(v => block.InstanceXform * v.Location)];
    }
}
