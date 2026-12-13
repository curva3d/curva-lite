using System.Text.Json;
using System.Text.Json.Nodes;
using CurvaLite.Core;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace CurvaLite;

/// <summary>
/// The walls and doors of one Rhino document: the core's model, and the blocks that show it. The records on
/// the blocks are the truth; the core's model is made again from them when needed.
/// </summary>
internal sealed class DocumentModel : IDisposable
{
    private readonly Dictionary<Guid, Tracked> objects = [];
    private double writtenScale;

    public DocumentModel(RhinoDoc doc)
    {
        Doc = doc;
        Changes = new RhinoChanges(this);
        Load();
    }

    public RhinoDoc Doc { get; }

    public CoreSession Core { get; private set; } = new();

    /// <summary>What Rhino did to the blocks since the last time Curva Lite looked.</summary>
    public RhinoChanges Changes { get; }

    /// <summary>Whether the blocks are being changed by Curva Lite itself.</summary>
    public bool IsWriting { get; private set; }

    public Units Units => Units.Of(Doc);

    /// <summary>Whether the document got another unit since the blocks were written.</summary>
    public bool UnitChanged => Math.Abs((Units.Scale / writtenScale) - 1) > 1e-9;

    public IReadOnlyDictionary<Guid, Tracked> Objects => objects;

    public Tracked? Get(Guid id) => objects.GetValueOrDefault(id);

    /// <summary>The block of an object, or null when it is not in the document.</summary>
    public InstanceObject? Block(Guid id) =>
        Doc.Objects.FindId(id) is InstanceObject { IsDeleted: false } block ? block : null;

    /// <summary>Make the core's model from the blocks in the document.</summary>
    public void Load()
    {
        objects.Clear();
        Changes.Clear();
        // Rhino adds the blocks of a file before it sets the file's unit.
        writtenScale = Units.Scale;
        List<ObjectRecord> records = [];
        foreach (RhinoObject item in AllBlocks())
        {
            if (ObjectRecord.Read(item) is not { } record)
            {
                continue;
            }
            if (record.Id == item.Id)
            {
                records.Add(record);
            }
            else
            {
                // Copied where Curva Lite was not installed.
                Changes.Touch(item.Id);
            }
        }
        Changes loaded = Core.Load(Texts(records, ObjectKind.Wall), Texts(records, ObjectKind.Door));
        Track(loaded);
        Report(loaded.Problems);
        foreach ((Guid id, Tracked known) in objects)
        {
            if (Block(id) is { } block && !Units.SamePlace(block.InstanceXform, Units.Place(known.Frame)))
            {
                Changes.TouchForeign(id);
            }
        }
    }

    /// <summary>Change the model and write the result into the undo record that is open.</summary>
    /// <exception cref="CoreException">The change is not possible. Nothing has changed.</exception>
    public void Edit(params JsonObject[] edits) => Write(Core.Apply(edits));

    /// <summary>Change the model as one user action of its own, outside a command.</summary>
    public void EditAsAction(string name, params JsonObject[] edits)
    {
        uint record = Doc.BeginUndoRecord(name);
        try
        {
            Edit(edits);
        }
        finally
        {
            Doc.EndUndoRecord(record);
        }
        Doc.Views.Redraw();
    }

    /// <summary>Write changed objects into Rhino: their place, shape and record.</summary>
    public void Write(Changes changes)
    {
        writtenScale = Units.Scale;
        Writing(() =>
        {
            BlockWriter writer = new(this);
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
        Report(changes.Problems);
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

    /// <summary>Make every block again, as after a change of the document's unit.</summary>
    public void WriteAll() => Write(Core.Shapes(objects.Keys));

    /// <summary>Remember what the core says about objects whose blocks are right already.</summary>
    public void Track(Changes changes)
    {
        foreach (Tracked t in changes.Walls.Select(Tracked.From).Concat(changes.Doors.Select(Tracked.From)))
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
        InstanceDefinition? definition = Block(item.Record.Id)?.InstanceDefinition;
        objects[item.Record.Id] = item with
        {
            Definition = definition?.Id ?? Guid.Empty,
            Layer = definition?.GetObjects().FirstOrDefault()?.Attributes.LayerIndex ?? -1,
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

    public static IEnumerable<string> Texts(IEnumerable<ObjectRecord> records, ObjectKind kind) =>
        records.Where(r => r.Kind == kind).Select(r => r.Text);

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