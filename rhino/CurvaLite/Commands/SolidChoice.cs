using System.Drawing;
using CurvaLite.Core;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Choosing among the solids of an object on the drawing: they are shown where they are, the one near the cursor lights up, and a
/// click takes it. For scripts the options say <c>All</c> or a number.
/// </summary>
internal static class SolidChoice
{
    /// <summary>How far from a solid on the screen a click still takes it, in pixels.</summary>
    private const double Near = 25;

    /// <summary>The solids that the user chose, or null when the user stopped.</summary>
    /// <param name="all">The solids in the order that they were attached.</param>
    public static Guid[]? Pick(DocumentModel model, Tracked host, CarriedSolid[] all)
    {
        Transform place = model.Units.Place(host.Frame);
        (Guid Id, Mesh[] Meshes)[] shown = [.. all.Select(s => (s.Id, Meshes: Meshes(s, model, place, host.Record.Id)))];
        for (int i = 0; i < all.Length; i++)
        {
            RhinoApp.WriteLine($"{i + 1}: {(all[i].Way == CarriedSolids.Add ? "added" : "subtracted")}, {all[i].Volume:0.###} m³");
        }
        using Highlight highlight = new(shown) { Enabled = true };
        using GetPoint get = new();
        get.SetCommandPrompt("Click a solid to extract, or choose");
        get.AcceptNothing(true);
        get.PermitObjectSnap(false);
        int allOption = get.AddOption("All");
        OptionInteger number = new(1, 1, all.Length);
        int numberOption = get.AddOptionInteger("Number", ref number);
        get.DynamicDraw += (_, e) => highlight.Hot = Nearest(shown, e.Viewport, e.Viewport.WorldToClient(e.CurrentPoint));
        while (true)
        {
            switch (get.Get())
            {
                case GetResult.Nothing:
                    return [.. all.Select(a => a.Id)];
                case GetResult.Option when get.OptionIndex() == allOption:
                    return [.. all.Select(a => a.Id)];
                case GetResult.Option when get.OptionIndex() == numberOption:
                    return [all[number.CurrentValue - 1].Id];
                case GetResult.Point:
                    Guid? hit = Nearest(shown, get.View().ActiveViewport, get.View().ActiveViewport.WorldToClient(get.Point()));
                    if (hit is { } chosen)
                    {
                        return [chosen];
                    }
                    RhinoApp.WriteLine("No solid is near. Click closer to one.");
                    break;
                default:
                    return null;
            }
        }
    }

    private static Mesh[] Meshes(CarriedSolid solid, DocumentModel model, Transform place, Guid host) =>
    [
        .. SolidBlob.Decode(solid.Solid, model.UnitsOf(host)).SelectMany(b =>
        {
            b.Transform(place);
            return Mesh.CreateFromBrep(b, MeshingParameters.FastRenderMesh) ?? [];
        }),
    ];

    /// <summary>The solid that the cursor is over, or the nearest within a few pixels.</summary>
    internal static Guid? Nearest((Guid Id, Mesh[] Meshes)[] solids, RhinoViewport viewport, Point2d cursor)
    {
        viewport.GetFrustumLine(cursor.X, cursor.Y, out Line ray);
        Guid? best = null;
        double distance = Near;
        foreach ((Guid id, Mesh[] meshes) in solids)
        {
            double own = meshes.Any(m => Rhino.Geometry.Intersect.Intersection.MeshLine(m, ray, out _) is { Length: > 0 })
                ? 0
                : meshes.SelectMany(m => m.Vertices.ToPoint3dArray()).Select(v => viewport.WorldToClient(v).DistanceTo(cursor))
                    .DefaultIfEmpty(double.MaxValue).Min();
            if (own < distance)
            {
                (best, distance) = (id, own);
            }
        }
        return best;
    }

    /// <summary>Draws the solids over the drawing, the chosen one in another colour.</summary>
    private sealed class Highlight((Guid Id, Mesh[] Meshes)[] solids) : DisplayConduit, IDisposable
    {
        public Guid? Hot { get; set; }

        /// <inheritdoc/>
        protected override void DrawOverlay(DrawEventArgs e)
        {
            foreach ((Guid id, Mesh[] meshes) in solids)
            {
                Color colour = id == Hot ? Color.OrangeRed : Color.DeepSkyBlue;
                using DisplayMaterial material = new(colour, 0.6);
                foreach (Mesh mesh in meshes)
                {
                    e.Display.DrawMeshShaded(mesh, material);
                    e.Display.DrawMeshWires(mesh, colour);
                }
            }
        }

        public void Dispose() => Enabled = false;
    }
}
