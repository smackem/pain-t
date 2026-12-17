using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.Core.Tests;

public class CanvasResizeTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);
    private static readonly Rgba32 Blue = new(0, 0, 255, 255);

    [Fact]
    public void ResizeCanvas_ExpansionKeepsTopLeftPixelsAndLeavesNewAreaTransparent()
    {
        var doc = Document.Create(2, 2, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, Red);
        layer.Pixels.SetPixel(1, 1, Blue);
        doc.Selection.SetRect(new IntRect(1, 1, 1, 1), 200);

        Assert.True(doc.ResizeCanvas(4, 3));

        Assert.Equal((4, 3), (doc.Width, doc.Height));
        Assert.Equal(Red, layer.Pixels.GetPixel(0, 0));
        Assert.Equal(Blue, layer.Pixels.GetPixel(1, 1));
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(3, 2));
        Assert.Equal(200, doc.Selection.Coverage(1, 1));
        Assert.Equal(0, doc.Selection.Coverage(3, 2));

        doc.History.Undo();
        Assert.Equal((2, 2), (doc.Width, doc.Height));
        Assert.Equal(Blue, layer.Pixels.GetPixel(1, 1));
        Assert.Equal(200, doc.Selection.Coverage(1, 1));
        doc.History.Redo();
        Assert.Equal((4, 3), (doc.Width, doc.Height));
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(3, 2));
    }

    [Fact]
    public void ResizeCanvas_ShrinkCropsBottomAndRightAndClearsFullyCroppedSelection()
    {
        var doc = Document.Create(3, 2, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 0, Blue);
        layer.Pixels.SetPixel(2, 1, Red);
        doc.Selection.SetRect(new IntRect(2, 1, 1, 1));

        doc.ResizeCanvas(2, 1);

        Assert.Equal((2, 1), (doc.Width, doc.Height));
        Assert.Equal(Blue, layer.Pixels.GetPixel(1, 0));
        Assert.False(doc.Selection.HasSelection);
        Assert.Equal(255, doc.Selection.Coverage(0, 0));
    }

    [Fact]
    public void ResizeCanvas_RejectsOverBudgetDimensionsWithoutChangingDocument()
    {
        var doc = Document.Create(2, 2, Rgba32.Transparent);
        doc.MemoryLimitBytes = 16;

        Assert.Throws<LimitExceededException>(() => doc.ResizeCanvas(3, 3));

        Assert.Equal((2, 2), (doc.Width, doc.Height));
        Assert.Equal(0, doc.History.UndoCount);
    }
}