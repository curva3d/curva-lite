using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>The models of the open documents.</summary>
internal static class Models
{
    private static readonly Dictionary<uint, DocumentModel> Open = [];

    /// <summary>The files that were closed. Rhino gives each file that it opens another number.</summary>
    private static readonly HashSet<uint> Closed = [];

    public static IEnumerable<DocumentModel> All => Open.Values;

    /// <summary>The model of a document that has walls or doors already.</summary>
    public static DocumentModel? Find(RhinoDoc? doc) =>
        doc is null ? null : Open.GetValueOrDefault(doc.RuntimeSerialNumber);

    /// <summary>Whether a document was closed, so that it must get no model again.</summary>
    public static bool IsClosed(RhinoDoc doc) => Closed.Contains(doc.RuntimeSerialNumber);

    /// <summary>A document is there, also when one with its number was closed before.</summary>
    public static void Opens(RhinoDoc doc) => Closed.Remove(doc.RuntimeSerialNumber);

    /// <summary>The model of a document, made when there is none.</summary>
    /// <exception cref="CoreException">The core could not be opened.</exception>
    public static DocumentModel For(RhinoDoc doc)
    {
        if (Find(doc) is { } model)
        {
            return model;
        }
        return Open[doc.RuntimeSerialNumber] = new DocumentModel(doc);
    }

    /// <summary>Read the walls and doors of a document that was opened. Nothing is made for a file without.</summary>
    public static void Read(RhinoDoc doc)
    {
        Opens(doc);
        if (Find(doc) is { } model)
        {
            model.Load();
        }
        else if (doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.InstanceReference).Any(o => ObjectRecord.Read(o) is not null)
            || doc.InstanceDefinitions.Any(Definitions.IsOurs))
        {
            For(doc);
        }
    }

    public static void Close(RhinoDoc doc)
    {
        Closed.Add(doc.RuntimeSerialNumber);
        if (Open.Remove(doc.RuntimeSerialNumber, out DocumentModel? model))
        {
            model.Dispose();
        }
    }
}