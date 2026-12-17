namespace PainT.Core.History;

/// <summary>
/// Records the changed region of one layer during a stroke, fill or transform. Tiles are saved
/// lazily the first time they are touched and compared against their final state on commit,
/// so only really modified tiles are kept.
/// </summary>
public sealed class LayerTransaction
{
    public const int TileSize = 64;

    private readonly HistoryService _history;
    private readonly Document _document;
    private readonly Dictionary<int, byte[]> _before = [];
    private readonly int _tilesX;
    private bool _finished;

    internal LayerTransaction(HistoryService history, Document document, string name, Layer layer)
    {
        _history = history;
        _document = document;
        Name = name;
        Layer = layer;
        _tilesX = (layer.Pixels.Width + TileSize - 1) / TileSize;
    }

    public string Name { get; }

    public Layer Layer { get; }

    /// <summary>Must be called before pixels inside <paramref name="rect"/> are modified.</summary>
    public void Touch(IntRect rect)
    {
        var pixels = Layer.Pixels;
        rect = rect.Intersect(pixels.Bounds);
        if (rect.IsEmpty)
        {
            return;
        }

        for (int ty = rect.Y / TileSize; ty <= (rect.Bottom - 1) / TileSize; ty++)
        {
            for (int tx = rect.X / TileSize; tx <= (rect.Right - 1) / TileSize; tx++)
            {
                int index = (ty * _tilesX) + tx;
                if (!_before.ContainsKey(index))
                {
                    _before[index] = pixels.CopyRegion(TileRect(index));
                }
            }
        }
    }

    /// <summary>The pixel as it was before this transaction changed it.</summary>
    public Rgba32 Original(int x, int y)
    {
        int index = ((y / TileSize) * _tilesX) + (x / TileSize);
        if (!_before.TryGetValue(index, out var tile))
        {
            return Layer.Pixels.GetPixel(x, y);
        }

        var rect = TileRect(index);
        int i = (((y - rect.Y) * rect.Width) + (x - rect.X)) * 4;
        return new Rgba32(tile[i], tile[i + 1], tile[i + 2], tile[i + 3]);
    }

    /// <summary>Restores a region to its pixels from before this transaction and invalidates it.</summary>
    public void RestoreOriginal(IntRect rect)
    {
        if (_finished)
        {
            throw new InvalidOperationException("The transaction has already finished.");
        }

        rect = rect.Intersect(Layer.Pixels.Bounds);
        if (rect.IsEmpty)
        {
            return;
        }

        foreach (var (index, before) in _before)
        {
            var tileRect = TileRect(index);
            var region = rect.Intersect(tileRect);
            if (region.IsEmpty)
            {
                continue;
            }

            var restored = new byte[region.Width * region.Height * 4];
            for (int y = region.Y; y < region.Bottom; y++)
            {
                int sourceOffset = (((y - tileRect.Y) * tileRect.Width) + (region.X - tileRect.X)) * 4;
                int destinationOffset = (y - region.Y) * region.Width * 4;
                before.AsSpan(sourceOffset, region.Width * 4)
                    .CopyTo(restored.AsSpan(destinationOffset, region.Width * 4));
            }

            Layer.Pixels.WriteRegion(region, restored);
            _document.Invalidate(region);
        }
    }

    /// <summary>Records the change as one undo step. Returns false when nothing actually changed.</summary>
    public bool Commit(string? name = null)
    {
        var command = CreateCommand(name);
        if (command == null)
        {
            return false;
        }

        _history.Push(command);
        return true;
    }

    /// <summary>
    /// Finishes the transaction and returns the undo command without recording it (for composite steps),
    /// or null when nothing changed.
    /// </summary>
    public IUndoableCommand? CreateCommand(string? name = null)
    {
        if (_finished)
        {
            return null;
        }

        _finished = true;
        var changes = new List<TileChange>();
        foreach (var (index, before) in _before)
        {
            var rect = TileRect(index);
            var after = Layer.Pixels.CopyRegion(rect);
            if (!before.AsSpan().SequenceEqual(after))
            {
                changes.Add(new TileChange(rect, before, after));
            }
        }

        _before.Clear();
        return changes.Count == 0 ? null : new TileSnapshotCommand(name ?? Name, _document, Layer, changes);
    }

    /// <summary>Restores every touched tile and discards the transaction.</summary>
    public void Rollback()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        IntRect dirty = IntRect.Empty;
        foreach (var (index, before) in _before)
        {
            var rect = TileRect(index);
            Layer.Pixels.WriteRegion(rect, before);
            dirty = dirty.Union(rect);
        }

        _before.Clear();
        _document.Invalidate(dirty);
    }

    private IntRect TileRect(int index)
    {
        int x = (index % _tilesX) * TileSize;
        int y = (index / _tilesX) * TileSize;
        return new IntRect(x, y, Math.Min(TileSize, Layer.Pixels.Width - x), Math.Min(TileSize, Layer.Pixels.Height - y));
    }
}

internal sealed record TileChange(IntRect Rect, byte[] Before, byte[] After);

internal sealed class TileSnapshotCommand : IUndoableCommand
{
    private readonly Document _document;
    private readonly Layer _layer;
    private readonly List<TileChange> _changes;

    public TileSnapshotCommand(string name, Document document, Layer layer, List<TileChange> changes)
    {
        Name = name;
        _document = document;
        _layer = layer;
        _changes = changes;
        ByteSize = changes.Sum(c => (long)c.Before.Length + c.After.Length);
    }

    public string Name { get; }

    public long ByteSize { get; }

    public void Undo() => Apply(static c => c.Before);

    public void Redo() => Apply(static c => c.After);

    private void Apply(Func<TileChange, byte[]> select)
    {
        IntRect dirty = IntRect.Empty;
        foreach (var change in _changes)
        {
            _layer.Pixels.WriteRegion(change.Rect, select(change));
            dirty = dirty.Union(change.Rect);
        }

        _document.Invalidate(dirty);
    }
}
