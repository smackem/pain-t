using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class FillSelectionTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);
    private static readonly Rgba32 Blue = new(0, 0, 255, 255);
    private static readonly Rgba32 Black = new(0, 0, 0, 255);

    /// <summary>A white 40x40 canvas with a closed black rectangle outline from (10,10) to (29,29).</summary>
    private static (Document Doc, Layer Layer) BoxedCanvas(Rgba32? border = null)
    {
        var doc = Document.Create(40, 40, Rgba32.White);
        var layer = doc.ActiveLayer!;
        var b = border ?? Black;
        for (int i = 10; i <= 29; i++)
        {
            layer.Pixels.SetPixel(i, 10, b);
            layer.Pixels.SetPixel(i, 29, b);
            layer.Pixels.SetPixel(10, i, b);
            layer.Pixels.SetPixel(29, i, b);
        }

        return (doc, layer);
    }

    private static void DoFill(Document doc, Layer layer, int x, int y, Rgba32 color, int tolerance)
    {
        var region = FloodFill.Region(layer.Pixels, x, y, tolerance, doc.Selection);
        var tx = doc.History.BeginLayerEdit("Fill", layer);
        PixelOps.Fill(doc, tx, region, color);
        tx.Commit();
    }

    [Fact]
    public void Fill_AtToleranceZero_StaysInsideBoundedRegion()
    {
        var (doc, layer) = BoxedCanvas();
        DoFill(doc, layer, 20, 20, Red, 0);

        for (int y = 0; y < 40; y++)
        {
            for (int x = 0; x < 40; x++)
            {
                bool inside = x is > 10 and < 29 && y is > 10 and < 29;
                var expected = inside ? Red : (x is >= 10 and <= 29 && y is >= 10 and <= 29 ? Black : Rgba32.White);
                Assert.True(expected == layer.Pixels.GetPixel(x, y), $"pixel {x},{y}");
            }
        }
    }

    [Fact]
    public void Fill_DoesNotLeakThroughDifferentlyColouredBoundary_AtToleranceZero()
    {
        // A boundary that is nearly white (differs by 1) still blocks a tolerance-0 fill.
        var (doc, layer) = BoxedCanvas(new Rgba32(254, 255, 255, 255));
        DoFill(doc, layer, 20, 20, Red, 0);
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(2, 2));
        Assert.Equal(Red, layer.Pixels.GetPixel(20, 20));
    }

    [Fact]
    public void Fill_WithTolerance_CrossesSimilarColours()
    {
        var (doc, layer) = BoxedCanvas(new Rgba32(254, 255, 255, 255));
        DoFill(doc, layer, 20, 20, Red, 5);
        Assert.Equal(Red, layer.Pixels.GetPixel(2, 2));
        Assert.Equal(Red, layer.Pixels.GetPixel(10, 10));
    }

    [Fact]
    public void Fill_IsFourConnected_DoesNotCrossDiagonalGaps()
    {
        var doc = Document.Create(6, 6, Rgba32.White);
        var layer = doc.ActiveLayer!;
        for (int i = 0; i < 6; i++)
        {
            layer.Pixels.SetPixel(i, 5 - i, Black);
        }

        var region = FloodFill.Region(layer.Pixels, 0, 0, 0);
        Assert.Equal(15, region.Count);
        Assert.Equal(0, region.Mask[(5 * 6) + 5]);
    }

    [Fact]
    public void Fill_OutsideCanvas_IsEmpty()
    {
        var doc = Document.Create(5, 5, Rgba32.White);
        Assert.True(FloodFill.Region(doc.ActiveLayer!.Pixels, -1, 0, 0).IsEmpty);
        Assert.True(FloodFill.Region(doc.ActiveLayer.Pixels, 5, 5, 0).IsEmpty);
    }

    [Fact]
    public void Fill_TransparentPixelsMatchRegardlessOfColourChannels()
    {
        var doc = Document.Create(4, 1, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 0, new Rgba32(200, 10, 10, 0));
        var region = FloodFill.Region(layer.Pixels, 0, 0, 0);
        Assert.Equal(4, region.Count);
    }

    [Fact]
    public void Fill_ConsidersAlpha()
    {
        var doc = Document.Create(4, 1, new Rgba32(10, 10, 10, 255));
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(2, 0, new Rgba32(10, 10, 10, 100));
        Assert.Equal(2, FloodFill.Region(layer.Pixels, 0, 0, 0).Count);
        Assert.Equal(1, FloodFill.Region(layer.Pixels, 2, 0, 0).Count);
    }

    [Fact]
    public void Fill_IsClippedBySelection_AndDoesNotEnterUnselectedPixels()
    {
        var doc = Document.Create(30, 10, Rgba32.White);
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(5, 0, 10, 10));
        DoFill(doc, layer, 7, 5, Red, 0);
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(4, 5));
        Assert.Equal(Red, layer.Pixels.GetPixel(5, 5));
        Assert.Equal(Red, layer.Pixels.GetPixel(14, 5));
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(15, 5));
    }

    [Fact]
    public void Fill_ClickOutsideSelection_ChangesNothing()
    {
        var doc = Document.Create(30, 10, Rgba32.White);
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(5, 0, 10, 10));
        DoFill(doc, layer, 25, 5, Red, 0);
        Assert.False(doc.History.CanUndo);
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(25, 5));
    }

    [Fact]
    public void Fill_UndoRedo_RestoresPixels()
    {
        var (doc, layer) = BoxedCanvas();
        var before = (byte[])layer.Pixels.Data.Clone();
        DoFill(doc, layer, 20, 20, Red, 0);
        var after = (byte[])layer.Pixels.Data.Clone();
        Assert.Equal(1, doc.History.UndoCount);
        doc.History.Undo();
        Assert.Equal(before, layer.Pixels.Data);
        doc.History.Redo();
        Assert.Equal(after, layer.Pixels.Data);
    }

    [Fact]
    public void Fill_WithTranslucentColour_BlendsOverExistingPixels()
    {
        var doc = Document.Create(4, 4, Rgba32.White);
        var layer = doc.ActiveLayer!;
        DoFill(doc, layer, 0, 0, new Rgba32(0, 0, 0, 128), 0);
        var px = layer.Pixels.GetPixel(2, 2);
        Assert.Equal(255, px.A);
        Assert.InRange(px.R, 126, 128);
    }

    [Fact]
    public void MagicWand_SelectsIrregularRegion_AndPaintAffectsOnlySelectedPixels()
    {
        // AC-03: an L-shaped region of colour Blue inside a white canvas.
        var doc = Document.Create(30, 30, Rgba32.White);
        var layer = doc.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(5, 5, 4, 20), Blue);
        layer.Pixels.Fill(new IntRect(5, 21, 20, 4), Blue);

        var region = MagicWand.Select(layer.Pixels, 6, 6, 0);
        doc.ChangeSelection("Magic Wand", m => MaskOps.ApplyRegion(m, region, SelectionMode.Replace));
        Assert.True(doc.Selection.HasSelection);
        Assert.Equal(4 * 20 + 16 * 4, region.Count);

        // Paint a thick stroke across the whole canvas.
        var tx = doc.History.BeginLayerEdit("Stroke", layer);
        var stroker = new Stroker(doc, tx, new StrokeOptions(Red, 8, 1, true));
        stroker.Begin(0, 15);
        stroker.LineTo(29, 15);
        stroker.End();
        tx.Commit();

        for (int y = 0; y < 30; y++)
        {
            for (int x = 0; x < 30; x++)
            {
                var px = layer.Pixels.GetPixel(x, y);
                bool selected = doc.Selection.Coverage(x, y) > 0;
                if (!selected)
                {
                    Assert.True(px == Rgba32.White || px == Blue, $"unselected pixel {x},{y} changed to {px}");
                }
            }
        }

        Assert.Equal(Red, layer.Pixels.GetPixel(6, 15));
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(15, 15));
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(20, 14));
    }

    [Fact]
    public void MaskOps_ReplaceAddSubtract_Rect()
    {
        var mask = new SelectionMask(20, 20);
        MaskOps.ApplyRect(mask, new IntRect(0, 0, 10, 10), SelectionMode.Replace);
        Assert.Equal(new IntRect(0, 0, 10, 10), mask.Bounds);

        MaskOps.ApplyRect(mask, new IntRect(5, 5, 10, 10), SelectionMode.Add);
        Assert.Equal(new IntRect(0, 0, 15, 15), mask.Bounds);
        Assert.Equal(255, mask.Coverage(12, 12));
        Assert.Equal(0, mask.Coverage(12, 2));

        MaskOps.ApplyRect(mask, new IntRect(0, 0, 8, 8), SelectionMode.Subtract);
        Assert.Equal(0, mask.Coverage(2, 2));
        Assert.Equal(255, mask.Coverage(9, 9));

        MaskOps.ApplyRect(mask, new IntRect(2, 2, 3, 3), SelectionMode.Replace);
        Assert.Equal(new IntRect(2, 2, 3, 3), mask.Bounds);
    }

    [Fact]
    public void MaskOps_AddOnNoSelection_BecomesTheSelection_SubtractOnNoSelection_IsNoOp()
    {
        var mask = new SelectionMask(10, 10);
        MaskOps.ApplyRect(mask, new IntRect(0, 0, 5, 5), SelectionMode.Subtract);
        Assert.False(mask.HasSelection);
        MaskOps.ApplyRect(mask, new IntRect(2, 2, 3, 3), SelectionMode.Add);
        Assert.Equal(new IntRect(2, 2, 3, 3), mask.Bounds);
    }

    [Fact]
    public void MaskOps_SubtractingEverything_LeavesNoSelection()
    {
        var mask = new SelectionMask(10, 10);
        MaskOps.ApplyRect(mask, new IntRect(2, 2, 3, 3), SelectionMode.Replace);
        MaskOps.ApplyRect(mask, new IntRect(0, 0, 10, 10), SelectionMode.Subtract);
        Assert.False(mask.HasSelection);
    }

    [Fact]
    public void MaskOps_Region_AddAndSubtract()
    {
        var doc = Document.Create(20, 5, Rgba32.White);
        var layer = doc.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(0, 0, 5, 5), Red);
        layer.Pixels.Fill(new IntRect(10, 0, 5, 5), Red);
        var mask = new SelectionMask(20, 5);
        MaskOps.ApplyRegion(mask, MagicWand.Select(layer.Pixels, 1, 1, 0), SelectionMode.Replace);
        MaskOps.ApplyRegion(mask, MagicWand.Select(layer.Pixels, 11, 1, 0), SelectionMode.Add);
        Assert.Equal(255, mask.Coverage(2, 2));
        Assert.Equal(255, mask.Coverage(12, 2));
        Assert.Equal(0, mask.Coverage(7, 2));
        MaskOps.ApplyRegion(mask, MagicWand.Select(layer.Pixels, 1, 1, 0), SelectionMode.Subtract);
        Assert.Equal(0, mask.Coverage(2, 2));
        Assert.Equal(255, mask.Coverage(12, 2));
    }

    [Fact]
    public void MaskOps_Translate_MovesMaskOnly()
    {
        var mask = new SelectionMask(10, 10);
        mask.SetRect(new IntRect(2, 2, 3, 3));
        MaskOps.Translate(mask, 3, 1);
        Assert.Equal(new IntRect(5, 3, 3, 3), mask.Bounds);
        MaskOps.Translate(mask, 10, 0);
        Assert.False(mask.HasSelection);
    }

    [Fact]
    public void ChangeSelection_IsUndoableAndRedoable()
    {
        var doc = Document.Create(20, 20, Rgba32.Transparent);
        Assert.True(doc.ChangeSelection("Rectangle Select", m => MaskOps.ApplyRect(m, new IntRect(2, 2, 5, 5), SelectionMode.Replace)));
        Assert.True(doc.ChangeSelection("Select All", m => m.SelectAll()));
        int events = 0;
        doc.SelectionChanged += (_, _) => events++;

        doc.History.Undo();
        Assert.Equal(new IntRect(2, 2, 5, 5), doc.Selection.Bounds);
        doc.History.Undo();
        Assert.False(doc.Selection.HasSelection);
        doc.History.Redo();
        Assert.Equal(new IntRect(2, 2, 5, 5), doc.Selection.Bounds);
        doc.History.Redo();
        Assert.Equal(new IntRect(0, 0, 20, 20), doc.Selection.Bounds);
        Assert.Equal(4, events);
    }

    [Fact]
    public void ChangeSelection_WithoutChange_RecordsNothing()
    {
        var doc = Document.Create(10, 10, Rgba32.Transparent);
        Assert.False(doc.ChangeSelection("Deselect", m => m.Clear()));
        doc.ChangeSelection("Select", m => m.SetRect(new IntRect(1, 1, 2, 2)));
        Assert.False(doc.ChangeSelection("Same", m => m.SetRect(new IntRect(1, 1, 2, 2))));
        Assert.Equal(1, doc.History.UndoCount);
    }

    [Fact]
    public void MixedPixelAndSelectionHistory_UndoesInOrder_AndNewEditClearsRedo()
    {
        var doc = Document.Create(20, 20, Rgba32.White);
        var layer = doc.ActiveLayer!;
        doc.ChangeSelection("Select", m => m.SetRect(new IntRect(0, 0, 10, 10)));
        DoFill(doc, layer, 5, 5, Red, 0);
        doc.ChangeSelection("Deselect", m => m.Clear());

        Assert.Equal(3, doc.History.UndoCount);
        doc.History.Undo();
        Assert.Equal(new IntRect(0, 0, 10, 10), doc.Selection.Bounds);
        doc.History.Undo();
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(5, 5));
        Assert.True(doc.History.CanRedo);

        doc.ChangeSelection("Select All", m => m.SelectAll());
        Assert.False(doc.History.CanRedo);
        Assert.Equal(2, doc.History.UndoCount);
    }

    [Fact]
    public void ClearSelected_ErasesOnlySelectedPixels_AndUndoes()
    {
        var doc = Document.Create(10, 10, Red);
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(2, 2, 4, 4));
        var tx = doc.History.BeginLayerEdit("Delete", layer);
        PixelOps.ClearSelected(doc, tx);
        tx.Commit();

        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(3, 3));
        Assert.Equal(Red, layer.Pixels.GetPixel(1, 1));
        Assert.Equal(Red, layer.Pixels.GetPixel(6, 6));
        doc.History.Undo();
        Assert.Equal(Red, layer.Pixels.GetPixel(3, 3));
    }

    [Fact]
    public void ClearSelected_WithoutSelection_ClearsWholeLayer()
    {
        var doc = Document.Create(6, 6, Red);
        var tx = doc.History.BeginLayerEdit("Delete", doc.ActiveLayer!);
        PixelOps.ClearSelected(doc, tx);
        tx.Commit();
        Assert.Equal(0, doc.ActiveLayer!.Pixels.GetPixel(5, 5).A);
        Assert.Equal(0, doc.ActiveLayer.Pixels.GetPixel(0, 0).A);
    }

    [Fact]
    public void FillSelection_RespectsPartialCoverageAndColorAlpha_AndUndoes()
    {
        var doc = Document.Create(3, 1, new Rgba32(0, 0, 255, 255));
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(0, 0, 1, 1), 128);
        doc.Selection.SetRect(new IntRect(1, 0, 1, 1), 255);
        var color = new Rgba32(255, 0, 0, 128);

        var tx = doc.History.BeginLayerEdit("Fill Selection", layer);
        PixelOps.FillSelection(doc, tx, color);
        tx.Commit();

        Assert.Equal(new Rgba32(64, 0, 191, 255), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(new Rgba32(128, 0, 127, 255), layer.Pixels.GetPixel(1, 0));
        Assert.Equal(new Rgba32(0, 0, 255, 255), layer.Pixels.GetPixel(2, 0));

        doc.History.Undo();
        Assert.Equal(new Rgba32(0, 0, 255, 255), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(new Rgba32(0, 0, 255, 255), layer.Pixels.GetPixel(1, 0));
        doc.History.Redo();
        Assert.Equal(new Rgba32(64, 0, 191, 255), layer.Pixels.GetPixel(0, 0));
    }

    [Fact]
    public void FillSelection_WithoutSelection_FillsWholeLayer()
    {
        var doc = Document.Create(2, 2, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        var color = new Rgba32(10, 20, 30, 128);
        var tx = doc.History.BeginLayerEdit("Fill Selection", layer);
        PixelOps.FillSelection(doc, tx, color);
        tx.Commit();

        Assert.Equal(color, layer.Pixels.GetPixel(0, 0));
        Assert.Equal(color, layer.Pixels.GetPixel(1, 1));
    }

    [Fact]
    public void SelectionOutline_Rectangle_HasFourSides()
    {
        var mask = new SelectionMask(20, 20);
        mask.SetRect(new IntRect(3, 4, 6, 5));
        var segments = SelectionOutline.Trace(mask);
        Assert.Equal(4, segments.Count);
        Assert.Contains(new OutlineSegment(3, 4, 9, 4), segments);
        Assert.Contains(new OutlineSegment(3, 9, 9, 9), segments);
        Assert.Contains(new OutlineSegment(3, 4, 3, 9), segments);
        Assert.Contains(new OutlineSegment(9, 4, 9, 9), segments);
    }

    [Fact]
    public void SelectionOutline_LShape_HasSixSides_AndNoneWithoutSelection()
    {
        var mask = new SelectionMask(20, 20);
        Assert.Empty(SelectionOutline.Trace(mask));
        mask.SetRect(new IntRect(0, 0, 4, 10));
        mask.SetRect(new IntRect(0, 6, 10, 4));
        var segments = SelectionOutline.Trace(mask);
        Assert.Equal(6, segments.Count);
        long length = segments.Sum(s => Math.Abs(s.X2 - s.X1) + Math.Abs(s.Y2 - s.Y1));
        Assert.Equal(40, length);
    }

    [Fact]
    public void SelectionOutline_SelectionTouchingCanvasEdge_IncludesEdge()
    {
        var mask = new SelectionMask(8, 8);
        mask.SelectAll();
        var segments = SelectionOutline.Trace(mask);
        Assert.Equal(4, segments.Count);
        Assert.Contains(new OutlineSegment(0, 0, 8, 0), segments);
        Assert.Contains(new OutlineSegment(8, 0, 8, 8), segments);
    }
}
