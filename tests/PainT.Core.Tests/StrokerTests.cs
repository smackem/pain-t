using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class StrokerTests
{
    private static (Document Doc, Layer Layer) NewDoc(int w = 100, int h = 100)
    {
        var doc = Document.Create(w, h, Rgba32.Transparent);
        return (doc, doc.ActiveLayer!);
    }

    private static void Stroke(Document doc, Layer layer, StrokeOptions options, params (double X, double Y)[] points)
    {
        var tx = doc.History.BeginLayerEdit("Stroke", layer);
        var stroker = new Stroker(doc, tx, options);
        stroker.Begin(points[0].X, points[0].Y);
        foreach (var p in points.Skip(1))
        {
            stroker.LineTo(p.X, p.Y);
        }

        stroker.End();
        tx.Commit();
    }

    private static bool IsOpaque(PixelBuffer b, int x, int y) => b.GetPixel(x, y).A != 0;

    [Fact]
    public void Pen_Width1_SingleClickPaintsExactlyOnePixel()
    {
        var (doc, layer) = NewDoc();
        Stroke(doc, layer, new StrokeOptions(new Rgba32(255, 0, 0, 255), 1, 1, true), (10.3, 20.7));
        int count = 0;
        for (int y = 0; y < 100; y++)
        {
            for (int x = 0; x < 100; x++)
            {
                if (IsOpaque(layer.Pixels, x, y))
                {
                    count++;
                    Assert.Equal((10, 20), (x, y));
                }
            }
        }

        Assert.Equal(1, count);
        Assert.Equal(new Rgba32(255, 0, 0, 255), layer.Pixels.GetPixel(10, 20));
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(3, 9)]
    public void Pen_SmallWidths_PaintExpectedBlocks(int width, int expectedPixels)
    {
        var (doc, layer) = NewDoc(20, 20);
        Stroke(doc, layer, new StrokeOptions(Rgba32.Black, width, 1, true), (10.2, 10.2));
        int count = 0;
        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                count += IsOpaque(layer.Pixels, x, y) ? 1 : 0;
            }
        }

        Assert.Equal(expectedPixels, count);
    }

    [Fact]
    public void FastPenStroke_LeavesNoGaps()
    {
        var (doc, layer) = NewDoc(200, 200);
        // A single huge jump, like a very fast pointer movement between two samples.
        Stroke(doc, layer, new StrokeOptions(Rgba32.Black, 1, 1, true), (2, 3), (180, 120));

        for (int x = 2; x <= 180; x++)
        {
            var ys = Enumerable.Range(0, 200).Where(y => IsOpaque(layer.Pixels, x, y)).ToList();
            Assert.NotEmpty(ys);
            if (x > 2)
            {
                var prev = Enumerable.Range(0, 200).Where(y => IsOpaque(layer.Pixels, x - 1, y)).ToList();
                // 8-connected: some pixel of this column touches a pixel of the previous column.
                Assert.Contains(ys, y => prev.Any(p => Math.Abs(p - y) <= 1));
            }
        }
    }

    [Fact]
    public void Brush_FastMove_IsContinuous()
    {
        var (doc, layer) = NewDoc(300, 100);
        Stroke(doc, layer, new StrokeOptions(Rgba32.Black, 10, 1, false), (10, 50), (280, 50));
        for (int x = 10; x <= 280; x++)
        {
            Assert.Equal(255, layer.Pixels.GetPixel(x, 50).A);
            Assert.Equal(255, layer.Pixels.GetPixel(x, 48).A);
        }
    }

    [Fact]
    public void Brush_Opacity_DoesNotAccumulateWithinOneStroke()
    {
        var (doc, layer) = NewDoc(100, 100);
        // Back-and-forth over the same area in a single stroke.
        Stroke(doc, layer, new StrokeOptions(Rgba32.Black, 20, 0.5, false), (20, 50), (80, 50), (20, 50), (80, 50));
        int a = layer.Pixels.GetPixel(50, 50).A;
        Assert.InRange(a, 127, 129);
    }

    [Fact]
    public void Brush_SeparateStrokes_Accumulate()
    {
        var (doc, layer) = NewDoc(100, 100);
        var options = new StrokeOptions(Rgba32.Black, 20, 0.5, false);
        Stroke(doc, layer, options, (20, 50), (80, 50));
        Stroke(doc, layer, options, (20, 50), (80, 50));
        Assert.InRange(layer.Pixels.GetPixel(50, 50).A, 190, 192);
    }

    [Fact]
    public void Stroke_IsClippedBySelectionMask()
    {
        var (doc, layer) = NewDoc(100, 100);
        doc.Selection.SetRect(new IntRect(40, 0, 20, 100));
        Stroke(doc, layer, new StrokeOptions(Rgba32.Black, 5, 1, true), (5, 50), (95, 50));
        Assert.Equal(0, layer.Pixels.GetPixel(30, 50).A);
        Assert.Equal(255, layer.Pixels.GetPixel(50, 50).A);
        Assert.Equal(0, layer.Pixels.GetPixel(70, 50).A);
    }

    [Fact]
    public void StrokeNearEdge_IsClippedToCanvas()
    {
        var (doc, layer) = NewDoc(20, 20);
        Stroke(doc, layer, new StrokeOptions(Rgba32.Black, 30, 1, false), (-10, -10), (30, 30));
        Assert.Equal(255, layer.Pixels.GetPixel(0, 0).A);
        Assert.Equal(255, layer.Pixels.GetPixel(19, 19).A);
    }

    [Fact]
    public void OverlappingStrokes_UndoRedoRestoreExactPixels()
    {
        var (doc, layer) = NewDoc(120, 120);
        var empty = (byte[])layer.Pixels.Data.Clone();

        Stroke(doc, layer, new StrokeOptions(new Rgba32(255, 0, 0, 255), 6, 1, true), (10, 10), (110, 100));
        var afterPen = (byte[])layer.Pixels.Data.Clone();
        Stroke(doc, layer, new StrokeOptions(new Rgba32(0, 0, 255, 255), 25, 0.6, false), (15, 100), (105, 15));
        var afterBrush = (byte[])layer.Pixels.Data.Clone();

        Assert.NotEqual(afterPen, afterBrush);
        Assert.Equal(2, doc.History.UndoCount);

        doc.History.Undo();
        Assert.Equal(afterPen, layer.Pixels.Data);
        doc.History.Undo();
        Assert.Equal(empty, layer.Pixels.Data);
        doc.History.Redo();
        Assert.Equal(afterPen, layer.Pixels.Data);
        doc.History.Redo();
        Assert.Equal(afterBrush, layer.Pixels.Data);
    }

    [Fact]
    public void Transaction_Rollback_RestoresPixels()
    {
        var (doc, layer) = NewDoc(50, 50);
        var before = (byte[])layer.Pixels.Data.Clone();
        var tx = doc.History.BeginLayerEdit("Stroke", layer);
        var stroker = new Stroker(doc, tx, new StrokeOptions(Rgba32.Black, 10, 1, false));
        stroker.Begin(25, 25);
        stroker.LineTo(40, 40);
        Assert.NotEqual(before, layer.Pixels.Data);
        tx.Rollback();
        Assert.Equal(before, layer.Pixels.Data);
        Assert.Equal(0, doc.History.UndoCount);
    }

    [Fact]
    public void Stroke_InvalidatesChangedRegion()
    {
        var (doc, layer) = NewDoc(100, 100);
        IntRect dirty = IntRect.Empty;
        doc.Invalidated += r => dirty = dirty.Union(r);
        Stroke(doc, layer, new StrokeOptions(Rgba32.Black, 4, 1, true), (20, 20), (40, 20));
        Assert.True(dirty.X <= 18 && dirty.Right >= 42);
        Assert.True(dirty.Area < 100 * 100);
    }
}
