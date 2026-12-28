using CurvaLite.Commands;
using CurvaLite.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace CurvaLite.Clashes;

/// <summary>
/// Opens the window of the clash tests. Run with a hyphen, as in a script, it has no window: it lists the tests and the
/// clashes they found, adds a test with every setting asked in turn, and starts, pauses or deletes one by its name.
/// </summary>
[System.Runtime.InteropServices.Guid("3c1e9a52-7d4b-4f0e-9b86-2a6d5e1f4c02")]
public sealed class ClashTestsCommand : ModelCommand
{
    /// <inheritdoc/>
    public override string EnglishName => "ClashTests";

    /// <inheritdoc/>
    protected override Result Run(RhinoDoc doc, RunMode mode)
    {
        if (mode == RunMode.Interactive)
        {
            new ClashTestsDialog(doc).Show();
            return Result.Success;
        }
        return Scripted(doc);
    }

    private static Result Scripted(RhinoDoc doc)
    {
        using GetString ask = new();
        ask.SetCommandPrompt("New, List, Play, Pause or Delete");
        ask.AcceptNothing(true);
        if (ask.GetLiteralString() is GetResult.Cancel)
        {
            return Result.Cancel;
        }
        string word = ask.StringResult().Trim().ToLowerInvariant();
        switch (word)
        {
            case "" or "list":
                List(doc);
                return Result.Success;
            case "new":
                return New(doc);
            case "play" or "pause" or "delete":
                return ByName(doc, word);
            default:
                RhinoApp.WriteLine($"Unknown choice: {word}.");
                return Result.Cancel;
        }
    }

    private static void List(RhinoDoc doc)
    {
        foreach (ClashTest test in ClashTestStore.Load(doc))
        {
            IReadOnlyList<Clash> found = ClashService.Clashes(doc, test.Id);
            string state = ClashService.Failure(doc, test.Id) is not null ? "failed" : test.Running ? "running" : "paused";
            RhinoApp.WriteLine($"{test.Name}: {state}, {found.Count} clashes");
            foreach (Clash clash in found)
            {
                RhinoApp.WriteLine($"  {clash.Kind}: {clash.Value:0.###}, {clash.A.Name} and {clash.B.Name}");
            }
        }
    }

    /// <summary>Asks each setting in turn. Enter keeps the starting value.</summary>
    private static Result New(RhinoDoc doc)
    {
        try
        {
            return Ask(doc);
        }
        catch (OperationCanceledException)
        {
            return Result.Cancel;
        }
    }

    private static Result Ask(RhinoDoc doc)
    {
        string? name = Text("Name of the clash test");
        ClashTest test = new()
        {
            Name = name ?? $"Clash test {ClashTestStore.Load(doc).Count + 1}",
            Hard = Yes("Hard clash (Yes or No)", true),
        };
        if (test.Hard)
        {
            test = test with { Tolerance = Number("Tolerance: only overlaps above this volume are shown", 0) };
        }
        test = test with { Soft = Yes("Soft clash (Yes or No)", false) };
        if (test.Soft)
        {
            test = test with { Clearance = Number("Clearance: objects closer than this distance are shown", 0) };
        }
        test = test with { A = Set("set A"), B = Set("set B") };
        ClashTestStore.Put(doc, test, "New clash test");
        RhinoApp.WriteLine($"Added {test.Name}, paused.");
        return Result.Success;
    }

    private static ClashSet Set(string which) => new()
    {
        Types = Words($"Types for {which}, separated by commas. Enter for all"),
        Layers = Words($"Layers for {which}, separated by commas. Enter for all"),
        Levels = Words($"Levels for {which}, separated by commas. Enter for all"),
    };

    private static Result ByName(RhinoDoc doc, string word)
    {
        using GetString named = new();
        named.SetCommandPrompt("Name of the clash test");
        if (named.GetLiteralString() != GetResult.String
            || ClashTestStore.Load(doc).FirstOrDefault(t => string.Equals(t.Name, named.StringResult().Trim(), StringComparison.OrdinalIgnoreCase)) is not { } test)
        {
            RhinoApp.WriteLine("No clash test has that name.");
            return Result.Cancel;
        }
        switch (word)
        {
            case "play":
                ClashService.SetRunning(doc, test.Id, true);
                break;
            case "pause":
                ClashService.SetRunning(doc, test.Id, false);
                break;
            default:
                ClashService.Drop(doc, test.Id);
                ClashTestStore.Delete(doc, test.Id);
                break;
        }
        return Result.Success;
    }

    /// <summary>A typed text, or null for Enter.</summary>
    private static string? Text(string prompt)
    {
        using GetString get = new();
        get.SetCommandPrompt(prompt);
        get.AcceptNothing(true);
        GetResult got = get.GetLiteralString();
        if (got == GetResult.Cancel)
        {
            throw new OperationCanceledException();
        }
        return got == GetResult.String && get.StringResult().Trim() is { Length: > 0 } text ? text : null;
    }

    /// <summary>Comma-separated names. Enter gives an empty list.</summary>
    private static List<string> Words(string prompt) =>
        Text(prompt) is { } text ? [.. text.Split(',').Select(w => w.Trim()).Where(w => w.Length > 0)] : [];

    private static bool Yes(string prompt, bool starting)
    {
        string? answer = Text($"{prompt}, starting {(starting ? "Yes" : "No")}");
        return answer is null ? starting : answer.StartsWith('y') || answer.StartsWith('Y');
    }

    private static double Number(string prompt, double starting)
    {
        using GetNumber get = new();
        get.SetCommandPrompt($"{prompt}");
        get.SetDefaultNumber(starting);
        get.AcceptNothing(true);
        GetResult got = get.Get();
        if (got == GetResult.Cancel)
        {
            throw new OperationCanceledException();
        }
        return got == GetResult.Number ? Math.Max(0, get.Number()) : starting;
    }
}
