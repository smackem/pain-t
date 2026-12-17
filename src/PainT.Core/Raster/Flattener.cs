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

        var dst = result.Data;
        foreach (var layer in document.Layers)
        {
            int opacity = layer.Opacity255;
            if (!layer.Visible || opacity == 0)
            {
                continue;
            }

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
                    new Rgba32(src[i], src[i + 1], src[i + 2], (byte)a));
                dst[i] = over.R;
                dst[i + 1] = over.G;
                dst[i + 2] = over.B;
                dst[i + 3] = over.A;
            }
        }

        return result;
    }
}
