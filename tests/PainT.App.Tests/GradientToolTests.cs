using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PainT.App.ViewModels;
using PainT.App.Views;
using PainT.Core;

namespace PainT.App.Tests;

public sealed class GradientToolTests
{
    private static Point P(MainWindow window, CanvasView canvas, double x, double y) =>
        canvas.TranslatePoint(canvas.ImageToView(new Point(x, y)), window)!.Value;

    [AvaloniaFact]
    public void GradientDrag_ReplacesPreview_ClipsSelection_AndCommitsOneUndoableEdit()
    {
        var window = new MainWindow();
        window.ViewModel.CreateDocument(new NewDocumentOptions(5, 1, BackgroundKind.White));
        window.ViewModel.Settings.Foreground = Avalonia.Media.Colors.Red;
        window.ViewModel.Settings.Background = Avalonia.Media.Colors.Blue;
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(0, 0, 5, 1), 128);
        vm.Tools.Single(tool => tool.Kind == ToolKind.Gradient).SelectCommand.Execute(null);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var canvas = window.GetVisualDescendants().OfType<CanvasView>().Single();
        var start = P(window, canvas, 0.5, 0.5);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(P(window, canvas, 4.5, 0.5));
        var firstPreview = layer.Pixels.GetPixel(2, 0);
        window.MouseMove(P(window, canvas, 2.5, 0.5));
        var latestPreview = layer.Pixels.GetPixel(2, 0);
        window.MouseUp(P(window, canvas, 2.5, 0.5), MouseButton.Left);

        Assert.NotEqual(firstPreview, latestPreview);
        Assert.Equal(new Rgba32(127, 127, 255, 255), latestPreview);
        Assert.Equal("Gradient", doc.History.UndoName);
        Assert.Equal(1, doc.History.UndoCount);

        vm.UndoCommand.Execute(null);
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(2, 0));
        vm.RedoCommand.Execute(null);
        Assert.Equal(new Rgba32(127, 127, 255, 255), layer.Pixels.GetPixel(2, 0));
    }

    [AvaloniaFact]
    public void GradientTool_DoesNotEditHiddenLayer()
    {
        var window = new MainWindow();
        window.ViewModel.CreateDocument(new NewDocumentOptions(5, 1, BackgroundKind.Transparent));
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        doc.ActiveLayer!.Visible = false;
        vm.Tools.Single(tool => tool.Kind == ToolKind.Gradient).SelectCommand.Execute(null);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var canvas = window.GetVisualDescendants().OfType<CanvasView>().Single();
        var start = P(window, canvas, 0.5, 0.5);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(P(window, canvas, 4.5, 0.5));
        window.MouseUp(P(window, canvas, 4.5, 0.5), MouseButton.Left);

        Assert.Equal(0, doc.History.UndoCount);
        Assert.Equal(Rgba32.Transparent, doc.ActiveLayer!.Pixels.GetPixel(0, 0));
    }
}