namespace PainT.Core.Persistence;

public sealed class LimitExceededException(string message) : Exception(message);

/// <summary>Safe size limits, enforced before any pixel memory is allocated (NFR-03, NFR-06).</summary>
public static class Limits
{
    public const int MaxDimension = 8192;

    public const long MaxLayerPixels = 8192L * 8192L;

    public const int MaxLayers = 100;

    /// <summary>Default total layer memory allowed for one document. 4096x4096 x 10 layers needs ~640 MiB.</summary>
    public const long DefaultMaxDocumentBytes = 2L * 1024 * 1024 * 1024;

    public static void ValidateDimensions(int width, int height)
    {
        if (width < 1 || height < 1)
        {
            throw new LimitExceededException($"Image size {width}x{height} is invalid; width and height must be at least 1.");
        }

        if (width > MaxDimension || height > MaxDimension)
        {
            throw new LimitExceededException(
                $"Image size {width}x{height} exceeds the maximum of {MaxDimension}x{MaxDimension} pixels.");
        }

        if ((long)width * height > MaxLayerPixels)
        {
            throw new LimitExceededException($"Image size {width}x{height} has too many pixels.");
        }
    }

    public static void ValidateDocumentBytes(long totalBytes, long maxBytes = DefaultMaxDocumentBytes)
    {
        if (totalBytes > maxBytes)
        {
            throw new LimitExceededException(
                $"The document would use {totalBytes / (1024 * 1024)} MiB, above the {maxBytes / (1024 * 1024)} MiB limit. " +
                "Reduce the canvas size or the number of layers.");
        }
    }
}
