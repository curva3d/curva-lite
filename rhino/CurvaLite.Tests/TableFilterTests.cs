using CurvaLite.Core;
using CurvaLite.UI;
using NUnit.Framework;

namespace CurvaLite.Tests;

/// <summary>The filters window of a table: a tick means shown, Apply keeps the window open, Cancel goes back.</summary>
public sealed class TableFilterTests : TablesTest
{
    [Test]
    public void ATickMeansShownApplyShowsAtOnceAndCancelGoesBack()
    {
        ThreeDoors();
        InPanel(p => p.New());
        Table table = Tables().Single();
        string layer = OnRhino.Get(() => Doc.Layers.First(l => !l.IsDeleted).FullPath);
        OnRhino.Do(() =>
        {
            DocumentModel model = Models.For(Doc);
            List<TableSettings> applied = [];
            using TableFilters window = new(Doc, table.Settings, ["Wide", "Narrow"], s =>
            {
                applied.Add(s);
                TablesPanel.SetFilters(model, table, s);
            });
            Assert.That(window.Current().IsFiltered, Is.False, "all are ticked at the start");
            window.Tick("styles", "Wide", false);
            window.Tick("layers", layer, false);
            window.Use();
            Assert.That(applied, Has.Count.EqualTo(1));
            Assert.That(applied[0].Styles, Is.EqualTo(new[] { "Wide" }), "what is not ticked is left out");
            Assert.That(applied[0].Layers, Is.EqualTo(new[] { layer }));
            Assert.That(model.Tables.All.Single().Settings.Styles, Is.EqualTo(new[] { "Wide" }), "the table shows it at once");
            window.Tick("styles", "Wide", true);
            window.Use();
            Assert.That(model.Tables.All.Single().Settings.Styles, Is.Empty);
            window.Tick("styles", "Narrow", false);
            window.Use();
            window.GoBack(false);
            Assert.That(model.Tables.All.Single().Settings.IsFiltered, Is.False, "Cancel puts back the filters from before");
        });
    }
}
