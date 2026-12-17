using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PainT.App.Tools;
using PainT.App.ViewModels;
using PainT.App.Views;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.Tests;

public class ToolTests
{
    private static (MainWindow Window, CanvasView Canvas) Start()
    {
        var window = new MainWindow();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var canvas = window.GetVisualDescendants().OfType<CanvasView>().Single();
        return (window, canvas);
    }

    private static Point ToWindow(MainWindow window, CanvasView canvas, double x, double y) =>
        canvas.TranslatePoint(canvas.ImageToView(new Point(x, y)), window)!.Value;

    private static void ShiftDrag(MainWindow window, CanvasView canvas, (double X, double Y) start, (double X, double Y) end)
    {
        window.MouseDown(ToWindow(window, canvas, start.X, start.Y), MouseButton.Left, RawInputModifiers.Shift);
        window.MouseMove(ToWindow(window, canvas, (start.X + end.X) / 2, (start.Y + end.Y) / 2), RawInputModifiers.Shift);
        window.MouseMove(ToWindow(window, canvas, end.X, end.Y), RawInputModifiers.Shift);
        window.MouseUp(ToWindow(window, canvas, end.X, end.Y), MouseButton.Left, RawInputModifiers.Shift);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(90, 90)]
    [InlineData(45, 45)]
    [InlineData(-17.6, -20)]
    [InlineData(2.49, 0)]
    [InlineData(2.51, 5)]
    [InlineData(-2.49, 0)]
    [InlineData(-2.51, -5)]
    public void SnapEndpoint_UsesNearestFiveDegreesAndPreservesDistance(double angle, double expectedAngle)
    {
        const double distance = 123.4;
        const double originX = 12.5;
        const double originY = 34.5;
        double radians = angle * Math.PI / 180;

        var endpoint = StrokeTool.SnapEndpoint(
            originX,
            originY,
            originX + (Math.Cos(radians) * distance),
            originY + (Math.Sin(radians) * distance));

        double expectedRadians = expectedAngle * Math.PI / 180;
        Assert.Equal(originX + (Math.Cos(expectedRadians) * distance), endpoint.X, 8);
        Assert.Equal(originY + (Math.Sin(expectedRadians) * distance), endpoint.Y, 8);
    }

    [AvaloniaFact]
    public void ShiftDrag_SnapsPenAndBrushToFiveDegreesAsOneUndoableStroke()
    {
        foreach (var kind in new[] { ToolKind.Pen, ToolKind.Brush })
        {
            var (window, canvas) = Start();
            var vm = window.ViewModel;
            if (kind == ToolKind.Brush)
            {
                vm.Tools.Single(t => t.Kind == kind).SelectCommand.Execute(null);
                vm.Settings.BrushSize = 1;
                vm.Settings.BrushOpacityPercent = 100;
            }
            else
            {
                vm.Settings.PenWidth = 1;
            }

            var layer = vm.Document!.Document.ActiveLayer!;
            ShiftDrag(window, canvas, (100.5, 100.5), (400.5, 170.5));

            Assert.NotEqual(0, layer.Pixels.GetPixel(250, 140).A);
            Assert.Equal(0, layer.Pixels.GetPixel(250, 135).A);
            Assert.Equal(1, vm.Document.Document.History.UndoCount);
            vm.UndoCommand.Execute(null);
            Assert.Equal(0, layer.Pixels.GetPixel(250, 140).A);
            vm.RedoCommand.Execute(null);
            Assert.NotEqual(0, layer.Pixels.GetPixel(250, 140).A);
        }
    }

    [AvaloniaFact]
    public void ShiftBrush_ReplacesPreviewAndPreservesTipOpacityBackgroundColorAndSelection()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        vm.Tools.Single(t => t.Kind == ToolKind.Brush).SelectCommand.Execute(null);
        vm.Settings.SelectedBrushTipPreset = BrushTips.Pencil;
        vm.Settings.BrushOpacityPercent = 50;
        vm.Settings.Background = Avalonia.Media.Colors.Red;
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(90, 90, 280, 400));

        var start = ToWindow(window, canvas, 100.5, 100.5);
        window.MouseDown(start, MouseButton.Right, RawInputModifiers.Shift);
        window.MouseMove(ToWindow(window, canvas, 250.5, 450.5), RawInputModifiers.Shift);
        Assert.InRange(layer.Pixels.GetPixel(150, 206).A, 127, 129);
        Assert.Equal(new Rgba32(255, 0, 0, 128), layer.Pixels.GetPixel(150, 206));

        window.MouseMove(ToWindow(window, canvas, 400.5, 170.5), RawInputModifiers.Shift);
        Assert.Equal(0, layer.Pixels.GetPixel(150, 206).A);
        Assert.InRange(layer.Pixels.GetPixel(150, 114).A, 127, 129);
        Assert.Equal(new Rgba32(255, 0, 0, 128), layer.Pixels.GetPixel(150, 114));
        Assert.Equal(0, layer.Pixels.GetPixel(380, 175).A);
        window.MouseUp(ToWindow(window, canvas, 400.5, 170.5), MouseButton.Right, RawInputModifiers.Shift);

        Assert.Equal(1, doc.History.UndoCount);
        vm.UndoCommand.Execute(null);
        Assert.Equal(0, layer.Pixels.GetPixel(150, 114).A);
        Assert.Equal(0, layer.Pixels.GetPixel(150, 206).A);
        vm.RedoCommand.Execute(null);
        Assert.Equal(new Rgba32(255, 0, 0, 128), layer.Pixels.GetPixel(150, 114));
    }

    [AvaloniaFact]
    public void ShiftRoundBrush_UsesConfiguredSizeAndOpacity()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        vm.Tools.Single(t => t.Kind == ToolKind.Brush).SelectCommand.Execute(null);
        vm.Settings.BrushSize = 12;
        vm.Settings.BrushOpacityPercent = 50;
        vm.Settings.Foreground = Avalonia.Media.Colors.Blue;
        var layer = vm.Document!.Document.ActiveLayer!;

        ShiftDrag(window, canvas, (100.5, 100.5), (300.5, 100.5));

        Assert.Equal(new Rgba32(0, 0, 255, 128), layer.Pixels.GetPixel(200, 105));
        Assert.Equal(0, layer.Pixels.GetPixel(200, 107).A);
    }

    [AvaloniaFact]
    public void PenStroke_WithoutShiftRemainsFreehand()
    {
        var (window, canvas) = Start();
        var layer = window.ViewModel.Document!.Document.ActiveLayer!;

        window.MouseDown(ToWindow(window, canvas, 100.5, 100.5), MouseButton.Left);
        window.MouseMove(ToWindow(window, canvas, 100.5, 300.5));
        window.MouseMove(ToWindow(window, canvas, 300.5, 100.5));
        window.MouseUp(ToWindow(window, canvas, 300.5, 100.5), MouseButton.Left);

        Assert.NotEqual(0, layer.Pixels.GetPixel(100, 250).A);
        Assert.NotEqual(0, layer.Pixels.GetPixel(200, 200).A);
        Assert.Equal(0, layer.Pixels.GetPixel(200, 100).A);
    }

    [AvaloniaFact]
    public void PenStroke_WithMouse_PaintsOneUndoableOperation()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var layer = vm.Document!.Document.ActiveLayer!;
        vm.Settings.PenWidth = 3;

        window.MouseDown(ToWindow(window, canvas, 10.5, 10.5), MouseButton.Left);
        window.MouseMove(ToWindow(window, canvas, 80.5, 60.5));
        window.MouseMove(ToWindow(window, canvas, 200.5, 120.5));
        window.MouseUp(ToWindow(window, canvas, 200.5, 120.5), MouseButton.Left);

        Assert.Equal(255, layer.Pixels.GetPixel(10, 10).A);
        Assert.Equal(255, layer.Pixels.GetPixel(200, 120).A);
        Assert.True(vm.Document.IsDirty);
        Assert.Equal(1, vm.Document.Document.History.UndoCount);
        Assert.Equal("Pen Stroke", vm.Document.Document.History.UndoName);

        vm.UndoCommand.Execute(null);
        Assert.Equal(0, layer.Pixels.GetPixel(10, 10).A);
        Assert.Equal(0, layer.Pixels.GetPixel(200, 120).A);
        vm.RedoCommand.Execute(null);
        Assert.Equal(255, layer.Pixels.GetPixel(10, 10).A);
    }

    [AvaloniaFact]
    public void RightButton_PaintsWithBackgroundColour()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        vm.Settings.Foreground = Avalonia.Media.Colors.Black;
        vm.Settings.Background = Avalonia.Media.Colors.Red;
        vm.Settings.PenWidth = 5;
        var layer = vm.Document!.Document.ActiveLayer!;

        var p = ToWindow(window, canvas, 50.5, 50.5);
        window.MouseDown(p, MouseButton.Right);
        window.MouseUp(p, MouseButton.Right);

        Assert.Equal(new Rgba32(255, 0, 0, 255), layer.Pixels.GetPixel(50, 50));
    }

    [AvaloniaFact]
    public void BrushTool_RespectsOpacity()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        vm.Tools.Single(t => t.Kind == ToolKind.Brush).SelectCommand.Execute(null);
        vm.Settings.BrushSize = 20;
        vm.Settings.BrushOpacityPercent = 50;
        var layer = vm.Document!.Document.ActiveLayer!;

        var a = ToWindow(window, canvas, 50.5, 50.5);
        window.MouseDown(a, MouseButton.Left);
        window.MouseUp(a, MouseButton.Left);

        Assert.InRange(layer.Pixels.GetPixel(50, 50).A, 127, 129);
        Assert.Equal("Brush Stroke", vm.Document.Document.History.UndoName);
    }

    [AvaloniaFact]
    public void BrushTool_UsesSelectedTipPreset()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        vm.Tools.Single(t => t.Kind == ToolKind.Brush).SelectCommand.Execute(null);
        vm.Settings.SelectedBrushTipPreset = BrushTips.Pencil;
        var layer = vm.Document!.Document.ActiveLayer!;

        var point = ToWindow(window, canvas, 50, 50);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);

        var painted = (from y in Enumerable.Range(0, layer.Pixels.Height)
                       from x in Enumerable.Range(0, layer.Pixels.Width)
                       where layer.Pixels.GetPixel(x, y).A != 0
                       select (x, y)).ToList();
        Assert.Equal(16, painted.Max(p => p.x) - painted.Min(p => p.x) + 1);
        Assert.Equal(32, painted.Max(p => p.y) - painted.Min(p => p.y) + 1);
    }

    [AvaloniaFact]
    public void BrushSettings_ExposeNamedTipPresets()
    {
        var settings = new ToolSettingsViewModel();

        Assert.Equal(new[] { "Round", "Pencil (16×32)", "Chalk (16×32)", "Cell (164×164)" }, settings.BrushTipPresets.Select(preset => preset.Name));
        Assert.True(settings.ShowBrushSize);
        settings.SelectedBrushTipPreset = BrushTips.Pencil;
        Assert.False(settings.ShowBrushSize);
        Assert.True(settings.ShowBrushTipSize);
        Assert.Equal("Tip: 16 × 32 px", settings.BrushTipSizeText);
        settings.SelectedBrushTipPreset = BrushTips.Chalk;
        Assert.Equal(BrushTipKind.Chalk, settings.BrushTip);
        Assert.Equal("Tip: 16 × 32 px", settings.BrushTipSizeText);
    }

    [AvaloniaFact]
    public void HiddenLayer_BlocksPainting_AndShowsNotice()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var layer = vm.Document!.Document.ActiveLayer!;
        layer.Visible = false;

        var p = ToWindow(window, canvas, 30.5, 30.5);
        window.MouseDown(p, MouseButton.Left);
        window.MouseUp(p, MouseButton.Left);

        Assert.Equal(0, layer.Pixels.GetPixel(30, 30).A);
        Assert.False(vm.Document.Document.History.CanUndo);
        Assert.Contains("hidden", vm.Document.Notice);
    }

    [AvaloniaFact]
    public void LockedLayer_BlocksPainting()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var layer = vm.Document!.Document.ActiveLayer!;
        layer.Locked = true;

        var p = ToWindow(window, canvas, 30.5, 30.5);
        window.MouseDown(p, MouseButton.Left);
        window.MouseUp(p, MouseButton.Left);

        Assert.Equal(0, layer.Pixels.GetPixel(30, 30).A);
        Assert.Contains("locked", vm.Document.Notice);
    }

    [AvaloniaFact]
    public void SwitchingToolMidStroke_CommitsStroke()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var layer = vm.Document!.Document.ActiveLayer!;

        window.MouseDown(ToWindow(window, canvas, 20.5, 20.5), MouseButton.Left);
        window.MouseMove(ToWindow(window, canvas, 60.5, 20.5));
        vm.Tools.Single(t => t.Kind == ToolKind.Brush).SelectCommand.Execute(null);

        Assert.Equal(1, vm.Document.Document.History.UndoCount);
        Assert.Equal(255, layer.Pixels.GetPixel(40, 20).A);
    }

    [AvaloniaFact]
    public void AllTools_AreAvailable_AndSelectable()
    {
        var vm = new MainViewModel(new FakeDialogs());
        Assert.Equal(7, vm.Tools.Count);
        foreach (var tool in vm.Tools)
        {
            Assert.True(tool.IsAvailable, tool.Name);
            Assert.True(tool.SelectCommand.CanExecute(null));
            tool.SelectCommand.Execute(null);
            Assert.Equal(tool.Kind, vm.ActiveTool.Kind);
            Assert.True(tool.IsActive);
        }
    }

    [AvaloniaFact]
    public void Settings_ClampAndSwap()
    {
        var s = new ToolSettingsViewModel();
        s.PenWidth = 500;
        Assert.Equal(100, s.PenWidth);
        s.PenWidth = -4;
        Assert.Equal(1, s.PenWidth);
        s.BrushOpacityPercent = 0;
        Assert.Equal(1, s.BrushOpacityPercent);
        s.Foreground = Avalonia.Media.Colors.Red;
        s.Background = Avalonia.Media.Colors.Blue;
        s.SwapColorsCommand.Execute(null);
        Assert.Equal(Avalonia.Media.Colors.Blue, s.Foreground);
        Assert.Equal(Avalonia.Media.Colors.Red, s.Background);
        Assert.Equal(new Rgba32(0, 0, 255, 255), s.ForegroundRgba);
    }
}
