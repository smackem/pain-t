using PainT.Core;
using PainT.Core.Persistence;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class LayerTests
{
    private static Document ThreeLayers()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        doc.Layers[0].Name = "Bottom";
        doc.Layers[0].Pixels.Fill(new Rgba32(255, 0, 0, 255));
        var mid = doc.CreateLayer("Middle");
        mid.Pixels.Fill(new IntRect(0, 0, 4, 2), new Rgba32(0, 255, 0, 255));
        var top = doc.CreateLayer("Top");
        top.Pixels.Fill(new IntRect(0, 0, 2, 4), new Rgba32(0, 0, 255, 255));
        doc.History.Clear();
        return doc;
    }

    private static string[] Names(Document d) => d.Layers.Select(l => l.Name).ToArray();

    [Fact]
    public void CreateLayer_InsertsAboveActive_AndIsUndoable()
    {
        var doc = ThreeLayers();
        doc.ActiveLayerIndex = 0;
        var layer = doc.CreateLayer();
        Assert.Equal(["Bottom", "Layer 4", "Middle", "Top"], Names(doc));
        Assert.Same(layer, doc.ActiveLayer);
        Assert.Equal(1, doc.ActiveLayerIndex);

        doc.History.Undo();
        Assert.Equal(["Bottom", "Middle", "Top"], Names(doc));
        Assert.Equal(0, doc.ActiveLayerIndex);
        doc.History.Redo();
        Assert.Equal(["Bottom", "Layer 4", "Middle", "Top"], Names(doc));
        Assert.Same(layer, doc.ActiveLayer);
    }

    [Fact]
    public void DeleteLayer_KeepsPixelsForUndo()
    {
        var doc = ThreeLayers();
        var middle = doc.Layers[1];
        var pixels = (byte[])middle.Pixels.Data.Clone();
        Assert.True(doc.DeleteLayer(1));
        Assert.Equal(["Bottom", "Top"], Names(doc));
        Assert.Equal(0, doc.ActiveLayerIndex);

        doc.History.Undo();
        Assert.Same(middle, doc.Layers[1]);
        Assert.Equal(pixels, doc.Layers[1].Pixels.Data);
        Assert.Equal(2, doc.ActiveLayerIndex);
        doc.History.Redo();
        Assert.Equal(["Bottom", "Top"], Names(doc));
    }

    [Fact]
    public void DeleteLayer_LastRemainingLayerIsProtected()
    {
        var doc = Document.Create(4, 4, Rgba32.White);
        Assert.False(doc.DeleteLayer(0));
        Assert.Single(doc.Layers);
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void DuplicateLayer_CopiesPixelsAndProperties()
    {
        var doc = ThreeLayers();
        doc.Layers[1].Opacity = 0.4;
        doc.Layers[1].Visible = false;
        doc.Layers[1].BlendMode = LayerBlendMode.Divide;
        var copy = doc.DuplicateLayer(1);
        Assert.Equal(["Bottom", "Middle", "Middle copy", "Top"], Names(doc));
        Assert.Equal(doc.Layers[1].Pixels.Data, copy.Pixels.Data);
        Assert.NotSame(doc.Layers[1].Pixels, copy.Pixels);
        Assert.Equal(0.4, copy.Opacity);
        Assert.Equal(LayerBlendMode.Divide, copy.BlendMode);
        Assert.False(copy.Visible);
        Assert.Same(copy, doc.ActiveLayer);

        copy.Pixels.SetPixel(0, 0, Rgba32.White);
        Assert.NotEqual(doc.Layers[1].Pixels.Data, copy.Pixels.Data);
        doc.History.Undo();
        Assert.Equal(3, doc.Layers.Count);
    }

    [Fact]
    public void SetLayerBlendMode_IsUndoableAndInvalidatesComposite()
    {
        var doc = Document.Create(2, 2, Rgba32.White);
        var layer = doc.ActiveLayer!;
        var invalidated = new List<IntRect>();
        doc.Invalidated += invalidated.Add;

        doc.SetLayerBlendMode(layer, LayerBlendMode.Multiply);

        Assert.Equal(LayerBlendMode.Multiply, layer.BlendMode);
        Assert.Equal(1, doc.History.UndoCount);
        Assert.Contains(doc.Bounds, invalidated);
        doc.History.Undo();
        Assert.Equal(LayerBlendMode.Normal, layer.BlendMode);
        doc.History.Redo();
        Assert.Equal(LayerBlendMode.Multiply, layer.BlendMode);
        Assert.Throws<ArgumentOutOfRangeException>(() => doc.SetLayerBlendMode(layer, (LayerBlendMode)999));
    }

    [Fact]
    public void MoveLayer_ReordersAndKeepsActiveLayer()
    {
        var doc = ThreeLayers();
        doc.ActiveLayerIndex = 2;
        Assert.True(doc.MoveLayer(2, 0));
        Assert.Equal(["Top", "Bottom", "Middle"], Names(doc));
        Assert.Equal("Top", doc.ActiveLayer!.Name);
        Assert.False(doc.MoveLayer(1, 1));
        Assert.False(doc.MoveLayer(0, 5));

        doc.History.Undo();
        Assert.Equal(["Bottom", "Middle", "Top"], Names(doc));
        Assert.Equal("Top", doc.ActiveLayer!.Name);
        doc.History.Redo();
        Assert.Equal(["Top", "Bottom", "Middle"], Names(doc));
    }

    [Fact]
    public void MergeLayerDown_CompositesAdjacentLayers_AndUndoRestoresThem()
    {
        var doc = Document.Create(2, 1, Rgba32.Transparent);
        var below = doc.Layers[0];
        below.Name = "Below";
        below.Pixels.Fill(new Rgba32(200, 30, 10, 255));
        var above = doc.CreateLayer("Above");
        above.Pixels.Fill(new Rgba32(10, 30, 220, 255));
        above.Opacity = 0.5;
        doc.History.Clear();

        using var compositor = new Compositor(doc);
        compositor.Refresh();
        var originalComposite = (byte[])compositor.Buffer.Clone();

        Assert.True(doc.MergeLayerDown(1));
        var merged = Assert.Single(doc.Layers);
        Assert.Equal("Below", merged.Name);
        Assert.Equal(1.0, merged.Opacity);
        Assert.True(merged.Visible);
        Assert.False(merged.Locked);
        Assert.Equal(0, doc.ActiveLayerIndex);
        compositor.Refresh();
        Assert.Equal(originalComposite, compositor.Buffer);

        doc.History.Undo();
        Assert.Equal(["Below", "Above"], Names(doc));
        Assert.Same(below, doc.Layers[0]);
        Assert.Same(above, doc.Layers[1]);
        Assert.Equal(1, doc.ActiveLayerIndex);
        compositor.Refresh();
        Assert.Equal(originalComposite, compositor.Buffer);

        doc.History.Redo();
        Assert.Same(merged, Assert.Single(doc.Layers));
        compositor.Refresh();
        Assert.Equal(originalComposite, compositor.Buffer);
    }

    [Fact]
    public void MergeLayerDown_AppliesUpperLayerBlendMode()
    {
        var doc = Document.Create(1, 1, new Rgba32(200, 100, 50, 255));
        var above = doc.CreateLayer("Above");
        above.Pixels.Fill(new Rgba32(100, 200, 50, 255));
        above.BlendMode = LayerBlendMode.Multiply;

        Assert.True(doc.MergeLayerDown(1));

        var merged = Assert.Single(doc.Layers);
        Assert.Equal(new Rgba32(78, 78, 10, 255), merged.Pixels.GetPixel(0, 0));
    }

    [Fact]
    public void MergeLayerDown_BottomLayerAndInvalidIndex_AreNoOps()
    {
        var doc = ThreeLayers();
        Assert.False(doc.MergeLayerDown(0));
        Assert.False(doc.MergeLayerDown(-1));
        Assert.False(doc.MergeLayerDown(doc.Layers.Count));
        Assert.Equal(3, doc.Layers.Count);
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void FlattenImage_CompositesVisibleLayersAndUndoRestoresStack()
    {
        var doc = Document.Create(2, 1, Rgba32.Transparent);
        var bottom = doc.Layers[0];
        bottom.Name = "Bottom";
        bottom.Pixels.Fill(new Rgba32(200, 20, 10, 192));
        bottom.Opacity = 0.75;
        var visible = doc.CreateLayer("Visible");
        visible.Pixels.Fill(new Rgba32(10, 180, 30, 160));
        visible.Opacity = 0.5;
        var hidden = doc.CreateLayer("Hidden");
        hidden.Pixels.Fill(new Rgba32(10, 20, 220, 255));
        hidden.Visible = false;
        doc.History.Clear();
        doc.ActiveLayerIndex = 1;

        var expectedPixels = (byte[])Flattener.Flatten(doc).Data.Clone();
        var originalLayers = doc.Layers.ToArray();

        Assert.True(doc.FlattenImage());
        var flattened = Assert.Single(doc.Layers);
        Assert.Equal("Background", flattened.Name);
        Assert.Equal(expectedPixels, flattened.Pixels.Data);
        Assert.Equal(0, doc.ActiveLayerIndex);

        doc.History.Undo();
        Assert.Equal(originalLayers, doc.Layers);
        Assert.Equal(1, doc.ActiveLayerIndex);
        Assert.Same(bottom, doc.Layers[0]);
        Assert.Same(visible, doc.Layers[1]);
        Assert.Same(hidden, doc.Layers[2]);

        doc.History.Redo();
        Assert.Same(flattened, Assert.Single(doc.Layers));
        Assert.Equal(expectedPixels, doc.ActiveLayer!.Pixels.Data);
    }

    [Fact]
    public void FlattenImage_WithSingleLayer_IsNoOp()
    {
        var doc = Document.Create(2, 1, Rgba32.White);
        Assert.False(doc.FlattenImage());
        Assert.Single(doc.Layers);
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void MergeAndFlatten_RejectMemoryOverLimitBeforeChangingLayers()
    {
        var mergeDocument = ThreeLayers();
        var mergeLayers = mergeDocument.Layers.ToArray();
        mergeDocument.MemoryLimitBytes = mergeDocument.LayerBytes;

        Assert.Throws<LimitExceededException>(() => mergeDocument.MergeLayerDown(1));
        Assert.Equal(mergeLayers, mergeDocument.Layers);
        Assert.False(mergeDocument.History.CanUndo);

        var flattenDocument = ThreeLayers();
        var flattenLayers = flattenDocument.Layers.ToArray();
        flattenDocument.MemoryLimitBytes = flattenDocument.LayerBytes;

        Assert.Throws<LimitExceededException>(() => flattenDocument.FlattenImage());
        Assert.Equal(flattenLayers, flattenDocument.Layers);
        Assert.False(flattenDocument.History.CanUndo);
    }

    [Fact]
    public void Properties_AreUndoable()
    {
        var doc = ThreeLayers();
        var layer = doc.Layers[1];
        doc.RenameLayer(layer, "  Sky ");
        doc.SetLayerVisible(layer, false);
        doc.SetLayerLocked(layer, true);
        doc.SetLayerOpacity(layer, 0.25);
        Assert.Equal(("Sky", false, true, 0.25), (layer.Name, layer.Visible, layer.Locked, layer.Opacity));
        Assert.Equal(4, doc.History.UndoCount);

        doc.History.Undo();
        Assert.Equal(1.0, layer.Opacity);
        doc.History.Undo();
        Assert.False(layer.Locked);
        doc.History.Undo();
        Assert.True(layer.Visible);
        doc.History.Undo();
        Assert.Equal("Middle", layer.Name);
        doc.History.Redo();
        Assert.Equal("Sky", layer.Name);
    }

    [Fact]
    public void Properties_NoOpChangesRecordNothing()
    {
        var doc = ThreeLayers();
        var layer = doc.Layers[1];
        doc.RenameLayer(layer, "Middle");
        doc.RenameLayer(layer, "   ");
        doc.SetLayerVisible(layer, true);
        doc.SetLayerOpacity(layer, 1.0);
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void OpacityPreview_CommitsOneStep()
    {
        var doc = ThreeLayers();
        var layer = doc.Layers[2];
        int changes = 0;
        doc.LayerPropertiesChanged += (_, _) => changes++;
        doc.PreviewLayerOpacity(layer, 0.9);
        doc.PreviewLayerOpacity(layer, 0.6);
        doc.PreviewLayerOpacity(layer, 0.3);
        Assert.False(doc.History.CanUndo);
        doc.CommitLayerOpacity(layer, 1.0);
        Assert.Equal(1, doc.History.UndoCount);
        Assert.Equal(3, changes);
        doc.History.Undo();
        Assert.Equal(1.0, layer.Opacity);
        doc.History.Redo();
        Assert.Equal(0.3, layer.Opacity);
    }

    [Fact]
    public void ActiveLayerSelection_DoesNotRaiseStructureChange()
    {
        var doc = ThreeLayers();
        int structure = 0, active = 0;
        doc.StructureChanged += (_, _) => structure++;
        doc.ActiveLayerChanged += (_, _) => active++;
        doc.ActiveLayerIndex = 0;
        Assert.Equal((0, 1), (structure, active));
        Assert.False(doc.History.CanUndo);
    }

    [Fact]
    public void Composite_AfterReorderHideAndOpacity_IsCorrect()
    {
        // AC-06: add three layers, reorder, hide one, change opacity.
        var doc = ThreeLayers();
        using var comp = new Compositor(doc);
        comp.Refresh();
        int Pixel(int x, int y, int c) => comp.Buffer[(((y * 4) + x) * 4) + c];

        // Order: Bottom red, Middle green (top half), Top blue (left half). Pixel (0,0) = blue.
        Assert.Equal(255, Pixel(0, 0, 0));
        Assert.Equal(0, Pixel(0, 0, 1));

        // Move Top below Middle: pixel (0,0) = green (B,G,R order => G index 1).
        doc.MoveLayer(2, 1);
        comp.Refresh();
        Assert.Equal(255, Pixel(0, 0, 1));
        Assert.Equal(0, Pixel(0, 0, 0));
        // Pixel (0,3) is outside Middle (rows 0-1) so blue shows.
        Assert.Equal(255, Pixel(0, 3, 0));

        // Hide Middle: pixel (0,0) shows blue.
        doc.SetLayerVisible(doc.Layers.Single(l => l.Name == "Middle"), false);
        comp.Refresh();
        Assert.Equal(255, Pixel(0, 0, 0));
        Assert.Equal(0, Pixel(0, 0, 1));

        // Top at 50%: pixel (0,0) is a blend of blue over red, (3,3) is plain red.
        doc.SetLayerOpacity(doc.Layers.Single(l => l.Name == "Top"), 0.5);
        comp.Refresh();
        Assert.InRange(Pixel(0, 0, 0), 127, 128);
        Assert.InRange(Pixel(0, 0, 2), 127, 128);
        Assert.Equal(255, Pixel(3, 3, 2));
        Assert.Equal(255, Pixel(0, 0, 3));

        // Undo everything back: hidden layer visible again.
        doc.History.Undo();
        doc.History.Undo();
        comp.Refresh();
        Assert.Equal(255, Pixel(0, 0, 1));
    }

    [Fact]
    public void Layers_RespectCountAndMemoryLimits()
    {
        var doc = new Document(4, 4) { MemoryLimitBytes = 4 * 4 * 4 * 2 };
        doc.AddLayer("a");
        doc.AddLayer("b");
        Assert.Throws<LimitExceededException>(() => doc.CreateLayer());
        Assert.Throws<LimitExceededException>(() => doc.DuplicateLayer(0));
        Assert.Equal(2, doc.Layers.Count);
    }

    [Fact]
    public void LayerHistoryEntries_CountRetainedLayerMemory()
    {
        var doc = Document.Create(64, 64, Rgba32.White);
        doc.CreateLayer();
        Assert.Equal(64L * 64 * 4, doc.History.UsedBytes);
    }

    [Fact]
    public void AddLayerWithHistory_RequiresMatchingSize()
    {
        var doc = Document.Create(4, 4, Rgba32.White);
        Assert.Throws<ArgumentException>(() => doc.AddLayerWithHistory(new Layer("x", new PixelBuffer(2, 2)), "x"));
    }
}
