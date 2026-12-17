using PainT.Core.History;

namespace PainT.Core.Raster;

/// <summary>Whole-region pixel operations that are clipped by the selection mask.</summary>
public static class PixelOps
{
    /// <summary>Fills a region with a colour, clipped by the selection and blended by colour alpha.</summary>
    public static void Fill(Document document, LayerTransaction transaction, FillRegion region, Rgba32 color)
    {
        if (region.IsEmpty)
        {
            return;
        }

        var pixels = transaction.Layer.Pixels;
        var selection = document.Selection;
        var bounds = region.Bounds;
        transaction.Touch(bounds);
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                if (region.Mask[(y * pixels.Width) + x] == 0)
                {
                    continue;
                }

                int coverage = selection.Coverage(x, y);
                if (coverage == 0)
                {
                    continue;
                }

                int alpha = coverage == 255 ? color.A : Blend.Div255(color.A * coverage);
                pixels.SetPixel(x, y, alpha == 255 ? color : Blend.Over(transaction.Original(x, y), color.WithAlpha((byte)alpha)));
            }
        }

        document.Invalidate(bounds);
    }

    /// <summary>Fills the selection (or the whole layer when nothing is selected) with a colour.</summary>
    public static void FillSelection(Document document, LayerTransaction transaction, Rgba32 color)
    {
        var pixels = transaction.Layer.Pixels;
        var selection = document.Selection;
        var bounds = selection.Bounds.Intersect(pixels.Bounds);
        if (bounds.IsEmpty)
        {
            return;
        }

        transaction.Touch(bounds);
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                int coverage = selection.Coverage(x, y);
                if (coverage == 0)
                {
                    continue;
                }

                int alpha = coverage == 255 ? color.A : Blend.Div255(color.A * coverage);
                var destination = transaction.Original(x, y);
                pixels.SetPixel(x, y, alpha == 255 ? color : Blend.Over(destination, color.WithAlpha((byte)alpha)));
            }
        }

        document.Invalidate(bounds);
    }

    public static void ApplyFilter(Document document, LayerTransaction transaction, FilterKind filter, int parameter = 0) =>
        FilterOps.Apply(document, transaction, filter, parameter);

    /// <summary>Makes the selected pixels (the whole layer when nothing is selected) transparent.</summary>
    public static void ClearSelected(Document document, LayerTransaction transaction)
    {
        var pixels = transaction.Layer.Pixels;
        var selection = document.Selection;
        var bounds = selection.Bounds.Intersect(pixels.Bounds);
        if (bounds.IsEmpty)
        {
            return;
        }

        transaction.Touch(bounds);
        var data = pixels.Data;
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            for (int x = bounds.X; x < bounds.Right; x++)
            {
                int coverage = selection.Coverage(x, y);
                if (coverage == 0)
                {
                    continue;
                }

                int i = ((y * pixels.Width) + x) * 4;
                if (coverage == 255)
                {
                    data[i] = data[i + 1] = data[i + 2] = data[i + 3] = 0;
                }
                else
                {
                    data[i + 3] = Blend.Div255(data[i + 3] * (255 - coverage));
                }
            }
        }

        document.Invalidate(bounds);
    }
}
