using PainT.Core.History;

namespace PainT.Core.Raster;

public static class GradientOps
{
    /// <summary>Draws a clamped foreground-to-background linear gradient over the editable selection bounds.</summary>
    public static void DrawLinear(
        Document document,
        LayerTransaction transaction,
        double startX,
        double startY,
        double endX,
        double endY,
        Rgba32 foreground,
        Rgba32 background)
    {
        double dx = endX - startX;
        double dy = endY - startY;
        double lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared <= 0)
        {
            return;
        }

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

                double projection = (((x + 0.5) - startX) * dx) + (((y + 0.5) - startY) * dy);
                double amount = Math.Clamp(projection / lengthSquared, 0, 1);
                var color = Interpolate(foreground, background, (byte)Math.Round(amount * 255, MidpointRounding.AwayFromZero));
                if (coverage != 255)
                {
                    color = Interpolate(transaction.Original(x, y), color, (byte)coverage);
                }

                pixels.SetPixel(x, y, color);
            }
        }

        document.Invalidate(bounds);
    }

    private static Rgba32 Interpolate(Rgba32 from, Rgba32 to, byte amount)
    {
        if (amount == 255)
        {
            return to;
        }

        if (amount == 0)
        {
            return from;
        }

        int fromWeight = from.A * (255 - amount);
        int toWeight = to.A * amount;
        int alphaWeight = fromWeight + toWeight;
        if (alphaWeight == 0)
        {
            return Rgba32.Transparent;
        }

        byte Channel(byte source, byte destination) =>
            (byte)(((source * fromWeight) + (destination * toWeight) + (alphaWeight / 2)) / alphaWeight);

        return new Rgba32(
            Channel(from.R, to.R),
            Channel(from.G, to.G),
            Channel(from.B, to.B),
            (byte)((alphaWeight + 127) / 255));
    }
}