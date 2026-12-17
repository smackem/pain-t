using PainT.Core.Persistence;

namespace PainT.Core;

/// <summary>A straight-alpha RGBA8 raster (4 bytes per pixel, row-major, no padding).</summary>
public sealed class PixelBuffer
{
    public PixelBuffer(int width, int height)
    {
        Limits.ValidateDimensions(width, height);
        Width = width;
        Height = height;
        Data = new byte[checked(width * height * 4)];
    }

    private PixelBuffer(int width, int height, byte[] data)
    {
        Width = width;
        Height = height;
        Data = data;
    }

    public int Width { get; }

    public int Height { get; }

    public int Stride => Width * 4;

    public byte[] Data { get; }

    public IntRect Bounds => new(0, 0, Width, Height);

    public static PixelBuffer FromRgba(int width, int height, byte[] data)
    {
        Limits.ValidateDimensions(width, height);
        if (data.Length != (long)width * height * 4)
        {
            throw new ArgumentException("Pixel data length does not match the dimensions.", nameof(data));
        }

        return new PixelBuffer(width, height, data);
    }

    public Rgba32 GetPixel(int x, int y)
    {
        int i = ((y * Width) + x) * 4;
        return new Rgba32(Data[i], Data[i + 1], Data[i + 2], Data[i + 3]);
    }

    public void SetPixel(int x, int y, Rgba32 c)
    {
        int i = ((y * Width) + x) * 4;
        Data[i] = c.R;
        Data[i + 1] = c.G;
        Data[i + 2] = c.B;
        Data[i + 3] = c.A;
    }

    public void Fill(Rgba32 color) => Fill(Bounds, color);

    public void Fill(IntRect rect, Rgba32 color)
    {
        rect = rect.Intersect(Bounds);
        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            int i = ((y * Width) + rect.X) * 4;
            for (int x = 0; x < rect.Width; x++, i += 4)
            {
                Data[i] = color.R;
                Data[i + 1] = color.G;
                Data[i + 2] = color.B;
                Data[i + 3] = color.A;
            }
        }
    }

    public PixelBuffer Clone() => new(Width, Height, (byte[])Data.Clone());

    /// <summary>Copies a region (clipped to the buffer) into a tightly packed array.</summary>
    public byte[] CopyRegion(IntRect rect)
    {
        rect = rect.Intersect(Bounds);
        var result = new byte[rect.Width * rect.Height * 4];
        for (int y = 0; y < rect.Height; y++)
        {
            Buffer.BlockCopy(Data, (((rect.Y + y) * Width) + rect.X) * 4, result, y * rect.Width * 4, rect.Width * 4);
        }

        return result;
    }

    /// <summary>Writes a tightly packed region; <paramref name="rect"/> must lie inside the buffer.</summary>
    public void WriteRegion(IntRect rect, ReadOnlySpan<byte> source)
    {
        if (rect.IsEmpty)
        {
            return;
        }

        if (rect.Intersect(Bounds) != rect || source.Length != rect.Width * rect.Height * 4)
        {
            throw new ArgumentException("Region does not fit the buffer.", nameof(rect));
        }

        for (int y = 0; y < rect.Height; y++)
        {
            source.Slice(y * rect.Width * 4, rect.Width * 4)
                .CopyTo(Data.AsSpan((((rect.Y + y) * Width) + rect.X) * 4));
        }
    }
}
