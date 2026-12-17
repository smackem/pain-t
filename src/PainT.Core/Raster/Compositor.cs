namespace PainT.Core.Raster;

/// <summary>
/// Composites visible layers (bottom to top) into a cached
/// premultiplied BGRA buffer, recomputing only dirty rectangles.
/// </summary>
public sealed class Compositor : IDisposable
{
    private readonly Document _document;
    private IntRect _dirty;

    public Compositor(Document document)
    {
        _document = document;
        Width = document.Width;
        Height = document.Height;
        Buffer = new byte[Width * Height * 4];
        _dirty = document.Bounds;
        document.Invalidated += OnInvalidated;
        document.StructureChanged += OnStructureChanged;
        document.LayerPropertiesChanged += OnStructureChanged;
    }

    public int Width { get; }

    public int Height { get; }

    public int Stride => Width * 4;

    /// <summary>Premultiplied BGRA pixels of the flattened document (transparent where empty).</summary>
    public byte[] Buffer { get; }

    public bool HasPendingChanges => !_dirty.IsEmpty;

    public void InvalidateAll() => _dirty = _document.Bounds;

    public void Dispose()
    {
        _document.Invalidated -= OnInvalidated;
        _document.StructureChanged -= OnStructureChanged;
        _document.LayerPropertiesChanged -= OnStructureChanged;
    }

    /// <summary>Recomposites the pending dirty region and returns it (empty when nothing changed).</summary>
    public IntRect Refresh()
    {
        var rect = _dirty;
        _dirty = IntRect.Empty;
        if (!rect.IsEmpty)
        {
            Composite(rect);
        }

        return rect;
    }

    public void Composite(IntRect rect)
    {
        rect = rect.Intersect(_document.Bounds);
        if (rect.IsEmpty)
        {
            return;
        }

        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            Buffer.AsSpan(((y * Width) + rect.X) * 4, rect.Width * 4).Clear();
        }

        foreach (var layer in _document.Layers)
        {
            if (!layer.Visible)
            {
                continue;
            }

            int opacity = layer.Opacity255;
            if (opacity == 0)
            {
                continue;
            }

            if (layer.BlendMode == LayerBlendMode.Normal)
            {
                BlendLayer(layer.Pixels.Data, opacity, rect);
            }
            else
            {
                BlendLayerWithMode(layer.Pixels.Data, opacity, layer.BlendMode, rect);
            }
        }
    }

    private void BlendLayer(byte[] src, int opacity, IntRect rect)
    {
        var dst = Buffer;
        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            int i = ((y * Width) + rect.X) * 4;
            for (int x = 0; x < rect.Width; x++, i += 4)
            {
                int a = src[i + 3];
                if (a == 0)
                {
                    continue;
                }

                int sa = opacity == 255 ? a : Blend.Div255(a * opacity);
                if (sa == 0)
                {
                    continue;
                }

                if (sa == 255)
                {
                    dst[i] = src[i + 2];
                    dst[i + 1] = src[i + 1];
                    dst[i + 2] = src[i];
                    dst[i + 3] = 255;
                    continue;
                }

                int inv = 255 - sa;
                dst[i] = (byte)(Blend.Div255(src[i + 2] * sa) + Blend.Div255(dst[i] * inv));
                dst[i + 1] = (byte)(Blend.Div255(src[i + 1] * sa) + Blend.Div255(dst[i + 1] * inv));
                dst[i + 2] = (byte)(Blend.Div255(src[i] * sa) + Blend.Div255(dst[i + 2] * inv));
                dst[i + 3] = (byte)(sa + Blend.Div255(dst[i + 3] * inv));
            }
        }
    }

    private void BlendLayerWithMode(byte[] src, int opacity, LayerBlendMode mode, IntRect rect)
    {
        var dst = Buffer;
        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            int i = ((y * Width) + rect.X) * 4;
            for (int x = 0; x < rect.Width; x++, i += 4)
            {
                int sourceAlpha = src[i + 3];
                if (sourceAlpha == 0)
                {
                    continue;
                }

                int sa = opacity == 255 ? sourceAlpha : Blend.Div255(sourceAlpha * opacity);
                if (sa == 0)
                {
                    continue;
                }

                int da = dst[i + 3];
                dst[i] = Blend.CompositePremultipliedChannel(dst[i], da, src[i + 2], sa, mode);
                dst[i + 1] = Blend.CompositePremultipliedChannel(dst[i + 1], da, src[i + 1], sa, mode);
                dst[i + 2] = Blend.CompositePremultipliedChannel(dst[i + 2], da, src[i], sa, mode);
                dst[i + 3] = (byte)(sa + Blend.Div255(da * (255 - sa)));
            }
        }
    }

    private void OnInvalidated(IntRect rect) => _dirty = _dirty.Union(rect);

    private void OnStructureChanged(object? sender, EventArgs e) => InvalidateAll();
}
