using CurvaLite.Core;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace CurvaLite;

/// <summary>
/// Listens to Rhino. While a command runs, it only notes which walls and doors were touched. When the
/// command ends, its undo record is still open, so what Curva Lite then changes belongs to the same undo step.
/// </summary>
internal static class Watcher
{
    private static readonly HashSet<uint> Restoring = [];

    public static void Start()
    {
        RhinoDoc.AddRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.UndeleteRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.DeleteRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.ReplaceRhinoObject += (_, e) => Touch(e.NewRhinoObject ?? e.OldRhinoObject);
        RhinoDoc.ModifyObjectAttributes += (_, e) => Touch(e.RhinoObject);
        RhinoDoc.BeforeTransformObjects += (_, e) => Guarded(() => Moving(e));
        RhinoDoc.BeginOpenDocument += (_, e) => Guarded(() => Opening(e));
        RhinoDoc.EndOpenDocument += (_, e) => Guarded(() => Opened(e));
        RhinoDoc.NewDocument += (_, e) => Guarded(() => Models.Read(e.Document));
        RhinoDoc.UnitsChangedWithScaling += (_, e) => Guarded(() =>
        {
            if (e.Document is { } doc)
            {
                LevelStore.Scaled(doc, e.Scale);
            }
        });
        RhinoDoc.BeginSaveDocument += (_, e) => Guarded(() =>
        {
            if (e.Document is { } doc)
            {
                LevelStore.Saving(doc);
            }
        });
        RhinoDoc.CloseDocument += (_, e) => Guarded(() =>
        {
            UndoChain.Forget(e.Document);
            Models.Close(e.Document);
            LevelStore.Forget(e.Document);
        });
        Command.UndoRedo += (_, e) => Guarded(() => NoteUndo(e));
        Command.EndCommand += (_, e) => Guarded(() => Ended(e));
        RhinoApp.Idle += (_, _) => Guarded(Idle);
        RhinoApp.Idle += (_, _) => Guarded(() => LevelStore.Update(RhinoDoc.ActiveDoc));
        foreach (RhinoDoc doc in RhinoDoc.OpenDocuments())
        {
            Guarded(() => Models.Read(doc));
        }
    }

    /// <summary>An error here must never end Rhino, and the user must know that something went wrong.</summary>
    private static void Guarded(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            RhinoApp.WriteLine(e is CoreException ? e.Message : $"Curva Lite had a problem: {e.Message}");
        }
    }

    private static void Opening(DocumentOpenEventArgs e)
    {
        if (e.Merge && e.Document is { } doc)
        {
            LevelStore.BeforeImport(doc);
        }
    }

    private static void Opened(DocumentOpenEventArgs e)
    {
        // An import is an ordinary change to the document that is open.
        if (e.Merge)
        {
            LevelStore.AfterImport(e.Document);
        }
        else
        {
            Models.Read(e.Document);
            LevelStore.Opened(e.Document);
        }
    }

    private static void Touch(RhinoObject? item)
    {
        if (item is not InstanceObject || item.Document is not { } doc)
        {
            return;
        }
        Guarded(() =>
        {
            DrawingLayers.Touch(doc, item);
            DocumentModel? model = Models.Find(doc);
            if (model is { IsWriting: true })
            {
                return;
            }
            if (model?.Get(item.Id) is not null || ObjectRecord.Read(item) is not null)
            {
                (model ?? Models.For(doc)).Changes.Touch(item.Id);
            }
        });
    }

    private static void Moving(RhinoTransformObjectsEventArgs e)
    {
        RhinoDoc? doc = e.Objects.FirstOrDefault()?.Document;
        if (Models.Find(doc) is { IsWriting: false } model)
        {
            model.Changes.Moving(e.Transform, e.Objects.Select(o => o.Id));
        }
    }

    private static void NoteUndo(UndoRedoEventArgs e)
    {
        if ((e.IsBeginUndo || e.IsBeginRedo) && Models.Find(RhinoDoc.ActiveDoc) is { } model)
        {
            Restoring.Add(model.Doc.RuntimeSerialNumber);
            UndoChain.Note(model.Doc, e);
        }
    }

    private static void Ended(CommandEventArgs e)
    {
        // While Rhino scales a model to another unit, a hidden command ends after every block. What follows from
        // the unit has to wait until all are done, so until Rhino is idle.
        if (Models.Find(e.Document) is { IsWriting: false, UnitChanged: false } model)
        {
            Update(model, e.CommandEnglishName);
        }
    }

    /// <summary>Changes made without a command, such as by a script, are picked up when Rhino is idle.</summary>
    private static void Idle()
    {
        if (!Command.InCommand())
        {
            UndoChain.Continue();
        }
        foreach (DocumentModel model in Models.All.Where(HasWork).ToArray())
        {
            if (Command.InCommand() || model.IsWriting)
            {
                return;
            }
            if (model.UnitChanged)
            {
                // Rhino cannot undo a change of unit. When it scales the model, it also forgets every step before
                // that, so the blocks that were made again must not stay behind as a step of their own.
                if (model.FollowUnit())
                {
                    model.Doc.ClearUndoRecords(false);
                }
                model.Doc.Views.Redraw();
                if (!model.Changes.Any && !DrawingLayers.Any(model.Doc))
                {
                    continue;
                }
            }
            if (model.HasOutdated || model.FormatChanged)
            {
                if (model.FormatChanged)
                {
                    model.FollowFormat();
                }
                if (model.HasOutdated)
                {
                    model.Renew();
                }
                model.Doc.Views.Redraw();
                if (!model.Changes.Any && !DrawingLayers.Any(model.Doc))
                {
                    continue;
                }
            }
            if (Restoring.Contains(model.Doc.RuntimeSerialNumber))
            {
                // Nothing is written after undo, so there is nothing to record.
                Update(model, null);
                continue;
            }
            uint record = model.Doc.BeginUndoRecord($"Update {ObjectRecord.Everything}");
            try
            {
                Update(model, null);
            }
            finally
            {
                model.Doc.EndUndoRecord(record);
            }
            UndoChain.Link(model.Doc, record);
        }
    }

    private static bool HasWork(DocumentModel model) =>
        model.Changes.Any || model.UnitChanged || model.HasOutdated || model.FormatChanged || DrawingLayers.Any(model.Doc);

    private static void Update(DocumentModel model, string? command)
    {
        bool restoring = Restoring.Remove(model.Doc.RuntimeSerialNumber);
        DrawingLayers.Follow(model.Doc, restoring);
        if (!model.Changes.Any)
        {
            model.Changes.Clear();
            return;
        }
        if (restoring)
        {
            model.Changes.Restored();
        }
        else
        {
            model.Changes.Apply(command);
        }
        model.Doc.Views.Redraw();
    }
}