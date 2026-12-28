using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>A sliding door and a sliding window, exported to IFC from Rhino and read back as text.</summary>
public sealed class IfcSlidingExportTests : TablesTest
{
    [Test]
    public void ASlidingDoorAndASlidingWindowAreWrittenAsSlidingInTheRealExport()
    {
        Wall(0, 0, 8, 0);
        OneAction(() => InWindow(ObjectKind.Door, draft => new DoorsDialog(Doc, draft), (w, _) => w.Type("opening", "sliding")));
        OneAction(() => InWindow(ObjectKind.Window, draft => new WindowsDialog(Doc, draft), (w, _) => w.Type("opening", "sliding")));
        Door(2, 0);
        Make($"_-Window _Style=One_leaf {WindowSize} _Elevation=0.9 5,0 5,1 _Enter", ObjectKind.Window);
        string path = Path.Combine(Path.GetTempPath(), $"curvalite-{Guid.NewGuid():N}.ifc");
        try
        {
            Type($"_-ExportToIFC _Enter \"{path}\"");
            string text = System.IO.File.ReadAllText(path);
            Assert.That(text, Does.Contain("SLIDING_TO_"), "the door is not written as sliding");
            Assert.That(text, Does.Contain("'Sliding window'"), "the window is not written as a sliding window");
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }
}
