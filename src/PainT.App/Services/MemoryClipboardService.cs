using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.App.Services;

/// <summary>An in-process clipboard, used when no system clipboard is available.</summary>
public sealed class MemoryClipboardService : IClipboardService
{
    private PixelBuffer? _image;

    public Task SetImageAsync(PixelBuffer pixels)
    {
        _image = pixels.Clone();
        return Task.CompletedTask;
    }

    public Task<PixelBuffer?> GetImageAsync() => Task.FromResult(_image?.Clone());
}
