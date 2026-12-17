using PainT.Core;
using PainT.Core.Persistence;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class ImageResizeTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);
    private static readonly Rgba32 Blue = new(0, 0, 255, 255);

    [Fact]
    public void NearestNeighbour_ReplicatesSourcePixels()
    {
        var source = new PixelBuffer(2, 1);
        source.SetPixel(0, 0, Rgba32.Black);
        source.SetPixel(1, 0, Rgba32.White);

        var resized = ImageResizer.Resize(source, 4, 1, ImageResamplingMode.NearestNeighbour);

        Assert.Equal(Rgba32.Black, resized.GetPixel(0, 0));
        Assert.Equal(Rgba32.Black, resized.GetPixel(1, 0));
        Assert.Equal(Rgba32.White, resized.GetPixel(2, 0));
        Assert.Equal(Rgba32.White, resized.GetPixel(3, 0));
    }

    [Theory]
    [InlineData(ImageResamplingMode.Bilinear)]
    [InlineData(ImageResamplingMode.Bicubic)]
    public void SmoothResampling_BlendsBlackAndWhite(ImageResamplingMode mode)
    {
        var source = new PixelBuffer(2, 1);
        source.SetPixel(0, 0, Rgba32.Black);
        source.SetPixel(1, 0, Rgba32.White);

        var resized = ImageResizer.Resize(source, 3, 1, mode);

        Assert.Equal(new Rgba32(128, 128, 128, 255), resized.GetPixel(1, 0));
    }

    [Theory]
    [InlineData(ImageResamplingMode.Bilinear)]
    [InlineData(ImageResamplingMode.Bicubic)]
    public void SmoothResampling_DoesNotPullColorFromTransparentEdge(ImageResamplingMode mode)
    {
        var source = new PixelBuffer(2, 1);
        source.SetPixel(0, 0, new Rgba32(255, 0, 0, 0));
        source.SetPixel(1, 0, new Rgba32(0, 0, 255, 255));

        var resized = ImageResizer.Resize(source, 3, 1, mode);
        var middle = resized.GetPixel(1, 0);

        Assert.Equal(0, middle.R);
        Assert.Equal(255, middle.B);
        Assert.InRange(middle.A, (byte)127, (byte)128);
    }

    [Fact]
    public void ResizeImage_PreservesLayersMetadataAndSelection_AndUndoesAndRedoes()
    {
        var doc = Document.Create(2, 1, Rgba32.Transparent);
        var bottom = doc.ActiveLayer!;
        bottom.Name = "Base";
        bottom.Visible = false;
        bottom.Opacity = 0.4;
        bottom.Pixels.SetPixel(0, 0, Red);
        bottom.Pixels.SetPixel(1, 0, Blue);
        var top = doc.CreateLayer("Ink");
        top.Locked = true;
        top.Pixels.SetPixel(1, 0, Rgba32.White);
        doc.Selection.SetRect(new IntRect(0, 0, 1, 1));

        Assert.True(doc.ResizeImage(4, 2, ImageResamplingMode.NearestNeighbour));

        Assert.Equal((4, 2), (doc.Width, doc.Height));
        Assert.Equal(2, doc.Layers.Count);
        Assert.Equal("Base", bottom.Name);
        Assert.False(bottom.Visible);
        Assert.Equal(0.4, bottom.Opacity);
        Assert.True(top.Locked);
        Assert.Same(top, doc.ActiveLayer);
        Assert.Equal(Red, bottom.Pixels.GetPixel(0, 0));
        Assert.Equal(Red, bottom.Pixels.GetPixel(1, 0));
        Assert.Equal(Blue, bottom.Pixels.GetPixel(2, 0));
        Assert.Equal((4, 2), (doc.Selection.Width, doc.Selection.Height));
        Assert.Equal(255, doc.Selection.Coverage(0, 0));
        Assert.Equal(255, doc.Selection.Coverage(1, 1));
        Assert.Equal(0, doc.Selection.Coverage(2, 0));
        Assert.Equal("Resize Image", doc.History.UndoName);

        doc.History.Undo();
        Assert.Equal((2, 1), (doc.Width, doc.Height));
        Assert.Equal(Blue, bottom.Pixels.GetPixel(1, 0));
        Assert.Equal((2, 1), (doc.Selection.Width, doc.Selection.Height));
        Assert.Equal(0, doc.Selection.Coverage(1, 0));

        doc.History.Redo();
        Assert.Equal((4, 2), (doc.Width, doc.Height));
        Assert.Equal(Blue, bottom.Pixels.GetPixel(3, 1));
        Assert.Equal(0, doc.Selection.Coverage(2, 0));
    }

    [Fact]
    public void ResizeImage_RejectsInvalidOrOverBudgetSizeBeforeChangingDocument()
    {
        var doc = Document.Create(2, 2, Rgba32.Transparent);
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, Red);
        doc.MemoryLimitBytes = 16;

        Assert.Throws<LimitExceededException>(() => doc.ResizeImage(3, 3, ImageResamplingMode.Bilinear));
        Assert.Throws<LimitExceededException>(() => doc.ResizeImage(Limits.MaxDimension + 1, 1, ImageResamplingMode.Bicubic));

        Assert.Equal((2, 2), (doc.Width, doc.Height));
        Assert.Equal(Red, layer.Pixels.GetPixel(0, 0));
        Assert.Equal(0, doc.History.UndoCount);
    }
}