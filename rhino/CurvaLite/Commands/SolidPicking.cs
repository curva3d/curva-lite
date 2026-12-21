using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Commands;

/// <summary>Picking the objects and the closed solids for the commands that add, subtract and cut with solids.</summary>
internal static class SolidPicking
{
    /// <summary>The kinds of object that can carry solids.</summary>
    private static readonly ObjectKind[] Carriers =
        [ObjectKind.Wall, ObjectKind.Door, ObjectKind.Opening, ObjectKind.Window, ObjectKind.Slab, ObjectKind.Roof, ObjectKind.Column, ObjectKind.Beam,
         ObjectKind.Stair, ObjectKind.Railing, ObjectKind.CurtainWall];

    public static bool IsCarrier(RhinoObject item) => ObjectRecord.Read(item) is { } record && Carriers.Contains(record.Kind);

    /// <summary>One or more objects that can carry solids. What was selected before is used at once.</summary>
    /// <param name="has">Only those that carry a solid of this way, or any when null.</param>
    public static Guid[] Hosts(RhinoDoc doc, string prompt, Func<RhinoObject, bool>? has = null)
    {
        using GetObject get = new() { GeometryFilter = ObjectType.InstanceReference, SubObjectSelect = false };
        get.SetCommandPrompt(prompt);
        get.SetCustomGeometryFilter((item, _, _) => IsCarrier(item) && (has?.Invoke(item) ?? true));
        Guid[] picked = get.GetMultiple(1, 0) == GetResult.Object ? [.. get.Objects().Select(o => o.ObjectId)] : [];
        foreach (Guid id in picked)
        {
            doc.Objects.Select(id, false);
        }
        return picked;
    }

    /// <summary>The solid of a plain Rhino object that is closed, or null.</summary>
    public static Brep? PlainSolid(RhinoObject item) => item switch
    {
        InstanceObject => null,
        { Geometry: Brep { IsSolid: true } brep } => brep,
        { Geometry: Extrusion { IsSolid: true } extrusion } => extrusion.ToBrep(true),
        _ => null,
    };

    /// <summary>The solids of an object in the model: the closed solid of a plain one, or the solids that a block shows.</summary>
    public static List<Brep> InModel(RhinoObject item)
    {
        if (PlainSolid(item) is { } plain)
        {
            return [plain.DuplicateBrep()];
        }
        if (item is not InstanceObject block)
        {
            return [];
        }
        List<Brep> solids = [];
        foreach (RhinoObject part in block.InstanceDefinition.GetObjects())
        {
            if (part.Geometry is Brep { IsSolid: true } brep)
            {
                Brep copy = brep.DuplicateBrep();
                copy.Transform(block.InstanceXform);
                solids.Add(copy);
            }
        }
        return solids;
    }

    /// <summary>Closed solids that are plain Rhino objects, picked one or more at a time.</summary>
    public static Guid[] Solids(RhinoDoc doc, string prompt, bool allowObjects = false, ICollection<Guid>? not = null)
    {
        using GetObject get = new()
        {
            GeometryFilter = ObjectType.Brep | ObjectType.Extrusion | (allowObjects ? ObjectType.InstanceReference : 0),
            SubObjectSelect = false,
        };
        get.SetCommandPrompt(prompt);
        get.SetCustomGeometryFilter((item, _, _) =>
            not?.Contains(item.Id) != true && (PlainSolid(item) is not null || (allowObjects && IsCarrier(item))));
        Guid[] picked = get.GetMultiple(1, 0) == GetResult.Object ? [.. get.Objects().Select(o => o.ObjectId)] : [];
        foreach (Guid id in picked)
        {
            doc.Objects.Select(id, false);
        }
        return picked;
    }

    /// <summary>Whether two sets of solids share some space or touch.</summary>
    public static bool Touch(RhinoDoc doc, IEnumerable<Brep> these, IEnumerable<Brep> those) =>
        these.Any(a => those.Any(b => SolidsOnShape.Touches(a, b, doc.ModelAbsoluteTolerance)));

    /// <summary>A solid of the model in the frame of an object, in the metres of the object, as the core keeps it. <paramref name="written"/> is the unit of the object when it is not that of the document.</summary>
    public static string InFrame(Brep solid, Core.Frame frame, Units units, Units? written = null)
    {
        using Brep copy = solid.DuplicateBrep();
        if (units.Place(frame).TryGetInverse(out Transform back))
        {
            copy.Transform(back);
        }
        return SolidBlob.Encode([copy], written ?? units);
    }
}
