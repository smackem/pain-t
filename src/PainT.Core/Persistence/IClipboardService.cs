namespace PainT.Core.Persistence;

/// <summary>Bitmap clipboard access. The UI layer provides the platform implementation (FR-11).</summary>
public interface IClipboardService
{
    /// <summary>Places the pixels on the clipboard (straight-alpha RGBA).</summary>
    Task SetImageAsync(PixelBuffer pixels);

    /// <summary>Returns the clipboard bitmap, or null when it holds no usable image.</summary>
    Task<PixelBuffer?> GetImageAsync();
}
