using System.Text.Json.Nodes;
using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>
/// Makes drawings of doors and windows seen from the front, one for those that are the same, side by side along a line.
/// Doors and windows without a tag get one, and a tag object shows it in plan, so that drawings and plans match.
/// It is not finished, so Rhino does not offer its name while typing, and it has no button.
/// </summary>
[System.Runtime.InteropServices.Guid("6b7a3f0d-5c1f-4f43-a0a5-0c3f6f2f7a5a")]
[CommandStyle(Style.Hidden)]
public sealed class OpeningElevationCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "OpeningElevation";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode) => DrawingPrompts.Guarded(() =>
    {
        if (Choose(doc) is not { } chosen)
        {
            return Result.Cancel;
        }
        DocumentModel model = Models.For(doc);
        OpeningGroups groups = model.Core.OpeningGroups(chosen);
        if (groups.Groups.Length == 0)
        {
            RhinoApp.WriteLine("There is no door or window in the selection.");
            return Result.Nothing;
        }
        // Made once for the preview: references that are new are still empty there.
        if (Make(doc, groups) is not { } first || AskLine(doc, groups, first) is not { } line)
        {
            return Result.Cancel;
        }
        doc.Objects.UnselectAll();
        Tag(model, groups);
        if (Make(doc, groups) is not { } made)
        {
            return Result.Cancel;
        }
        int layer = HomeLayers.Named(doc, HomeLayers.Documentation);
        foreach ((OpeningGroup group, MadeDrawing drawing) in groups.Groups.Zip(made))
        {
            DrawingBlocks.Add(doc, drawing.Record, drawing.Parts, Place(line, group, model.Units.Scale), layer);
        }
        doc.Views.Redraw();
        RhinoApp.WriteLine(made.Length == 1 ? "1 opening elevation." : $"{made.Length} opening elevations.");
        return Result.Success;
    });

    private static Guid[]? Choose(RhinoDoc doc)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt("Select doors and windows");
        get.SetCustomGeometryFilter((item, _, _) => ObjectRecord.Read(item) is { Kind: ObjectKind.Door or ObjectKind.Window });
        get.EnablePreSelect(true, true);
        return get.GetMultiple(1, 0) == GetResult.Object ? [.. get.Objects().Select(o => o.ObjectId)] : null;
    }

    private static MadeDrawing[]? Make(RhinoDoc doc, OpeningGroups groups) =>
        DrawingMaker.Make(doc, [.. groups.Groups.Select(g => ((PlacedDrawing?)null, (JsonObject?)DrawingEdits.NewOpeningElevation(g.Openings)))]);

    /// <summary>Give those without a tag the reference of their drawing, and those that no tag shows a tag.</summary>
    private static void Tag(DocumentModel model, OpeningGroups groups)
    {
        LevelList levels = LevelStore.Of(model.Doc).List;
        JsonObject[] edits =
        [
            .. groups.Groups.Where(g => g.Untagged.Length > 0).Select(g => Edits.Change(ObjectKind.Door, g.Untagged, "tag", g.Reference)),
            .. groups.WithoutTag.Select(id => TagEdits.Add(Guid.NewGuid(), id, null, levels, new JsonObject())),
        ];
        if (edits.Length > 0)
        {
            HomeLayers.Using(ObjectKind.Tag, HomeLayers.Named(model.Doc, HomeLayers.Documentation), () => model.Edit(edits));
        }
    }

    /// <summary>The start of the line and the direction of its x axis, in the construction plane where it was given.</summary>
    private static Plane? AskLine(RhinoDoc doc, OpeningGroups groups, MadeDrawing[] made)
    {
        Line[][] lines = [.. made.Select(m => m.Parts.Select(p => p.Geometry).OfType<Curve>().SelectMany(DrawingPrompts.Lines).ToArray())];
        double scale = Units.Of(doc).Scale;
        Line[] Placed(Plane line) => [.. groups.Groups.Zip(lines).SelectMany(g =>
        {
            Transform place = Place(line, g.First, scale);
            return g.Second.Select(l => new Line(place * l.From, place * l.To));
        })];
        using PreviewConduit preview = new(doc);
        Plane? start = null;
        using (PreviewGetPoint get = new("Start of the line along which the drawings go", preview, null))
        {
            get.Moved += (viewport, to) => preview.Show(Placed(Along(viewport, to)));
            if (get.Get() != GetResult.Point || (get.View() ?? doc.Views.ActiveView)?.ActiveViewport is not { } view)
            {
                return null;
            }
            start = Along(view, get.Point());
        }
        Plane from = start.Value;
        using PreviewGetPoint end = new("End of the line", preview, null);
        end.SetBasePoint(from.Origin, true);
        end.DrawLineFromPoint(from.Origin, true);
        end.Moved += (_, to) => preview.Show(Placed(Toward(from, to)));
        return end.Get() == GetResult.Point ? Toward(from, end.Point()) : null;
    }

    /// <summary>A drawing lies flat on the construction plane where the line starts, also when the point was snapped to something above it.</summary>
    private static Plane Along(Rhino.Display.RhinoViewport view, Point3d at)
    {
        Plane plane = view.ConstructionPlane();
        plane.Origin = plane.ClosestPoint(at);
        return plane;
    }

    /// <summary>The same plane with its x axis along the line.</summary>
    private static Plane Toward(Plane from, Point3d to)
    {
        Vector3d along = to - from.Origin;
        along -= from.ZAxis * (along * from.ZAxis);
        if (!along.Unitize())
        {
            return from;
        }
        return new Plane(from.Origin, along, Vector3d.CrossProduct(from.ZAxis, along));
    }

    private static Transform Place(Plane line, OpeningGroup group, double scale)
    {
        Plane at = line;
        at.Origin = line.PointAt(group.At * scale, 0);
        return Transform.PlaneToPlane(Plane.WorldXY, at);
    }
}
