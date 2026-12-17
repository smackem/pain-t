using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

public class BlendTests
{
    [Fact]
    public void Div255_IsExactRoundedDivision()
    {
        for (int v = 0; v <= 255 * 255; v++)
        {
            Assert.Equal((int)Math.Round(v / 255.0, MidpointRounding.AwayFromZero), Blend.Div255(v));
        }
    }

    [Fact]
    public void Over_OpaqueSourceReplacesDestination()
    {
        var result = Blend.Over(new Rgba32(10, 20, 30, 255), new Rgba32(200, 100, 50, 255));
        Assert.Equal(new Rgba32(200, 100, 50, 255), result);
    }

    [Fact]
    public void Over_TransparentSourceKeepsDestination()
    {
        var dst = new Rgba32(10, 20, 30, 128);
        Assert.Equal(dst, Blend.Over(dst, new Rgba32(1, 2, 3, 0)));
    }

    [Fact]
    public void Over_HalfAlphaRedOverOpaqueWhite_IsPink()
    {
        var result = Blend.Over(Rgba32.White, new Rgba32(255, 0, 0, 128));
        Assert.Equal(255, result.A);
        Assert.Equal(255, result.R);
        Assert.InRange(result.G, 126, 127);
        Assert.InRange(result.B, 126, 127);
    }

    [Fact]
    public void Over_OntoTransparentKeepsSourceColour()
    {
        var result = Blend.Over(Rgba32.Transparent, new Rgba32(40, 80, 120, 100));
        Assert.Equal(new Rgba32(40, 80, 120, 100), result);
    }
}
