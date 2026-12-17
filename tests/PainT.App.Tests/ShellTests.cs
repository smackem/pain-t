using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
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
}
