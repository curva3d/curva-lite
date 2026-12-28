using CurvaLite.Core;
using CurvaLite.Display;
using CurvaLite.Drawings;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.DocObjects.Tables;

namespace CurvaLite;

/// <summary>
/// Listens to Rhino. While a command runs, it only notes which walls and doors were touched. When the
/// command ends, its undo record is still open, so what Curva Lite then changes belongs to the same undo step.
/// </summary>
internal static class Watcher
{
    private static readonly HashSet<uint> Restoring = [];

    /// <summary>The styles of the documents that a file is being imported into.</summary>
    private static readonly Dictionary<uint, string?[]> Importing = [];

    public static void Start()
    {
        RhinoDoc.AddRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.UndeleteRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.DeleteRhinoObject += (_, e) => Touch(e.TheObject);
        RhinoDoc.ReplaceRhinoObject += (_, e) => Touch(e.NewRhinoObject ?? e.OldRhinoObject);
        RhinoDoc.ModifyObjectAttributes += (_, e) => Touch(e.RhinoObject);
        RhinoDoc.LayerTableEvent += (_, e) => Guard.Run(() => LayerChanged(e));
        RhinoDoc.BeforeTransformObjects += (_, e) => Guard.Run(() => Moving(e));
        RhinoDoc.BeginOpenDocument += (_, e) => Guard.Run(() => Opening(e));
        RhinoDoc.EndOpenDocument += (_, e) => Guard.Run(() => Opened(e));
        // A tag in a block follows the block when the user changes it.
        RhinoDoc.InstanceDefinitionTableEvent += (_, e) => Guard.Run(() => BlockChanged(e));
        RhinoDoc.NewDocument += (_, e) => Guard.Run(() => Models.Read(e.Document));
        RhinoDoc.UnitsChangedWithScaling += (_, e) => Guard.Run(() =>
        {
            if (e.Document is { } doc)
            {
                LevelStore.Scaled(doc, e.Scale);
            }
        });
        RhinoDoc.BeginSaveDocument += (_, e) => Guard.Run(() =>
        {
            if (e.Document is { } doc)
            {
                LevelStore.Saving(doc);
            }
        });
        RhinoDoc.CloseDocument += (_, e) => Guard.Run(() =>
        {
            UndoChain.Forget(e.Document);
            Models.Close(e.Document);
            LevelStore.Forget(e.Document);
            LevelViews.Forget();
            DrawingLayers.Forget(e.Document);
            Restoring.Remove(e.Document.RuntimeSerialNumber);
        });
        Command.UndoRedo += (_, e) => Guard.Run(() => NoteUndo(e));
        Command.EndCommand += (_, e) => Guard.Run(() => Ended(e));
        RhinoApp.Idle += (_, _) => Guard.Run(Idle);
        RhinoApp.Idle += (_, _) => Guard.Run(() => LevelStore.Update(RhinoDoc.ActiveDoc));
        RhinoApp.Idle += (_, _) => Guard.Run(() => ActiveViews.Keep(RhinoDoc.ActiveDoc));
        foreach (RhinoDoc doc in RhinoDoc.OpenDocuments())
        {
            Guard.Run(() => Models.Read(doc));
        }
    }

    private static void Opening(DocumentOpenEventArgs e)
    {
        if (e.Document is not { } doc)
        {
            return;
        }
        if (e.Merge)
        {
            LevelStore.BeforeImport(doc);
            Importing[doc.RuntimeSerialNumber] = StyleStore.Texts(doc);
        }
        else
        {
            Models.Opens(doc);
        }
    }

    private static void Opened(DocumentOpenEventArgs e)
    {
        // An import is an ordinary change to the document that is open.
        if (e.Merge)
        {
            LevelStore.AfterImport(e.Document);
            if (Importing.Remove(e.Document.RuntimeSerialNumber, out string?[]? styles) && !Models.IsLeftAlone(e.Document))
            {
                StyleStore.KeepRemovedOut(e.Document, styles);
            }
        }
        else
        {
            try
            {
                Models.Read(e.Document);
            }
            finally
            {
                LevelStore.Opened(e.Document);
            }
        }
    }

    /// <summary>Note that an object of ours came, went or changed.</summary>
    internal static void Touch(RhinoObject? item)
    {
        if (item?.Document is { } changed && !Models.IsLeftAlone(changed))
        {
            Models.Find(changed)?.ObjectsChanged();
        }
        // Rhino can still say that the objects of a file are deleted after it closed the file.
        if (item is not InstanceObject && item?.Document is { } plain && !Models.IsLeftAlone(plain)
            && Models.Find(plain) is { IsWriting: false } owner && CutterIndex.IsCutter(owner, item.Id))
        {
            // A solid that cuts an object: the cut follows it.
            owner.Changes.TouchCutter(item.Id);
        }
        if (item is not InstanceObject || item.Document is not { } doc || Models.IsLeftAlone(doc))
        {
            return;
        }
        Guard.Run(() =>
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

    private static void LayerChanged(LayerTableEventArgs e)
    {
        if (e.EventType == LayerTableEventType.Modified && Models.Find(e.Document) is { } model && e.NewState is { } now
            && PartLooks.IsOther(e.OldState, now))
        {
            model.LayerChanged(now.Id);
        }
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
            if (e.IsBeginUndo)
            {
                model.Undoing(e.UndoSerialNumber);
            }
        }
        if (e.IsEndUndo && Models.Find(RhinoDoc.ActiveDoc) is { } after)
        {
            after.Undone();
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

    /// <summary>The user changed, deleted or brought back a block of their own: the tags framed by blocks and the section lines with arrows of blocks are made again at idle.</summary>
    private static void BlockChanged(Rhino.DocObjects.Tables.InstanceDefinitionTableEventArgs e)
    {
        RhinoDoc? doc = e.Document ?? RhinoDoc.ActiveDoc;
        int index = e.InstanceDefinitionIndex;
        InstanceDefinition? block = doc is not null && index >= 0 && index < doc.InstanceDefinitions.Count ? doc.InstanceDefinitions[index] : null;
        if (e.EventType is Rhino.DocObjects.Tables.InstanceDefinitionTableEventType.Added or Rhino.DocObjects.Tables.InstanceDefinitionTableEventType.Modified
            or Rhino.DocObjects.Tables.InstanceDefinitionTableEventType.Deleted or Rhino.DocObjects.Tables.InstanceDefinitionTableEventType.Undeleted
            && !Definitions.IsOurName(block?.Name) && Models.Find(doc) is { } model)
        {
            model.TagsFollowBlock(block?.Name);
            model.SectionsFollowBlock(block?.Name);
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
                double was = model.WrittenScale;
                if (model.FollowUnit())
                {
                    model.Doc.ClearUndoRecords(false);
                }
                UnitStyles.Follow(model, was);
                model.Doc.Views.Redraw();
                if (!model.Changes.Any && !DrawingLayers.Any(model.Doc))
                {
                    continue;
                }
            }
            if (model.HasOutdated || model.FormatChanged || model.LayersChanged || model.FieldLayersToCheck || model.HasLate)
            {
                if (model.FieldLayersToCheck)
                {
                    model.FieldLayersToCheck = false;
                    model.FollowFieldLayers();
                }
                if (model.LayersChanged)
                {
                    model.FollowLayers();
                }
                if (model.FormatChanged)
                {
                    model.FollowFormat();
                }
                if (model.HasOutdated)
                {
                    model.Renew();
                }
                if (model.HasLate)
                {
                    model.TakeLate();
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
        model.Changes.Any || model.UnitChanged || model.HasOutdated || model.HasLate || model.FormatChanged || model.LayersChanged || model.FieldLayersToCheck || DrawingLayers.Any(model.Doc);

    private static void Update(DocumentModel model, string? command)
    {
        bool isCommand = command is not null;
        bool restoring = Restoring.Remove(model.Doc.RuntimeSerialNumber);
        DrawingLayers.Follow(model.Doc, restoring);
        if (!restoring)
        {
            ReachFaces.Refresh(model);
        }
        if (!model.Changes.Any)
        {
            model.Changes.Clear();
            model.FieldLayersToCheck = true;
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
        model.FieldLayersToCheck = true;
        // Rhino draws the views itself after a command ended.
        if (!isCommand)
        {
            model.Doc.Views.Redraw();
        }
    }
}