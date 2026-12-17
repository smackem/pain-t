using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class FloatingSelectionTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);
    private static readonly Rgba32 Blue = new(0, 0, 255, 255);

    private static (Document Doc, Layer Layer) RedSquare()
    {
        var doc = Document.Create(30, 30, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(2, 2, 4, 4), Red);
        doc.Selection.SetRect(new IntRect(2, 2, 4, 4));
        doc.History.Clear();
        return (doc, layer);
    }

    [Fact]
    public void MoveCommitUndoRedo_BehavesAsSpecified()
    {
        var (doc, layer) = RedSquare();
        var original = (byte[])layer.Pixels.Data.Clone();

        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.MoveTo(10, 12);
        Assert.Equal(0, layer.Pixels.GetPixel(3, 3).A);
        Assert.Equal(Red, layer.Pixels.GetPixel(11, 13));
        Assert.Equal(new IntRect(10, 12, 4, 4), doc.Selection.Bounds);

        Assert.True(floating.Commit());
        var committed = (byte[])layer.Pixels.Data.Clone();
        Assert.Equal(1, doc.History.UndoCount);
        Assert.Equal("Move Pixels", doc.History.UndoName);
        Assert.Equal(new IntRect(10, 12, 4, 4), doc.Selection.Bounds);

        doc.History.Undo();
        Assert.Equal(original, layer.Pixels.Data);
        Assert.Equal(new IntRect(2, 2, 4, 4), doc.Selection.Bounds);
        doc.History.Redo();
        Assert.Equal(committed, layer.Pixels.Data);
        Assert.Equal(new IntRect(10, 12, 4, 4), doc.Selection.Bounds);
    }

    [Fact]
    public void Cancel_RestoresLayerAndSelectionExactly_AfterMoveAndResize()
    {
        var (doc, layer) = RedSquare();
        layer.Pixels.Fill(new IntRect(20, 20, 5, 5), Blue);
        doc.History.Clear();
        var original = (byte[])layer.Pixels.Data.Clone();
        var originalMask = (byte[])doc.Selection.RawData!.Clone();

        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.MoveTo(19, 19);
        floating.SetDest(new IntRect(18, 18, 9, 9));
        floating.SetDest(new IntRect(-3, 5, 2, 3));
        floating.Cancel();

        Assert.Equal(original, layer.Pixels.Data);
        Assert.Equal(originalMask, doc.Selection.RawData);
        Assert.False(doc.History.CanUndo);
        Assert.True(floating.IsFinished);
    }

    [Fact]
    public void LiftWithoutMoving_ThenCommit_ChangesNothingAndRecordsNothing()
    {
        var (doc, layer) = RedSquare();
        // Partial coverage on the edge must not cause rounding drift when nothing moved.
        layer.Pixels.SetPixel(2, 2, new Rgba32(10, 20, 30, 201));
        doc.Selection.EnsureData()[(2 * 30) + 2] = 77;
        var before = (byte[])layer.Pixels.Data.Clone();
        var floating = FloatingSelection.Lift(doc, layer)!;
        Assert.False(floating.Commit());
        Assert.Equal(before, layer.Pixels.Data);
        Assert.False(doc.History.CanUndo);
        Assert.Equal(77, doc.Selection.Coverage(2, 2));
    }

    [Fact]
    public void MoveAwayAndBack_IsTreatedAsNoChange()
    {
        var (doc, layer) = RedSquare();
        var before = (byte[])layer.Pixels.Data.Clone();
        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.MoveTo(15, 15);
        floating.MoveTo(2, 2);
        Assert.False(floating.Commit());
        Assert.Equal(before, layer.Pixels.Data);
    }

    [Fact]
    public void Resize_UsesNearestNeighbour()
    {
        var doc = Document.Create(20, 20, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        var green = new Rgba32(0, 255, 0, 255);
        var white = Rgba32.White;
        layer.Pixels.SetPixel(0, 0, Red);
        layer.Pixels.SetPixel(1, 0, green);
        layer.Pixels.SetPixel(0, 1, Blue);
        layer.Pixels.SetPixel(1, 1, white);
        doc.Selection.SetRect(new IntRect(0, 0, 2, 2));
        doc.History.Clear();

        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.SetDest(new IntRect(10, 10, 4, 4));
        Assert.True(floating.Commit());
        Assert.Equal("Resize Pixels", doc.History.UndoName);

        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                var expected = (x < 2, y < 2) switch
                {
                    (true, true) => Red,
                    (false, true) => green,
                    (true, false) => Blue,
                    _ => white,
                };
                Assert.Equal(expected, layer.Pixels.GetPixel(10 + x, 10 + y));
            }
        }

        Assert.Equal(new IntRect(10, 10, 4, 4), doc.Selection.Bounds);
        Assert.Equal(0, layer.Pixels.GetPixel(0, 0).A);
    }

    [Fact]
    public void Downscale_PicksCentreSamples()
    {
        var doc = Document.Create(20, 20, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                layer.Pixels.SetPixel(x, y, new Rgba32((byte)(x * 10), (byte)(y * 10), 0, 255));
            }
        }

        doc.Selection.SetRect(new IntRect(0, 0, 4, 4));
        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.SetDest(new IntRect(10, 10, 2, 2));
        floating.Commit();
        var p = layer.Pixels.GetPixel(10, 10);
        Assert.Equal((10, 10), (p.R, p.G));
        var q = layer.Pixels.GetPixel(11, 11);
        Assert.Equal((30, 30), (q.R, q.G));
    }

    [Fact]
    public void Transparency_IsPreserved_WhenMovingOverExistingPixels()
    {
        var doc = Document.Create(20, 20, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        // A 3x3 block with a transparent hole in the middle.
        layer.Pixels.Fill(new IntRect(1, 1, 3, 3), Red);
        layer.Pixels.SetPixel(2, 2, Rgba32.Transparent);
        // Blue backdrop where the block will land.
        layer.Pixels.Fill(new IntRect(10, 10, 3, 3), Blue);
        doc.Selection.SetRect(new IntRect(1, 1, 3, 3));
        doc.History.Clear();

        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.MoveTo(10, 10);
        floating.Commit();

        Assert.Equal(Red, layer.Pixels.GetPixel(10, 10));
        Assert.Equal(Blue, layer.Pixels.GetPixel(11, 11));
        Assert.Equal(Red, layer.Pixels.GetPixel(12, 12));
    }

    [Fact]
    public void WholeLayerMove_WithoutSelection_KeepsNoSelection()
    {
        var doc = Document.Create(10, 10, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, Red);
        var floating = FloatingSelection.Lift(doc, layer)!;
        Assert.Equal(doc.Bounds, floating.Source);
        floating.MoveTo(3, 2);
        Assert.False(doc.Selection.HasSelection);
        floating.Commit();
        Assert.False(doc.Selection.HasSelection);
        Assert.Equal(Red, layer.Pixels.GetPixel(3, 2));
        Assert.Equal(0, layer.Pixels.GetPixel(0, 0).A);
        doc.History.Undo();
        Assert.Equal(Red, layer.Pixels.GetPixel(0, 0));
        Assert.False(doc.Selection.HasSelection);
    }

    [Fact]
    public void MovingPartlyOutsideCanvas_ClipsAndUndoRestores()
    {
        var (doc, layer) = RedSquare();
        var before = (byte[])layer.Pixels.Data.Clone();
        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.MoveTo(28, 28);
        floating.Commit();
        Assert.Equal(Red, layer.Pixels.GetPixel(29, 29));
        Assert.Equal(0, layer.Pixels.GetPixel(3, 3).A);
        doc.History.Undo();
        Assert.Equal(before, layer.Pixels.Data);
    }

    [Fact]
    public void PartialSelectionCoverage_SplitsPixelsBetweenSourceAndFloat()
    {
        var doc = Document.Create(10, 10, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 1, new Rgba32(100, 100, 100, 200));
        doc.Selection.EnsureData()[(1 * 10) + 1] = 128;
        var floating = FloatingSelection.Lift(doc, layer)!;
        floating.MoveTo(5, 5);
        floating.Commit();
        // Source keeps roughly (255-128)/255 of its alpha, destination gets roughly 128/255.
        Assert.InRange(layer.Pixels.GetPixel(1, 1).A, 98, 102);
        Assert.InRange(layer.Pixels.GetPixel(5, 5).A, 99, 102);
    }

    [Fact]
    public void Lift_WithEmptySelectionBounds_ReturnsNull()
    {
        var doc = Document.Create(10, 10, Rgba32.White);
        doc.Selection.SetRect(new IntRect(20, 20, 3, 3));
        Assert.Null(FloatingSelection.Lift(doc, doc.ActiveLayer!));
    }

    [Fact]
    public void Paste_FloatsThenCommitsAsOneStep_AndCancelRemovesIt()
    {
        var doc = Document.Create(20, 20, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        var content = new PixelBuffer(3, 3);
        content.Fill(Red);
        content.SetPixel(1, 1, Rgba32.Transparent);

        var cancelled = FloatingSelection.FromPixels(doc, layer, content, 4, 4);
        Assert.Equal(Red, layer.Pixels.GetPixel(4, 4));
        Assert.Equal(new IntRect(4, 4, 3, 3), doc.Selection.Bounds);
        cancelled.Cancel();
        Assert.Equal(0, layer.Pixels.GetPixel(4, 4).A);
        Assert.False(doc.Selection.HasSelection);

        var floating = FloatingSelection.FromPixels(doc, layer, content, 4, 4);
        floating.MoveTo(8, 9);
        Assert.True(floating.Commit());
        Assert.Equal("Paste", doc.History.UndoName);
        Assert.Equal(Red, layer.Pixels.GetPixel(8, 9));
        Assert.Equal(0, layer.Pixels.GetPixel(9, 10).A);
        Assert.Equal(new IntRect(8, 9, 3, 3), doc.Selection.Bounds);
        doc.History.Undo();
        Assert.Equal(0, layer.Pixels.GetPixel(8, 9).A);
        Assert.False(doc.Selection.HasSelection);
        doc.History.Redo();
        Assert.Equal(Red, layer.Pixels.GetPixel(8, 9));
    }

    [Fact]
    public void SelectionOutlineMove_ChangesMaskOnly()
    {
        // AC-04
        var (doc, layer) = RedSquare();
        var pixels = (byte[])layer.Pixels.Data.Clone();
        var edit = doc.BeginSelectionEdit();
        edit.Preview(m => MaskOps.Translate(m, 5, 7));
        Assert.Equal(new IntRect(7, 9, 4, 4), doc.Selection.Bounds);
        edit.Preview(m => MaskOps.Translate(m, 8, 3));
        Assert.Equal(new IntRect(10, 5, 4, 4), doc.Selection.Bounds);
        Assert.True(edit.Commit("Move Selection"));

        Assert.Equal(pixels, layer.Pixels.Data);
        Assert.Equal(1, doc.History.UndoCount);
        doc.History.Undo();
        Assert.Equal(new IntRect(2, 2, 4, 4), doc.Selection.Bounds);
        Assert.Equal(pixels, layer.Pixels.Data);
        doc.History.Redo();
        Assert.Equal(new IntRect(10, 5, 4, 4), doc.Selection.Bounds);
    }

    [Fact]
    public void SelectionEdit_CancelRestoresMask_AndNoChangeRecordsNothing()
    {
        var (doc, _) = RedSquare();
        var edit = doc.BeginSelectionEdit();
        edit.Preview(m => MaskOps.Translate(m, 5, 5));
        edit.Cancel();
        Assert.Equal(new IntRect(2, 2, 4, 4), doc.Selection.Bounds);

        var same = doc.BeginSelectionEdit();
        same.Preview(m => MaskOps.Translate(m, 0, 0));
        Assert.False(same.Commit("Move Selection"));
        Assert.False(doc.History.CanUndo);
    }
}
