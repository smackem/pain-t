using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PainT.App.Services;
using PainT.App.ViewModels;
using PainT.App.Views;
using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.App.Tests;

public class LayerAndTransformTests
{
    private static readonly Rgba32 Red = new(255, 0, 0, 255);
    private static readonly Rgba32 Blue = new(0, 0, 255, 255);

    private static (MainWindow Window, CanvasView Canvas) Start()
    {
        var window = new MainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, window.GetVisualDescendants().OfType<CanvasView>().Single());
    }

    private static Point P(MainWindow window, CanvasView canvas, double x, double y) =>
        canvas.TranslatePoint(canvas.ImageToView(new Point(x, y)), window)!.Value;

    private static void Select(MainViewModel vm, ToolKind kind) =>
        vm.Tools.Single(t => t.Kind == kind).SelectCommand.Execute(null);

    private static void Drag(MainWindow w, CanvasView c, (double X, double Y) from, (double X, double Y) to,
        RawInputModifiers mods = RawInputModifiers.None)
    {
        w.MouseDown(P(w, c, from.X, from.Y), MouseButton.Left, mods);
        w.MouseMove(P(w, c, (from.X + to.X) / 2, (from.Y + to.Y) / 2), mods);
        w.MouseMove(P(w, c, to.X, to.Y), mods);
        w.MouseUp(P(w, c, to.X, to.Y), MouseButton.Left, mods);
    }

    private static void Click(MainWindow w, CanvasView c, double x, double y)
    {
        var p = P(w, c, x, y);
        w.MouseDown(p, MouseButton.Left);
        w.MouseUp(p, MouseButton.Left);
    }

    /// <summary>A transparent document with a red 40x40 square at (100,100), selected.</summary>
    private static (MainWindow Window, CanvasView Canvas, MainViewModel Vm, Document Doc, Layer Layer) WithSelectedSquare()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(100, 100, 40, 40), Red);
        doc.Selection.SetRect(new IntRect(100, 100, 40, 40));
        doc.NotifySelectionChanged();
        return (window, canvas, vm, doc, layer);
    }

    [AvaloniaFact]
    public void LayerPanelCommands_AddDuplicateMoveDelete_WithUndo()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.White));
        var d = vm.Document!;
        Assert.False(d.DeleteLayerCommand.CanExecute(null));
        Assert.False(d.MoveLayerUpCommand.CanExecute(null));
        Assert.False(d.MoveLayerDownCommand.CanExecute(null));

        d.AddLayerCommand.Execute(null);
        Assert.Equal(2, d.Layers.Count);
        Assert.Equal("Layer 2", d.Layers[0].Name);
        Assert.Same(d.Layers[0], d.ActiveLayer);
        Assert.True(d.DeleteLayerCommand.CanExecute(null));
        Assert.False(d.MoveLayerUpCommand.CanExecute(null));
        Assert.True(d.MoveLayerDownCommand.CanExecute(null));

        d.MoveLayerDownCommand.Execute(null);
        Assert.Equal(["Background", "Layer 2"], d.Layers.Select(l => l.Name).ToArray());
        Assert.Equal("Layer 2", d.ActiveLayer!.Name);
        Assert.True(d.MoveLayerUpCommand.CanExecute(null));

        d.DuplicateLayerCommand.Execute(null);
        Assert.Equal(3, d.Layers.Count);
        Assert.Contains(d.Layers, l => l.Name == "Layer 2 copy");

        d.DeleteLayerCommand.Execute(null);
        Assert.Equal(2, d.Layers.Count);

        vm.UndoCommand.Execute(null);
        Assert.Equal(3, d.Layers.Count);
        vm.UndoCommand.Execute(null);
        vm.UndoCommand.Execute(null);
        vm.UndoCommand.Execute(null);
        Assert.Single(d.Layers);
    }

    [AvaloniaFact]
    public void LayerCommands_MergeDownAndFlatten_AreUndoableAndUpdateAvailability()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.Transparent));
        var doc = vm.Document!;

        Assert.False(doc.MergeLayerDownCommand.CanExecute(null));
        Assert.False(doc.FlattenImageCommand.CanExecute(null));

        doc.AddLayerCommand.Execute(null);
        Assert.True(doc.MergeLayerDownCommand.CanExecute(null));
        Assert.True(doc.FlattenImageCommand.CanExecute(null));

        doc.MergeLayerDownCommand.Execute(null);
        Assert.Single(doc.Layers);
        Assert.False(doc.MergeLayerDownCommand.CanExecute(null));
        Assert.False(doc.FlattenImageCommand.CanExecute(null));

        vm.UndoCommand.Execute(null);
        Assert.Equal(2, doc.Layers.Count);
        Assert.True(doc.MergeLayerDownCommand.CanExecute(null));
        Assert.True(doc.FlattenImageCommand.CanExecute(null));

        doc.FlattenImageCommand.Execute(null);
        Assert.Single(doc.Layers);
        vm.UndoCommand.Execute(null);
        Assert.Equal(2, doc.Layers.Count);
    }

    [AvaloniaFact]
    public void LayerProperties_FromViewModel_AreUndoable()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.White));
        var layer = vm.Document!.ActiveLayer!;

        layer.Name = "Sky";
        layer.IsVisible = false;
        layer.IsLocked = true;
        layer.OpacityPercent = 80;
        layer.OpacityPercent = 60;
        layer.OpacityPercent = 40;
        layer.CommitOpacity();

        var doc = vm.Document.Document;
        Assert.Equal(("Sky", false, true, 0.4), (doc.Layers[0].Name, doc.Layers[0].Visible, doc.Layers[0].Locked, doc.Layers[0].Opacity));
        Assert.Equal(4, doc.History.UndoCount);
        Assert.Equal("Opacity: 40%", layer.OpacityText);

        vm.UndoCommand.Execute(null);
        Assert.Equal(1.0, doc.Layers[0].Opacity);
        Assert.Equal("Opacity: 100%", layer.OpacityText);

        layer.Name = "   ";
        Assert.Equal("Sky", layer.Name);
    }

    [AvaloniaFact]
    public void LayerBlendMode_FromPanelViewModel_IsUndoable()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.White));
        var layer = vm.Document!.ActiveLayer!;

        Assert.Contains(LayerBlendMode.Multiply, layer.BlendModes.Cast<LayerBlendMode>());
        layer.BlendMode = LayerBlendMode.Multiply;
        Assert.Equal(LayerBlendMode.Multiply, layer.Layer.BlendMode);

        vm.UndoCommand.Execute(null);
        Assert.Equal(LayerBlendMode.Normal, layer.BlendMode);
        vm.RedoCommand.Execute(null);
        Assert.Equal(LayerBlendMode.Multiply, layer.BlendMode);
    }

    [AvaloniaFact]
    public void LayerPanelBlendModeSelector_BindsAllModes()
    {
        var (window, _) = Start();
        var panel = window.GetVisualDescendants().OfType<LayerPanel>().Single();
        var selector = panel.GetVisualDescendants().OfType<ComboBox>().Single();

        Assert.Equal(Enum.GetValues<LayerBlendMode>(), selector.Items.Cast<LayerBlendMode>());
        Assert.Equal(LayerBlendMode.Normal, selector.SelectedItem);

        selector.SelectedItem = LayerBlendMode.Xor;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(LayerBlendMode.Xor, selector.SelectedItem);
        Assert.Equal(LayerBlendMode.Xor, window.ViewModel.Document!.Document.ActiveLayer!.BlendMode);
    }

    [AvaloniaFact]
    public void SelectingLayerInPanel_ChangesPaintTarget()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var d = vm.Document!;
        d.AddLayerCommand.Execute(null);
        var top = d.Layers[0];
        var bottom = d.Layers[1];
        d.ActiveLayer = bottom;
        Assert.Same(bottom.Layer, d.Document.ActiveLayer);

        vm.Settings.PenWidth = 5;
        Click(window, canvas, 50.5, 50.5);
        Assert.Equal(255, bottom.Layer.Pixels.GetPixel(50, 50).A);
        Assert.Equal(0, top.Layer.Pixels.GetPixel(50, 50).A);

        d.ActiveLayer = top;
        Click(window, canvas, 80.5, 80.5);
        Assert.Equal(255, top.Layer.Pixels.GetPixel(80, 80).A);
        Assert.Equal(0, bottom.Layer.Pixels.GetPixel(80, 80).A);
    }

    [AvaloniaFact]
    public void CanvasRender_FollowsLayerReorderHideAndOpacity()
    {
        var (window, canvas) = Start();
        var d = window.ViewModel.Document!;
        d.Document.ActiveLayer!.Pixels.Fill(Red);
        d.AddLayerCommand.Execute(null);
        d.Document.ActiveLayer!.Pixels.Fill(Blue);
        d.Document.Invalidate(d.Document.Bounds);
        Dispatcher.UIThread.RunJobs();

        var center = canvas.TranslatePoint(canvas.ImageToView(new Point(600, 300)), window)!.Value;
        (byte R, byte G, byte B) At() => Pixel(window.CaptureRenderedFrame()!, (int)center.X, (int)center.Y);

        var (r, _, b) = At();
        Assert.True(b > 200 && r < 50, "blue on top");

        d.MoveLayerDownCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        (r, _, b) = At();
        Assert.True(r > 200 && b < 50, "red on top after reorder");

        d.Layers[0].IsVisible = false;
        Dispatcher.UIThread.RunJobs();
        (r, _, b) = At();
        Assert.True(b > 200 && r < 50, "blue visible when red hidden");
    }

    [AvaloniaFact]
    public void MoveSelectionTool_DragMovesOutline_NotPixels_AndArrowsNudge()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        var pixels = (byte[])layer.Pixels.Data.Clone();
        Select(vm, ToolKind.MoveSelection);

        Drag(window, canvas, (120, 120), (170, 150));
        Assert.Equal(new IntRect(150, 130, 40, 40), doc.Selection.Bounds);
        Assert.Equal(pixels, layer.Pixels.Data);
        Assert.Equal("Move Selection", doc.History.UndoName);

        Assert.True(vm.HandleKey(Key.Right, KeyModifiers.None));
        Assert.Equal(new IntRect(151, 130, 40, 40), doc.Selection.Bounds);
        Assert.True(vm.HandleKey(Key.Down, KeyModifiers.Shift));
        Assert.Equal(new IntRect(151, 140, 40, 40), doc.Selection.Bounds);
        Assert.Equal(pixels, layer.Pixels.Data);

        vm.UndoCommand.Execute(null);
        vm.UndoCommand.Execute(null);
        Assert.Equal(new IntRect(150, 130, 40, 40), doc.Selection.Bounds);
        vm.UndoCommand.Execute(null);
        Assert.Equal(new IntRect(100, 100, 40, 40), doc.Selection.Bounds);
    }

    [AvaloniaFact]
    public void MoveSelectionTool_WithoutSelection_ShowsNotice()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        Select(vm, ToolKind.MoveSelection);
        Drag(window, canvas, (10, 10), (50, 50));
        Assert.Contains("selection", vm.Document!.Notice);
        Assert.False(vm.Document.Document.History.CanUndo);
    }

    [AvaloniaFact]
    public void TransformTool_ShowsFrameAroundSelection()
    {
        var (_, _, vm, _, _) = WithSelectedSquare();
        Select(vm, ToolKind.Transform);
        Assert.Equal(new IntRect(100, 100, 40, 40), vm.Document!.TransformBounds);
        Assert.False(vm.Document.IsFloating);
        Select(vm, ToolKind.Pen);
        Assert.Null(vm.Document.TransformBounds);
    }

    [AvaloniaFact]
    public void TransformTool_MoveCommitWithEnter_UndoRedo()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        var original = (byte[])layer.Pixels.Data.Clone();
        Select(vm, ToolKind.Transform);

        Drag(window, canvas, (120, 120), (170, 150));
        Assert.True(vm.Document!.IsFloating);
        Assert.Equal(new IntRect(150, 130, 40, 40), vm.Document.TransformBounds);
        Assert.Equal(0, layer.Pixels.GetPixel(110, 110).A);
        Assert.Equal(Red, layer.Pixels.GetPixel(160, 140));
        Assert.False(doc.History.CanUndo);

        Assert.True(vm.HandleKey(Key.Enter, KeyModifiers.None));
        Assert.False(vm.Document.IsFloating);
        Assert.Equal(1, doc.History.UndoCount);
        Assert.Equal("Move Pixels", doc.History.UndoName);
        Assert.Equal(new IntRect(150, 130, 40, 40), doc.Selection.Bounds);
        var committed = (byte[])layer.Pixels.Data.Clone();

        vm.UndoCommand.Execute(null);
        Assert.Equal(original, layer.Pixels.Data);
        Assert.Equal(new IntRect(100, 100, 40, 40), doc.Selection.Bounds);
        vm.RedoCommand.Execute(null);
        Assert.Equal(committed, layer.Pixels.Data);
    }

    [AvaloniaFact]
    public void TransformTool_EscapeCancelsAndRestoresExactly()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        var original = (byte[])layer.Pixels.Data.Clone();
        Select(vm, ToolKind.Transform);

        Drag(window, canvas, (120, 120), (200, 200));
        Drag(window, canvas, (200, 200), (220, 230));
        Assert.True(vm.Document!.IsFloating);
        Assert.True(vm.HandleKey(Key.Escape, KeyModifiers.None));

        Assert.Equal(original, layer.Pixels.Data);
        Assert.Equal(new IntRect(100, 100, 40, 40), doc.Selection.Bounds);
        Assert.False(doc.History.CanUndo);
        Assert.False(vm.Document.IsFloating);
    }

    [AvaloniaFact]
    public void TransformTool_ClickOutsideCommits_AndToolSwitchCommits()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        Select(vm, ToolKind.Transform);

        Drag(window, canvas, (120, 120), (170, 150));
        Click(window, canvas, 600, 400);
        Assert.False(vm.Document!.IsFloating);
        Assert.Equal(1, doc.History.UndoCount);
        Assert.Equal(Red, layer.Pixels.GetPixel(160, 140));

        Drag(window, canvas, (170, 150), (180, 160));
        Assert.True(vm.Document.IsFloating);
        Select(vm, ToolKind.Pen);
        Assert.False(vm.Document.IsFloating);
        Assert.Equal(2, doc.History.UndoCount);
        Assert.Equal(Red, layer.Pixels.GetPixel(170, 150));
    }

    [AvaloniaFact]
    public void TransformTool_ResizeWithHandle_UsesNearestNeighbour()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        Select(vm, ToolKind.Transform);

        // Drag the south-east corner handle outwards by 40 px in both directions.
        Drag(window, canvas, (140, 140), (180, 180));
        Assert.Equal(new IntRect(100, 100, 80, 80), vm.Document!.TransformBounds);
        Assert.Equal(Red, layer.Pixels.GetPixel(170, 170));

        vm.HandleKey(Key.Enter, KeyModifiers.None);
        Assert.Equal("Resize Pixels", doc.History.UndoName);
        Assert.Equal(new IntRect(100, 100, 80, 80), doc.Selection.Bounds);
        Assert.Equal(Red, layer.Pixels.GetPixel(179, 179));
        Assert.Equal(0, layer.Pixels.GetPixel(180, 180).A);

        vm.UndoCommand.Execute(null);
        Assert.Equal(0, layer.Pixels.GetPixel(170, 170).A);
        Assert.Equal(Red, layer.Pixels.GetPixel(139, 139));
    }

    [AvaloniaFact]
    public void TransformTool_ShiftCornerDrag_KeepsAspectRatio()
    {
        var (window, canvas, vm, _, _) = WithSelectedSquare();
        Select(vm, ToolKind.Transform);
        Drag(window, canvas, (140, 140), (180, 140), RawInputModifiers.Shift);
        Assert.Equal(new IntRect(100, 100, 80, 80), vm.Document!.TransformBounds);
    }

    [AvaloniaFact]
    public void TransformTool_WestHandleResizesFromTheLeft_AndNeverCollapses()
    {
        var (window, canvas, vm, _, _) = WithSelectedSquare();
        Select(vm, ToolKind.Transform);
        Drag(window, canvas, (100, 120), (90, 120));
        Assert.Equal(new IntRect(90, 100, 50, 40), vm.Document!.TransformBounds);
        Drag(window, canvas, (90, 120), (300, 120));
        Assert.Equal(1, vm.Document.TransformBounds!.Value.Width);
        Assert.Equal(40, vm.Document.TransformBounds.Value.Height);
    }

    [AvaloniaFact]
    public void TransformTool_ArrowKeysNudgeFloatingPixels()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        Select(vm, ToolKind.Transform);
        Assert.False(vm.HandleKey(Key.Left, KeyModifiers.None));

        Drag(window, canvas, (120, 120), (121, 120));
        Assert.True(vm.HandleKey(Key.Left, KeyModifiers.None));
        Assert.True(vm.HandleKey(Key.Down, KeyModifiers.Shift));
        Assert.Equal(new IntRect(100, 110, 40, 40), vm.Document!.TransformBounds);
        vm.HandleKey(Key.Enter, KeyModifiers.None);
        Assert.Equal(Red, layer.Pixels.GetPixel(100, 110));
        Assert.Equal(1, doc.History.UndoCount);
    }

    [AvaloniaFact]
    public void UndoWhileFloating_CommitsThenUndoesToTheOriginal()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        var original = (byte[])layer.Pixels.Data.Clone();
        Select(vm, ToolKind.Transform);
        Drag(window, canvas, (120, 120), (170, 150));

        vm.UndoCommand.Execute(null);

        Assert.Equal(original, layer.Pixels.Data);
        Assert.False(vm.Document!.IsFloating);
        Assert.True(doc.History.CanRedo);
    }

    [AvaloniaFact]
    public void TransformTool_OnLockedLayer_DoesNothing()
    {
        var (window, canvas, vm, _, layer) = WithSelectedSquare();
        layer.Locked = true;
        Select(vm, ToolKind.Transform);
        Drag(window, canvas, (120, 120), (170, 150));
        Assert.False(vm.Document!.IsFloating);
        Assert.Equal(Red, layer.Pixels.GetPixel(110, 110));
        Assert.Contains("locked", vm.Document.Notice);
    }

    [AvaloniaFact]
    public void TransformTool_WithoutSelection_MovesWholeLayer()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var layer = vm.Document!.Document.ActiveLayer!;
        layer.Pixels.SetPixel(10, 10, Red);
        Select(vm, ToolKind.Transform);
        Drag(window, canvas, (500, 300), (520, 310));
        vm.HandleKey(Key.Enter, KeyModifiers.None);
        Assert.Equal(Red, layer.Pixels.GetPixel(30, 20));
        Assert.Equal(0, layer.Pixels.GetPixel(10, 10).A);
        Assert.False(vm.Document.Document.Selection.HasSelection);
    }

    [AvaloniaFact]
    public void KeyboardEvents_ReachTheActiveTool()
    {
        var (window, canvas, vm, doc, layer) = WithSelectedSquare();
        Select(vm, ToolKind.Transform);
        canvas.Focus();
        Drag(window, canvas, (120, 120), (170, 150));
        Assert.True(vm.Document!.IsFloating);

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.False(vm.Document.IsFloating);
        Assert.Equal(Red, layer.Pixels.GetPixel(110, 110));
        Assert.False(doc.History.CanUndo);
    }

    private sealed class MemoryClipboard : IClipboardService
    {
        public PixelBuffer? Image { get; set; }

        public Task SetImageAsync(PixelBuffer pixels)
        {
            Image = ImageCodec.Decode(ImageCodec.EncodePng(pixels));
            return Task.CompletedTask;
        }

        public Task<PixelBuffer?> GetImageAsync() => Task.FromResult(Image);
    }

    private static async Task Run(System.Windows.Input.ICommand command) =>
        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)command).ExecuteAsync(null);

    [AvaloniaFact]
    public async Task CopyPaste_FloatsAtViewportAndKeepsTransparency_IntoAnotherLayer()
    {
        var clipboard = new MemoryClipboard();
        var vm = new MainViewModel(new FakeDialogs(), null, clipboard);
        vm.CreateDocument(new NewDocumentOptions(300, 200, BackgroundKind.Transparent));
        var d = vm.Document!;
        var source = d.Document.ActiveLayer!;
        source.Pixels.Fill(new IntRect(100, 100, 20, 20), Red);
        source.Pixels.SetPixel(105, 105, Rgba32.Transparent);
        d.Document.Selection.SetRect(new IntRect(100, 100, 20, 20));

        await Run(vm.CopyCommand);
        Assert.NotNull(clipboard.Image);
        Assert.Equal((20, 20), (clipboard.Image!.Width, clipboard.Image.Height));
        Assert.Equal(0, clipboard.Image.GetPixel(5, 5).A);

        d.AddLayerCommand.Execute(null);
        var target = d.Document.ActiveLayer!;
        d.ViewportOrigin = (30, 40);
        await Run(vm.PasteCommand);

        Assert.Equal(ToolKind.Transform, vm.ActiveTool.Kind);
        Assert.True(d.IsFloating);
        Assert.Equal(new IntRect(30, 40, 20, 20), d.TransformBounds);
        Assert.Equal(Red, target.Pixels.GetPixel(31, 41));

        Assert.True(vm.HandleKey(Key.Enter, KeyModifiers.None));
        Assert.Equal("Paste", d.Document.History.UndoName);
        Assert.Equal(Red, target.Pixels.GetPixel(30, 40));
        Assert.Equal(0, target.Pixels.GetPixel(35, 45).A);
        Assert.Equal(Red, source.Pixels.GetPixel(100, 100));

        vm.UndoCommand.Execute(null);
        Assert.Equal(0, target.Pixels.GetPixel(30, 40).A);
    }

    [AvaloniaFact]
    public async Task Paste_CancelWithEscape_LeavesLayerUntouched()
    {
        var clipboard = new MemoryClipboard();
        var vm = new MainViewModel(new FakeDialogs(), null, clipboard);
        vm.CreateDocument(new NewDocumentOptions(50, 50, BackgroundKind.White));
        var layer = vm.Document!.Document.ActiveLayer!;
        var content = new PixelBuffer(10, 10);
        content.Fill(Red);
        clipboard.Image = content;
        var before = (byte[])layer.Pixels.Data.Clone();

        await Run(vm.PasteCommand);
        Assert.Equal(Red, layer.Pixels.GetPixel(2, 2));
        vm.HandleKey(Key.Escape, KeyModifiers.None);

        Assert.Equal(before, layer.Pixels.Data);
        Assert.False(vm.Document.Document.History.CanUndo);
        Assert.False(vm.Document.Document.Selection.HasSelection);
    }

    [AvaloniaFact]
    public async Task Cut_ClearsSelection_PasteAsNewLayerAddsLayer()
    {
        var clipboard = new MemoryClipboard();
        var vm = new MainViewModel(new FakeDialogs(), null, clipboard);
        vm.CreateDocument(new NewDocumentOptions(60, 60, BackgroundKind.White));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(10, 10, 5, 5));

        await Run(vm.CutCommand);
        Assert.Equal(0, layer.Pixels.GetPixel(12, 12).A);
        Assert.Equal(255, layer.Pixels.GetPixel(20, 20).A);
        Assert.Equal("Cut", doc.History.UndoName);

        await Run(vm.PasteAsNewLayerCommand);
        Assert.Equal(2, doc.Layers.Count);
        Assert.Equal(Rgba32.White, doc.ActiveLayer!.Pixels.GetPixel(2, 2));
        Assert.Equal("Paste as New Layer", doc.History.UndoName);

        vm.UndoCommand.Execute(null);
        Assert.Single(doc.Layers);
        vm.UndoCommand.Execute(null);
        Assert.Equal(255, layer.Pixels.GetPixel(12, 12).A);
    }

    [AvaloniaFact]
    public async Task Cut_OnLockedLayer_DoesNotTouchClipboardOrLayer()
    {
        var clipboard = new MemoryClipboard();
        var vm = new MainViewModel(new FakeDialogs(), null, clipboard);
        vm.CreateDocument(new NewDocumentOptions(20, 20, BackgroundKind.White));
        vm.Document!.Document.ActiveLayer!.Locked = true;
        await Run(vm.CutCommand);
        Assert.Null(clipboard.Image);
        Assert.Equal(255, vm.Document.Document.ActiveLayer!.Pixels.GetPixel(5, 5).A);
    }

    [AvaloniaFact]
    public async Task Paste_WithEmptyClipboard_ShowsNotice()
    {
        var vm = new MainViewModel(new FakeDialogs(), null, new MemoryClipboard());
        vm.CreateDocument(new NewDocumentOptions(20, 20, BackgroundKind.White));
        await Run(vm.PasteCommand);
        Assert.Contains("clipboard", vm.Document!.Notice);
        await Run(vm.PasteAsNewLayerCommand);
        Assert.Single(vm.Document.Document.Layers);
    }

    [AvaloniaFact]
    public async Task Copy_WithNoSelection_CopiesWholeLayer()
    {
        var clipboard = new MemoryClipboard();
        var vm = new MainViewModel(new FakeDialogs(), null, clipboard);
        vm.CreateDocument(new NewDocumentOptions(30, 20, BackgroundKind.White));
        await Run(vm.CopyCommand);
        Assert.Equal((30, 20), (clipboard.Image!.Width, clipboard.Image.Height));
        Assert.False(vm.Document!.Document.History.CanUndo);
    }

    [AvaloniaFact]
    public async Task AvaloniaClipboardService_RoundTripsPixelsWithAlpha()
    {
        var window = new Window();
        window.Show();
        var service = new AvaloniaClipboardService(window);
        var image = new PixelBuffer(6, 4);
        image.Fill(new IntRect(0, 0, 3, 4), new Rgba32(10, 200, 30, 255));
        image.SetPixel(4, 1, new Rgba32(200, 0, 0, 255));

        await service.SetImageAsync(image);
        var back = await service.GetImageAsync();

        Assert.NotNull(back);
        Assert.Equal((6, 4), (back!.Width, back.Height));
        Assert.Equal(new Rgba32(10, 200, 30, 255), back.GetPixel(1, 1));
        Assert.Equal(new Rgba32(200, 0, 0, 255), back.GetPixel(4, 1));
        Assert.Equal(0, back.GetPixel(5, 3).A);
    }

    private static (byte R, byte G, byte B) Pixel(Avalonia.Media.Imaging.WriteableBitmap frame, int x, int y)
    {
        using var fb = frame.Lock();
        int value = System.Runtime.InteropServices.Marshal.ReadInt32(fb.Address + (y * fb.RowBytes) + (x * 4));
        byte b0 = (byte)(value & 0xFF);
        byte b1 = (byte)((value >> 8) & 0xFF);
        byte b2 = (byte)((value >> 16) & 0xFF);
        return fb.Format == Avalonia.Platform.PixelFormat.Bgra8888 ? (b2, b1, b0) : (b0, b1, b2);
    }
}
