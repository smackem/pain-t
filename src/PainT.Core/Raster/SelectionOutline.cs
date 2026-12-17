namespace PainT.Core.Raster;

public readonly record struct OutlineSegment(int X1, int Y1, int X2, int Y2);

/// <summary>Traces the boundary of a selection mask as axis-aligned segments in image coordinates.</summary>
public static class SelectionOutline
{
    /// <summary>Coverage at or above this value counts as inside the outline.</summary>
    public const byte Threshold = 128;

    public static List<OutlineSegment> Trace(SelectionMask mask)
    {
        var result = new List<OutlineSegment>();
        var data = mask.RawData;
        if (data == null)
        {
            return result;
        }

        int w = mask.Width;
        int h = mask.Height;
        var b = mask.Bounds;
        if (b.IsEmpty)
        {
            return result;
        }

        int x0 = b.X, x1 = b.Right, y0 = b.Y, y1 = b.Bottom;
        bool Inside(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && data[(y * w) + x] >= Threshold;

        for (int y = y0; y <= y1; y++)
        {
            int run = -1;
            for (int x = x0; x < x1; x++)
            {
                bool edge = Inside(x, y - 1) != Inside(x, y);
                if (edge && run < 0)
                {
                    run = x;
                }
                else if (!edge && run >= 0)
                {
                    result.Add(new OutlineSegment(run, y, x, y));
                    run = -1;
                }
            }

            if (run >= 0)
            {
                result.Add(new OutlineSegment(run, y, x1, y));
            }
        }

        var starts = new int[x1 - x0 + 1];
        Array.Fill(starts, -1);
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                bool edge = Inside(x - 1, y) != Inside(x, y);
                int index = x - x0;
                if (edge)
                {
                    if (starts[index] < 0)
                    {
                        starts[index] = y;
                    }
                }
                else if (starts[index] >= 0)
                {
                    result.Add(new OutlineSegment(x, starts[index], x, y));
                    starts[index] = -1;
                }
            }
        }

        for (int index = 0; index < starts.Length; index++)
        {
            if (starts[index] >= 0)
            {
                result.Add(new OutlineSegment(x0 + index, starts[index], x0 + index, y1));
            }
        }

        return result;
    }
}
