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

    /// <summary>Composites source over destination using the selected layer blend mode.</summary>
    public static Rgba32 Over(Rgba32 dst, Rgba32 src, LayerBlendMode mode)
    {
        if (mode == LayerBlendMode.Normal)
        {
            return Over(dst, src);
        }

        if (src.A == 0)
        {
            return dst;
        }

        if (dst.A == 0)
        {
            return src;
        }

        byte outA = (byte)(src.A + Div255(dst.A * (255 - src.A)));
        return new Rgba32(
            Unpremultiply(CompositePremultipliedChannel(Div255(dst.R * dst.A), dst.A, src.R, src.A, mode), outA),
            Unpremultiply(CompositePremultipliedChannel(Div255(dst.G * dst.A), dst.A, src.G, src.A, mode), outA),
            Unpremultiply(CompositePremultipliedChannel(Div255(dst.B * dst.A), dst.A, src.B, src.A, mode), outA),
            outA);
    }

    /// <summary>Composites one straight-alpha source channel into a premultiplied destination channel.</summary>
    public static byte CompositePremultipliedChannel(
        byte backdropPremultiplied,
        int backdropAlpha,
        byte source,
        int sourceAlpha,
        LayerBlendMode mode)
    {
        int backdrop = backdropAlpha == 0
            ? 0
            : Math.Min(255, ((backdropPremultiplied * 255) + (backdropAlpha / 2)) / backdropAlpha);
        int blended = BlendChannel(mode, backdrop, source);
        long numerator =
            ((long)backdropPremultiplied * (255 - sourceAlpha) * 255) +
            ((long)source * sourceAlpha * (255 - backdropAlpha)) +
            ((long)blended * sourceAlpha * backdropAlpha);
        return (byte)Math.Clamp((numerator + 32512) / 65025, 0, 255);
    }

    private static byte Unpremultiply(byte channel, byte alpha) =>
        alpha == 0 ? (byte)0 : (byte)Math.Min(255, ((channel * 255) + (alpha / 2)) / alpha);

    private static int BlendChannel(LayerBlendMode mode, int backdrop, int source) => mode switch
    {
        LayerBlendMode.Normal => source,
        LayerBlendMode.Multiply => Div255(backdrop * source),
        LayerBlendMode.Divide => source == 0 ? 255 : Math.Min(255, ((backdrop * 255) + (source / 2)) / source),
        LayerBlendMode.Add => Math.Min(255, backdrop + source),
        LayerBlendMode.Subtract => Math.Max(0, backdrop - source),
        LayerBlendMode.Xor => backdrop ^ source,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown layer blend mode."),
    };
}
