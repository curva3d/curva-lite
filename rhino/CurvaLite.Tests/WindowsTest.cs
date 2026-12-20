using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.UI;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Tests;

/// <summary>A test with windows.</summary>
public abstract class WindowsTest : PicturesTest
{
    protected const string OneLeaf = "One leaf", TwoLeaves = "Two leaves", FixedPane = "Fixed pane";

    /// <summary>The hole of a window in a wall of 300 mm, at the size of its style.</summary>
    protected const double WindowOpening = 1.2 * 1.35 * 0.3;

    /// <summary>The four ways one leaf opens: +1 is the side of a higher y, or the hinges at a higher x.</summary>
    private protected static readonly (string OpensTo, string Hinge, int Out, int Along)[] Ways =
        [("left", "start", 1, -1), ("left", "end", 1, 1), ("right", "start", -1, -1), ("right", "end", -1, 1)];

    /// <summary>A window at a point near a wall, opening towards a higher y unless told otherwise.</summary>
    private protected Guid Window(double x, double y, string options = "", int side = 1) => Make(
        $"_-Window _Style=One_leaf {WindowSize} _FirstLeaf=_Start _Elevation=0.9 _Alignment=_Centre {options} {Text(x)},{Text(y)} {Text(x)},{Text(y + side)} _Enter",
        ObjectKind.Window);

    private protected static void ChangeWindow(Guid window, string key, JsonNode? value) =>
        Edit(Edits.Change(ObjectKind.Window, [window], key, value));

    private protected static WindowStyle Starting(string name) =>
        OnRhino.Get(() => (WindowStyle)StyleStore.AllOf(Doc, ObjectKind.Window).Single(s => s.Name == name));

    private protected static void InWindow(Action<WindowsDialog, StyleDraft> use) =>
        InWindow(ObjectKind.Window, draft => new WindowsDialog(Doc, draft), use);

    /// <summary>The boxes of the parts with a name, as they stand in the model.</summary>
    private protected static BoundingBox[] PartsOf(Guid window, string name) => OnRhino.Get(() =>
    {
        InstanceObject block = (InstanceObject)Doc.Objects.FindId(window);
        return block.InstanceDefinition.GetObjects().Where(p => p.Attributes.Name == name)
            .Select(p => p.Geometry.GetBoundingBox(block.InstanceXform)).ToArray();
    });

    private protected static BoundingBox Frame(Guid window) => PartsOf(window, "Frame").Aggregate(BoundingBox.Empty, BoundingBox.Union);

    /// <summary>The joint that OPO leaves around the frame.</summary>
    protected const double Joint = 0.01;

    /// <summary>Check which hole the frame is in. The sills are outside it.</summary>
    private protected static void AssertFrame(Guid window, double x1, double x2, double z1, double z2)
    {
        BoundingBox box = Frame(window);
        NUnit.Framework.Assert.That(new[] { box.Min.X - Joint, box.Max.X + Joint, box.Min.Z - Joint, box.Max.Z + Joint },
            NUnit.Framework.Is.EqualTo(new[] { x1, x2, z1, z2 }).Within(1e-6));
    }
}
