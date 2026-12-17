using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PainT.Core;
using PainT.Core.Persistence;
using PainT.Core.Raster;
using CoreDocument = PainT.Core.Document;

namespace PainT.App.ViewModels;

public sealed class DocumentViewModel : ObservableObject, IDisposable
{
    private double _zoom = 1.0;
    private int? _cursorX;
    private int? _cursorY;
    private string _notice = string.Empty;
    private IntRect? _pendingSelection;
    private IntRect? _transformBounds;
    private bool _isFloating;
    private bool _rebuilding;
    private LayerViewModel? _activeLayer;

    public DocumentViewModel(CoreDocument document)
    {
        Document = document;
        Compositor = new Compositor(document);
        document.DimensionsChanged += OnDimensionsChanged;
        document.StructureChanged += OnStructureChanged;
        document.ActiveLayerChanged += OnActiveLayerChanged;
        document.LayerPropertiesChanged += OnLayerPropertiesChanged;
        document.DirtyChanged += OnDirtyChanged;
        document.History.Changed += OnHistoryChanged;
        AddLayerCommand = new RelayCommand(() => Edit("Cannot add layer", () => Document.CreateLayer()));
        DuplicateLayerCommand = new RelayCommand(
            () => Edit("Cannot duplicate layer", () => Document.DuplicateLayer(Document.ActiveLayerIndex)));
        DeleteLayerCommand = new RelayCommand(
            () => Edit("Cannot delete layer", () => Document.DeleteLayer(Document.ActiveLayerIndex)),
            () => Document.Layers.Count > 1);
        MergeLayerDownCommand = new RelayCommand(
            () => Edit("Cannot merge layers", () => Document.MergeLayerDown(Document.ActiveLayerIndex)),
            () => Document.ActiveLayerIndex > 0);
        FlattenImageCommand = new RelayCommand(
            () => Edit("Cannot flatten image", () => Document.FlattenImage()),
            () => Document.Layers.Count > 1);
        MoveLayerUpCommand = new RelayCommand(
            () => Edit("Cannot move layer", () => Document.MoveLayer(Document.ActiveLayerIndex, Document.ActiveLayerIndex + 1)),
            () => Document.ActiveLayerIndex < Document.Layers.Count - 1);
        MoveLayerDownCommand = new RelayCommand(
            () => Edit("Cannot move layer", () => Document.MoveLayer(Document.ActiveLayerIndex, Document.ActiveLayerIndex - 1)),
            () => Document.ActiveLayerIndex > 0);
        RebuildLayers();
    }

    public ICommand AddLayerCommand { get; }

    public ICommand DuplicateLayerCommand { get; }

    public ICommand DeleteLayerCommand { get; }

    public ICommand MergeLayerDownCommand { get; }

    public ICommand FlattenImageCommand { get; }

    public ICommand MoveLayerUpCommand { get; }

    public ICommand MoveLayerDownCommand { get; }

    /// <summary>Called before any edit that must not overlap a floating selection or an unfinished stroke.</summary>
    public Action? PrepareForEdit { get; set; }

    /// <summary>Raised with (title, message) when an operation fails with a user-visible error.</summary>
    public event Action<string, string>? ErrorOccurred;

    /// <summary>Bounds of the transform frame (with handles) shown by the overlay, or null when hidden.</summary>
    public IntRect? TransformBounds
    {
        get => _transformBounds;
        set => SetProperty(ref _transformBounds, value);
    }

    /// <summary>True while pixels are floating (uncommitted).</summary>
    public bool IsFloating
    {
        get => _isFloating;
        set => SetProperty(ref _isFloating, value);
    }

    /// <summary>Top-left image pixel currently visible in the canvas view; pastes are placed here.</summary>
    public (int X, int Y) ViewportOrigin { get; set; }

    public bool HasActiveLayer => _activeLayer != null;

    public CoreDocument Document { get; }

    public Compositor Compositor { get; private set; }

    /// <summary>Layers in display order: the top-most layer first.</summary>
    public ObservableCollection<LayerViewModel> Layers { get; } = [];

    public string Name => Document.Name;

    public bool IsDirty => Document.IsDirty;

    public bool CanUndo => Document.History.CanUndo;

    public bool CanRedo => Document.History.CanRedo;

    public string UndoHeader => Document.History.UndoName is { } n ? $"_Undo {n}" : "_Undo";

    public string RedoHeader => Document.History.RedoName is { } n ? $"_Redo {n}" : "_Redo";

    /// <summary>A short message for the status bar (for example why a tool did nothing).</summary>
    public string Notice
    {
        get => _notice;
        set => SetProperty(ref _notice, value);
    }

    /// <summary>The rectangle being dragged by a selection tool; shown by the overlay until it is committed.</summary>
    public IntRect? PendingSelection
    {
        get => _pendingSelection;
        set => SetProperty(ref _pendingSelection, value);
    }

    public string SizeText => $"{Document.Width} × {Document.Height} px";

    public double Zoom
    {
        get => _zoom;
        set
        {
            if (SetProperty(ref _zoom, value))
            {
                OnPropertyChanged(nameof(ZoomText));
            }
        }
    }

    public string ZoomText => $"{Math.Round(_zoom * 100, 1)}%";

    public string CursorText => _cursorX is { } x && _cursorY is { } y ? $"{x}, {y} px" : string.Empty;

    public LayerViewModel? ActiveLayer
    {
        get => _activeLayer;
        set
        {
            if (_rebuilding || value == null || ReferenceEquals(value, _activeLayer))
            {
                return;
            }

            int index = Document.Layers.ToList().IndexOf(value.Layer);
            if (index >= 0)
            {
                PrepareForEdit?.Invoke();
                Document.ActiveLayerIndex = index;
            }
        }
    }

    /// <summary>Raised when a menu command asks the canvas view to change the viewport.</summary>
    public event Action<ViewAction>? ViewActionRequested;

    public void RequestView(ViewAction action) => ViewActionRequested?.Invoke(action);

    public void SetCursor(int? x, int? y)
    {
        if (_cursorX == x && _cursorY == y)
        {
            return;
        }

        _cursorX = x;
        _cursorY = y;
        OnPropertyChanged(nameof(CursorText));
    }

    public void Dispose()
    {
        Document.StructureChanged -= OnStructureChanged;
        Document.DimensionsChanged -= OnDimensionsChanged;
        Document.ActiveLayerChanged -= OnActiveLayerChanged;
        Document.LayerPropertiesChanged -= OnLayerPropertiesChanged;
        Document.DirtyChanged -= OnDirtyChanged;
        Document.History.Changed -= OnHistoryChanged;
        Compositor.Dispose();
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoHeader));
        OnPropertyChanged(nameof(RedoHeader));
    }

    private void OnDirtyChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(Name));
    }

    private void OnStructureChanged(object? sender, EventArgs e) => RebuildLayers();

    private void OnDimensionsChanged(object? sender, EventArgs e)
    {
        var oldCompositor = Compositor;
        Compositor = new Compositor(Document);
        oldCompositor.Dispose();
        OnPropertyChanged(nameof(Compositor));
        OnPropertyChanged(nameof(SizeText));
    }

    private void OnActiveLayerChanged(object? sender, EventArgs e)
    {
        _activeLayer = Layers.FirstOrDefault(l => ReferenceEquals(l.Layer, Document.ActiveLayer));
        OnPropertyChanged(nameof(ActiveLayer));
        OnPropertyChanged(nameof(HasActiveLayer));
        NotifyLayerCommands();
    }

    private void OnLayerPropertiesChanged(object? sender, EventArgs e)
    {
        foreach (var layer in Layers)
        {
            layer.Refresh();
        }
    }

    private void Edit(string errorTitle, Action action)
    {
        PrepareForEdit?.Invoke();
        try
        {
            action();
        }
        catch (LimitExceededException ex)
        {
            ErrorOccurred?.Invoke(errorTitle, ex.Message);
        }
    }

    private void NotifyLayerCommands()
    {
        foreach (var command in new[]
        {
            DeleteLayerCommand,
            MergeLayerDownCommand,
            FlattenImageCommand,
            MoveLayerUpCommand,
            MoveLayerDownCommand,
        })
        {
            ((RelayCommand)command).NotifyCanExecuteChanged();
        }
    }

    private void RebuildLayers()
    {
        _rebuilding = true;
        try
        {
            Layers.Clear();
            LayerViewModel? active = null;
            for (int i = Document.Layers.Count - 1; i >= 0; i--)
            {
                var vm = new LayerViewModel(this, Document.Layers[i]);
                Layers.Add(vm);
                if (i == Document.ActiveLayerIndex)
                {
                    active = vm;
                }
            }

            _activeLayer = active;
            OnPropertyChanged(nameof(ActiveLayer));
            OnPropertyChanged(nameof(HasActiveLayer));
            NotifyLayerCommands();
        }
        finally
        {
            _rebuilding = false;
        }
    }
}
