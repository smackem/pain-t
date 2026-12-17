using System.Runtime.InteropServices;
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
using CoreDocument = PainT.Core.Document;

namespace PainT.App.Tests;

public class ShellTests
{
    private static (byte R, byte G, byte B) ReadPixel(Avalonia.Media.Imaging.WriteableBitmap frame, int x, int y)
    {
        using var fb = frame.Lock();
        int value = Marshal.ReadInt32(fb.Address + (y * fb.RowBytes) + (x * 4));
        // Headless frames are BGRA or RGBA depending on platform; decode via the reported format.
        byte b0 = (byte)(value & 0xFF);
        byte b1 = (byte)((value >> 8) & 0xFF);
        byte b2 = (byte)((value >> 16) & 0xFF);
        return fb.Format == Avalonia.Platform.PixelFormat.Bgra8888 ? (b2, b1, b0) : (b0, b1, b2);
    }

    [AvaloniaFact]
    public void MainWindow_StartsWithCleanBlankDocument()
    {
        var window = new MainWindow();
        window.Show();
        var vm = window.ViewModel;
        Assert.NotNull(vm.Document);
        Assert.False(vm.Document!.IsDirty);
        Assert.Equal("Untitled — PainT", window.Title);
        Assert.Equal("1024 × 1024 px", vm.Document.SizeText);
        Assert.True(vm.Tools[0].IsActive);
    }

    [AvaloniaFact]
    public void FillSelectionMenuItems_UseBareCommaAndPeriodGestures()
    {
        var window = new MainWindow();
        var foreground = window.FindControl<MenuItem>("FillForegroundMenuItem")!;
        var background = window.FindControl<MenuItem>("FillBackgroundMenuItem")!;

        Assert.Equal(new KeyGesture(Key.OemComma), ShortcutMap.FillForeground);
        Assert.Equal(new KeyGesture(Key.OemPeriod), ShortcutMap.FillBackground);
        Assert.Equal(ShortcutMap.FillForeground, foreground.HotKey);
        Assert.Equal(ShortcutMap.FillBackground, background.HotKey);
    }

    [AvaloniaFact]
    public void InvertSelectionMenuItem_UsesItsViewModelCommand()
    {
        var window = new MainWindow();

        Assert.Same(window.ViewModel.InvertSelectionCommand, window.FindControl<MenuItem>("InvertSelectionMenuItem")!.Command);
    }

    [AvaloniaFact]
    public void LayerPanel_DoesNotExposeLayerLockingControls()
    {
        var window = new MainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var panel = window.GetVisualDescendants().OfType<LayerPanel>().Single();

        Assert.DoesNotContain(panel.GetVisualDescendants().OfType<CheckBox>(), control => Equals(control.Content, "Locked"));
        Assert.DoesNotContain(panel.GetVisualDescendants().OfType<TextBlock>(), control => control.Text == "🔒");
    }

    [AvaloniaFact]
    public void MainWindow_FillShortcutsWorkBeforeOpeningMenu()
    {
        var window = new MainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();

        window.KeyPressQwerty(PhysicalKey.Comma, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Comma, RawInputModifiers.None);

        Assert.Equal(window.ViewModel.Settings.ForegroundRgba, window.ViewModel.Document!.Document.ActiveLayer!.Pixels.GetPixel(0, 0));

        window.KeyPressQwerty(PhysicalKey.Period, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Period, RawInputModifiers.None);

        Assert.Equal(window.ViewModel.Settings.BackgroundRgba, window.ViewModel.Document.Document.ActiveLayer!.Pixels.GetPixel(0, 0));
    }

    [AvaloniaFact]
    public void MainWindow_SlashShortcutSwapsColorsBeforeOpeningMenu()
    {
        var window = new MainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new KeyGesture(Key.Oem2), ShortcutMap.SwapColors);
        Assert.Equal(Avalonia.Media.Colors.Black, window.ViewModel.Settings.Foreground);
        Assert.Equal(Avalonia.Media.Colors.White, window.ViewModel.Settings.Background);

        window.KeyPressQwerty(PhysicalKey.Slash, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Slash, RawInputModifiers.None);

        Assert.Equal(Avalonia.Media.Colors.White, window.ViewModel.Settings.Foreground);
        Assert.Equal(Avalonia.Media.Colors.Black, window.ViewModel.Settings.Background);
    }

    [AvaloniaFact]
    public void ImageMenu_ProvidesResizeImageCommand()
    {
        var window = new MainWindow();
        var resizeImage = window.FindControl<MenuItem>("ResizeImageMenuItem");
        var resizeCanvas = window.FindControl<MenuItem>("ResizeCanvasMenuItem");

        Assert.NotNull(resizeImage);
        Assert.Same(window.ViewModel.ResizeImageCommand, resizeImage!.Command);
        Assert.NotNull(resizeCanvas);
        Assert.Same(window.ViewModel.ResizeCanvasCommand, resizeCanvas!.Command);
    }

    [AvaloniaFact]
    public void FiltersMenu_ProvidesAllFilterCommands()
    {
        var window = new MainWindow();
        Assert.Same(window.ViewModel.InvertColorsCommand, window.FindControl<MenuItem>("InvertColorsMenuItem")!.Command);
        Assert.Same(window.ViewModel.BlackAndWhiteCommand, window.FindControl<MenuItem>("BlackAndWhiteMenuItem")!.Command);
        Assert.Same(window.ViewModel.BrightenCommand, window.FindControl<MenuItem>("BrightenMenuItem")!.Command);
        Assert.Same(window.ViewModel.DarkenCommand, window.FindControl<MenuItem>("DarkenMenuItem")!.Command);
        Assert.Same(window.ViewModel.GaussianBlurCommand, window.FindControl<MenuItem>("GaussianBlurMenuItem")!.Command);
        Assert.Same(window.ViewModel.MedianBlurCommand, window.FindControl<MenuItem>("MedianBlurMenuItem")!.Command);
    }

    [AvaloniaFact]
    public void LayerMenu_ProvidesMergeAndFlattenCommands()
    {
        var window = new MainWindow();
        var document = window.ViewModel.Document!;

        Assert.Same(document.MergeLayerDownCommand, window.FindControl<MenuItem>("MergeLayerDownMenuItem")!.Command);
        Assert.Same(document.FlattenImageCommand, window.FindControl<MenuItem>("FlattenImageMenuItem")!.Command);
    }

    [AvaloniaFact]
    public void NewDocumentDialog_DefaultsTo1024SquareCanvas()
    {
        var dialog = new NewDocumentDialog();
        Assert.Equal(1024m, dialog.FindControl<NumericUpDown>("WidthBox")!.Value);
        Assert.Equal(1024m, dialog.FindControl<NumericUpDown>("HeightBox")!.Value);
    }

    [AvaloniaFact]
    public void DirtyDocument_ShowsMarkerInTitle()
    {
        var window = new MainWindow();
        window.Show();
        window.ViewModel.Document!.Document.MarkDirty();
        Assert.Equal("Untitled* — PainT", window.Title);
    }

    [AvaloniaFact]
    public async Task ConfirmDiscard_PromptsOnlyWhenDirty()
    {
        var dialogs = new FakeDialogs { Choice = Services.UnsavedChoice.Cancel };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.White));
        Assert.True(await vm.ConfirmDiscardAsync());
        Assert.Equal(0, dialogs.ConfirmCalls);

        vm.Document!.Document.MarkDirty();
        Assert.False(await vm.ConfirmDiscardAsync());
        Assert.Equal(1, dialogs.ConfirmCalls);

        dialogs.Choice = Services.UnsavedChoice.Discard;
        Assert.True(await vm.ConfirmDiscardAsync());
    }

    [AvaloniaFact]
    public async Task NewCommand_ReplacesDocumentAfterConfirmation()
    {
        var dialogs = new FakeDialogs
        {
            Choice = Services.UnsavedChoice.Discard,
            NewOptions = new NewDocumentOptions(32, 16, BackgroundKind.Black),
        };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.White));
        vm.Document!.Document.MarkDirty();

        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)vm.NewCommand).ExecuteAsync(null);

        Assert.Equal(1, dialogs.ConfirmCalls);
        Assert.Equal(32, vm.Document.Document.Width);
        Assert.Equal(16, vm.Document.Document.Height);
        Assert.False(vm.Document.IsDirty);
    }

    [AvaloniaFact]
    public async Task NewCommand_OversizedImageShowsError()
    {
        var dialogs = new FakeDialogs { NewOptions = new NewDocumentOptions(100000, 100000, BackgroundKind.White) };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.White));
        var before = vm.Document;

        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)vm.NewCommand).ExecuteAsync(null);

        Assert.Same(before, vm.Document);
        Assert.Equal(1, dialogs.ErrorCalls);
    }

    [AvaloniaFact]
    public void Canvas_FitsInitiallyAndMapsCoordinates()
    {
        var doc = CoreDocument.Create(64, 64, Rgba32.White);
        var vm = new DocumentViewModel(doc);
        var canvas = new CanvasView { Document = vm };
        var window = new Window { Width = 200, Height = 200, Content = canvas };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1.0, vm.Zoom, 3);
        var topLeft = canvas.ImageToView(new Point(0, 0));
        Assert.Equal(68, topLeft.X, 1);
        Assert.Equal(68, topLeft.Y, 1);
        var back = canvas.ViewToImage(canvas.ImageToView(new Point(10.5, 20.25)));
        Assert.Equal(10.5, back.X, 6);
        Assert.Equal(20.25, back.Y, 6);

        vm.RequestView(ViewAction.ZoomIn);
        Assert.Equal(1.5, vm.Zoom, 3);
        vm.RequestView(ViewAction.ZoomOut);
        vm.RequestView(ViewAction.ZoomOut);
        Assert.Equal(0.67, vm.Zoom, 3);
        vm.RequestView(ViewAction.FitToWindow);
        Assert.Equal(168.0 / 64.0, vm.Zoom, 3);
        vm.RequestView(ViewAction.ActualSize);
        Assert.Equal(1.0, vm.Zoom, 3);
    }

    [AvaloniaFact]
    public void Canvas_ZoomKeepsPointUnderCursorFixed()
    {
        var vm = new DocumentViewModel(CoreDocument.Create(512, 512, Rgba32.White));
        var canvas = new CanvasView { Document = vm };
        var window = new Window { Width = 300, Height = 300, Content = canvas };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var anchor = new Point(100, 120);
        var before = canvas.ViewToImage(anchor);
        canvas.ZoomAt(canvas.Zoom * 2, anchor);
        var after = canvas.ViewToImage(anchor);
        Assert.Equal(before.X, after.X, 3);
        Assert.Equal(before.Y, after.Y, 3);
    }

    [AvaloniaFact]
    public void Canvas_RendersLayerPixelsAndCheckerboard()
    {
        var doc = CoreDocument.Create(64, 64, Rgba32.Transparent);
        doc.ActiveLayer!.Pixels.Fill(new IntRect(0, 0, 32, 64), new Rgba32(255, 0, 0, 255));
        var vm = new DocumentViewModel(doc);
        var canvas = new CanvasView { Document = vm };
        var window = new Window { Width = 200, Height = 200, Content = canvas };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        var red = canvas.ImageToView(new Point(10, 10));
        var (r, g, b) = ReadPixel(frame!, (int)red.X, (int)red.Y);
        Assert.True(r > 200 && g < 50 && b < 50, $"expected red, got {r},{g},{b}");

        var empty = canvas.ImageToView(new Point(40, 10));
        var (er, eg, eb) = ReadPixel(frame!, (int)empty.X, (int)empty.Y);
        Assert.True(er > 190 && eg > 190 && eb > 190, $"expected checkerboard grey/white, got {er},{eg},{eb}");

        // Painting into the layer shows up after invalidation.
        doc.ActiveLayer.Pixels.Fill(new IntRect(32, 0, 32, 64), new Rgba32(0, 0, 255, 255));
        doc.Invalidate(doc.Bounds);
        Dispatcher.UIThread.RunJobs();
        frame = window.CaptureRenderedFrame();
        var (br, bg, bb) = ReadPixel(frame!, (int)empty.X, (int)empty.Y);
        Assert.True(bb > 200 && br < 50 && bg < 50, $"expected blue, got {br},{bg},{bb}");
    }

    [AvaloniaFact]
    public void CanvasAndSelectionOverlay_RefreshAfterCanvasResize()
    {
        var window = new MainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var canvas = window.GetVisualDescendants().OfType<CanvasView>().Single();
        var document = window.ViewModel.Document!.Document;
        document.Selection.SetRect(new IntRect(2, 2, 4, 4));

        document.ResizeCanvas(32, 16);
        document.ActiveLayer!.Pixels.SetPixel(24, 8, new Rgba32(255, 0, 0, 255));
        document.Invalidate(document.Bounds);
        canvas.ZoomAt(4, new Point(canvas.Bounds.Width / 2, canvas.Bounds.Height / 2));
        Dispatcher.UIThread.RunJobs();

        var frame = window.CaptureRenderedFrame();
        var point = canvas.TranslatePoint(canvas.ImageToView(new Point(24.5, 8.5)), window)!.Value;
        var (red, green, blue) = ReadPixel(frame!, (int)point.X, (int)point.Y);

        Assert.Equal((32, 16), (window.ViewModel.Document.Document.Width, window.ViewModel.Document.Document.Height));
        Assert.Equal(255, document.Selection.Coverage(2, 2));
        Assert.Equal(0, document.Selection.Coverage(30, 14));
        Assert.True(red > 200 && green < 50 && blue < 50, $"expected red at resized canvas coordinate, got {red},{green},{blue}");
    }
}
