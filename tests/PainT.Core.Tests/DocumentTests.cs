using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.Core.Tests;

public class DocumentTests
{
    [Fact]
    public void Create_MakesCleanDocumentWithBackgroundLayer()
    {
        var doc = Document.Create(10, 5, Rgba32.White);
        Assert.Equal(10, doc.Width);
        Assert.Single(doc.Layers);
        Assert.Equal("Background", doc.ActiveLayer!.Name);
        Assert.False(doc.IsDirty);
        Assert.Equal(Rgba32.White, doc.Layers[0].Pixels.GetPixel(9, 4));
    }

    [Fact]
    public void AddLayer_BecomesActiveAndMarksDirty()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        int dirtyEvents = 0;
        doc.DirtyChanged += (_, _) => dirtyEvents++;
        var layer = doc.AddLayer("Layer 2");
        Assert.Same(layer, doc.ActiveLayer);
        Assert.Equal(1, doc.ActiveLayerIndex);
        Assert.True(doc.IsDirty);
        Assert.Equal(1, dirtyEvents);
        doc.MarkClean();
        Assert.False(doc.IsDirty);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 5)]
    [InlineData(Limits.MaxDimension + 1, 10)]
    public void InvalidDimensions_AreRejectedBeforeAllocation(int w, int h)
    {
        Assert.Throws<LimitExceededException>(() => new Document(w, h));
        Assert.Throws<LimitExceededException>(() => new PixelBuffer(w, h));
    }

    [Fact]
    public void DocumentMemoryBudget_IsEnforced()
    {
        var doc = new Document(4, 4) { MemoryLimitBytes = 4 * 4 * 4 * 2 };
        doc.AddLayer("one");
        doc.AddLayer("two");
        Assert.Throws<LimitExceededException>(() => doc.AddLayer("three"));
        Assert.Equal(2, doc.Layers.Count);
    }

    [Fact]
    public void PixelBuffer_RegionRoundTrip()
    {
        var buf = new PixelBuffer(5, 5);
        buf.Fill(new IntRect(1, 1, 3, 2), new Rgba32(1, 2, 3, 4));
        var region = buf.CopyRegion(new IntRect(1, 1, 3, 2));
        var other = new PixelBuffer(5, 5);
        other.WriteRegion(new IntRect(1, 1, 3, 2), region);
        Assert.Equal(buf.Data, other.Data);
        Assert.Equal(Rgba32.Transparent, other.GetPixel(0, 0));
    }

    [Fact]
    public void SelectionMask_NoSelectionIsOpen()
    {
        var mask = new SelectionMask(4, 4);
        Assert.False(mask.HasSelection);
        Assert.Equal(255, mask.Coverage(2, 2));
        mask.SetRect(new IntRect(1, 1, 2, 2));
        Assert.True(mask.HasSelection);
        Assert.Equal(0, mask.Coverage(0, 0));
        Assert.Equal(255, mask.Coverage(1, 1));
        Assert.Equal(new IntRect(1, 1, 2, 2), mask.Bounds);
        mask.Clear();
        Assert.False(mask.HasSelection);
        Assert.Equal(new IntRect(0, 0, 4, 4), mask.Bounds);
    }

    [Fact]
    public void SelectionMask_InvertCreatesUndoableExplicitEmptySelection()
    {
        var doc = Document.Create(3, 2, Rgba32.Transparent);
        var mask = doc.Selection;
        mask.SetRect(new IntRect(1, 0, 1, 1), 128);

        Assert.True(doc.ChangeSelection("Invert Selection", selection => selection.Invert()));

        Assert.Equal(255, mask.Coverage(0, 0));
        Assert.Equal(127, mask.Coverage(1, 0));
        Assert.Equal(255, mask.Coverage(2, 0));
        doc.History.Undo();
        Assert.Equal(128, mask.Coverage(1, 0));
        doc.History.Redo();
        Assert.Equal(127, mask.Coverage(1, 0));

        doc.ChangeSelection("Select All", selection => selection.SelectAll());
        doc.ChangeSelection("Invert Selection", selection => selection.Invert());
        Assert.True(mask.HasSelection);
        Assert.True(mask.Bounds.IsEmpty);
        Assert.Equal(0, mask.Coverage(0, 0));

        var resized = mask.ResizeNearestNeighbour(4, 3);
        Assert.True(resized.HasSelection);
        Assert.True(resized.Bounds.IsEmpty);
        doc.History.Undo();
        Assert.Equal(255, mask.Coverage(0, 0));
        doc.History.Redo();
        Assert.Equal(0, mask.Coverage(0, 0));
    }

    [Fact]
    public void IntRect_IntersectAndUnion()
    {
        var a = new IntRect(0, 0, 10, 10);
        var b = new IntRect(5, 5, 10, 10);
        Assert.Equal(new IntRect(5, 5, 5, 5), a.Intersect(b));
        Assert.Equal(new IntRect(0, 0, 15, 15), a.Union(b));
        Assert.True(a.Intersect(new IntRect(20, 20, 2, 2)).IsEmpty);
        Assert.Equal(b, IntRect.Empty.Union(b));
    }
}
