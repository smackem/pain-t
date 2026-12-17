using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public sealed class GradientOpsTests
{
    [Fact]
    public void DrawLinear_ProjectsAndClampsColors_AndIsUndoable()
    {
        var doc = Document.Create(5, 3, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        var transaction = doc.History.BeginLayerEdit("Gradient", layer);

        GradientOps.DrawLinear(doc, transaction, 0.5, 1.5, 4.5, 1.5, Rgba32.Black, Rgba32.White);
        transaction.Commit();

        Assert.Equal(Rgba32.Black, layer.Pixels.GetPixel(0, 1));
        Assert.Equal(new Rgba32(128, 128, 128, 255), layer.Pixels.GetPixel(2, 1));
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(4, 1));
        Assert.Equal(new Rgba32(128, 128, 128, 255), layer.Pixels.GetPixel(2, 0));
        Assert.Equal("Gradient", doc.History.UndoName);

        doc.History.Undo();
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(2, 1));
        doc.History.Redo();
        Assert.Equal(new Rgba32(128, 128, 128, 255), layer.Pixels.GetPixel(2, 1));
    }

    [Fact]
    public void DrawLinear_RespectsSelectionCoverageAndLeavesUnselectedPixelsUntouched()
    {
        var original = new Rgba32(0, 0, 255, 255);
        var doc = Document.Create(3, 1, original);
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(0, 0, 1, 1), 128);
        doc.Selection.SetRect(new IntRect(2, 0, 1, 1));
        var transaction = doc.History.BeginLayerEdit("Gradient", layer);

        GradientOps.DrawLinear(doc, transaction, 0.5, 0.5, 2.5, 0.5, Rgba32.Black, Rgba32.Black);
        transaction.Commit();

        Assert.Equal(new Rgba32(0, 0, 127, 255), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(original, layer.Pixels.GetPixel(1, 0));
        Assert.Equal(Rgba32.Black, layer.Pixels.GetPixel(2, 0));
    }

    [Fact]
    public void DrawLinear_InterpolatesAlphaWithoutTransparentEdgeColorBleed()
    {
        var doc = Document.Create(3, 1, Rgba32.Transparent);
        var transaction = doc.History.BeginLayerEdit("Gradient", doc.ActiveLayer!);

        GradientOps.DrawLinear(
            doc,
            transaction,
            0.5,
            0.5,
            2.5,
            0.5,
            new Rgba32(255, 0, 0, 255),
            new Rgba32(0, 0, 255, 0));

        Assert.Equal(new Rgba32(255, 0, 0, 127), doc.ActiveLayer!.Pixels.GetPixel(1, 0));
    }
}