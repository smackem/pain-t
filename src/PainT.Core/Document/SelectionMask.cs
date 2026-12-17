using PainT.Core.Persistence;

namespace PainT.Core;

/// <summary>
/// A canvas-sized 8-bit coverage mask. When no selection exists the mask is "open":
/// every pixel is fully editable.
/// </summary>
public sealed class SelectionMask
{
    private byte[]? _data;

    public SelectionMask(int width, int height)
    {
        Width = width;
        Height = height;
    }

    public int Width { get; }

    public int Height { get; }

    public bool HasSelection => _data != null;

    /// <summary>The raw coverage bytes, or null when there is no selection.</summary>
    public byte[]? RawData => _data;

    public byte Coverage(int x, int y) => _data == null ? (byte)255 : _data[(y * Width) + x];

    public bool IsSelected(int x, int y) => Coverage(x, y) > 0;

    public void Clear() => _data = null;

    public void SelectAll()
    {
        _data = new byte[Width * Height];
        Array.Fill(_data, (byte)255);
    }

    /// <summary>Inverts every coverage value; without a selection, creates an explicit empty selection.</summary>
    public void Invert()
    {
        if (_data == null)
        {
            _data = new byte[Width * Height];
            return;
        }

        for (int i = 0; i < _data.Length; i++)
        {
            _data[i] = (byte)(255 - _data[i]);
        }
    }

    /// <summary>Returns the data array, creating an empty selection when none exists.</summary>
    public byte[] EnsureData() => _data ??= new byte[Width * Height];

    public void SetRect(IntRect rect, byte value = 255)
    {
        var data = EnsureData();
        rect = rect.Intersect(new IntRect(0, 0, Width, Height));
        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            Array.Fill(data, value, (y * Width) + rect.X, rect.Width);
        }
    }

    /// <summary>Replaces the mask contents with a copy of <paramref name="data"/> (null clears the selection).</summary>
    public void Restore(byte[]? data)
    {
        if (data != null && data.Length != Width * Height)
        {
            throw new ArgumentException("Mask size mismatch.", nameof(data));
        }

        _data = (byte[]?)data?.Clone();
    }

    /// <summary>Turns a selection that contains no selected pixels into "no selection".</summary>
    public void NormalizeEmpty()
    {
        if (_data != null && Array.TrueForAll(_data, static b => b == 0))
        {
            _data = null;
        }
    }

    public void CopyFrom(SelectionMask other)
    {
        if (other.Width != Width || other.Height != Height)
        {
            throw new ArgumentException("Mask size mismatch.", nameof(other));
        }

        _data = (byte[]?)other._data?.Clone();
    }

    public SelectionMask Clone()
    {
        var copy = new SelectionMask(Width, Height);
        copy.CopyFrom(this);
        return copy;
    }

    public SelectionMask ResizeNearestNeighbour(int width, int height)
    {
        Limits.ValidateDimensions(width, height);
        var resized = new SelectionMask(width, height);
        if (_data == null)
        {
            return resized;
        }

        bool wasEmpty = Array.TrueForAll(_data, static b => b == 0);
        var data = resized.EnsureData();
        for (int y = 0; y < height; y++)
        {
            int sourceY = Math.Min(Height - 1, (int)(((2L * y + 1) * Height) / (2L * height)));
            for (int x = 0; x < width; x++)
            {
                int sourceX = Math.Min(Width - 1, (int)(((2L * x + 1) * Width) / (2L * width)));
                data[(y * width) + x] = _data[(sourceY * Width) + sourceX];
            }
        }

        if (!wasEmpty)
        {
            resized.NormalizeEmpty();
        }

        return resized;
    }

    public SelectionMask ResizeCanvasTopLeft(int width, int height)
    {
        Limits.ValidateDimensions(width, height);
        var resized = new SelectionMask(width, height);
        if (_data == null)
        {
            return resized;
        }

        bool wasEmpty = Array.TrueForAll(_data, static b => b == 0);
        int copyWidth = Math.Min(Width, width);
        int copyHeight = Math.Min(Height, height);
        var data = resized.EnsureData();
        for (int y = 0; y < copyHeight; y++)
        {
            _data.AsSpan(y * Width, copyWidth).CopyTo(data.AsSpan(y * width, copyWidth));
        }

        if (!wasEmpty)
        {
            resized.NormalizeEmpty();
        }

        return resized;
    }

    /// <summary>Bounding box of all pixels with non-zero coverage. The whole canvas when no selection exists.</summary>
    public IntRect Bounds
    {
        get
        {
            if (_data == null)
            {
                return new IntRect(0, 0, Width, Height);
            }

            int minX = Width, minY = Height, maxX = -1, maxY = -1;
            for (int y = 0; y < Height; y++)
            {
                var row = _data.AsSpan(y * Width, Width);
                for (int x = 0; x < Width; x++)
                {
                    if (row[x] == 0)
                    {
                        continue;
                    }

                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = y;
                }
            }

            return maxX < 0 ? IntRect.Empty : IntRect.FromLTRB(minX, minY, maxX + 1, maxY + 1);
        }
    }
}
