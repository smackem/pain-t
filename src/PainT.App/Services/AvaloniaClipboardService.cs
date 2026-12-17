using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.App.Services;

/// <summary>
/// Copies and pastes bitmaps through the system clipboard as PNG, which keeps transparency wherever the
/// platform clipboard supports it. If the system clipboard is unavailable the image stays in an in-app clipboard.
/// </summary>
public sealed class AvaloniaClipboardService(TopLevel owner) : IClipboardService
{
    private readonly MemoryClipboardService _fallback = new();
    private bool _useFallback;
    private Bitmap? _published;

    public async Task SetImageAsync(PixelBuffer pixels)
    {
        await _fallback.SetImageAsync(pixels);
        var clipboard = owner.Clipboard;
        if (clipboard == null)
        {
            _useFallback = true;
            return;
        }

        try
        {
            using var stream = new MemoryStream(ImageCodec.EncodePng(pixels));
            var bitmap = new Bitmap(stream);
            await clipboard.SetValueAsync(DataFormat.Bitmap, bitmap);

            // Some platform clipboards keep a reference to the object, so it must outlive this call.
            _published?.Dispose();
            _published = bitmap;
            _useFallback = false;
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or IOException or System.Runtime.InteropServices.ExternalException)
        {
            _useFallback = true;
        }
    }

    public async Task<PixelBuffer?> GetImageAsync()
    {
        var clipboard = owner.Clipboard;
        if (clipboard == null || _useFallback)
        {
            return await _fallback.GetImageAsync();
        }

        try
        {
            using var bitmap = await clipboard.TryGetValueAsync(DataFormat.Bitmap);
            if (bitmap == null)
            {
                return null;
            }

            using var stream = new MemoryStream();
            bitmap.Save(stream);
            return ImageCodec.Decode(stream.ToArray());
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or IOException
                                       or ImageFormatException or LimitExceededException
                                       or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }
}
