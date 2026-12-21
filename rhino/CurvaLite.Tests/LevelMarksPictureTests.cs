using CurvaLite.Core;
using NUnit.Framework;
using Rhino;
using Rhino.Display;

namespace CurvaLite.Tests;

/// <summary>Pictures of the level marks and the scale symbol in a front view, to look at.</summary>
public sealed class LevelMarksPictureTests : PicturesTest
{
    [Test]
    public void FrontWithThreeLevels()
    {
        OnRhino.Do(() =>
        {
            Guid building = LevelStore.Of(Doc).List.Buildings[0].Id;
            LevelStore.Edit(Doc, LevelEdits.AddLevel(Guid.NewGuid(), building));
            LevelStore.Edit(Doc, LevelEdits.AddLevel(Guid.NewGuid(), building));
            Doc.Views.ActiveView = Doc.Views.FirstOrDefault(v => v.ActiveViewport.Name == "Front") ?? Doc.Views.ActiveView;
            RhinoViewport view = Doc.Views.ActiveView.ActiveViewport;
            view.SetProjection(DefinedViewportProjection.Front, "Front", true);
            view.ZoomExtents();
        });
        Save("level-marks-front", "Front", "Shaded");
    }
}
