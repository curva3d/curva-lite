using CurvaLite.Commands;
using CurvaLite.Core;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace CurvaLite.Drawings;

/// <summary>
/// Makes drawings again by themselves when they are out of date and their setting "update by itself" is on. It waits until
/// Rhino has nothing else to do, and makes them in one undo step. A drawing that is not asked to is never changed.
/// </summary>
internal static class AutoUpdate
{
    private static readonly HashSet<uint> Dirty = [];
    private static bool isUpdating;

    public static void Start()
    {
        RhinoDoc.AddRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.DeleteRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.UndeleteRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.ReplaceRhinoObject += (_, e) => Touch(e.NewRhinoObject);
        RhinoDoc.ModifyObjectAttributes += (_, e) => Touch(e.RhinoObject);
        RhinoDoc.LayerTableEvent += (_, e) => Dirty.Add(e.Document.RuntimeSerialNumber);
        Command.UndoRedo += (_, _) => { if (RhinoDoc.ActiveDoc is { } active) { Dirty.Add(active.RuntimeSerialNumber); } };
        RhinoApp.Idle += (_, _) => Guard.Run(Idle);
    }

    /// <summary>Make the drawings that ask for it again, now. Returns how many were made again.</summary>
    internal static int Run(RhinoDoc doc)
    {
        PlacedDrawing[] asking = [.. DrawingMaker.All(doc).Where(IsAsking)];
        if (asking.Length == 0)
        {
            return 0;
        }
        DrawingObject[] objects = DrawingSources.Of(doc);
        PlacedDrawing[] old = [.. asking.Where(d => DrawingMaker.Note(doc, d, objects) is { } note && note.StartsWith("Out of date", StringComparison.Ordinal))];
        if (old.Length == 0)
        {
            return 0;
        }
        isUpdating = true;
        uint record = doc.BeginUndoRecord("Update drawings");
        int made = 0;
        try
        {
            made = Updating.Drawings(doc, [.. old.Select(d => (RhinoObject)d.Block)]) == Result.Success ? old.Length : 0;
        }
        finally
        {
            doc.EndUndoRecord(record);
            isUpdating = false;
        }
        if (made > 0)
        {
            // The drawings belong to the change that made them out of date: one Undo takes back both, and one Redo brings both.
            UndoChain.Link(doc, record);
        }
        return made;
    }

    private static bool IsAsking(PlacedDrawing drawing) =>
        drawing.Record.Settings()["auto_update"]?.GetValue<bool>() == true;

    private static void Touch(RhinoObject? item)
    {
        if (!isUpdating && item?.Document is { } doc && PlacedDrawing.Of(item) is null)
        {
            Dirty.Add(doc.RuntimeSerialNumber);
        }
    }

    private static void Idle()
    {
        // While Rhino undoes or redoes a change together with its drawings, the drawings are not made again between the two halves.
        if (UndoChain.IsBusy)
        {
            return;
        }
        if (isUpdating || Command.InCommand() || RhinoDoc.ActiveDoc is not { } doc || !Dirty.Remove(doc.RuntimeSerialNumber))
        {
            return;
        }
        Run(doc);
    }
}
