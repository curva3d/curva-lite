using System.Text.Json.Nodes;
using CurvaLite.UI;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite.Clashes;

/// <summary>An object that the check compares: its solids in the model, copied and moved to where they are.</summary>
/// <param name="Id">Its id in Rhino.</param>
/// <param name="Name">What the user sees: its name, or its kind and a short id.</param>
/// <param name="Type">Its kind, such as "Wall", or "Solid" for a plain Rhino solid.</param>
/// <param name="Layer">The full name of its layer.</param>
/// <param name="Level">The name of its level, or an empty text.</param>
/// <param name="Solids">Copies of its solids, in model space.</param>
/// <param name="Box">The box around all its solids.</param>
internal sealed record ClashObject(Guid Id, string Name, string Type, string Layer, string Level, Brep[] Solids, BoundingBox Box);

/// <summary>
/// The copies of the objects of a document, kept from one gathering to the next. An object is copied again only when its
/// runtime serial number, its box, or the serial numbers of the objects in its block changed.
/// </summary>
internal sealed class ClashObjectCache
{
    private readonly Dictionary<Guid, (string Stamp, ClashObject? Item)> entries = [];

    /// <summary>How many objects were copied again by the last gathering.</summary>
    public int Copied { get; private set; }

    /// <summary>Gather the objects of a document, copying only those that changed.</summary>
    public List<ClashObject> Gather(RhinoDoc doc)
    {
        ObjectEnumeratorSettings settings = new()
        {
            NormalObjects = true,
            ObjectTypeFilter = ObjectType.Brep | ObjectType.Extrusion | ObjectType.InstanceReference,
            HiddenObjects = true,
            LockedObjects = true,
            ActiveObjects = true,
            ReferenceObjects = false,
        };
        Dictionary<string, string> levels = Levels(doc);
        HashSet<Guid> seen = [];
        List<ClashObject> all = [];
        Copied = 0;
        foreach (RhinoObject item in doc.Objects.GetObjectList(settings))
        {
            seen.Add(item.Id);
            string stamp = Stamp(item);
            if (!entries.TryGetValue(item.Id, out var entry) || entry.Stamp != stamp)
            {
                entry = (stamp, ClashObjects.Describe(doc, item, levels));
                entries[item.Id] = entry;
                Copied++;
            }
            if (entry.Item is { } found)
            {
                all.Add(found);
            }
        }
        foreach (Guid gone in entries.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            entries.Remove(gone);
        }
        return all;
    }

    /// <summary>What must be the same for a copy to still be right: the object, its box, and its block's objects.</summary>
    private static string Stamp(RhinoObject item)
    {
        BoundingBox box = item.Geometry.GetBoundingBox(false);
        string block = item is InstanceObject instance
            ? string.Join(",", instance.InstanceDefinition.GetObjects().Select(o => o.RuntimeSerialNumber)) + "|" + instance.InstanceXform
            : "";
        return $"{item.RuntimeSerialNumber}|{box}|{block}";
    }

    /// <summary>The level names by the value that objects store.</summary>
    internal static Dictionary<string, string> Levels(RhinoDoc doc)
    {
        Dictionary<string, string> names = [];
        foreach ((string value, string label) in SettingField.Levels(doc))
        {
            names[value] = label;
        }
        return names;
    }
}

/// <summary>Reads the objects of a document that a clash test can compare. Hidden and locked objects are included.</summary>
internal static class ClashObjects
{
    /// <summary>Every object with a solid in the document, copied now. Used by tests and by the first gathering.</summary>
    public static List<ClashObject> Gather(RhinoDoc doc) => new ClashObjectCache().Gather(doc);

    /// <summary>Whether an object passes the filters of a set. Filters are checked after the picks.</summary>
    public static bool Passes(ClashObject item, ClashSet set) =>
        (set.AllObjects || set.Picked.Contains(item.Id))
        && (set.Types.Count == 0 || set.Types.Contains(item.Type))
        && (set.Layers.Count == 0 || set.Layers.Contains(item.Layer))
        && (set.Levels.Count == 0 || set.Levels.Contains(item.Level));

    /// <summary>Copies the solids of one object, or null when it has none the check can use.</summary>
    internal static ClashObject? Describe(RhinoDoc doc, RhinoObject item, Dictionary<string, string> levels)
    {
        List<Brep> solids = [];
        Collect(item, Transform.Identity, solids, 0);
        if (solids.Count == 0)
        {
            return null;
        }
        ObjectRecord? record = ObjectRecord.Read(item);
        string type = record is null ? "Solid" : record.Kind.Words();
        string layer = doc.Layers.FindIndex(item.Attributes.LayerIndex) is { } l ? l.FullPath : "";
        string stored = (record?.Settings()["level"] as JsonValue)?.ToString().Trim('"') ?? "";
        string level = levels.GetValueOrDefault(stored, "");
        string name = string.IsNullOrWhiteSpace(item.Name) ? $"{type} {item.Id.ToString()[..6]}" : item.Name;
        BoundingBox box = BoundingBox.Empty;
        foreach (Brep solid in solids)
        {
            box.Union(solid.GetBoundingBox(true));
        }
        return new ClashObject(item.Id, name, type, layer, level, [.. solids], box);
    }

    /// <summary>Copies the solids of an object, and of the objects inside its block, moved by all the blocks above it.</summary>
    private static void Collect(RhinoObject item, Transform moved, List<Brep> into, int depth)
    {
        if (depth > 8)
        {
            return;
        }
        if (item is InstanceObject block)
        {
            Transform inside = moved * block.InstanceXform;
            foreach (RhinoObject child in block.InstanceDefinition.GetObjects())
            {
                Collect(child, inside, into, depth + 1);
            }
            return;
        }
        Brep? brep = item.Geometry switch
        {
            Brep solid => solid.DuplicateBrep(),
            Extrusion extrusion => extrusion.ToBrep(),
            _ => null,
        };
        if (brep is not null && brep.IsValid)
        {
            brep.Transform(moved);
            into.Add(brep);
        }
    }
}
