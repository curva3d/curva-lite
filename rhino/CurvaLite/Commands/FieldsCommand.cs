using CurvaLite.Core;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace CurvaLite.Commands;

/// <summary>
/// The fields of your own of the file: a window to make, change and remove them. A hyphenated run asks on the command line
/// instead: List, Add, Edit, Remove, a starting Value, and the Value that selected objects have.
/// </summary>
[System.Runtime.InteropServices.Guid("3d1c5e5a-2f0b-4b1c-9d7e-5a3f0c1b7e01")]
public sealed class FieldsCommand : Command
{
    /// <inheritdoc/>
    public override string EnglishName => "Fields";

    /// <inheritdoc/>
    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        DocumentModel model = Models.For(doc);
        if (mode != RunMode.Scripted)
        {
            new FieldsWindow(model).ShowModal(RhinoEtoApp.MainWindow);
            return Result.Success;
        }
        DocumentFieldSource source = new(model);
        string[] options = ["List", "Add", "Edit", "Remove", "Value", "ObjectValue"];
        while (true)
        {
            GetOption go = new();
            go.SetCommandPrompt("Fields");
            go.AcceptNothing(true);
            Dictionary<int, string> found = options.ToDictionary(o => go.AddOption(o), o => o);
            GetResult got = go.Get();
            if (got != GetResult.Option)
            {
                return got == GetResult.Cancel ? Result.Cancel : Result.Success;
            }
            string? why = Do(doc, model, source, found[go.OptionIndex()]);
            if (why is not null)
            {
                RhinoApp.WriteLine(why);
            }
        }
    }

    private static string? Do(RhinoDoc doc, DocumentModel model, DocumentFieldSource source, string option)
    {
        switch (option)
        {
            case "List":
                foreach (FieldRow row in source.Rows())
                {
                    FieldLine line = row.Line;
                    string where = line.Objects.Length == 0 ? "all objects" : string.Join(", ", line.Objects);
                    RhinoApp.WriteLine($"{line.Name} ({line.Kind}, {line.Category}) on {where}{(row.Value.Length > 0 ? $", starts as {row.Value}" : "")}");
                }
                return null;
            case "Add" or "Edit":
                return Make(source, option == "Edit");
            case "Remove":
                return Ask("Name of the field") is { } gone ? source.Remove(gone) : null;
            case "Value":
                string? name = Ask("Name of the field");
                string? text = name is null ? null : Ask("Starting value, or nothing for none", true);
                return name is null || text is null ? null : source.Type(name, text);
            default:
                return ObjectValue(doc, model);
        }
    }

    private static string? Make(DocumentFieldSource source, bool isEdit)
    {
        string? old = isEdit ? Ask("Name of the field to change") : null;
        if (isEdit && old is null)
        {
            return null;
        }
        FieldLine? had = old is null ? null : source.Rows().Select(r => r.Line).FirstOrDefault(l => l.Name == old);
        if (isEdit && had is null)
        {
            return $"There is no field named \"{old}\".";
        }
        string? name = Ask(isEdit ? "New name (nothing keeps it)" : "Name of the new field", isEdit);
        if (name is null || (!isEdit && name.Length == 0))
        {
            return null;
        }
        GetOption kinds = new();
        kinds.SetCommandPrompt("Type");
        FieldKindInfo[] all = [.. source.Kinds];
        Dictionary<int, FieldKindInfo> byIndex = all.ToDictionary(k => kinds.AddOption(k.Label.Replace(" ", "")), k => k);
        if (kinds.Get() != GetResult.Option)
        {
            return null;
        }
        FieldDefinition field = (had?.Definition ?? new FieldDefinition("", "General", "text", "", [], [])) with
        {
            Name = name.Length > 0 ? name : old!,
            Kind = byIndex[kinds.OptionIndex()].Kind,
        };
        string? objects = Ask("Kinds of objects, separated by commas, or nothing for all", true);
        string? layers = objects is null ? null : Ask("Layers, separated by commas, or nothing for all", true);
        if (layers is null)
        {
            return null;
        }
        string[] Split(string text) => [.. text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
        field = field with { Objects = Split(objects!), Layers = Split(layers) };
        return isEdit ? source.Edit(old!, field) : source.Add(field);
    }

    /// <summary>Type the value of a field on the selected objects, in one undo step.</summary>
    private static string? ObjectValue(RhinoDoc doc, DocumentModel model)
    {
        Guid[] ids = [.. doc.Objects.GetSelectedObjects(false, false).Select(o => o.Id).Where(id => model.Get(id) is not null)];
        if (ids.Length == 0)
        {
            return "Select objects of Curva Lite first.";
        }
        if (Ask("Name of the field") is not { } name || Ask("Value, or nothing to take it away", true) is not { } text)
        {
            return null;
        }
        return FieldValues.Type(model, ids, name, text);
    }

    private static string? Ask(string prompt, bool allowEmpty = false)
    {
        GetString gs = new();
        gs.SetCommandPrompt(prompt);
        gs.AcceptNothing(allowEmpty);
        GetResult got = gs.Get();
        if (got == GetResult.Nothing && allowEmpty)
        {
            return "";
        }
        return got == GetResult.String ? gs.StringResult().Trim() : null;
    }
}
