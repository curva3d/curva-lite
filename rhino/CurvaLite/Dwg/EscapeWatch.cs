using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;

namespace CurvaLite.Dwg;

/// <summary>
/// Esc as Rhino reports it to this program, and not the keyboard of the whole computer: a key typed in another program does not
/// count. Long work runs on another thread while Rhino handles its messages (<see cref="GetCancel"/>), and Rhino's own
/// <see cref="RhinoApp.EscapeKeyPressed"/> event is heard too, for the time between two long parts.
/// </summary>
internal sealed class EscapeWatch : IDisposable
{
    private readonly RhinoDoc doc;

    public EscapeWatch(RhinoDoc doc)
    {
        this.doc = doc;
        RhinoApp.EscapeKeyPressed += OnEscape;
    }

    /// <summary>Whether Esc was pressed since this watch began.</summary>
    public bool Pressed { get; private set; }

    /// <summary>Run work on another thread and wait for it while Rhino stays alive. Esc stops it.</summary>
    /// <exception cref="OperationCanceledException">Esc was pressed.</exception>
    public T Wait<T>(Func<CancellationToken, T> work)
    {
        using GetCancel get = new();
        Task<T> task = Task.Run(() => work(get.Token));
        Result result = get.Wait(task, doc);
        // After Esc, Rhino does not wait for the end, but the work still uses its copies.
        T made;
        try
        {
            made = task.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            Pressed = true;
            throw;
        }
        if (result != Result.Success || Pressed)
        {
            Pressed = true;
            throw new OperationCanceledException("Esc was pressed.");
        }
        return made;
    }

    /// <summary>Ends with an exception when Esc was pressed.</summary>
    /// <exception cref="OperationCanceledException">Esc was pressed.</exception>
    public void Throw()
    {
        RhinoApp.Wait();
        if (Pressed)
        {
            throw new OperationCanceledException("Esc was pressed.");
        }
    }

    /// <inheritdoc/>
    public void Dispose() => RhinoApp.EscapeKeyPressed -= OnEscape;

    private void OnEscape(object? sender, EventArgs e) => Pressed = true;
}
