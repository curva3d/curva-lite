using System.Drawing;
using CurvaLite.Core;
using CurvaLite.Display;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Drawings;

/// <summary>What a part of a drawing is. It is the name of the part in the block.</summary>
internal enum PartKind
{
    /// <summary>The hatch of a space, behind everything else.</summary>
    SpaceHatch,
    SpaceOutline,

    /// <summary>The border of the label of a space.</summary>
    SpaceBorder,

    /// <summary>A letter of the label of a space.</summary>
    SpaceLabel,

    /// <summary>What is cut, behind the lines.</summary>
    Fill,

    /// <summary>A line of the hatch of what is cut.</summary>
    Hatch,

    /// <summary>The outline of what is cut.</summary>
    Cut,

    /// <summary>The visible edges of what lies further away.</summary>
    Beyond,

    /// <summary>Between the layers of a wall or slab.</summary>
    Layer,

    /// <summary>The open leaf and the swing of a door, and the cut line and the arrow of a stair.</summary>
    Symbol,

    /// <summary>The line of a beam above the cut of a plan.</summary>
    Above,

    /// <summary>The steps of a stair above the cut of a plan.</summary>
    StepsAbove,

    /// <summary>The outline of something else above the cut, such as a slab.</summary>
    OutlineAbove,

    /// <summary>A letter of the number of a step of a stair.</summary>
    Number,
    /// <summary>What is around the text of a tag.</summary>
    TagFrame,

    /// <summary>A letter of a tag.</summary>
    TagLabel,

    /// <summary>The line of a guide.</summary>
    GuideLine,

    /// <summary>What is around the label of a guide.</summary>
    GuideFrame,

    /// <summary>A letter of the label of a guide.</summary>
    GuideLabel,

    /// <summary>A line of a size in an opening elevation.</summary>
    Dimension,

    /// <summary>A letter of a size in an opening elevation.</summary>
    DimensionText,
    Boundary,

    /// <summary>A letter of the title.</summary>
    Title,
}

/// <summary>A part of a drawing, flat in the drawing's own plane.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Geometry">Its shape.</param>
/// <param name="Colour">A colour of its own, or null for the one that its kind has.</param>
/// <param name="Width">A print width of its own in millimetres, or null for the one that its kind has.</param>
internal sealed record DrawnPart(PartKind Kind, GeometryBase Geometry, Color? Colour = null, double? Width = null);

/// <summary>
/// Makes the lines and fills of a drawing. Everything is first placed as the drawing sees it: its plane is the XY plane
/// and it looks down, for a section too. It works on copies, so it can run while Rhino stays alive.
/// </summary>
internal sealed class Linework
{
    /// <summary>A solid, with how it looks where it is cut and the colour of it. No look is the usual grey.</summary>
    private sealed record Solid(Guid Item, GeometryBase Geometry, CutLook? Look = null, Color Colour = default, HatchedPart? Hatched = null);

    private readonly List<Solid> solids = [];
    private readonly List<(Guid Item, PartKind Kind, Curve Line)> lines = [];
    private readonly List<(Point3d At, GeometryBase[] Letters)> texts = [];
    private readonly PlanSpaces spaces;
    private readonly PlanTags tags;
    private readonly PlanGuides guides;
    private readonly Transform flatten = Transform.PlanarProjection(Plane.WorldXY);
    private readonly DrawingView view;
    private readonly HashSet<Guid> isCut;

    /// <summary>The holes in walls of what is cut at a height of its own, flat.</summary>
    private readonly Dictionary<Guid, PlanHoles> holes;

    /// <summary>The walls and slabs of which each layer is a solid.</summary>
    private readonly HashSet<Guid> isSplit;
    private readonly Dictionary<Guid, ObjectKind?> kinds;
    private readonly WallJoints joints;
    private readonly int solidPattern;
    private readonly double tolerance;
    /// <summary>The angle under which edges count as one, when the drawing has its own. Else Rhino's lines stay as they are.</summary>
    private readonly double? angle;
    private readonly double cut;
    private readonly double? depth;
    private readonly double unit;

    /// <summary>The edge of an area that comes from a curve, in the drawing, or null for a rectangle.</summary>
    private readonly Curve? region;

    /// <summary>Where the hatches start: the origin of the model, as in the views.</summary>
    private readonly Point3d origin;

    /// <summary>Copy what is needed from the document.</summary>
    public Linework(RhinoDoc doc, DrawingView view, DrawingContent content)
    {
        Units units = Units.Of(doc);
        this.view = view;
        (unit, isCut, joints) = (units.Scale, [.. content.Cut], new WallJoints(content.Joints, units.Scale));
        // Rhino keeps the number when the file gets another unit: 0.01 mm becomes 0.01 m, which is too coarse here.
        tolerance = view.Tolerance is { } given ? given * unit : Math.Min(doc.ModelAbsoluteTolerance, 0.001 * unit);
        angle = view.AngleTolerance is { } degrees ? RhinoMath.ToRadians(degrees) : null;
        spaces = new PlanSpaces(doc, content.Spaces, view);
        tags = new PlanTags(doc, content.Tags, view);
        guides = new PlanGuides(doc, content.Guides, view);
        solidPattern = FilledText.SolidPattern(doc);
        Transform seen = Transform.PlaneToPlane(
            new Plane(units.Point(view.Origin), Direction(view.XAxis), Direction(view.YAxis)), Plane.WorldXY);
        if (view.Reflected)
        {
            // A ceiling plan looks up from the cut. Upside down it looks down, as a floor plan does, and its x and y stay.
            seen = Transform.Scale(Plane.WorldXY, 1, 1, -1) * seen;
        }
        region = Region(view, units, seen);
        cut = (seen * units.Point(view.Cut.Point)).Z;
        origin = flatten * (seen * Point3d.Origin);
        depth = view.Depth is { } limit ? (seen * units.Point(limit.Point)).Z : null;
        kinds = content.Shown.ToDictionary(id => id, id => ObjectRecord.Read(doc.Objects.FindId(id))?.Kind);
        Dictionary<Guid, PlacedCut> shifted = content.OwnCuts.ToDictionary(c => c.Id, c => PlacedCut.Of(c, units));
        holes = PlanHoles.Of(shifted.Values, hole =>
        {
            hole.Transform(flatten * seen);
            return hole;
        });
        isSplit = [.. content.Cut.Where(id => Definitions.IsSplit(doc.Objects.FindId(id)))];
        foreach (RhinoObject item in content.Shown.Select(doc.Objects.FindId).Where(o => o is not null))
        {
            // The lines around the sides of a slab lie under its edges in a plan.
            bool isPlanOfSlab = IsPlan && kinds[item.Id] is ObjectKind.Slab or ObjectKind.Roof;
            // A step whose top is in the cut belongs to the lower part of a stair, so it has to be clear of the cut.
            Transform place = IsPlan && kinds[item.Id] == ObjectKind.Stair ? Transform.Translation(0, 0, -5 * tolerance) * seen : seen;
            if (shifted.TryGetValue(item.Id, out PlacedCut? moved))
            {
                place = Transform.Translation(0, 0, moved.Shift) * seen;
            }
            foreach (Leaf leaf in DrawingSources.Leaves(item, IsPlan).Where(l => (!isPlanOfSlab || l.Geometry is not Curve) && !Display.PlanOnlyParts.LeftOut(l.Part, IsPlan)))
            {
                GeometryBase copy = leaf.Geometry.Duplicate();
                if (copy.Transform(place * leaf.Place))
                {
                    CutLook? look = isCut.Contains(item.Id) ? CutLook.Of(leaf.Part, item) : null;
                    Color own = leaf.Part.Attributes.ColorSource == ObjectColorSource.ColorFromParent ? item.Attributes.DrawColor(doc) : leaf.Part.Attributes.DrawColor(doc);
                    solids.Add(new Solid(item.Id, copy, look, own, SameHatch.Part(leaf.Part, item, look, () => [])));
                }
            }
        }
        foreach (ObjectLines of in content.Lines)
        {
            Add(of, kinds.GetValueOrDefault(of.Id) is ObjectKind.Wall or ObjectKind.Slab or ObjectKind.Roof ? PartKind.Layer : PartKind.Symbol);
        }
        foreach (ObjectLines of in content.Overhead)
        {
            Add(of, ObjectRecord.Read(doc.Objects.FindId(of.Id))?.Kind switch
            {
                ObjectKind.Beam => PartKind.Above,
                ObjectKind.Stair => PartKind.StepsAbove,
                _ => PartKind.OutlineAbove,
            });
        }
        foreach (PlanText text in content.Texts)
        {
            Point3d at = flatten * seen * units.Point(text.At);
            texts.Add((at, FilledText.Of(doc, LevelText.Make(text.Text, new Plane(at, Vector3d.ZAxis), text.Height * unit))));
        }

        void Add(ObjectLines of, PartKind kind) =>
            lines.AddRange(units.Lines(seen, of.Lines).Select(l => (of.Id, kind, (Curve)new PolylineCurve(l))));
    }

    private Curve? Region(DrawingView drawn, Units units, Transform seen)
    {
        if (drawn.Outline is not { Length: > 2 } corners)
        {
            return null;
        }
        List<Point3d> points = [.. corners.Select(c => flatten * seen * units.Point([c[0], c[1], 0]))];
        points.Add(points[0]);
        return new PolylineCurve(points);
    }

    /// <summary>A section has no limit up and down.</summary>
    private bool IsPlan => view.Height is not null;

    /// <summary>All parts. Null when it was stopped.</summary>
    /// <exception cref="CoreException">Rhino could not make the lines.</exception>
    public DrawnPart[]? Make(CancellationToken stop)
    {
        Dictionary<Guid, List<Curve>> outlines = [];
        List<CutShape> shapes = [], plain = [];
        List<(Solid Solid, Curve[] Loops)> styled = [];
        List<PlainCut> plainCuts = [];
        List<Curve> open = [];
        foreach (Solid solid in solids.Where(s => isCut.Contains(s.Item)))
        {
            if (stop.IsCancellationRequested)
            {
                return null;
            }
            Curve[] loops = [.. CutFaces.Outlines(solid.Geometry, new Plane(new Point3d(0, 0, cut), -Vector3d.ZAxis), tolerance).Select(Flat)];
            if (holes.TryGetValue(solid.Item, out PlanHoles? inWall))
            {
                loops = [.. inWall.Outside([.. loops.Where(l => l.IsClosed)], Plane.WorldXY, tolerance), .. loops.Where(l => !l.IsClosed)];
            }
            outlines.TryAdd(solid.Item, []);
            outlines[solid.Item].AddRange(loops);
            if (IsPlan && IsOf(ObjectKind.Stair, solid.Item))
            {
                // A plan shows the cut of a stair as a line across it.
                continue;
            }
            ILookup<bool, Curve> isFilled = loops.ToLookup(l => IsSolid(solid.Geometry) && l.IsClosed);
            CutShape shape = new(solid.Item, [.. isFilled[true]]);
            shapes.Add(shape);
            if (solid.Look is null)
            {
                plain.Add(shape);
                if (solid.Hatched is not null)
                {
                    plainCuts.Add(new PlainCut(solid.Hatched, shape.Loops));
                }
            }
            else
            {
                styled.Add((solid, shape.Loops));
            }
            open.AddRange(isFilled[false]);
        }
        // What is behind a joint would be drawn where its line is left out, so that is looked for with all outlines.
        Curve[]? beyond = view.HasProjection && solids.Count > 0 ? Beyond([.. outlines.Values.SelectMany(o => o)], stop) : [];
        if (beyond is null)
        {
            return null;
        }
        // The line between two layers lies on the edge of both, so it is looked for in all layers together.
        ILookup<Guid, Curve> walls = Whole(shapes).SelectMany(s => s.Loops.Select(l => (s.Item, Loop: l))).ToLookup(s => s.Item, s => s.Loop);
        plain = styled.Count == 0 ? [] : joints.Unite(Whole(plain));
        shapes = joints.Unite(Whole(shapes));
        CutCover faces = new(shapes.Select(s => s.Loops), tolerance);
        beyond = [.. beyond.SelectMany(faces.Outside)];
        ColumnCover columns = new(IsPlan ? shapes.Where(s => IsOf(ObjectKind.Column, s.Item)).SelectMany(s => s.Loops) : [], tolerance);
        CutStyles styles = new(
            [.. styled.Select(s => new StyledCut(s.Solid.Item, s.Solid.Look!, s.Solid.Colour, s.Loops, s.Solid.Hatched))], [.. plainCuts], origin, unit, tolerance);
        DrawnPart[] heavy =
        [
            .. shapes.SelectMany(s => (IsOf(ObjectKind.Wall, s.Item) ? s.Loops.SelectMany(columns.Outside) : s.Loops).SelectMany(l => styles.Outline(s.Item, l))),
            .. open.Select(c => new DrawnPart(PartKind.Cut, c)),
        ];
        AreaTrim area = new(Area([.. heavy.Select(h => h.Geometry).OfType<Curve>(), .. beyond, .. lines.Select(l => l.Line)]), tolerance, region);
        return
        [
            .. spaces.Inside(area),
            .. (styled.Count == 0 ? shapes : plain).SelectMany(s => Brep.CreatePlanarBreps(s.Loops, tolerance) ?? []).SelectMany(area.Inside)
                .Select(Fill).OfType<Hatch>().Select(h => new DrawnPart(PartKind.Fill, h)),
            .. styles.Inside(area, Fill, item => IsOf(ObjectKind.Wall, item) ? columns : ColumnCover.None),
            .. beyond.SelectMany(area.Inside).Select(c => new DrawnPart(PartKind.Beyond, c)),
            .. lines.SelectMany(l => InWall(l.Kind, Flat(l.Line), [.. walls[l.Item]])
                .SelectMany(c => l.Kind == PartKind.Layer ? columns.Outside(c) : [c]).SelectMany(area.Inside)
                .Select(c => new DrawnPart(l.Kind, c))),
            .. texts.Where(t => area.Has(t.At)).SelectMany(t => t.Letters).Select(l => new DrawnPart(PartKind.Number, l)),
            .. heavy.SelectMany(h => area.Inside((Curve)h.Geometry).Select(c => h with { Geometry = c })),
            .. tags.Inside(area),
            .. guides.Inside(area),
        ];
    }

    /// <summary>The layers of a wall or a slab are cut as one shape, whatever they look like.</summary>
    private List<CutShape> Whole(List<CutShape> shapes) =>
    [
        .. shapes.Where(s => !isSplit.Contains(s.Item)),
        .. shapes.Where(s => isSplit.Contains(s.Item)).GroupBy(s => s.Item)
            .Select(g => new CutShape(g.Key, CutFaces.AsOne(g.Select(s => s.Loops), Plane.WorldXY, tolerance))),
    ];

    private bool IsOf(ObjectKind kind, Guid item) => kinds.GetValueOrDefault(item) == kind;

    private static Vector3d Direction(double[] d) => new(d[0], d[1], d[2]);

    private static bool IsSolid(GeometryBase geometry) =>
        geometry is Brep { IsSolid: true } or Extrusion { IsSolid: true } or Mesh { IsClosed: true } or SubD { IsSolid: true };

    private Curve Flat(Curve curve)
    {
        Curve flat = curve.DuplicateCurve();
        flat.Transform(flatten);
        return flat;
    }

    private Hatch? Fill(Brep face) => Hatch.CreateFromBrep(face, 0, solidPattern, 0, 1, Point3d.Origin);

    /// <summary>A section has no limit up and down, so its area is as high as what it shows.</summary>
    private BoundingBox Area(Curve[] all)
    {
        double width = view.Width * unit;
        if (view.Height is { } height)
        {
            return new BoundingBox(0, 0, 0, width, height * unit, 0);
        }
        BoundingBox box = new(0, 0, 0, width, 1, 0);
        foreach (Curve curve in all)
        {
            box.Union(curve.GetBoundingBox(true));
        }
        return new BoundingBox(0, box.Min.Y - 1, 0, width, box.Max.Y + 1, 0);
    }

    /// <summary>
    /// The lines between the layers go through the openings in a section, as the core knows no solids there. What is
    /// outside the cut face of their wall is taken away.
    /// </summary>
    private IEnumerable<Curve> InWall(PartKind kind, Curve line, Curve[] outline)
    {
        if (kind != PartKind.Layer || IsPlan || outline.Length == 0)
        {
            return [line];
        }
        return ColumnCover.Pieces(line, outline, tolerance).Where(p => outline.Count(o => o.IsClosed
            && o.Contains(p.PointAt(p.Domain.Mid), Plane.WorldXY, tolerance) == PointContainment.Inside) % 2 == 1);
    }

    /// <summary>The visible edges behind the cut, without those that lie under its outline. Null when it was stopped.</summary>
    private Curve[]? Beyond(Curve[] heavy, CancellationToken stop)
    {
        HiddenLineDrawing? drawing;
        try
        {
            drawing = HiddenLineDrawing.Compute(Parameters(), true, null, stop);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        if (stop.IsCancellationRequested)
        {
            return null;
        }
        if (drawing is null)
        {
            throw new CoreException("Rhino could not make the lines of this drawing. An object in it may be damaged.");
        }
        using (drawing)
        {
            using RTree near = new();
            for (int i = 0; i < heavy.Length; i++)
            {
                near.Insert(heavy[i].GetBoundingBox(true), i);
            }
            List<Curve> found = [];
            joints.FindSeams(solids.Select(s => (s.Item, s.Geometry)));
            foreach (var edges in drawing.Segments.Where(s => s.SegmentVisibility == HiddenLineDrawingSegment.Visibility.Visible)
                .GroupBy(s => s.ParentCurve?.SourceObject?.Tag))
            {
                Curve[] own =
                [
                    .. edges.Select(s => Flat(s.CurveGeometry)).SelectMany(c => joints.WithoutSeams(edges.Key as Guid?, c))
                        .Where(c => c.GetLength() > tolerance && !IsUnder(c, heavy, near)),
                ];
                found.AddRange(Curve.JoinCurves(own, tolerance).Select(Smoothed));
                if (stop.IsCancellationRequested)
                {
                    return null;
                }
            }
            return [.. found];
        }
    }

    /// <summary>A line without the corners that are flatter than the angle tolerance of the drawing.</summary>
    private Curve Smoothed(Curve line) =>
        angle is { } limit && line.Simplify(CurveSimplifyOptions.All, tolerance, limit) is { } simpler ? simpler : line;

    private HiddenLineDrawingParameters Parameters()
    {
        HiddenLineDrawingParameters all = new()
        {
            AbsoluteTolerance = tolerance,
            Flatten = true,
            IncludeHiddenCurves = false,
            IncludeTangentEdges = false,
            IncludeTangentSeams = false,
        };
        BoundingBox box = BoundingBox.Empty;
        foreach (Solid solid in solids)
        {
            box.Union(solid.Geometry.GetBoundingBox(false));
            GeometryBase shape = solid.Geometry is SubD smooth ? smooth.ToBrep() : solid.Geometry;
            all.AddGeometry(shape, Transform.Identity, solid.Item, true);
        }
        double space = Math.Max(box.Diagonal.Length, unit);
        ViewportInfo camera = new();
        camera.ChangeToParallelProjection(true);
        camera.SetCameraLocation(new Point3d(0, 0, box.Max.Z + space));
        camera.SetCameraDirection(-Vector3d.ZAxis);
        camera.SetCameraUp(Vector3d.YAxis);
        camera.SetFrustum(box.Min.X - space, box.Max.X + space, box.Min.Y - space, box.Max.Y + space, space / 2, box.Max.Z - box.Min.Z + (space * 2));
        all.SetViewport(camera);
        // These planes take away what their normal points to. Rhino leaves gaps where an edge lies in the cut, and it
        // loses lines that lie at the depth, so the one is moved in and the other out.
        all.AddClippingPlane(new Plane(new Point3d(0, 0, cut - (tolerance * 3)), Vector3d.ZAxis));
        if (depth is { } low)
        {
            all.AddClippingPlane(new Plane(new Point3d(0, 0, low - tolerance), -Vector3d.ZAxis));
        }
        return all;
    }

    /// <summary>Whether a line lies on the outline of what is cut, which is drawn there already.</summary>
    private bool IsUnder(Curve line, Curve[] heavy, RTree near)
    {
        double reach = tolerance * 5;
        return new[] { 0, 0.25, 0.5, 0.75, 1 }.All(at =>
        {
            Point3d place = line.PointAt(line.Domain.ParameterAt(at));
            bool isOn = false;
            near.Search(new Sphere(place, reach), (sender, found) =>
            {
                isOn = heavy[found.Id].ClosestPoint(place, out _, reach);
                found.Cancel = isOn;
            });
            return isOn;
        });
    }
}
