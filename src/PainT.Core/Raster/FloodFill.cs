namespace PainT.Core.Raster;

/// <summary>The result of a flood-fill or magic-wand region search.</summary>
public sealed class FillRegion
{
    public static readonly FillRegion None = new([], IntRect.Empty, 0);

    public FillRegion(byte[] mask, IntRect bounds, long count)
    {
        Mask = mask;
        Bounds = bounds;
        Count = count;
    }

    /// <summary>Canvas-sized mask: 255 inside the region, 0 outside.</summary>
    public byte[] Mask { get; }

    public IntRect Bounds { get; }

    public long Count { get; }

    public bool IsEmpty => Count == 0;
}

/// <summary>Contiguous (4-connected) scanline flood fill over RGBA colour similarity.</summary>
public static class FloodFill
{
    /// <summary>Converts a 0..100 percentage to the 0..255 per-channel tolerance used by the search.</summary>
    public static int ToleranceFromPercent(double percent) =>
        (int)Math.Round(Math.Clamp(percent, 0, 100) * 255.0 / 100.0);

    /// <summary>
    /// Finds the connected region of pixels whose every RGBA channel is within <paramref name="tolerance"/>
    /// of the seed pixel. When <paramref name="limit"/> has a selection, the search cannot enter unselected pixels.
    /// </summary>
    public static FillRegion Region(PixelBuffer pixels, int seedX, int seedY, int tolerance, SelectionMask? limit = null)
    {
        int w = pixels.Width;
        int h = pixels.Height;
        if (seedX < 0 || seedY < 0 || seedX >= w || seedY >= h)
        {
            return FillRegion.None;
        }

        byte[]? limitData = limit?.RawData;
        if (limitData != null && limitData[(seedY * w) + seedX] == 0)
        {
            return FillRegion.None;
        }

        var data = pixels.Data;
        var seed = pixels.GetPixel(seedX, seedY);
        var mask = new byte[w * h];
        long count = 0;
        int minX = w, minY = h, maxX = -1, maxY = -1;

        bool Matches(int x, int y)
        {
            int p = (y * w) + x;
            if (mask[p] != 0 || (limitData != null && limitData[p] == 0))
            {
                return false;
            }

            int i = p * 4;
            int a = data[i + 3];
            if (a == 0 && seed.A == 0)
            {
                return true;
            }

            return Math.Abs(a - seed.A) <= tolerance
                && Math.Abs(data[i] - seed.R) <= tolerance
                && Math.Abs(data[i + 1] - seed.G) <= tolerance
                && Math.Abs(data[i + 2] - seed.B) <= tolerance;
        }

        var stack = new Stack<(int X, int Y)>();
        stack.Push((seedX, seedY));
        while (stack.Count > 0)
        {
            var (x, y) = stack.Pop();
            if (!Matches(x, y))
            {
                continue;
            }

            int left = x;
            while (left > 0 && Matches(left - 1, y))
            {
                left--;
            }

            int right = x;
            while (right < w - 1 && Matches(right + 1, y))
            {
                right++;
            }

            Array.Fill(mask, (byte)255, (y * w) + left, right - left + 1);
            count += right - left + 1;
            minX = Math.Min(minX, left);
            maxX = Math.Max(maxX, right);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);

            for (int ny = y - 1; ny <= y + 1; ny += 2)
            {
                if (ny < 0 || ny >= h)
                {
                    continue;
                }

                bool inRun = false;
                for (int nx = left; nx <= right; nx++)
                {
                    bool ok = Matches(nx, ny);
                    if (ok && !inRun)
                    {
                        stack.Push((nx, ny));
                    }

                    inRun = ok;
                }
            }
        }

        return count == 0
            ? FillRegion.None
            : new FillRegion(mask, IntRect.FromLTRB(minX, minY, maxX + 1, maxY + 1), count);
    }
}
