using Rhino;

namespace CurvaLite.Clashes;

/// <summary>
/// Runs the clash tests that are on, in the background. A change of the model waits about half a second, so that a
/// drag does not start a run for every step, and then restarts the runs when Rhino is idle. Rhino itself is never kept
/// waiting for a check.
/// </summary>
internal static class ClashService
{
    /// <summary>How long the model must be still before the runs start again.</summary>
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    /// <summary>What one document has: the results of its tests, the runs that are still going, and its object copies.</summary>
    private sealed class DocState
    {
        public Dictionary<Guid, List<Clash>> Results { get; } = [];

        public Dictionary<Guid, CancellationTokenSource> Runs { get; } = [];

        /// <summary>The message of a run that threw, by test. Cleared when the test runs again.</summary>
        public Dictionary<Guid, string> Failures { get; } = [];

        public ClashObjectCache Cache { get; } = new();

        /// <summary>Goes up at each finished or failed run, so that the panel knows to show the results again.</summary>
        public int Version { get; set; }
    }

    private static readonly Dictionary<uint, DocState> States = [];

    /// <summary>Documents whose model changed, with when it last changed.</summary>
    private static readonly Dictionary<uint, (RhinoDoc Doc, DateTime Since)> Dirty = [];

    private static bool started;

    private static uint lastActive;

    /// <summary>Raised on Rhino's thread when a run has finished, so that the panel can show its clashes.</summary>
    public static event Action? Changed;

    /// <summary>Listen to Rhino. Call once when the plug-in loads.</summary>
    public static void Start()
    {
        if (started)
        {
            return;
        }
        started = true;
        new ClashDisplay { Enabled = true };
        RhinoDoc.AddRhinoObject += (_, e) => Touch(e.TheObject.Document);
        RhinoDoc.DeleteRhinoObject += (_, e) => Touch(e.TheObject.Document);
        RhinoDoc.UndeleteRhinoObject += (_, e) => Touch(e.TheObject.Document);
        RhinoDoc.ReplaceRhinoObject += (_, e) => Touch((e.NewRhinoObject ?? e.OldRhinoObject)?.Document);
        RhinoDoc.ModifyObjectAttributes += (_, e) => Touch(e.RhinoObject.Document);
        RhinoDoc.AfterTransformObjects += (_, _) => Touch(RhinoDoc.ActiveDoc);
        RhinoDoc.EndOpenDocument += (_, e) => Touch(e.Document);
        RhinoDoc.NewDocument += (_, e) => Touch(e.Document);
        RhinoDoc.CloseDocument += (_, e) => Forget(e.Document);
        RhinoApp.Idle += (_, _) => OnIdle();
    }

    /// <summary>The clashes that a test has found, as they were at its last finished run.</summary>
    public static IReadOnlyList<Clash> Clashes(RhinoDoc doc, Guid test) =>
        StateOf(doc).Results.GetValueOrDefault(test) is { } list ? list : [];

    /// <summary>The message of the last run of a test that failed, or null.</summary>
    public static string? Failure(RhinoDoc doc, Guid test) => StateOf(doc).Failures.GetValueOrDefault(test);

    /// <summary>Goes up when a run finishes.</summary>
    public static int Version(RhinoDoc doc) => StateOf(doc).Version;

    /// <summary>Whether a test has a run that is still going.</summary>
    public static bool IsChecking(RhinoDoc doc, Guid test) => StateOf(doc).Runs.ContainsKey(test);

    /// <summary>Start or pause a test. Pausing stops its run at once and keeps its list as it was.</summary>
    public static void SetRunning(RhinoDoc doc, Guid test, bool running)
    {
        List<ClashTest> tests = [.. ClashTestStore.Load(doc)];
        int index = tests.FindIndex(t => t.Id == test);
        if (index < 0 || tests[index].Running == running)
        {
            return;
        }
        tests[index] = tests[index] with { Running = running };
        ClashTestStore.Save(doc, tests, null);
        if (!running)
        {
            Stop(StateOf(doc), test);
        }
        Refresh(doc);
    }

    /// <summary>Start the runs of the tests that are on, and stop the rest. Each run reads the model as it is now.</summary>
    public static void Refresh(RhinoDoc doc)
    {
        DocState state = StateOf(doc);
        foreach (Guid id in state.Runs.Keys.ToList())
        {
            Stop(state, id);
        }
        List<ClashTest> running = [.. ClashTestStore.Load(doc).Where(t => t.Running && t.Problem() is null)];
        if (running.Count == 0)
        {
            return;
        }
        List<ClashObject> all = state.Cache.Gather(doc);
        foreach (ClashTest test in running)
        {
            Launch(doc, test, all.Where(o => ClashObjects.Passes(o, test.A)).ToList(), all.Where(o => ClashObjects.Passes(o, test.B)).ToList());
        }
    }

    /// <summary>Start one run in the background. Internal, so that a test can start a run with objects of its own.</summary>
    internal static void Launch(RhinoDoc doc, ClashTest test, List<ClashObject> a, List<ClashObject> b)
    {
        DocState state = StateOf(doc);
        Stop(state, test.Id);
        state.Failures.Remove(test.Id);
        CancellationTokenSource source = new();
        state.Runs[test.Id] = source;
        CancellationToken token = source.Token;
        double tolerance = doc.ModelAbsoluteTolerance;
        Task.Run(() => Check(state, test, a, b, tolerance, token));
    }

    /// <summary>Stop every run and forget the document. Used when it closes.</summary>
    public static void Forget(RhinoDoc doc)
    {
        if (States.Remove(doc.RuntimeSerialNumber, out DocState? state))
        {
            foreach (CancellationTokenSource source in state.Runs.Values)
            {
                source.Cancel();
            }
        }
        Dirty.Remove(doc.RuntimeSerialNumber);
        ClashDisplay.Clear(doc);
    }

    /// <summary>Forget a test's results and stop its run, when the test is deleted.</summary>
    public static void Drop(RhinoDoc doc, Guid test)
    {
        DocState state = StateOf(doc);
        Stop(state, test);
        state.Results.Remove(test);
        state.Failures.Remove(test);
    }

    private static void Check(DocState state, ClashTest test, List<ClashObject> a, List<ClashObject> b, double tolerance, CancellationToken token)
    {
        try
        {
            List<Clash> found = ClashFinder.Run(test, a, b, tolerance, token);
            if (token.IsCancellationRequested)
            {
                return;
            }
            Action done = () => Finish(state, test.Id, token, found);
            RhinoApp.InvokeOnUiThread(done);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            string message = e.Message;
            Action failed = () => Fail(state, test.Id, token, message);
            RhinoApp.InvokeOnUiThread(failed);
        }
    }

    /// <summary>Whether a run is still the current one of its test: not cancelled, and not replaced.</summary>
    private static bool IsCurrent(DocState state, Guid test, CancellationToken token) =>
        !token.IsCancellationRequested && state.Runs.TryGetValue(test, out CancellationTokenSource? current) && current.Token == token;

    private static void Finish(DocState state, Guid test, CancellationToken token, List<Clash> found)
    {
        if (!IsCurrent(state, test, token))
        {
            return;
        }
        state.Runs.Remove(test);
        state.Results[test] = found;
        state.Failures.Remove(test);
        state.Version++;
        Changed?.Invoke();
    }

    /// <summary>A run that threw: its list is empty, and the test shows that it failed, with the message.</summary>
    private static void Fail(DocState state, Guid test, CancellationToken token, string message)
    {
        if (!IsCurrent(state, test, token))
        {
            return;
        }
        state.Runs.Remove(test);
        state.Results[test] = [];
        state.Failures[test] = message;
        state.Version++;
        Changed?.Invoke();
    }

    private static void Stop(DocState state, Guid test)
    {
        if (state.Runs.Remove(test, out CancellationTokenSource? source))
        {
            source.Cancel();
        }
    }

    /// <summary>A change: the document waits for the model to be still, and a shown clash is cleared, since it may be gone.</summary>
    private static void Touch(RhinoDoc? doc)
    {
        if (doc is null)
        {
            return;
        }
        Dirty[doc.RuntimeSerialNumber] = (doc, DateTime.UtcNow);
        ClashDisplay.Clear(doc);
    }

    private static void OnIdle()
    {
        RhinoDoc? active = RhinoDoc.ActiveDoc;
        if (active is not null && active.RuntimeSerialNumber != lastActive)
        {
            lastActive = active.RuntimeSerialNumber;
            Dirty[lastActive] = (active, DateTime.MinValue);
        }
        foreach ((uint serial, (RhinoDoc doc, DateTime since)) in Dirty.ToList())
        {
            if (DateTime.UtcNow - since < Quiet)
            {
                continue;
            }
            Dirty.Remove(serial);
            Refresh(doc);
        }
    }

    private static DocState StateOf(RhinoDoc doc)
    {
        if (!States.TryGetValue(doc.RuntimeSerialNumber, out DocState? state))
        {
            state = States[doc.RuntimeSerialNumber] = new DocState();
        }
        return state;
    }

    /// <summary>The object copies of a document, for tests that count how many were copied again.</summary>
    internal static int CopiedLastTime(RhinoDoc doc) => StateOf(doc).Cache.Copied;
}
