using SkiaSharp;

namespace PainT.Core.Persistence;

public sealed class ImageFormatException(string message, Exception? inner = null) : Exception(message, inner);

public enum ImageFileFormat
{
    Png,
    Jpeg,
}

/// <summary>PNG and JPEG import/export on top of SkiaSharp. Sizes are validated before pixels are allocated.</summary>
public static class ImageCodec
{
    public const long MaxFileBytes = 256L * 1024 * 1024;

    public static PixelBuffer DecodeFile(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > MaxFileBytes)
        {
            throw new LimitExceededException($"The file is {info.Length / (1024 * 1024)} MiB, above the {MaxFileBytes / (1024 * 1024)} MiB limit.");
        }

        return Decode(File.ReadAllBytes(path));
    }

    public static PixelBuffer Decode(byte[] bytes)
    {
        if (bytes.Length > MaxFileBytes)
        {
            throw new LimitExceededException("The image file is too large.");
        }

        if (ImageHeader.TryReadDimensions(bytes, out int headerWidth, out int headerHeight))
        {
            Limits.ValidateDimensions(headerWidth, headerHeight);
        }

        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data)
            ?? throw new ImageFormatException("The file is not a valid PNG or JPEG image.");
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg))
        {
            throw new ImageFormatException($"Unsupported image format ({codec.EncodedFormat}). Only PNG and JPEG can be opened.");
        }

        var size = codec.Info;
        Limits.ValidateDimensions(size.Width, size.Height);

        var buffer = new PixelBuffer(size.Width, size.Height);
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var result = codec.GetPixels(info, buffer.Data);
        if (result != SKCodecResult.Success)
        {
            throw new ImageFormatException($"The image could not be decoded ({result}). The file may be corrupt or truncated.");
        }

        return ApplyOrigin(buffer, codec.EncodedOrigin);
    }

    public static byte[] Encode(PixelBuffer pixels, ImageFileFormat format, int jpegQuality = 90) => format switch
    {
        ImageFileFormat.Png => EncodePng(pixels),
        _ => EncodeJpeg(pixels, jpegQuality),
    };

    public static byte[] EncodePng(PixelBuffer pixels) => Encode(pixels, SKEncodedImageFormat.Png, 100);

    public static byte[] EncodeJpeg(PixelBuffer pixels, int quality = 90) =>
        Encode(pixels, SKEncodedImageFormat.Jpeg, Math.Clamp(quality, 1, 100));

    public static ImageFileFormat? FormatFromExtension(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => ImageFileFormat.Png,
            ".jpg" or ".jpeg" => ImageFileFormat.Jpeg,
            _ => null,
        };

    private static byte[] Encode(PixelBuffer pixels, SKEncodedImageFormat format, int quality)
    {
        var info = new SKImageInfo(pixels.Width, pixels.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var image = SKImage.FromPixelCopy(info, pixels.Data)
            ?? throw new ImageFormatException("The image could not be prepared for encoding.");
        using var data = image.Encode(format, quality)
            ?? throw new ImageFormatException($"The image could not be encoded as {format}.");
        return data.ToArray();
    }

    private static PixelBuffer ApplyOrigin(PixelBuffer src, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return src;
        }

        int w = src.Width;
        int h = src.Height;
        bool swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var dst = new PixelBuffer(swap ? h : w, swap ? w : h);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                (int dx, int dy) = origin switch
                {
                    SKEncodedOrigin.TopRight => (w - 1 - x, y),
                    SKEncodedOrigin.BottomRight => (w - 1 - x, h - 1 - y),
                    SKEncodedOrigin.BottomLeft => (x, h - 1 - y),
                    SKEncodedOrigin.LeftTop => (y, x),
                    SKEncodedOrigin.RightTop => (h - 1 - y, x),
                    SKEncodedOrigin.RightBottom => (h - 1 - y, w - 1 - x),
                    SKEncodedOrigin.LeftBottom => (y, w - 1 - x),
                    _ => (x, y),
                };
                Buffer.BlockCopy(src.Data, ((y * w) + x) * 4, dst.Data, ((dy * dst.Width) + dx) * 4, 4);
            }
        }

        return dst;
    }
}
