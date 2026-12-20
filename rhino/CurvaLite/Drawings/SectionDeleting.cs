using CurvaLite.Core;
using Rhino;

namespace CurvaLite.Drawings;

/// <summary>A section line takes its drawings with it when it is deleted, in the same undo step. The command line says how many went.</summary>
internal static class SectionDeleting
{
    /// <summary>Delete the section lines and their drawings as one undo step.</summary>
    public static void Delete(RhinoDoc doc, DocumentModel model, IReadOnlyCollection<Guid> lines)
    {
        uint record = doc.BeginUndoRecord("Delete section");
        try
        {
            model.Edit(Edits.Delete(lines));
            DeleteDrawingsOf(doc, lines);
        }
        finally
        {
            doc.EndUndoRecord(record);
        }
    }

    /// <summary>Delete the drawings of section lines that are gone. Returns how many.</summary>
    public static int DeleteDrawingsOf(RhinoDoc doc, IReadOnlyCollection<Guid> lines)
    {
        if (lines.Count == 0)
        {
            return 0;
        }
        HashSet<Guid> gone = [.. lines];
        Guid[] drawings = [.. DrawingMaker.All(doc).Where(d => d.Record.Kind == "section"
            && Guid.TryParse(d.Record.Settings()["section"]?.GetValue<string>(), out Guid line) && gone.Contains(line)).Select(d => d.Block.Id)];
        Guid[] definitions = [.. drawings.Select(id => ((Rhino.DocObjects.InstanceObject)doc.Objects.FindId(id)).InstanceDefinition.Id)];
        foreach (Guid id in drawings)
        {
            doc.Objects.Delete(id, true);
        }
        new Definitions(doc).DeleteUnused(definitions);
        if (drawings.Length > 0)
        {
            RhinoApp.WriteLine(drawings.Length == 1 ? "1 drawing of the section line was deleted too." : $"{drawings.Length} drawings of the section lines were deleted too.");
        }
        return drawings.Length;
    }
}
