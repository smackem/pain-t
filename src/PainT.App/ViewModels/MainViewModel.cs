using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PainT.App.Services;
using PainT.App.Tools;
using PainT.Core;
using PainT.Core.Persistence;
using PainT.Core.Raster;
using CoreDocument = PainT.Core.Document;

namespace PainT.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private const string AppName = "PainT";

    private readonly IDialogService _dialogs;
    private readonly AppSettings _appSettings;
    private readonly IClipboardService _clipboard;
    private readonly TransformTool _transformTool;
    private DocumentViewModel? _document;
    private ToolViewModel _activeTool;

    public MainViewModel(IDialogService dialogs, AppSettings? appSettings = null, IClipboardService? clipboard = null)
    {
        _dialogs = dialogs;
        _appSettings = appSettings ?? new AppSettings();
        _clipboard = clipboard ?? new MemoryClipboardService();
        _transformTool = new TransformTool();
        Settings = new ToolSettingsViewModel();
        Tools =
        [
            new(ToolKind.Pen, "Pen", "Pen", "✎", Key.P, new PenTool(Settings), SelectTool),
            new(ToolKind.Brush, "Brush", "Brush", "●", Key.B, new BrushTool(Settings), SelectTool),
            new(ToolKind.Gradient, "Gradient", "Gradient", "◧", Key.G, new GradientTool(Settings), SelectTool),
            new(ToolKind.Fill, "Fill", "Fill", "◩", Key.F, new FillTool(Settings), SelectTool),
            new(ToolKind.RectSelect, "Rectangle Select", "Select", "▭", Key.S, new RectSelectTool(Settings), SelectTool),
            new(ToolKind.MagicWand, "Magic Wand", "Wand", "✦", Key.W, new MagicWandTool(Settings), SelectTool),
            new(ToolKind.MoveSelection, "Move Selection", "Move", "✥", Key.M, new MoveSelectionTool(), SelectTool),
            new(ToolKind.Transform, "Transform Pixels", "Resize", "⤡", Key.T, _transformTool, SelectTool),
        ];
        _activeTool = Tools[0];
        _activeTool.IsActive = true;
        CopyCommand = new AsyncRelayCommand(CopyAsync, () => Document != null);
        CutCommand = new AsyncRelayCommand(CutAsync, () => Document != null);
        PasteCommand = new AsyncRelayCommand(PasteAsync, () => Document != null);
        PasteAsNewLayerCommand = new AsyncRelayCommand(PasteAsNewLayerAsync, () => Document != null);

        NewCommand = new AsyncRelayCommand(NewDocumentAsync);
        OpenCommand = new AsyncRelayCommand(OpenAsync);
        SaveCommand = new AsyncRelayCommand(() => SaveAsync(), () => Document != null);
        SaveAsCommand = new AsyncRelayCommand(() => SaveAsAsync(), () => Document != null);
        ExportPngCommand = new AsyncRelayCommand(() => ExportAsync(ImageFileFormat.Png), () => Document != null);
        ExportJpegCommand = new AsyncRelayCommand(() => ExportAsync(ImageFileFormat.Jpeg), () => Document != null);
        UndoCommand = new RelayCommand(Undo, () => Document?.CanUndo == true);
        RedoCommand = new RelayCommand(Redo, () => Document?.CanRedo == true);
        SelectAllCommand = new RelayCommand(SelectAll, () => Document != null);
        DeselectCommand = new RelayCommand(Deselect, () => Document != null);
        InvertSelectionCommand = new RelayCommand(InvertSelection, () => Document != null);
        DeleteCommand = new RelayCommand(DeleteSelection, () => Document != null);
        FillForegroundCommand = new RelayCommand(FillForegroundSelection, () => Document != null);
        FillBackgroundCommand = new RelayCommand(FillBackgroundSelection, () => Document != null);
        ResizeImageCommand = new AsyncRelayCommand(ResizeImageAsync, () => Document != null);
        ResizeCanvasCommand = new AsyncRelayCommand(ResizeCanvasAsync, () => Document != null);
        InvertColorsCommand = new RelayCommand(() => ApplyFilter(FilterKind.InvertColors), () => Document != null);
        BlackAndWhiteCommand = new RelayCommand(() => ApplyFilter(FilterKind.BlackAndWhite), () => Document != null);
        BrightenCommand = new AsyncRelayCommand(() => ApplyParameterizedFilterAsync(
            FilterKind.Brighten, new FilterParameterOptions("Brighten", "Amount (%)", 10, 1, FilterOps.MaximumIntensityPercent)),
            () => Document != null);
        DarkenCommand = new AsyncRelayCommand(() => ApplyParameterizedFilterAsync(
            FilterKind.Darken, new FilterParameterOptions("Darken", "Amount (%)", 10, 1, FilterOps.MaximumIntensityPercent)),
            () => Document != null);
        GaussianBlurCommand = new AsyncRelayCommand(() => ApplyParameterizedFilterAsync(
            FilterKind.GaussianBlur, new FilterParameterOptions("Gaussian Blur", "Radius (px)", 2, 1, FilterOps.MaximumRadius)),
            () => Document != null);
        MedianBlurCommand = new AsyncRelayCommand(() => ApplyParameterizedFilterAsync(
            FilterKind.MedianBlur, new FilterParameterOptions("Median Blur", "Radius (px)", 1, 1, FilterOps.MaximumRadius)),
            () => Document != null);
        ZoomInCommand = new RelayCommand(() => Document?.RequestView(ViewAction.ZoomIn), () => Document != null);
        ZoomOutCommand = new RelayCommand(() => Document?.RequestView(ViewAction.ZoomOut), () => Document != null);
        ActualSizeCommand = new RelayCommand(() => Document?.RequestView(ViewAction.ActualSize), () => Document != null);
        FitToWindowCommand = new RelayCommand(() => Document?.RequestView(ViewAction.FitToWindow), () => Document != null);
    }

    public ToolSettingsViewModel Settings { get; }

    public ObservableCollection<ToolViewModel> Tools { get; }

    public ICommand NewCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand SaveAsCommand { get; }

    public ICommand ExportPngCommand { get; }

    public ICommand ExportJpegCommand { get; }

    public ICommand UndoCommand { get; }

    public ICommand RedoCommand { get; }

    public ICommand CopyCommand { get; }

    public ICommand CutCommand { get; }

    public ICommand PasteCommand { get; }

    public ICommand PasteAsNewLayerCommand { get; }

    public ICommand SelectAllCommand { get; }

    public ICommand DeselectCommand { get; }

    public ICommand InvertSelectionCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand FillForegroundCommand { get; }

    public ICommand FillBackgroundCommand { get; }

    public ICommand ResizeImageCommand { get; }

    public ICommand ResizeCanvasCommand { get; }

    public ICommand InvertColorsCommand { get; }

    public ICommand BlackAndWhiteCommand { get; }

    public ICommand BrightenCommand { get; }

    public ICommand DarkenCommand { get; }

    public ICommand GaussianBlurCommand { get; }

    public ICommand MedianBlurCommand { get; }

    public ICommand ZoomInCommand { get; }

    public ICommand ZoomOutCommand { get; }

    public ICommand ActualSizeCommand { get; }

    public ICommand FitToWindowCommand { get; }

    public DocumentViewModel? Document
    {
        get => _document;
        private set
        {
            var old = _document;
            if (old != null)
            {
                ActiveTool.Implementation?.FinishInteraction(old);
                ActiveTool.Implementation?.Deactivated(old);
            }

            if (!SetProperty(ref _document, value))
            {
                return;
            }

            if (old != null)
            {
                old.PropertyChanged -= OnDocumentPropertyChanged;
                old.PrepareForEdit = null;
                old.ErrorOccurred -= OnDocumentError;
                old.Dispose();
            }

            if (value != null)
            {
                value.PropertyChanged += OnDocumentPropertyChanged;
                value.PrepareForEdit = () => ActiveTool.Implementation?.FinishInteraction(_document);
                value.ErrorOccurred += OnDocumentError;
                ActiveTool.Implementation?.Activated(value);
            }

            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(HasDocument));
            OnPropertyChanged(nameof(UndoHeader));
            OnPropertyChanged(nameof(RedoHeader));
            NotifyCommandStates();
        }
    }

    public bool HasDocument => _document != null;

    public ToolViewModel ActiveTool
    {
        get => _activeTool;
        private set
        {
            var old = _activeTool;
            if (ReferenceEquals(old, value))
            {
                return;
            }

            old.Implementation?.FinishInteraction(Document);
            old.Implementation?.Deactivated(Document);
            if (SetProperty(ref _activeTool, value))
            {
                old.IsActive = false;
                value.IsActive = true;
                value.Implementation?.Activated(Document);
                OnPropertyChanged(nameof(ActiveToolImplementation));
                OnPropertyChanged(nameof(IsPenActive));
                OnPropertyChanged(nameof(IsBrushActive));
                OnPropertyChanged(nameof(IsGradientActive));
                OnPropertyChanged(nameof(IsFillActive));
                OnPropertyChanged(nameof(IsMoveToolActive));
                OnPropertyChanged(nameof(IsTransformActive));
                OnPropertyChanged(nameof(IsWandActive));
                OnPropertyChanged(nameof(IsSelectionToolActive));
            }
        }
    }

    public ITool? ActiveToolImplementation => _activeTool.Implementation;

    public bool IsPenActive => _activeTool.Kind == ToolKind.Pen;

    public bool IsBrushActive => _activeTool.Kind == ToolKind.Brush;

    public bool IsGradientActive => _activeTool.Kind == ToolKind.Gradient;

    public bool IsFillActive => _activeTool.Kind == ToolKind.Fill;

    public bool IsWandActive => _activeTool.Kind == ToolKind.MagicWand;

    public bool IsMoveToolActive => _activeTool.Kind == ToolKind.MoveSelection;

    public bool IsTransformActive => _activeTool.Kind == ToolKind.Transform;

    public bool IsSelectionToolActive => _activeTool.Kind is ToolKind.RectSelect or ToolKind.MagicWand;

    public string UndoHeader => _document?.UndoHeader ?? "_Undo";

    public string RedoHeader => _document?.RedoHeader ?? "_Redo";

    public string Title => _document == null
        ? AppName
        : $"{_document.Name}{(_document.IsDirty ? "*" : string.Empty)} — {AppName}";

    /// <summary>Gives the active tool a chance to handle Enter, Escape and arrow keys. Returns true when consumed.</summary>
    public bool HandleKey(Key key, KeyModifiers modifiers) =>
        _document != null && ActiveTool.Implementation?.KeyDown(_document, key, modifiers) == true;

    public void CreateDocument(NewDocumentOptions options)
    {
        AttachDocument(CoreDocument.Create(options.Width, options.Height, options.BackgroundColor));
    }

    private void AttachDocument(CoreDocument document)
    {
        document.History.MemoryBudgetBytes = _appSettings.HistoryBudgetBytes;
        Document = new DocumentViewModel(document);
    }

    /// <summary>Returns true when it is safe to replace or close the current document.</summary>
    public async Task<bool> ConfirmDiscardAsync()
    {
        if (_document is not { IsDirty: true })
        {
            return true;
        }

        ActiveTool.Implementation?.FinishInteraction(_document);
        var choice = await _dialogs.ConfirmUnsavedAsync(_document.Name, canSave: true);
        if (choice == UnsavedChoice.Save)
        {
            return await SaveAsync();
        }

        return choice == UnsavedChoice.Discard;
    }

    private async Task NewDocumentAsync()
    {
        if (!await ConfirmDiscardAsync())
        {
            return;
        }

        var options = await _dialogs.ShowNewDocumentAsync();
        if (options == null)
        {
            return;
        }

        try
        {
            CreateDocument(options);
        }
        catch (LimitExceededException ex)
        {
            await _dialogs.ShowErrorAsync("Cannot create image", ex.Message);
        }
    }

    private async Task OpenAsync()
    {
        if (!await ConfirmDiscardAsync())
        {
            return;
        }

        string? path = await _dialogs.PickOpenFileAsync();
        if (path == null)
        {
            return;
        }

        try
        {
            CoreDocument document;
            if (path.EndsWith(ProjectFile.Extension, StringComparison.OrdinalIgnoreCase))
            {
                document = await Task.Run(() => ProjectFile.Load(path));
            }
            else
            {
                var pixels = await Task.Run(() => ImageCodec.DecodeFile(path));
                document = new CoreDocument(pixels.Width, pixels.Height)
                {
                    Name = Path.GetFileNameWithoutExtension(path),
                };
                document.InsertLayer(new Layer("Background", pixels));
                document.MarkClean();
            }

            AttachDocument(document);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            await _dialogs.ShowErrorAsync("Cannot open file", $"{Path.GetFileName(path)}: {ex.Message}");
        }
    }

    private async Task ResizeImageAsync()
    {
        var document = _document;
        if (document == null)
        {
            return;
        }

        var options = await _dialogs.ShowResizeImageAsync(document.Document.Width, document.Document.Height);
        if (options == null || !ReferenceEquals(document, _document))
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(document);
        try
        {
            document.Document.ResizeImage(options.Width, options.Height, options.Interpolation);
        }
        catch (LimitExceededException ex)
        {
            await _dialogs.ShowErrorAsync("Cannot resize image", ex.Message);
        }
    }

    private async Task ResizeCanvasAsync()
    {
        var document = _document;
        if (document == null)
        {
            return;
        }

        var options = await _dialogs.ShowResizeCanvasAsync(document.Document.Width, document.Document.Height);
        if (options == null || !ReferenceEquals(document, _document))
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(document);
        try
        {
            document.Document.ResizeCanvas(options.Width, options.Height);
        }
        catch (LimitExceededException ex)
        {
            await _dialogs.ShowErrorAsync("Cannot resize canvas", ex.Message);
        }
    }

    private async Task ApplyParameterizedFilterAsync(FilterKind filter, FilterParameterOptions options)
    {
        var document = _document;
        if (document == null)
        {
            return;
        }

        int? parameter = await _dialogs.ShowFilterParameterAsync(options);
        if (parameter == null || !ReferenceEquals(document, _document))
        {
            return;
        }

        ApplyFilter(document, filter, parameter.Value);
    }

    private void ApplyFilter(FilterKind filter, int parameter = 0) => ApplyFilter(_document, filter, parameter);

    private void ApplyFilter(DocumentViewModel? document, FilterKind filter, int parameter = 0)
    {
        if (document == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(document);
        var layer = ToolHelpers.GetEditableLayer(document);
        if (layer == null)
        {
            return;
        }

        var transaction = document.Document.History.BeginLayerEdit(FilterName(filter), layer);
        try
        {
            PixelOps.ApplyFilter(document.Document, transaction, filter, parameter);
            transaction.Commit();
        }
        catch (LimitExceededException ex)
        {
            transaction.Rollback();
            _ = _dialogs.ShowErrorAsync("Cannot apply filter", ex.Message);
        }
    }

    private static string FilterName(FilterKind filter) => filter switch
    {
        FilterKind.InvertColors => "Invert Colors",
        FilterKind.BlackAndWhite => "Black and White",
        FilterKind.Brighten => "Brighten",
        FilterKind.Darken => "Darken",
        FilterKind.GaussianBlur => "Gaussian Blur",
        FilterKind.MedianBlur => "Median Blur",
        _ => filter.ToString(),
    };

    private async Task ExportAsync(ImageFileFormat format)
    {
        if (_document == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(_document);
        var document = _document.Document;
        string formatName = format == ImageFileFormat.Png ? "PNG" : "JPEG";

        JpegExportOptions? jpeg = null;
        if (format == ImageFileFormat.Jpeg)
        {
            jpeg = await _dialogs.ShowJpegExportAsync(Settings.BackgroundRgba);
            if (jpeg == null)
            {
                return;
            }
        }
        else if (document.Layers.Count > 1 && !await _dialogs.ConfirmFlattenAsync(formatName))
        {
            return;
        }

        string? path = await _dialogs.PickExportPathAsync(document.Name, format);
        if (path == null)
        {
            return;
        }

        path = EnsureExtension(path, format);
        try
        {
            // Flatten on the UI thread so the exported image is a consistent snapshot.
            var flat = Flattener.Flatten(document, jpeg?.Background);
            int quality = jpeg?.Quality ?? 100;
            await Task.Run(() => AtomicFile.WriteAllBytes(path, ImageCodec.Encode(flat, format, quality)));
            _document.Notice = $"Exported {Path.GetFileName(path)}";
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            await _dialogs.ShowErrorAsync("Export failed", $"{Path.GetFileName(path)}: {ex.Message}");
        }
    }

    private static string EnsureExtension(string path, ImageFileFormat format)
    {
        var existing = ImageCodec.FormatFromExtension(path);
        if (existing == format)
        {
            return path;
        }

        return path + (format == ImageFileFormat.Png ? ".png" : ".jpg");
    }

    private static bool IsExpected(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or ImageFormatException or LimitExceededException
            or ProjectFormatException or InvalidDataException or OutOfMemoryException;

    /// <summary>Saves the layered project; asks for a location the first time. Returns true when saved.</summary>
    public async Task<bool> SaveAsync()
    {
        if (_document == null)
        {
            return false;
        }

        ActiveTool.Implementation?.FinishInteraction(_document);
        return _document.Document.FilePath is { } path
            ? await WriteProjectAsync(_document, path)
            : await SaveAsAsync();
    }

    public async Task<bool> SaveAsAsync()
    {
        var doc = _document;
        if (doc == null)
        {
            return false;
        }

        ActiveTool.Implementation?.FinishInteraction(doc);
        string? path = await _dialogs.PickSaveProjectPathAsync(doc.Name);
        if (path == null)
        {
            return false;
        }

        if (!path.EndsWith(ProjectFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            path += ProjectFile.Extension;
        }

        return await WriteProjectAsync(doc, path);
    }

    private async Task<bool> WriteProjectAsync(DocumentViewModel doc, string path)
    {
        try
        {
            // Written on the UI thread so the file is a consistent snapshot of the document.
            ProjectFile.Save(doc.Document, path);
            doc.Document.FilePath = path;
            doc.Document.Name = Path.GetFileNameWithoutExtension(path);
            doc.Document.MarkClean();
            doc.Notice = $"Saved {Path.GetFileName(path)}";
            return true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            await _dialogs.ShowErrorAsync("Cannot save project", $"{Path.GetFileName(path)}: {ex.Message}");
            return false;
        }
    }

    /// <summary>Selects the tool bound to <paramref name="key"/> (single-key shortcuts). Returns true when a tool was selected.</summary>
    public bool TrySelectToolByKey(Key key)
    {
        var tool = Tools.FirstOrDefault(t => t.Shortcut == key && t.IsAvailable);
        if (tool == null)
        {
            return false;
        }

        ActiveTool = tool;
        return true;
    }

    private void Undo()
    {
        ActiveTool.Implementation?.FinishInteraction(_document);
        _document?.Document.History.Undo();
    }

    private void Redo()
    {
        ActiveTool.Implementation?.FinishInteraction(_document);
        _document?.Document.History.Redo();
    }

    private async Task CopyAsync()
    {
        var doc = _document;
        if (doc == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(doc);
        var layer = doc.Document.ActiveLayer;
        var content = layer == null ? null : ClipboardOps.Copy(doc.Document, layer);
        if (content == null)
        {
            doc.Notice = "Nothing to copy.";
            return;
        }

        await _clipboard.SetImageAsync(content);
        doc.Notice = $"Copied {content.Width} × {content.Height} px";
    }

    private async Task CutAsync()
    {
        var doc = _document;
        if (doc == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(doc);
        var layer = ToolHelpers.GetEditableLayer(doc);
        if (layer == null)
        {
            return;
        }

        var content = ClipboardOps.Cut(doc.Document, layer);
        if (content == null)
        {
            doc.Notice = "Nothing to cut.";
            return;
        }

        await _clipboard.SetImageAsync(content);
        doc.Notice = $"Cut {content.Width} × {content.Height} px";
    }

    private async Task PasteAsync()
    {
        var doc = _document;
        if (doc == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(doc);
        var image = await _clipboard.GetImageAsync();
        if (image == null)
        {
            doc.Notice = "The clipboard does not contain an image.";
            return;
        }

        if (!ReferenceEquals(doc, _document))
        {
            return;
        }

        var layer = ToolHelpers.GetEditableLayer(doc);
        if (layer == null)
        {
            return;
        }

        var (x, y) = doc.ViewportOrigin;
        var floating = FloatingSelection.FromPixels(doc.Document, layer, image, x, y);
        ActiveTool = Tools.Single(t => t.Kind == ToolKind.Transform);
        _transformTool.BeginFloating(doc, floating);
        doc.Notice = "Drag to place the pasted pixels, then press Enter to apply or Escape to cancel.";
    }

    private async Task PasteAsNewLayerAsync()
    {
        var doc = _document;
        if (doc == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(doc);
        var image = await _clipboard.GetImageAsync();
        if (image == null)
        {
            doc.Notice = "The clipboard does not contain an image.";
            return;
        }

        if (!ReferenceEquals(doc, _document))
        {
            return;
        }

        try
        {
            var (x, y) = doc.ViewportOrigin;
            ClipboardOps.PasteAsNewLayer(doc.Document, image, x, y);
        }
        catch (LimitExceededException ex)
        {
            await _dialogs.ShowErrorAsync("Cannot paste", ex.Message);
        }
    }

    private void SelectAll()
    {
        ActiveTool.Implementation?.FinishInteraction(_document);
        _document?.Document.ChangeSelection("Select All", mask => mask.SelectAll());
    }

    private void Deselect()
    {
        ActiveTool.Implementation?.FinishInteraction(_document);
        _document?.Document.ChangeSelection("Deselect", mask => mask.Clear());
    }

    private void InvertSelection()
    {
        ActiveTool.Implementation?.FinishInteraction(_document);
        _document?.Document.ChangeSelection("Invert Selection", mask => mask.Invert());
    }

    private void DeleteSelection()
    {
        if (_document == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(_document);
        var layer = ToolHelpers.GetEditableLayer(_document);
        if (layer == null)
        {
            return;
        }

        var transaction = _document.Document.History.BeginLayerEdit("Erase Selection", layer);
        PixelOps.ClearSelected(_document.Document, transaction);
        transaction.Commit();
    }

    private void FillForegroundSelection() => FillSelection(Settings.ForegroundRgba, "Fill with Foreground Color");

    private void FillBackgroundSelection() => FillSelection(Settings.BackgroundRgba, "Fill with Background Color");

    private void FillSelection(Rgba32 color, string historyName)
    {
        var document = _document;
        if (document == null)
        {
            return;
        }

        ActiveTool.Implementation?.FinishInteraction(document);
        var layer = ToolHelpers.GetEditableLayer(document);
        if (layer == null)
        {
            return;
        }

        var transaction = document.Document.History.BeginLayerEdit(historyName, layer);
        PixelOps.FillSelection(document.Document, transaction, color);
        transaction.Commit();
    }

    private void SelectTool(ToolViewModel tool)
    {
        if (tool.IsAvailable)
        {
            ActiveTool = tool;
        }
    }

    private void NotifyCommandStates()
    {
        foreach (var command in new ICommand[]
                 {
                     UndoCommand, RedoCommand, ZoomInCommand, ZoomOutCommand, ActualSizeCommand,
                     FitToWindowCommand, ExportPngCommand, ExportJpegCommand, SaveCommand, SaveAsCommand, SelectAllCommand,
                    DeselectCommand, InvertSelectionCommand, DeleteCommand, FillForegroundCommand, FillBackgroundCommand,
                     ResizeImageCommand, ResizeCanvasCommand, InvertColorsCommand, BlackAndWhiteCommand, BrightenCommand,
                     DarkenCommand, GaussianBlurCommand, MedianBlurCommand,
                     CopyCommand, CutCommand, PasteCommand, PasteAsNewLayerCommand,
                 })
        {
            if (command is IRelayCommand relay)
            {
                relay.NotifyCanExecuteChanged();
            }
        }
    }

    private void OnDocumentError(string title, string message) => _ = _dialogs.ShowErrorAsync(title, message);

    private void OnDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(DocumentViewModel.IsDirty) or nameof(DocumentViewModel.Name):
                OnPropertyChanged(nameof(Title));
                break;
            case nameof(DocumentViewModel.CanUndo) or nameof(DocumentViewModel.CanRedo):
                NotifyCommandStates();
                break;
            case nameof(DocumentViewModel.UndoHeader):
                OnPropertyChanged(nameof(UndoHeader));
                break;
            case nameof(DocumentViewModel.RedoHeader):
                OnPropertyChanged(nameof(RedoHeader));
                break;
        }
    }
}
