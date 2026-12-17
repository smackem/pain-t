using PainT.Core.Persistence;

namespace PainT.Core.Raster;

public static class CanvasResizer
{
    public static PixelBuffer ResizeTopLeft(PixelBuffer source, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(source);
        Limits.ValidateDimensions(width, height);

        var result = new PixelBuffer(width, height);
        int copyWidth = Math.Min(source.Width, width);
        int copyHeight = Math.Min(source.Height, height);
        for (int y = 0; y < copyHeight; y++)
        {
            source.Data.AsSpan(y * source.Width * 4, copyWidth * 4)
                .CopyTo(result.Data.AsSpan(y * width * 4, copyWidth * 4));
        }

        return result;
    }
}