namespace PainT.Core.Raster;

public static class Flattener
{
    /// <summary>
    /// Flattens visible layers into one straight-alpha buffer. With a background colour the result is
    /// composited over it (fully opaque for an opaque background); otherwise transparency is kept.
    /// </summary>
    public static PixelBuffer Flatten(Document document, Rgba32? background = null)
    {
        var result = new PixelBuffer(document.Width, document.Height);
        if (background is { } bg)
        {
            result.Fill(bg);
        }

        foreach (var layer in document.Layers)
        {
            CompositeLayer(result, layer);
        }

        return result;
    }

    /// <summary>Composites two same-sized layers from bottom to top, applying their visibility and opacity.</summary>
    public static PixelBuffer MergeLayers(Layer below, Layer above)
    {
        if (below.Pixels.Width != above.Pixels.Width || below.Pixels.Height != above.Pixels.Height)
        {
            throw new ArgumentException("Layers must have the same dimensions.", nameof(above));
        }

        var result = new PixelBuffer(below.Pixels.Width, below.Pixels.Height);
        CompositeLayer(result, below);
        CompositeLayer(result, above);
        return result;
    }

    private static void CompositeLayer(PixelBuffer result, Layer layer)
    {
        int opacity = layer.Opacity255;
        if (!layer.Visible || opacity == 0)
        {
            return;
        }

        var dst = result.Data;
        var src = layer.Pixels.Data;
        for (int i = 0; i < src.Length; i += 4)
        {
            int a = src[i + 3];
            if (a == 0)
            {
                continue;
            }

            if (opacity != 255)
            {
                a = Blend.Div255(a * opacity);
                if (a == 0)
                {
                    continue;
                }
            }

            var over = Blend.Over(
                new Rgba32(dst[i], dst[i + 1], dst[i + 2], dst[i + 3]),
                new Rgba32(src[i], src[i + 1], src[i + 2], (byte)a),
                layer.BlendMode);
            dst[i] = over.R;
            dst[i + 1] = over.G;
            dst[i + 2] = over.B;
            dst[i + 3] = over.A;
        }
    }
}
