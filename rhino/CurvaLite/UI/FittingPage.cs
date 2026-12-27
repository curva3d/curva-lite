using Eto.Drawing;
using Eto.Forms;

namespace CurvaLite.UI;

/// <summary>Something that looks different where there is little room beside each other.</summary>
internal interface IFitting
{
    /// <param name="width">How wide the page is that it is on.</param>
    void Fit(int width);
}

/// <summary>
/// A page of the Properties panel, or what is in a panel. It is exactly as wide as the panel, whatever width the user gives
/// that, and scrolls when it is higher.
/// </summary>
internal sealed class FittingPage : Scrollable
{
    /// <summary>How wide a scroll bar is.</summary>
    private const int Bar = 18;

    /// <summary>How wide a list starts. It is less than the narrowest panel, and grows with it.</summary>
    private const int ListStart = 150;

    private readonly int? least;
    private bool isFitting;

    /// <param name="inside">What is on the page.</param>
    /// <param name="least">
    /// For something with a list that takes the height that is left: how high it has to be at least. Else it is as high as it needs.
    /// </param>
    public FittingPage(Control inside, int? least = null)
    {
        this.least = least;
        Border = BorderType.None;
        // Without this, what is inside gets the width that it would like to have, and reaches out of the panel.
        ExpandContentWidth = false;
        ExpandContentHeight = false;
        StartLists(inside);
        Content = inside;
        SizeChanged += (_, _) => Fit();
        Load += (_, _) => Fit();
    }

    /// <summary>Show something else.</summary>
    public void Show(Control inside)
    {
        StartLists(inside);
        Content = inside;
        Fit();
    }

    /// <summary>Give each list a width to start with. In a page that scrolls, a list without one shows no columns and no rows until its size changes.</summary>
    private static void StartLists(Control inside)
    {
        foreach (GridView list in inside is Container container ? container.Children.OfType<GridView>() : [])
        {
            if (list.Width <= 0)
            {
                list.Width = ListStart;
            }
        }
    }

    /// <summary>Arrange what is inside for the width of now. A part that folds changes the height, and so whether there is a scroll bar.</summary>
    public void Fit()
    {
        if (isFitting || Width <= Bar || Content is not { } inside)
        {
            return;
        }
        isFitting = true;
        Arrange(inside, Width);
        if ((least ?? inside.GetPreferredSize(new SizeF(Width, float.PositiveInfinity)).Height) > Height)
        {
            Arrange(inside, Width - Bar);
        }
        if (least is { } height)
        {
            inside.Height = Math.Max(height, Height);
        }
        isFitting = false;
    }

    private static void Arrange(Control inside, int width)
    {
        IEnumerable<Control> all = inside is Container container ? container.Children.Prepend(inside) : [inside];
        foreach (IFitting part in all.OfType<IFitting>().ToArray())
        {
            part.Fit(width);
        }
        inside.Width = width;
    }
}
