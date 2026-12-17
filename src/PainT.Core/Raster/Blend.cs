namespace PainT.Core.Raster;

public static class Blend
{
    /// <summary>Exact rounded division of a value in 0..65025 by 255.</summary>
    public static byte Div255(int v)
    {
        v += 128;
        return (byte)((v + (v >> 8)) >> 8);
    }

    /// <summary>Normal "source over destination" blend of two straight-alpha colours.</summary>
    public static Rgba32 Over(Rgba32 dst, Rgba32 src)
    {
        if (src.A == 255)
        {
            return src;
        }

        if (src.A == 0)
        {
            return dst;
        }

        int sa = src.A;
        int da = dst.A;
        int outA = sa + Div255(da * (255 - sa));
        if (outA == 0)
        {
            return Rgba32.Transparent;
        }

        long denom = (long)outA * 255;
        byte Channel(byte s, byte d)
        {
            long num = ((long)s * sa * 255) + ((long)d * da * (255 - sa));
            return (byte)Math.Min(255, (num + (denom / 2)) / denom);
        }

        return new Rgba32(Channel(src.R, dst.R), Channel(src.G, dst.G), Channel(src.B, dst.B), (byte)outA);
    }
}
