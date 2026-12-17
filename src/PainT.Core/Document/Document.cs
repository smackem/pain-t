using PainT.Core.History;
using PainT.Core.Persistence;
using PainT.Core.Raster;

namespace PainT.Core;

public sealed class Document
{
    private readonly List<Layer> _layers = [];
    private int _activeLayerIndex = -1;
    private bool _isDirty;
    private string _name = "Untitled";

    public Document(int width, int height)
    {
        Limits.ValidateDimensions(width, height);
        Width = width;
        Height = height;
        Selection = new SelectionMask(width, height);
        History = new HistoryService(this);
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public string Name
    {
        get => _name;
        set
        {
            _name = value;
            DirtyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Path of the file this document was loaded from or saved to, if any.</summary>
    public string? FilePath { get; set; }

    public SelectionMask Selection { get; private set; }

    public HistoryService History { get; }

    /// <summary>Maximum total layer memory for this document.</summary>
    public long MemoryLimitBytes { get; set; } = Limits.DefaultMaxDocumentBytes;

    /// <summary>Layers from bottom (index 0) to top.</summary>
    public IReadOnlyList<Layer> Layers => _layers;

    public IntRect Bounds => new(0, 0, Width, Height);

    public int ActiveLayerIndex
    {
        get => _activeLayerIndex;
        set
        {
            if (value < 0 || value >= _layers.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (_activeLayerIndex == value)
            {
                return;
            }

            _activeLayerIndex = value;
            ActiveLayerChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public Layer? ActiveLayer => _activeLayerIndex >= 0 ? _layers[_activeLayerIndex] : null;

    public bool IsDirty => _isDirty;

    public long LayerBytes => _layers.Sum(l => (long)l.Pixels.Data.Length);

    /// <summary>Raised when a region of the composite changed and must be redrawn.</summary>
    public event Action<IntRect>? Invalidated;

    /// <summary>Raised when the layer list, order, visibility, opacity, blend mode or active layer changed.</summary>
    public event EventHandler? StructureChanged;

    /// <summary>Raised when only the active layer changed.</summary>
    public event EventHandler? ActiveLayerChanged;

    /// <summary>Raised when layer properties change without changing the layer list.</summary>
    public event EventHandler? LayerPropertiesChanged;

    public event EventHandler? DirtyChanged;

    /// <summary>Raised when the selection mask changed (including undo and redo).</summary>
    public event EventHandler? SelectionChanged;

    public event EventHandler? DimensionsChanged;

    public static Document Create(int width, int height, Rgba32 background)
    {
        var doc = new Document(width, height);
        var layer = doc.AddLayer("Background");
        if (background.A != 0)
        {
            layer.Pixels.Fill(background);
        }

        doc.MarkClean();
        return doc;
    }

    /// <summary>Adds a new transparent layer above <paramref name="index"/> (or on top) and makes it active.</summary>
    public Layer AddLayer(string name, int? index = null)
    {
        if (_layers.Count >= Limits.MaxLayers)
        {
            throw new LimitExceededException($"A document can have at most {Limits.MaxLayers} layers.");
        }

        Limits.ValidateDocumentBytes(LayerBytes + ((long)Width * Height * 4), MemoryLimitBytes);
        return InsertLayer(new Layer(name, new PixelBuffer(Width, Height)), index);
    }

    public Layer InsertLayer(Layer layer, int? index = null)
    {
        if (layer.Pixels.Width != Width || layer.Pixels.Height != Height)
        {
            throw new ArgumentException("Layer size must match the canvas.", nameof(layer));
        }

        int at = Math.Clamp(index ?? _layers.Count, 0, _layers.Count);
        _layers.Insert(at, layer);
        _activeLayerIndex = at;
        StructureChanged?.Invoke(this, EventArgs.Empty);
        Invalidate(Bounds);
        MarkDirty();
        return layer;
    }

    /// <summary>
    /// Applies a selection edit as one undoable step. Returns false (and records nothing) when the mask did not change.
    /// </summary>
    public bool ChangeSelection(string name, Action<SelectionMask> edit)
    {
        var before = (byte[]?)Selection.RawData?.Clone();
        edit(Selection);
        var after = Selection.RawData;
        bool same = before == null || after == null
            ? before == null && after == null
            : before.AsSpan().SequenceEqual(after);
        if (same)
        {
            return false;
        }

        History.Push(new SelectionCommand(this, name, before, (byte[]?)after?.Clone()));
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Resizes every layer and the selection mask, recording the change as one undoable step.</summary>
    public bool ResizeImage(int width, int height, ImageResamplingMode mode)
    {
        Limits.ValidateDimensions(width, height);
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown image resampling mode.");
        }

        if (width == Width && height == Height)
        {
            return false;
        }

        long newLayerBytes = checked((long)width * height * 4 * _layers.Count);
        Limits.ValidateDocumentBytes(newLayerBytes, MemoryLimitBytes);

        var before = new DocumentDimensionsState(
            Width,
            Height,
            _layers.Select(layer => layer.Pixels).ToArray(),
            Selection.Clone());
        var resizedLayers = _layers
            .Select(layer => ImageResizer.Resize(layer.Pixels, width, height, mode))
            .ToArray();
        var resizedSelection = Selection.ResizeNearestNeighbour(width, height);
        var after = new DocumentDimensionsState(
            width,
            height,
            resizedLayers.Select(layer => layer.Clone()).ToArray(),
            resizedSelection.Clone());

        ApplyDimensions(width, height, resizedLayers, resizedSelection);
        History.Push(new DocumentStateCommand(this, before, after, "Resize Image"));
        return true;
    }

    /// <summary>Crops or extends the canvas at its bottom and right edges as one undoable step.</summary>
    public bool ResizeCanvas(int width, int height)
    {
        Limits.ValidateDimensions(width, height);
        if (width == Width && height == Height)
        {
            return false;
        }

        long newLayerBytes = checked((long)width * height * 4 * _layers.Count);
        Limits.ValidateDocumentBytes(newLayerBytes, MemoryLimitBytes);

        var before = new DocumentDimensionsState(
            Width,
            Height,
            _layers.Select(layer => layer.Pixels).ToArray(),
            Selection.Clone());
        var resizedLayers = _layers
            .Select(layer => CanvasResizer.ResizeTopLeft(layer.Pixels, width, height))
            .ToArray();
        var resizedSelection = Selection.ResizeCanvasTopLeft(width, height);
        var after = new DocumentDimensionsState(
            width,
            height,
            resizedLayers.Select(layer => layer.Clone()).ToArray(),
            resizedSelection.Clone());

        ApplyDimensions(width, height, resizedLayers, resizedSelection);
        History.Push(new DocumentStateCommand(this, before, after, "Resize Canvas"));
        return true;
    }

    internal void RestoreDimensions(DocumentDimensionsState state)
    {
        if (state.Layers.Length != _layers.Count)
        {
            throw new InvalidOperationException("The layer count does not match the stored document dimensions.");
        }

        var restoredLayers = state.Layers.Select(layer => layer.Clone()).ToArray();
        ApplyDimensions(state.Width, state.Height, restoredLayers, state.Selection.Clone());
    }

    internal void RestoreSelection(byte[]? data)
    {
        Selection.Restore(data);
        NotifySelectionChanged();
    }

    public void Invalidate(IntRect rect)
    {
        rect = rect.Intersect(Bounds);
        if (!rect.IsEmpty)
        {
            Invalidated?.Invoke(rect);
        }
    }

    public void MarkDirty()
    {
        if (_isDirty)
        {
            return;
        }

        _isDirty = true;
        DirtyChanged?.Invoke(this, EventArgs.Empty);
    }

    public void MarkClean()
    {
        if (!_isDirty)
        {
            return;
        }

        _isDirty = false;
        DirtyChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NotifyStructureChanged() => StructureChanged?.Invoke(this, EventArgs.Empty);

    public void NotifySelectionChanged() => SelectionChanged?.Invoke(this, EventArgs.Empty);

    public void NotifyLayerPropertiesChanged()
    {
        LayerPropertiesChanged?.Invoke(this, EventArgs.Empty);
        Invalidate(Bounds);
    }

    private void ApplyDimensions(int width, int height, PixelBuffer[] layers, SelectionMask selection)
    {
        Width = width;
        Height = height;
        for (int i = 0; i < _layers.Count; i++)
        {
            _layers[i].Pixels = layers[i];
        }

        Selection = selection;
        DimensionsChanged?.Invoke(this, EventArgs.Empty);
        StructureChanged?.Invoke(this, EventArgs.Empty);
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        Invalidate(Bounds);
    }

    /// <summary>Starts a previewable selection edit that is recorded in history only when committed.</summary>
    public SelectionEdit BeginSelectionEdit() => new(this);

    /// <summary>Adds a transparent layer above the active one as an undoable step.</summary>
    public Layer CreateLayer(string? name = null)
    {
        CheckCanAddLayer();
        var layer = new Layer(name ?? NextLayerName(), new PixelBuffer(Width, Height));
        int at = Math.Clamp(_activeLayerIndex + 1, 0, _layers.Count);
        StructuralEdit("Add Layer", () =>
        {
            _layers.Insert(at, layer);
            _activeLayerIndex = at;
        });
        return layer;
    }

    /// <summary>Adds an existing layer (for example pasted pixels) above the active one as an undoable step.</summary>
    public Layer AddLayerWithHistory(Layer layer, string historyName)
    {
        if (layer.Pixels.Width != Width || layer.Pixels.Height != Height)
        {
            throw new ArgumentException("Layer size must match the canvas.", nameof(layer));
        }

        CheckCanAddLayer();
        int at = Math.Clamp(_activeLayerIndex + 1, 0, _layers.Count);
        StructuralEdit(historyName, () =>
        {
            _layers.Insert(at, layer);
            _activeLayerIndex = at;
        });
        return layer;
    }

    public Layer DuplicateLayer(int index)
    {
        CheckCanAddLayer();
        var source = _layers[index];
        var copy = new Layer($"{source.Name} copy", source.Pixels.Clone())
        {
            Visible = source.Visible,
            Opacity = source.Opacity,
            BlendMode = source.BlendMode,
            Locked = source.Locked,
        };
        StructuralEdit("Duplicate Layer", () =>
        {
            _layers.Insert(index + 1, copy);
            _activeLayerIndex = index + 1;
        });
        return copy;
    }

    /// <summary>Merges a layer into the layer immediately below it as one undoable step.</summary>
    public bool MergeLayerDown(int index)
    {
        if (index <= 0 || index >= _layers.Count)
        {
            return false;
        }

        long mergedLayerBytes = (long)Width * Height * 4;
        Limits.ValidateDocumentBytes(LayerBytes + mergedLayerBytes, MemoryLimitBytes);

        var below = _layers[index - 1];
        var above = _layers[index];
        var merged = new Layer(below.Name, Flattener.MergeLayers(below, above))
        {
            BlendMode = below.BlendMode,
        };
        StructuralEdit("Merge Layer Down", () =>
        {
            _layers[index - 1] = merged;
            _layers.RemoveAt(index);
            _activeLayerIndex = index - 1;
        });
        return true;
    }

    /// <summary>Flattens the visible composite into a single transparent-capable layer as one undoable step.</summary>
    public bool FlattenImage()
    {
        if (_layers.Count <= 1)
        {
            return false;
        }

        long flattenedLayerBytes = (long)Width * Height * 4;
        Limits.ValidateDocumentBytes(LayerBytes + flattenedLayerBytes, MemoryLimitBytes);

        var flattened = new Layer("Background", Flattener.Flatten(this));
        StructuralEdit("Flatten Image", () =>
        {
            _layers.Clear();
            _layers.Add(flattened);
            _activeLayerIndex = 0;
        });
        return true;
    }

    /// <summary>Deletes a layer. The last remaining layer cannot be deleted.</summary>
    public bool DeleteLayer(int index)
    {
        if (_layers.Count <= 1 || index < 0 || index >= _layers.Count)
        {
            return false;
        }

        StructuralEdit("Delete Layer", () =>
        {
            _layers.RemoveAt(index);
            _activeLayerIndex = Math.Max(0, index - 1);
        });
        return true;
    }

    /// <summary>Moves a layer to a new position in the stack (0 is the bottom).</summary>
    public bool MoveLayer(int from, int to)
    {
        if (from == to || from < 0 || to < 0 || from >= _layers.Count || to >= _layers.Count)
        {
            return false;
        }

        var active = ActiveLayer;
        StructuralEdit("Move Layer", () =>
        {
            var layer = _layers[from];
            _layers.RemoveAt(from);
            _layers.Insert(to, layer);
            _activeLayerIndex = active != null ? _layers.IndexOf(active) : 0;
        });
        return true;
    }

    public void RenameLayer(Layer layer, string name)
    {
        name = name.Trim();
        if (name.Length > 0)
        {
            SetLayerProperty(layer, "Rename Layer", static l => l.Name, static (l, v) => l.Name = v, name);
        }
    }

    public void SetLayerVisible(Layer layer, bool visible) =>
        SetLayerProperty(layer, visible ? "Show Layer" : "Hide Layer", static l => l.Visible, static (l, v) => l.Visible = v, visible);

    public void SetLayerLocked(Layer layer, bool locked) =>
        SetLayerProperty(layer, locked ? "Lock Layer" : "Unlock Layer", static l => l.Locked, static (l, v) => l.Locked = v, locked);

    public void SetLayerOpacity(Layer layer, double opacity) =>
        SetLayerProperty(layer, "Layer Opacity", static l => l.Opacity, static (l, v) => l.Opacity = v, Math.Clamp(opacity, 0, 1));

    public void SetLayerBlendMode(Layer layer, LayerBlendMode blendMode)
    {
        if (!Enum.IsDefined(blendMode))
        {
            throw new ArgumentOutOfRangeException(nameof(blendMode), blendMode, "Unknown layer blend mode.");
        }

        SetLayerProperty(layer, "Layer Blend Mode", static l => l.BlendMode, static (l, v) => l.BlendMode = v, blendMode);
    }

    /// <summary>Changes the opacity without recording history, for live slider feedback. Finish with <see cref="CommitLayerOpacity"/>.</summary>
    public void PreviewLayerOpacity(Layer layer, double opacity)
    {
        layer.Opacity = Math.Clamp(opacity, 0, 1);
        NotifyLayerPropertiesChanged();
    }

    /// <summary>Records one history step for a previewed opacity change.</summary>
    public void CommitLayerOpacity(Layer layer, double originalOpacity)
    {
        double current = layer.Opacity;
        if (Math.Abs(current - originalOpacity) < 1e-9)
        {
            return;
        }

        History.Push(new LayerPropertyCommand(
            this,
            "Layer Opacity",
            () => layer.Opacity = originalOpacity,
            () => layer.Opacity = current));
    }

    internal void RestoreLayers(Layer[] layers, int activeIndex)
    {
        _layers.Clear();
        _layers.AddRange(layers);
        _activeLayerIndex = activeIndex;
        StructureChanged?.Invoke(this, EventArgs.Empty);
        Invalidate(Bounds);
    }

    private void SetLayerProperty<T>(Layer layer, string historyName, Func<Layer, T> get, Action<Layer, T> set, T value)
    {
        var old = get(layer);
        if (EqualityComparer<T>.Default.Equals(old, value))
        {
            return;
        }

        set(layer, value);
        History.Push(new LayerPropertyCommand(this, historyName, () => set(layer, old), () => set(layer, value)));
        NotifyLayerPropertiesChanged();
    }

    private void StructuralEdit(string historyName, Action mutate)
    {
        var before = _layers.ToArray();
        int beforeActive = _activeLayerIndex;
        mutate();
        History.Push(new LayerStructureCommand(this, historyName, before, beforeActive, _layers.ToArray(), _activeLayerIndex));
        StructureChanged?.Invoke(this, EventArgs.Empty);
        Invalidate(Bounds);
    }

    private void CheckCanAddLayer()
    {
        if (_layers.Count >= Limits.MaxLayers)
        {
            throw new LimitExceededException($"A document can have at most {Limits.MaxLayers} layers.");
        }

        Limits.ValidateDocumentBytes(LayerBytes + ((long)Width * Height * 4), MemoryLimitBytes);
    }

    private string NextLayerName()
    {
        int n = _layers.Count + 1;
        while (_layers.Any(l => l.Name == $"Layer {n}"))
        {
            n++;
        }

        return $"Layer {n}";
    }
}
