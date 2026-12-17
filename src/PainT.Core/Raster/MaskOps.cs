namespace PainT.Core.Raster;

public enum SelectionMode
{
    Replace,
    Add,
    Subtract,
}

public static class MaskOps
{
    public static void ApplyRegion(SelectionMask mask, FillRegion region, SelectionMode mode)
    {
        if (region.IsEmpty)
        {
            if (mode == SelectionMode.Replace)
            {
                mask.Clear();
            }

            return;
        }

        ApplyMask(mask, region.Mask, mode);
    }

    /// <summary>Combines a canvas-sized coverage array with the selection.</summary>
    public static void ApplyMask(SelectionMask mask, byte[] other, SelectionMode mode)
    {
        if (other.Length != mask.Width * mask.Height)
        {
            throw new ArgumentException("Mask size mismatch.", nameof(other));
        }

        switch (mode)
        {
            case SelectionMode.Replace:
                other.CopyTo(mask.EnsureData(), 0);
                break;
            case SelectionMode.Add when !mask.HasSelection:
                other.CopyTo(mask.EnsureData(), 0);
                break;
            case SelectionMode.Add:
                var add = mask.EnsureData();
                for (int i = 0; i < add.Length; i++)
                {
                    if (other[i] > add[i])
                    {
                        add[i] = other[i];
                    }
                }

                break;
            case SelectionMode.Subtract when mask.HasSelection:
                var sub = mask.EnsureData();
                for (int i = 0; i < sub.Length; i++)
                {
                    if (other[i] != 0)
                    {
                        sub[i] = Blend.Div255(sub[i] * (255 - other[i]));
                    }
                }

                break;
        }

        mask.NormalizeEmpty();
    }

    public static void ApplyRect(SelectionMask mask, IntRect rect, SelectionMode mode)
    {
        rect = rect.Intersect(new IntRect(0, 0, mask.Width, mask.Height));
        switch (mode)
        {
            case SelectionMode.Replace:
                mask.Clear();
                if (!rect.IsEmpty)
                {
                    mask.SetRect(rect);
                }

                break;
            case SelectionMode.Add:
                if (!rect.IsEmpty)
                {
                    mask.SetRect(rect);
                }

                break;
            case SelectionMode.Subtract:
                if (mask.HasSelection && !rect.IsEmpty)
                {
                    mask.SetRect(rect, 0);
                }

                break;
        }

        mask.NormalizeEmpty();
    }

    /// <summary>Moves the mask by an offset. Pixels shifted outside the canvas are lost; vacated pixels become unselected.</summary>
    public static void Translate(SelectionMask mask, int dx, int dy)
    {
        if (!mask.HasSelection || (dx == 0 && dy == 0))
        {
            return;
        }

        int w = mask.Width;
        int h = mask.Height;
        var src = mask.RawData!;
        var dst = new byte[src.Length];
        for (int y = 0; y < h; y++)
        {
            int ny = y + dy;
            if (ny < 0 || ny >= h)
            {
                continue;
            }

            int x0 = Math.Max(0, -dx);
            int x1 = Math.Min(w, w - dx);
            if (x1 > x0)
            {
                Buffer.BlockCopy(src, (y * w) + x0, dst, (ny * w) + x0 + dx, x1 - x0);
            }
        }

        mask.Restore(dst);
        mask.NormalizeEmpty();
    }
}
