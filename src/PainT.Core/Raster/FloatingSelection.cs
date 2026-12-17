using PainT.Core.History;

namespace PainT.Core.Raster;

/// <summary>
/// Uncommitted ("floating") pixels on a layer: the selected pixels of a layer that are being moved or
/// resized, or freshly pasted pixels. The layer shows the live result while the original tiles are kept
/// in a transaction, so <see cref="Cancel"/> restores the layer exactly and <see cref="Commit"/> records
/// one undo step covering pixels and selection (FR-09).
/// </summary>
public sealed class FloatingSelection
{
    private readonly Document _document;
    private readonly Layer _layer;
    private readonly LayerTransaction _transaction;
    private readonly SelectionEdit _selectionEdit;
    private readonly PixelBuffer _content;
    private readonly byte[] _coverage;
    private readonly IntRect _source;
    private readonly bool _isPaste;
    private readonly bool _updateMask;
    private IntRect _dest;
    private bool _finished;

    private FloatingSelection(
        Document document, Layer layer, PixelBuffer content, byte[] coverage, IntRect source, IntRect dest, bool isPaste, bool updateMask)
    {
        _document = document;
        _layer = layer;
        _content = content;
        _coverage = coverage;
        _source = source;
        _dest = dest;
        _isPaste = isPaste;
        _updateMask = updateMask;
        _transaction = document.History.BeginLayerEdit("Move Pixels", layer);
        _selectionEdit = document.BeginSelectionEdit();
    }

    public Layer Layer => _layer;

    /// <summary>The original bounds of the lifted pixels (empty for pasted content).</summary>
    public IntRect Source => _source;

    public IntRect Dest => _dest;

    public PixelBuffer Content => _content;

    public bool IsPaste => _isPaste;

    public bool IsFinished => _finished;

    public string OperationName => _isPaste
        ? "Paste"
        : _dest.Width != _source.Width || _dest.Height != _source.Height ? "Resize Pixels" : "Move Pixels";

    /// <summary>
    /// Lifts the selected pixels of a layer (the whole layer when nothing is selected) so they can be moved.
    /// Returns null when there is nothing to lift.
    /// </summary>
    public static FloatingSelection? Lift(Document document, Layer layer)
    {
        var content = Extract(document, layer, out var bounds, out var coverage);
        if (content == null)
        {
            return null;
        }

        var floating = new FloatingSelection(
            document, layer, content, coverage!, bounds, bounds, isPaste: false, updateMask: document.Selection.HasSelection);
        floating.RenderRegion(bounds);
        floating.WriteMask(bounds);
        document.Invalidate(bounds);
        return floating;
    }

    /// <summary>Places new pixels (for example from the clipboard) as floating content at (x, y).</summary>
    public static FloatingSelection FromPixels(Document document, Layer layer, PixelBuffer content, int x, int y)
    {
        var coverage = new byte[content.Width * content.Height];
        Array.Fill(coverage, (byte)255);
        var dest = new IntRect(x, y, content.Width, content.Height);
        var floating = new FloatingSelection(
            document, layer, content.Clone(), coverage, IntRect.Empty, dest, isPaste: true, updateMask: true);
        floating.RenderRegion(dest);
        floating.WriteMask(IntRect.Empty);
        document.Invalidate(dest);
        return floating;
    }

    /// <summary>
    /// Copies the selected pixels of a layer (alpha scaled by selection coverage) into a tightly cropped buffer.
    /// </summary>
    internal static PixelBuffer? Extract(Document document, Layer layer, out IntRect bounds, out byte[]? coverage)
    {
        var selection = document.Selection;
        bounds = selection.Bounds.Intersect(layer.Pixels.Bounds);
        coverage = null;
        if (bounds.IsEmpty)
        {
            return null;
        }

        var content = new PixelBuffer(bounds.Width, bounds.Height);
        coverage = new byte[bounds.Width * bounds.Height];
        for (int y = 0; y < bounds.Height; y++)
        {
            for (int x = 0; x < bounds.Width; x++)
            {
                byte c = selection.Coverage(bounds.X + x, bounds.Y + y);
                coverage[(y * bounds.Width) + x] = c;
                if (c == 0)
                {
                    continue;
                }

                var px = layer.Pixels.GetPixel(bounds.X + x, bounds.Y + y);
                byte alpha = c == 255 ? px.A : Blend.Div255(px.A * c);
                content.SetPixel(x, y, new Rgba32(px.R, px.G, px.B, alpha));
            }
        }

        return content;
    }

    public void MoveTo(int x, int y) => SetDest(new IntRect(x, y, _dest.Width, _dest.Height));

    /// <summary>Changes the placement (position and size) of the floating pixels; size is at least 1x1.</summary>
    public void SetDest(IntRect dest)
    {
        if (_finished)
        {
            return;
        }

        dest = new IntRect(dest.X, dest.Y, Math.Max(1, dest.Width), Math.Max(1, dest.Height));
        if (dest == _dest)
        {
            return;
        }

        var old = _dest;
        _dest = dest;
        var region = old.Union(dest);
        RenderRegion(region);
        WriteMask(old);
        _document.Invalidate(region);
    }

    /// <summary>Applies the floating pixels as one undo step. Unchanged lifted pixels are simply put back.</summary>
    public bool Commit()
    {
        if (_finished)
        {
            return false;
        }

        if (!_isPaste && _dest == _source)
        {
            Cancel();
            return false;
        }

        _finished = true;
        string name = OperationName;
        var parts = new List<IUndoableCommand>();
        if (_transaction.CreateCommand(name) is { } pixels)
        {
            parts.Add(pixels);
        }

        if (_updateMask && _selectionEdit.CreateCommand(name) is { } selection)
        {
            parts.Add(selection);
        }

        if (parts.Count == 0)
        {
            return false;
        }

        _document.History.Push(parts.Count == 1 ? parts[0] : new CompositeCommand(name, parts));
        return true;
    }

    /// <summary>Discards the floating pixels and restores the layer and selection exactly as they were.</summary>
    public void Cancel()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        _transaction.Rollback();
        _selectionEdit.Cancel();
    }

    private int SampleX(int x) => (int)Math.Min(_content.Width - 1, ((((long)(x - _dest.X) * 2) + 1) * _content.Width) / (2L * _dest.Width));

    private int SampleY(int y) => (int)Math.Min(_content.Height - 1, ((((long)(y - _dest.Y) * 2) + 1) * _content.Height) / (2L * _dest.Height));

    private void RenderRegion(IntRect region)
    {
        var pixels = _layer.Pixels;
        region = region.Intersect(pixels.Bounds);
        if (region.IsEmpty)
        {
            return;
        }

        _transaction.Touch(region);
        for (int y = region.Y; y < region.Bottom; y++)
        {
            for (int x = region.X; x < region.Right; x++)
            {
                var p = _transaction.Original(x, y);
                if (_source.Contains(x, y))
                {
                    byte c = _coverage[((y - _source.Y) * _source.Width) + (x - _source.X)];
                    if (c == 255)
                    {
                        p = Rgba32.Transparent;
                    }
                    else if (c > 0)
                    {
                        p = p.WithAlpha(Blend.Div255(p.A * (255 - c)));
                    }
                }

                if (_dest.Contains(x, y))
                {
                    var s = _content.GetPixel(SampleX(x), SampleY(y));
                    if (s.A != 0)
                    {
                        p = Blend.Over(p, s);
                    }
                }

                pixels.SetPixel(x, y, p);
            }
        }
    }

    /// <summary>Makes the selection mask follow the floating pixels (when the original had a selection or for pastes).</summary>
    private void WriteMask(IntRect clear)
    {
        if (!_updateMask)
        {
            return;
        }

        var mask = _document.Selection;
        var data = mask.EnsureData();
        int w = mask.Width;
        var bounds = new IntRect(0, 0, mask.Width, mask.Height);

        // The very first update replaces the original selection, which lies inside the source bounds.
        foreach (var area in new[] { clear.Intersect(bounds), _source.Intersect(bounds) })
        {
            for (int y = area.Y; y < area.Bottom; y++)
            {
                Array.Clear(data, (y * w) + area.X, area.Width);
            }
        }

        var d = _dest.Intersect(bounds);
        for (int y = d.Y; y < d.Bottom; y++)
        {
            int sy = SampleY(y);
            for (int x = d.X; x < d.Right; x++)
            {
                data[(y * w) + x] = _coverage[(sy * _content.Width) + SampleX(x)];
            }
        }

        _document.NotifySelectionChanged();
    }
}
