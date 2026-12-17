using PainT.Core;
using PainT.Core.Persistence;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class FilterOpsTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);
    private static readonly Rgba32 Black = new(0, 0, 0, 255);
    private static readonly Rgba32 White = new(255, 255, 255, 255);

    [Fact]
    public void InvertColors_PreservesAlphaAndRespectsPartialSelection_AndUndoes()
    {
        var doc = Document.Create(3, 1, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, new Rgba32(10, 20, 30, 40));
        layer.Pixels.SetPixel(1, 0, new Rgba32(100, 50, 0, 200));
        layer.Pixels.SetPixel(2, 0, new Rgba32(25, 35, 45, 55));
        doc.Selection.SetRect(new IntRect(0, 0, 1, 1), 128);
        doc.Selection.SetRect(new IntRect(1, 0, 1, 1));

        Apply(doc, FilterKind.InvertColors);

        Assert.Equal(new Rgba32(128, 128, 128, 40), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(new Rgba32(155, 205, 255, 200), layer.Pixels.GetPixel(1, 0));
        Assert.Equal(new Rgba32(25, 35, 45, 55), layer.Pixels.GetPixel(2, 0));
        Assert.Equal("Invert Colors", doc.History.UndoName);

        doc.History.Undo();
        Assert.Equal(new Rgba32(10, 20, 30, 40), layer.Pixels.GetPixel(0, 0));
        doc.History.Redo();
        Assert.Equal(new Rgba32(128, 128, 128, 40), layer.Pixels.GetPixel(0, 0));
    }

    [Fact]
    public void BlackAndWhite_UsesLuminanceAndKeepsAlpha()
    {
        var doc = Document.Create(1, 1, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, new Rgba32(255, 0, 0, 73));

        Apply(doc, FilterKind.BlackAndWhite);

        Assert.Equal(new Rgba32(76, 76, 76, 73), layer.Pixels.GetPixel(0, 0));
    }

    [Fact]
    public void BrightenAndDarken_UsePercentAmountAndPreserveAlpha()
    {
        var doc = Document.Create(1, 1, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, new Rgba32(100, 128, 0, 77));

        Apply(doc, FilterKind.Brighten, 50);
        Assert.Equal(new Rgba32(178, 192, 128, 77), layer.Pixels.GetPixel(0, 0));

        Apply(doc, FilterKind.Darken, 50);
        Assert.Equal(new Rgba32(89, 96, 64, 77), layer.Pixels.GetPixel(0, 0));
    }

    [Fact]
    public void GaussianBlur_RespectsSelectionAndRecordsOneUndoStep()
    {
        var doc = Document.Create(3, 3, Black);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 1, White);
        doc.Selection.SetRect(new IntRect(1, 1, 1, 1));

        Apply(doc, FilterKind.GaussianBlur, 1);

        var blurred = layer.Pixels.GetPixel(1, 1);
        Assert.InRange(blurred.R, (byte)150, (byte)170);
        Assert.Equal(255, blurred.A);
        Assert.Equal(Black, layer.Pixels.GetPixel(0, 0));
        Assert.Equal("Gaussian Blur", doc.History.UndoName);
        doc.History.Undo();
        Assert.Equal(White, layer.Pixels.GetPixel(1, 1));
        doc.History.Redo();
        Assert.Equal(blurred, layer.Pixels.GetPixel(1, 1));
    }

    [Fact]
    public void MedianBlur_RemovesAnIsolatedPixelAndRespectsSelection()
    {
        var doc = Document.Create(3, 3, Black);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 1, White);
        doc.Selection.SetRect(new IntRect(1, 1, 1, 1));

        Apply(doc, FilterKind.MedianBlur, 1);

        Assert.Equal(Black, layer.Pixels.GetPixel(1, 1));
        Assert.Equal(Black, layer.Pixels.GetPixel(0, 0));
        Assert.Equal("Median Blur", doc.History.UndoName);
        doc.History.Undo();
        Assert.Equal(White, layer.Pixels.GetPixel(1, 1));
        doc.History.Redo();
        Assert.Equal(Black, layer.Pixels.GetPixel(1, 1));
    }

    [Fact]
    public void BlurAndIntensityFilters_RejectInvalidParameters()
    {
        var doc = Document.Create(1, 1, Red);
        var layer = doc.ActiveLayer!;

        Assert.Throws<ArgumentOutOfRangeException>(() => Apply(doc, FilterKind.Brighten, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Apply(doc, FilterKind.MedianBlur, FilterOps.MaximumRadius + 1));
        Assert.Equal(0, doc.History.UndoCount);
        Assert.Equal(Red, layer.Pixels.GetPixel(0, 0));
    }

    [Fact]
    public void BlurFilters_RejectTemporaryMemoryOverBudgetBeforeEditing()
    {
        var doc = Document.Create(3, 3, Black);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 1, White);
        doc.MemoryLimitBytes = layer.Pixels.Data.LongLength;
        var transaction = doc.History.BeginLayerEdit("Gaussian Blur", layer);

        Assert.Throws<LimitExceededException>(() => PixelOps.ApplyFilter(doc, transaction, FilterKind.GaussianBlur, 1));

        transaction.Rollback();
        Assert.Equal(White, layer.Pixels.GetPixel(1, 1));
        Assert.Equal(0, doc.History.UndoCount);
    }

    private static void Apply(Document doc, FilterKind filter, int parameter = 0)
    {
        var transaction = doc.History.BeginLayerEdit(FilterName(filter), doc.ActiveLayer!);
        PixelOps.ApplyFilter(doc, transaction, filter, parameter);
        transaction.Commit();
    }

    private static string FilterName(FilterKind filter) => filter switch
    {
        FilterKind.InvertColors => "Invert Colors",
        FilterKind.BlackAndWhite => "Black and White",
        FilterKind.Brighten => "Brighten",
        FilterKind.Darken => "Darken",
        FilterKind.GaussianBlur => "Gaussian Blur",
        FilterKind.MedianBlur => "Median Blur",
        _ => filter.ToString(),
    };
}