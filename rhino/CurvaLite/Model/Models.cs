using CurvaLite.Core;
using Rhino;

namespace CurvaLite;

/// <summary>The models of the open documents.</summary>
internal static class Models
{
    private static readonly Dictionary<uint, DocumentModel> Open = [];

    /// <summary>The files that were closed. Rhino gives each file that it opens another number.</summary>
    private static readonly HashSet<uint> Closed = [];

    /// <summary>The files that this version cannot read, and why. Curva Lite leaves them as they are: what it would make of them is not what they say.</summary>
    private static readonly Dictionary<uint, string> Refused = [];

    /// <summary>Shows the user why a file is left alone.</summary>
    internal static Action<string> Tell { get; set; } = ShowSoon;

    public static IEnumerable<DocumentModel> All => Open.Values;

    /// <summary>The model of a document that has walls or doors already.</summary>
    public static DocumentModel? Find(RhinoDoc? doc) =>
        doc is null ? null : Open.GetValueOrDefault(doc.RuntimeSerialNumber);

    /// <summary>Whether a document must get no model: it was closed, or this version cannot read it.</summary>
    public static bool IsLeftAlone(RhinoDoc doc) => Closed.Contains(doc.RuntimeSerialNumber) || Refusal(doc) is not null;

    /// <summary>Why this version cannot read a document, or null when it can.</summary>
    public static string? Refusal(RhinoDoc doc) => Refused.GetValueOrDefault(doc.RuntimeSerialNumber);

    /// <summary>Everything that writes something of Curva Lite into a document asks this first.</summary>
    /// <exception cref="CoreException">This version cannot read the document, so it changes nothing in it.</exception>
    public static void MustBeReadable(RhinoDoc doc)
    {
        if (Refusal(doc) is { } why)
        {
            throw new CoreException(why);
        }
    }

    /// <summary>A document is there, also when one with its number was closed before.</summary>
    public static void Opens(RhinoDoc doc)
    {
        Closed.Remove(doc.RuntimeSerialNumber);
        Refused.Remove(doc.RuntimeSerialNumber);
    }

    /// <summary>The model of a document, made when there is none.</summary>
    /// <exception cref="CoreException">The core could not be opened, or this version cannot read the document.</exception>
    public static DocumentModel For(RhinoDoc doc)
    {
        if (Find(doc) is { } model)
        {
            return model;
        }
        MustBeReadable(doc);
        return Open[doc.RuntimeSerialNumber] = new DocumentModel(doc);
    }

    /// <summary>Read the walls and doors of a document that was opened. Nothing is made for a file without.</summary>
    /// <exception cref="CoreException">This version cannot read the file, and leaves it alone from now on.</exception>
    public static void Read(RhinoDoc doc)
    {
        Opens(doc);
        try
        {
            ReadAll(doc);
        }
        catch (CoreException e)
        {
            // Rhino adds the blocks before the texts, so there can be a model already, of a part of the file.
            Drop(doc);
            Refused[doc.RuntimeSerialNumber] = e.Message;
            if (!doc.IsHeadless)
            {
                Tell(e.Message);
            }
            throw;
        }
    }

    private static void ReadAll(RhinoDoc doc)
    {
        if (Find(doc) is { } model)
        {
            model.Load(isOpening: true);
        }
        else if (StyleStore.HasRemoved(doc) || doc.Objects.GetObjectList(Rhino.DocObjects.ObjectType.InstanceReference).Any(o => ObjectRecord.Read(o) is not null)
            || doc.InstanceDefinitions.Any(Definitions.IsOurs))
        {
            Open[doc.RuntimeSerialNumber] = new DocumentModel(doc, isOpening: true);
        }
    }

    public static void Close(RhinoDoc doc)
    {
        Closed.Add(doc.RuntimeSerialNumber);
        Refused.Remove(doc.RuntimeSerialNumber);
        Drop(doc);
    }

    private static void Drop(RhinoDoc doc)
    {
        if (Open.Remove(doc.RuntimeSerialNumber, out DocumentModel? model))
        {
            model.Dispose();
        }
    }

    /// <summary>A window has to wait until Rhino is done with opening the file.</summary>
    private static void ShowSoon(string message)
    {
        void Show(object? sender, EventArgs e)
        {
            RhinoApp.Idle -= Show;
            Rhino.UI.Dialogs.ShowMessage(message, "Curva Lite");
        }
        RhinoApp.Idle += Show;
    }
}