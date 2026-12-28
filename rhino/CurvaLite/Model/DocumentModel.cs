using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// The building objects, spaces and section lines of one Rhino document: the core's model, and the blocks that show it.
/// The records on the blocks are the truth; the core's model is made again from them when needed.
/// </summary>
internal sealed class DocumentModel : IDisposable
{
    internal const string CutDepthIsHidden =
        "The opening goes right through the wall: its cut depth is not shown yet with alignment Centre. "
        + "Choose Exterior or Interior to cut only that deep.";

    private static int lastRevision;

    private readonly Dictionary<Guid, Tracked> objects = [];
    private (int Revision, ILookup<Guid, (Guid, double)> Found)? joints;
    private Guid[] outdated = [];
    private IStyleList? updatedStyles;
    private double writtenScale;
    private NumberFormat? writtenFormat;
    private readonly FieldLayers fieldLayers;

    public DocumentModel(RhinoDoc doc, bool isOpening = false)
    {
        Doc = doc;
        Last = new LastSettings(doc);
        Changes = new RhinoChanges(this);
        fieldLayers = new FieldLayers(this);
        AllStyles = [.. StyleStore.Kinds.Select(kind => new StyleStore(doc, kind))];
        Tables = new TableStore(doc);
        Fields = new FieldStore(doc);
        Load(isOpening);
    }

    public RhinoDoc Doc { get; }

    private readonly HashSet<Guid> changedLayers = [];

    /// <summary>The settings that objects were made with last.</summary>
    public LastSettings Last { get; }

    public CoreSession Core { get; private set; } = new();

    /// <summary>What Rhino did to the blocks since the last time Curva Lite looked.</summary>
    public RhinoChanges Changes { get; }

    /// <summary>The styles of each kind of object that has its own.</summary>
    public StyleStore[] AllStyles { get; }

    /// <summary>The tables, which have no blocks.</summary>
    public TableStore Tables { get; }

    /// <summary>The own fields of the document, which have no blocks.</summary>
    public FieldStore Fields { get; }

    /// <summary>
    /// Another number when an object changes, so that what is drawn from the model can be kept until then. No two
    /// models have the same one.
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>The walls or beams that each one joins without a line, and how far apart the edges can be that they share.</summary>
    public ILookup<Guid, (Guid Other, double Near)> Joints
    {
        get
        {
            if (joints?.Revision != Revision)
            {
                joints = (Revision, Display.Joints.ByObject(Core.Joints(), Units.Scale));
            }
            return joints.Value.Found;
        }
    }

    /// <summary>Whether the blocks are being changed by Curva Lite itself.</summary>
    public bool IsWriting { get; private set; }

    /// <summary>Whether a version that made other shapes, or wrote them down in another way, saved some of the objects or the wall styles.</summary>
    public bool HasOutdated => outdated.Length > 0 || updatedStyles is not null;

    private long takenLate = CoreSession.Late;

    /// <summary>The undo records that gave walls and slabs their late corners.</summary>
    private readonly HashSet<uint> lateRecords = [];

    /// <summary>Whether something was undone and nothing has changed since, so that it may be redone.</summary>
    private bool redoable;

    /// <summary>
    /// Whether a join or cut that had run out of time has ended since the model last looked, and it can be shown now. A new
    /// undo record would take away what can be redone, so after an undo this waits for the next change.
    /// </summary>
    public bool HasLate => CoreSession.Late != takenLate && !redoable;

    /// <summary>Note that Rhino starts to undo a record. Undoing late corners brings the plain ends back, so they are made again later.</summary>
    public void Undoing(uint record)
    {
        if (lateRecords.Contains(record))
        {
            takenLate = -1;
        }
    }

    /// <summary>Note that Rhino is done with an undo.</summary>
    public void Undone() => redoable = true;

    /// <summary>Note that an object of the document came, went or changed. Such a change of the user takes away what could be redone.</summary>
    public void ObjectsChanged()
    {
        if (Doc.UndoRecordingEnabled && !Doc.UndoActive && !Doc.RedoActive)
        {
            redoable = false;
        }
    }

    /// <summary>Whether layers look different than when the blocks were made.</summary>
    public bool LayersChanged => changedLayers.Count > 0;

    public Units Units => Units.Of(Doc);

    /// <summary>
    /// The unit that the solids an object carries are written in. They are kept as the object itself is described, so the
    /// unit of the document times how much larger the object is than its description, as its parts are made too. Where a file
    /// got another unit and kept its numbers, the two cancel out.
    /// </summary>
    public Units UnitsOf(Guid id) =>
        Get(id) is { } known && Math.Abs(known.Record.Scale() - 1) > 1e-12
            ? new Units(double.Parse((Units.Scale * known.Record.Scale()).ToString("G12", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture))
            : Units;

    /// <summary>Whether the document got another unit since the blocks were written.</summary>
    /// <summary>How many of the unit of the document were in a metre when the model was last made.</summary>
    public double WrittenScale => writtenScale;

    public bool UnitChanged => Math.Abs((Units.Scale / writtenScale) - 1) > 1e-9;

    /// <summary>Whether the document shows numbers another way since the labels were written.</summary>
    public bool FormatChanged => writtenFormat != Format;

    /// <summary>Labels have as many decimals as Rhino shows elsewhere.</summary>
    private NumberFormat Format => new(Math.Clamp(Doc.ModelDistanceDisplayPrecision, 0, 12), Units.Scale);

    public IReadOnlyDictionary<Guid, Tracked> Objects => objects;

    public Tracked? Get(Guid id) => objects.GetValueOrDefault(id);

    /// <summary>The styles of a kind of object.</summary>
    public StyleStore StylesOf(ObjectKind kind) => AllStyles.First(s => s.Kind == kind);

    /// <summary>Read the styles and the tables in the document, for the core.</summary>
    public (string Name, JsonNode? Styles)[] ReadStyles() =>
        [.. AllStyles.Select(s => (s.Name, s.ReadForCore())), (TableStore.Name, Tables.Read()), (FieldStore.Name, Fields.Read())];

    /// <summary>The block of an object, or null when it is not in the document.</summary>
    public InstanceObject? Block(Guid id) =>
        Doc.Objects.FindId(id) is InstanceObject { IsDeleted: false } block ? block : null;

    /// <summary>Make the core's model from the blocks in the document.</summary>
    /// <param name="isOpening">Whether the file was just opened. Then all of it must be readable. Later, a block that is not came with a paste or an import.</param>
    /// <exception cref="CoreException">This version cannot read the file.</exception>
    public void Load(bool isOpening = false)
    {
        objects.Clear();
        fieldLayers.Forget();
        Changes.Clear();
        // Rhino adds the blocks of a file before it sets the file's unit.
        writtenScale = Units.Scale;
        writtenFormat = Format;
        Core.SetFormat(writtenFormat);
        List<ObjectRecord> records = [];
        List<(Guid Id, double Factor)> factors = [];
        foreach (RhinoObject item in AllBlocks())
        {
            if (ObjectRecord.Read(item) is not { } record)
            {
                continue;
            }
            if (record.Id == item.Id && (isOpening || !RemovedStyles.IsIn(record)))
            {
                records.Add(record);
                factors.Add((item.Id, Units.FromUnit(((InstanceObject)item).InstanceXform, ObjectRecord.ReadUnit(item)).Factor));
            }
            else
            {
                // Copied where Curva Lite was not installed, or with a style that this version does not know.
                Changes.Touch(item.Id);
            }
        }
        Changes loaded = Core.Load(records, ReadStyles());
        IStyleList? read = loaded.StylesOf(ObjectKind.Wall);
        Track(loaded);
        Report(loaded.Problems);
        JsonObject[] resized = [.. Edits.ChangeUnit(factors)];
        if (resized.Length > 0)
        {
            // The blocks stay as they are: their numbers are right.
            Changes larger = Core.Apply(resized);
            Track(larger);
            Report(larger.Problems);
            loaded = Core.Shapes(objects.Keys);
        }
        IEnumerable<Guid> older = records.Where(r => Get(r.Id) is { } known && r.Version() < known.Record.Version()).Select(r => r.Id);
        outdated = [.. new BlockWriter(this).FindOutdated(loaded).Union(older)];
        updatedStyles = read is { } styles && !StylesOf(ObjectKind.Wall).IsSaved(styles) ? styles : null;
        foreach ((Guid id, Tracked known) in objects)
        {
            if (Block(id) is { } block && !Units.SamePlace(block.InstanceXform, Units.Place(known.Frame)))
            {
                Changes.TouchForeign(id);
            }
        }
        // The blocks keep the texts they were saved with: only what comes next needs the layers.
        if (fieldLayers.Differences() is { } layers)
        {
            Core.SetObjectLayers(layers);
        }
    }

    /// <summary>Change the model and write the result into the undo record that is open.</summary>
    /// <returns>What changed.</returns>
    /// <exception cref="CoreException">The change is not possible. Nothing has changed.</exception>
    public Changes Edit(params JsonObject[] edits)
    {
        FollowUnit();
        Changes changes = Core.Apply(edits);
        Write(changes);
        return changes;
    }

    /// <summary>
    /// Do what the user chose when the document got another unit. When Rhino scaled the model, the real sizes
    /// stay. When it did not, the numbers stay, so the blocks do too and the real sizes change.
    /// </summary>
    /// <returns>Whether Rhino scaled the model, so that every block was made again.</returns>
    public bool FollowUnit()
    {
        if (!UnitChanged)
        {
            return false;
        }
        double size = objects.Keys.Select(Block).OfType<InstanceObject>()
            .Select(b => Units.SizeOf(b.InstanceXform)).DefaultIfEmpty(1).First();
        if (Math.Abs(size - 1) < 1e-6)
        {
            Load();
            return false;
        }
        double factor = writtenScale * size / Units.Scale;
        writtenScale = Units.Scale;
        Changes.Clear();
        if (Math.Abs(factor - 1) > 1e-6)
        {
            // The unit changed more than once, and not each time with the model.
            Changes larger = Core.Apply(Edits.ChangeUnit(objects.Keys.Select(id => (id, factor))));
            Track(larger);
            Report(larger.Problems);
        }
        writtenFormat = Format;
        Track(Core.SetFormat(writtenFormat));
        Write(Core.Shapes(objects.Keys));
        return true;
    }

    /// <summary>
    /// Make what an older version saved with the wrong shape again. That is no step to undo: it only brings the file up to
    /// date.
    /// </summary>
    public void Renew()
    {
        Guid[] old = outdated;
        IStyleList? styles = updatedStyles;
        outdated = [];
        Unrecorded(() =>
        {
            StylesOf(ObjectKind.Wall).Write(styles);
            Write(Core.Shapes(old));
        });
        updatedStyles = null;
    }

    /// <summary>
    /// Give walls and slabs their corners and cuts, once these were worked out after all. The model stays as it is, so
    /// this is no step of its own to undo: it is undone together with the step before it. It is recorded, as Rhino could
    /// not undo an earlier step of an object whose block was changed without a record.
    /// </summary>
    public void TakeLate()
    {
        takenLate = CoreSession.Late;
        Changes changes = Core.TakeLate();
        if (changes.Walls.Length + changes.Doors.Length + changes.Slabs.Length == 0)
        {
            return;
        }
        uint record = Doc.BeginUndoRecord($"Update {ObjectRecord.Everything}");
        try
        {
            Write(changes);
        }
        finally
        {
            Doc.EndUndoRecord(record);
        }
        lateRecords.Add(record);
        UndoChain.Link(Doc, record);
    }

    /// <summary>A block of the user changed: only the tags that it frames are made again, when Rhino is idle. Nothing is written when they look the same.</summary>
    public void TagsFollowBlock(string? name)
    {
        Guid[] tags = [.. objects.Where(o => o.Value.Kind == ObjectKind.Tag).Select(o => o.Key)];
        if (tags.Length == 0)
        {
            return;
        }
        Guid[] framed = [.. Core.Shapes(tags).Tags
            .Where(t => t.Drawn.Block is { Length: > 0 } used && (string.IsNullOrEmpty(name) || string.Equals(used, name, StringComparison.OrdinalIgnoreCase)))
            .Select(t => ObjectRecord.From(ObjectKind.Tag, t.Record).Id)];
        outdated = [.. outdated.Union(framed)];
    }

    /// <summary>A block of the user changed: the section lines with an arrow of it are made again, when Rhino is idle.</summary>
    public void SectionsFollowBlock(string? name)
    {
        Guid[] lines = [.. objects.Where(o => o.Value.Kind == ObjectKind.Section).Select(o => o.Key)];
        if (lines.Length == 0)
        {
            return;
        }
        Guid[] arrowed = [.. Core.Shapes(lines).Sections
            .Where(s => s.Blocks.Any(b => string.IsNullOrEmpty(name) || string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)))
            .Select(s => s.Record.GetProperty("id").GetGuid())];
        outdated = [.. outdated.Union(arrowed)];
    }

    /// <summary>Note that a layer looks different now.</summary>
    public void LayerChanged(Guid layer) => changedLayers.Add(layer);

    /// <summary>
    /// Make the parts again that look like the layer of their object while they are on another one. Undo of the layer comes
    /// here too, so this is no step of its own.
    /// </summary>
    public void FollowLayers()
    {
        Guid[] near = [.. objects.Keys.Where(id => Block(id) is { } block
            && changedLayers.Any(layer => PartLooks.HasPartsAwayFrom(block.InstanceDefinition, layer)))];
        changedLayers.Clear();
        if (near.Length > 0)
        {
            Guid[] old = [.. new BlockWriter(this).FindOutdated(Core.Shapes(near))];
            Unrecorded(() => Write(Core.Shapes(old)));
        }
    }

    /// <summary>Whether objects may have moved to other layers since the core was told, to be looked at when Rhino is idle.</summary>
    public bool FieldLayersToCheck { get; set; }

    /// <summary>Tell the core the layers of objects that changed, so that fields limited to layers show where they should.</summary>
    public void FollowFieldLayers()
    {
        if (fieldLayers.Differences() is { } layers)
        {
            Changes changes = Core.SetObjectLayers(layers);
            Unrecorded(() => Write(changes));
        }
    }

    /// <summary>Write the numbers in labels as the document shows numbers now. Rhino cannot undo that setting either.</summary>
    public void FollowFormat()
    {
        writtenFormat = Format;
        Changes changes = Core.SetFormat(writtenFormat);
        Unrecorded(() => Write(changes));
    }

    private void Unrecorded(Action write)
    {
        bool isRecording = Doc.UndoRecordingEnabled;
        Doc.UndoRecordingEnabled = false;
        try
        {
            write();
        }
        finally
        {
            Doc.UndoRecordingEnabled = isRecording;
        }
    }

    /// <summary>Change the model as one user action of its own, outside a command.</summary>
    public void EditAsAction(string name, params JsonObject[] edits)
    {
        // Rhino draws the views again for each definition that comes or goes. Once at the end is enough.
        bool isDrawn = Doc.Views.RedrawEnabled;
        int layers = Doc.Layers.Count;
        Doc.Views.EnableRedraw(false, false, false);
        uint record = Doc.BeginUndoRecord(name);
        try
        {
            Edit(edits);
        }
        finally
        {
            Doc.EndUndoRecord(record);
            // With the list of layers Rhino draws everything a second time, so only when it has a new one.
            Doc.Views.EnableRedraw(isDrawn, isDrawn, isDrawn && Doc.Layers.Count != layers);
        }
    }

    /// <summary>Write changed objects into Rhino: their place, shape and record.</summary>
    public void Write(Changes changes)
    {
        // Only when it starts to be so: moving such an opening should not say it again.
        bool hidesCutDepth = changes.Doors.Select(Tracked.From)
            .Any(d => d.HidesCutDepth && Get(d.Record.Id) is not { HidesCutDepth: true });
        if (changes.StylesOf(ObjectKind.Wall) is not null)
        {
            updatedStyles = null;
        }
        Array.ForEach(AllStyles, s => s.Write(changes.StylesOf(s.Kind)));
        Tables.Write(changes.Tables);
        Fields.Write(changes.DocumentFields);
        BlockWriter writer = new(this);
        Writing(() =>
        {
            writer.Write(changes);
            foreach (Guid id in changes.Removed)
            {
                // A block that lost its record is an ordinary block now, and stays.
                if (Block(id) is { } block && ObjectRecord.Read(block) is not null)
                {
                    writer.Forget(block.InstanceDefinition.Id);
                    Doc.Objects.Delete(block, true, true);
                }
                objects.Remove(id);
            }
            writer.DeleteUnused();
        });
        if (writer.Measured.Count > 0)
        {
            // What the solids leave of the volume is only known once Rhino has made the shape.
            Write(Core.Apply([SolidEdits.Measure(writer.Measured)]));
        }
        Report(changes.Problems);
        if (hidesCutDepth)
        {
            RhinoApp.WriteLine(CutDepthIsHidden);
        }
    }

    /// <summary>Change blocks without seeing that as something the user did.</summary>
    public void Writing(Action change)
    {
        bool before = IsWriting;
        IsWriting = true;
        try
        {
            change();
        }
        finally
        {
            IsWriting = before;
        }
    }

    /// <summary>Remember what the core says about objects whose blocks are right already.</summary>
    public void Track(Changes changes)
    {
        Array.ForEach(AllStyles, s => s.Track(changes.StylesOf(s.Kind)));
        Tables.Track(changes.Tables);
        foreach (Tracked t in Tracked.From(changes))
        {
            Track(t);
        }
        foreach (Guid id in changes.Removed)
        {
            objects.Remove(id);
        }
    }

    public void Track(Tracked item)
    {
        Revision = ++lastRevision;
        InstanceObject? block = Block(item.Record.Id);
        InstanceDefinition? definition = block?.InstanceDefinition;
        objects[item.Record.Id] = item with
        {
            Saved = ObjectRecord.Read(block)?.Text,
            Definition = definition?.Id ?? Guid.Empty,
            Layer = PartLooks.Home(Doc, definition),
        };
    }

    public void Report(IEnumerable<Problem> problems)
    {
        foreach (string message in problems.Select(p => p.Message).Distinct())
        {
            RhinoApp.WriteLine(message);
        }
    }

    public void Dispose() => Core.Dispose();

    private IEnumerable<RhinoObject> AllBlocks() => Doc.Objects.GetObjectList(new ObjectEnumeratorSettings
    {
        ObjectTypeFilter = ObjectType.InstanceReference,
        HiddenObjects = true,
        LockedObjects = true,
        NormalObjects = true,
        ActiveObjects = true,
        ReferenceObjects = false,
        DeletedObjects = false,
        IdefObjects = false,
    });
}