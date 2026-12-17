using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class CompositorTests
{
    private static (byte B, byte G, byte R, byte A) Px(Compositor c, int x, int y)
    {
        int i = ((y * c.Width) + x) * 4;
        return (c.Buffer[i], c.Buffer[i + 1], c.Buffer[i + 2], c.Buffer[i + 3]);
    }

    [Fact]
    public void EmptyDocument_CompositesToTransparent()
    {
        var doc = Document.Create(4, 4, Rgba32.Transparent);
        using var comp = new Compositor(doc);
        comp.Refresh();
        Assert.All(comp.Buffer, b => Assert.Equal(0, b));
    }

    [Fact]
    public void OpaqueBackground_IsWrittenAsBgra()
    {
        var doc = Document.Create(2, 2, new Rgba32(10, 20, 30, 255));
        using var comp = new Compositor(doc);
        comp.Refresh();
        Assert.Equal(((byte)30, (byte)20, (byte)10, (byte)255), Px(comp, 1, 1));
    }

    [Fact]
    public void LayerOrder_TopLayerWins()
    {
        var doc = Document.Create(2, 2, new Rgba32(255, 0, 0, 255));
        var top = doc.AddLayer("Top");
        top.Pixels.Fill(new Rgba32(0, 0, 255, 255));
        using var comp = new Compositor(doc);
        comp.Refresh();
        Assert.Equal(((byte)255, (byte)0, (byte)0, (byte)255), Px(comp, 0, 0));
    }

    [Fact]
    public void HiddenLayer_IsNotRendered()
    {
        var doc = Document.Create(2, 2, new Rgba32(255, 0, 0, 255));
        var top = doc.AddLayer("Top");
        top.Pixels.Fill(new Rgba32(0, 0, 255, 255));
        top.Visible = false;
        using var comp = new Compositor(doc);
        comp.Refresh();
        Assert.Equal(((byte)0, (byte)0, (byte)255, (byte)255), Px(comp, 0, 0));
    }

    [Fact]
    public void LayerOpacity_BlendsWithLayerBelow()
    {
        var doc = Document.Create(1, 1, Rgba32.White);
        var top = doc.AddLayer("Top");
        top.Pixels.Fill(Rgba32.Black);
        top.Opacity = 0.5;
        using var comp = new Compositor(doc);
        comp.Refresh();
        var (b, g, r, a) = Px(comp, 0, 0);
        Assert.Equal(255, a);
        Assert.InRange(r, 127, 128);
        Assert.Equal(r, g);
        Assert.Equal(r, b);
    }

    [Theory]
    [InlineData(LayerBlendMode.Multiply, 78, 78, 10)]
    [InlineData(LayerBlendMode.Divide, 255, 128, 255)]
    [InlineData(LayerBlendMode.Add, 255, 255, 100)]
    [InlineData(LayerBlendMode.Subtract, 100, 0, 0)]
    [InlineData(LayerBlendMode.Xor, 172, 172, 0)]
    public void LayerBlendMode_CompositesExpectedColor(LayerBlendMode mode, byte red, byte green, byte blue)
    {
        var doc = Document.Create(1, 1, new Rgba32(200, 100, 50, 255));
        var top = doc.AddLayer("Top");
        top.Pixels.Fill(new Rgba32(100, 200, 50, 255));
        top.BlendMode = mode;

        using var comp = new Compositor(doc);
        comp.Refresh();

        Assert.Equal(((byte)blue, (byte)green, (byte)red, (byte)255), Px(comp, 0, 0));
        Assert.Equal(new Rgba32(red, green, blue, 255), Flattener.Flatten(doc).GetPixel(0, 0));
    }

    [Fact]
    public void LayerBlendMode_RespectsLayerOpacity()
    {
        var doc = Document.Create(1, 1, Rgba32.White);
        var top = doc.AddLayer("Top");
        top.Pixels.Fill(Rgba32.Black);
        top.BlendMode = LayerBlendMode.Multiply;
        top.Opacity = 0.5;

        using var comp = new Compositor(doc);
        comp.Refresh();

        var (b, g, r, a) = Px(comp, 0, 0);
        Assert.Equal((byte)255, a);
        Assert.InRange(r, 127, 128);
        Assert.Equal(r, g);
        Assert.Equal(r, b);
    }

    [Fact]
    public void SemiTransparentPixel_IsPremultiplied()
    {
        var doc = Document.Create(1, 1, new Rgba32(200, 100, 50, 128));
        using var comp = new Compositor(doc);
        comp.Refresh();
        var (b, g, r, a) = Px(comp, 0, 0);
        Assert.Equal(128, a);
        Assert.Equal(Blend.Div255(200 * 128), r);
        Assert.Equal(Blend.Div255(100 * 128), g);
        Assert.Equal(Blend.Div255(50 * 128), b);
    }

    [Fact]
    public void Refresh_OnlyRecompositesDirtyRect()
    {
        var doc = Document.Create(8, 8, Rgba32.White);
        using var comp = new Compositor(doc);
        Assert.Equal(doc.Bounds, comp.Refresh());
        Assert.False(comp.HasPendingChanges);
        Assert.True(comp.Refresh().IsEmpty);

        doc.ActiveLayer!.Pixels.SetPixel(1, 1, Rgba32.Black);
        doc.ActiveLayer.Pixels.SetPixel(6, 6, Rgba32.Black);
        doc.Invalidate(new IntRect(1, 1, 1, 1));

        var refreshed = comp.Refresh();
        Assert.Equal(new IntRect(1, 1, 1, 1), refreshed);
        Assert.Equal(((byte)0, (byte)0, (byte)0, (byte)255), Px(comp, 1, 1));
        // (6,6) was changed without invalidation, so the cached composite is still white there.
        Assert.Equal(((byte)255, (byte)255, (byte)255, (byte)255), Px(comp, 6, 6));
    }

    [Fact]
    public void Invalidations_AreUnioned()
    {
        var doc = Document.Create(10, 10, Rgba32.White);
        using var comp = new Compositor(doc);
        comp.Refresh();
        doc.Invalidate(new IntRect(1, 1, 2, 2));
        doc.Invalidate(new IntRect(7, 8, 2, 2));
        Assert.Equal(IntRect.FromLTRB(1, 1, 9, 10), comp.Refresh());
    }

    [Fact]
    public void StructureChange_RecompositesEverything()
    {
        var doc = Document.Create(4, 4, Rgba32.White);
        using var comp = new Compositor(doc);
        comp.Refresh();
        doc.Layers[0].Visible = false;
        doc.NotifyStructureChanged();
        Assert.Equal(doc.Bounds, comp.Refresh());
        Assert.Equal(((byte)0, (byte)0, (byte)0, (byte)0), Px(comp, 0, 0));
    }
}
