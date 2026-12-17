using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class ClipboardOpsTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);

    [Fact]
    public void Copy_CropsToSelection_AndKeepsTransparency()
    {
        var doc = Document.Create(20, 20, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(5, 5, 4, 4), Red);
        layer.Pixels.SetPixel(6, 6, Rgba32.Transparent);
        layer.Pixels.SetPixel(7, 7, new Rgba32(0, 255, 0, 100));
        doc.Selection.SetRect(new IntRect(4, 4, 6, 6));

        var copy = ClipboardOps.Copy(doc, layer)!;
        Assert.Equal((6, 6), (copy.Width, copy.Height));
        Assert.Equal(0, copy.GetPixel(0, 0).A);
        Assert.Equal(Red, copy.GetPixel(1, 1));
        Assert.Equal(0, copy.GetPixel(2, 2).A);
        Assert.Equal(new Rgba32(0, 255, 0, 100), copy.GetPixel(3, 3));
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void Copy_WithoutSelection_CopiesWholeLayer()
    {
        var doc = Document.Create(8, 6, Red);
        var copy = ClipboardOps.Copy(doc, doc.ActiveLayer!)!;
        Assert.Equal((8, 6), (copy.Width, copy.Height));
        Assert.Equal(Red, copy.GetPixel(7, 5));
    }

    [Fact]
    public void Copy_IrregularSelection_ExcludesUnselectedPixels()
    {
        var doc = Document.Create(10, 10, Red);
        doc.Selection.SetRect(new IntRect(0, 0, 3, 3));
        doc.Selection.SetRect(new IntRect(1, 1, 1, 1), 0);
        var copy = ClipboardOps.Copy(doc, doc.ActiveLayer!)!;
        Assert.Equal(Red, copy.GetPixel(0, 0));
        Assert.Equal(0, copy.GetPixel(1, 1).A);
    }

    [Fact]
    public void Cut_CopiesAndClears_AsOneUndoStep()
    {
        var doc = Document.Create(10, 10, Red);
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(2, 2, 3, 3));
        var cut = ClipboardOps.Cut(doc, layer)!;
        Assert.Equal((3, 3), (cut.Width, cut.Height));
        Assert.Equal(Red, cut.GetPixel(1, 1));
        Assert.Equal(0, layer.Pixels.GetPixel(3, 3).A);
        Assert.Equal(Red, layer.Pixels.GetPixel(0, 0));
        Assert.Equal("Cut", doc.History.UndoName);
        doc.History.Undo();
        Assert.Equal(Red, layer.Pixels.GetPixel(3, 3));
    }

    [Fact]
    public void PasteAsNewLayer_PlacesPixelsAndKeepsAlpha_UndoRemovesLayer()
    {
        var doc = Document.Create(10, 10, Rgba32.White);
        var content = new PixelBuffer(3, 3);
        content.SetPixel(0, 0, new Rgba32(0, 0, 255, 128));
        content.SetPixel(1, 1, Red);

        var layer = ClipboardOps.PasteAsNewLayer(doc, content, 4, 5);
        Assert.Equal(2, doc.Layers.Count);
        Assert.Same(layer, doc.ActiveLayer);
        Assert.Equal(new Rgba32(0, 0, 255, 128), layer.Pixels.GetPixel(4, 5));
        Assert.Equal(Red, layer.Pixels.GetPixel(5, 6));
        Assert.Equal(0, layer.Pixels.GetPixel(6, 7).A);
        Assert.Equal(Rgba32.White, doc.Layers[0].Pixels.GetPixel(4, 5));

        doc.History.Undo();
        Assert.Single(doc.Layers);
        doc.History.Redo();
        Assert.Equal(2, doc.Layers.Count);
    }

    [Fact]
    public void PasteAsNewLayer_ContentLargerThanCanvas_IsClipped()
    {
        var doc = Document.Create(4, 4, Rgba32.White);
        var content = new PixelBuffer(10, 10);
        content.Fill(Red);
        var layer = ClipboardOps.PasteAsNewLayer(doc, content, -3, -3);
        Assert.Equal(Red, layer.Pixels.GetPixel(0, 0));
        Assert.Equal(0, layer.Pixels.GetPixel(3, 3).A == 255 ? 0 : 1);
    }

    [Fact]
    public void CopyThenPasteIntoAnotherLayer_RetainsTransparency()
    {
        // AC-07 at the document level.
        var doc = Document.Create(12, 12, Rgba32.Transparent);
        var source = doc.ActiveLayer!;
        source.Pixels.Fill(new IntRect(2, 2, 4, 4), Red);
        source.Pixels.SetPixel(3, 3, Rgba32.Transparent);
        doc.Selection.SetRect(new IntRect(2, 2, 4, 4));
        var copy = ClipboardOps.Copy(doc, source)!;

        var target = doc.CreateLayer("Target");
        var floating = FloatingSelection.FromPixels(doc, target, copy, 6, 6);
        floating.Commit();

        Assert.Equal(Red, target.Pixels.GetPixel(6, 6));
        Assert.Equal(0, target.Pixels.GetPixel(7, 7).A);
        Assert.Equal(0, source.Pixels.GetPixel(3, 3).A);
    }
}
