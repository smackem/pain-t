using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PainT.App.Services;
using PainT.App.ViewModels;
using PainT.App.Views;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.Tests;

public sealed class SelectionToolTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("paint-settings").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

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
        RawInputModifiers mods = RawInputModifiers.None, MouseButton button = MouseButton.Left)
    {
        w.MouseDown(P(w, c, from.X, from.Y), button, mods);
        w.MouseMove(P(w, c, (from.X + to.X) / 2, (from.Y + to.Y) / 2), mods);
        w.MouseMove(P(w, c, to.X, to.Y), mods);
        w.MouseUp(P(w, c, to.X, to.Y), button, mods);
    }

    [AvaloniaFact]
    public void FillTool_FillsLayerWithForeground_AsOneUndoStep()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        vm.Settings.Foreground = Avalonia.Media.Colors.Red;
        Select(vm, ToolKind.Fill);
        var layer = vm.Document!.Document.ActiveLayer!;

        var p = P(window, canvas, 100.5, 100.5);
        window.MouseDown(p, MouseButton.Left);
        window.MouseUp(p, MouseButton.Left);

        Assert.Equal(new Rgba32(255, 0, 0, 255), layer.Pixels.GetPixel(5, 5));
        Assert.Equal(new Rgba32(255, 0, 0, 255), layer.Pixels.GetPixel(1000, 600));
        Assert.Equal("Fill", vm.Document.Document.History.UndoName);
        Assert.Equal(1, vm.Document.Document.History.UndoCount);

        vm.UndoCommand.Execute(null);
        Assert.Equal(0, layer.Pixels.GetPixel(5, 5).A);
    }

    [AvaloniaFact]
    public void FillTool_StopsAtBoundaries_AndRightButtonUsesBackground()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        for (int i = 100; i <= 200; i++)
        {
            layer.Pixels.SetPixel(i, 100, Rgba32.Black);
            layer.Pixels.SetPixel(i, 200, Rgba32.Black);
            layer.Pixels.SetPixel(100, i, Rgba32.Black);
            layer.Pixels.SetPixel(200, i, Rgba32.Black);
        }

        vm.Settings.Background = Avalonia.Media.Colors.Blue;
        vm.Settings.FillTolerancePercent = 0;
        Select(vm, ToolKind.Fill);
        var p = P(window, canvas, 150.5, 150.5);
        window.MouseDown(p, MouseButton.Right);
        window.MouseUp(p, MouseButton.Right);

        Assert.Equal(new Rgba32(0, 0, 255, 255), layer.Pixels.GetPixel(150, 150));
        Assert.Equal(Rgba32.Black, layer.Pixels.GetPixel(100, 150));
        Assert.Equal(0, layer.Pixels.GetPixel(50, 50).A);
    }

    [AvaloniaFact]
    public void FillSelectionCommands_UseChosenColorsAndAreUndoable()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(3, 1, BackgroundKind.Transparent));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        vm.Settings.Foreground = Avalonia.Media.Colors.Red;
        vm.Settings.Background = Avalonia.Media.Colors.Blue;
        doc.Selection.SetRect(new IntRect(0, 0, 1, 1), 128);
        doc.Selection.SetRect(new IntRect(1, 0, 1, 1));

        vm.FillForegroundCommand.Execute(null);

        Assert.Equal(new Rgba32(255, 0, 0, 128), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(new Rgba32(255, 0, 0, 255), layer.Pixels.GetPixel(1, 0));
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(2, 0));
        Assert.Equal("Fill with Foreground Color", doc.History.UndoName);

        vm.UndoCommand.Execute(null);
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(0, 0));
        doc.Selection.Clear();
        vm.FillBackgroundCommand.Execute(null);

        Assert.Equal(new Rgba32(0, 0, 255, 255), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(new Rgba32(0, 0, 255, 255), layer.Pixels.GetPixel(2, 0));
        vm.UndoCommand.Execute(null);
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(2, 0));
    }

    [AvaloniaFact]
    public void InvertSelectionCommand_InvertsCoverageAndSupportsAnUndoableEmptySelection()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(3, 1, BackgroundKind.Transparent));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        doc.Selection.SetRect(new IntRect(1, 0, 1, 1), 128);

        vm.InvertSelectionCommand.Execute(null);

        Assert.Equal(255, doc.Selection.Coverage(0, 0));
        Assert.Equal(127, doc.Selection.Coverage(1, 0));
        Assert.Equal(255, doc.Selection.Coverage(2, 0));
        vm.UndoCommand.Execute(null);
        Assert.Equal(128, doc.Selection.Coverage(1, 0));
        vm.RedoCommand.Execute(null);
        Assert.Equal(127, doc.Selection.Coverage(1, 0));

        doc.Selection.Clear();
        vm.InvertSelectionCommand.Execute(null);
        Assert.True(doc.Selection.HasSelection);
        Assert.True(doc.Selection.Bounds.IsEmpty);
        vm.FillForegroundCommand.Execute(null);
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(0, 0));
        Assert.Equal(2, doc.History.UndoCount);

        vm.UndoCommand.Execute(null);
        Assert.False(doc.Selection.HasSelection);
        vm.RedoCommand.Execute(null);
        Assert.True(doc.Selection.Bounds.IsEmpty);
    }

    [AvaloniaFact]
    public void FillSelectionCommands_EditVisibleLayerAndRespectVisibility()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(2, 1, BackgroundKind.Transparent));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        vm.Settings.Foreground = Avalonia.Media.Colors.Red;

        vm.FillForegroundCommand.Execute(null);
        Assert.Equal(new Rgba32(255, 0, 0, 255), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(1, doc.History.UndoCount);

        vm.UndoCommand.Execute(null);
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(0, 0));
        layer.Visible = false;
        vm.FillBackgroundCommand.Execute(null);
        Assert.Equal(Rgba32.Transparent, layer.Pixels.GetPixel(1, 0));
        Assert.Equal(0, doc.History.UndoCount);
    }

    [AvaloniaFact]
    public void RectSelect_DragCreatesSelection_ClickDeselects_AndIsUndoable()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        Select(vm, ToolKind.RectSelect);

        Drag(window, canvas, (10, 10), (60, 40));

        Assert.Equal(new IntRect(10, 10, 50, 30), doc.Selection.Bounds);
        Assert.Null(vm.Document.PendingSelection);
        Assert.Equal("Rectangle Select", doc.History.UndoName);

        var click = P(window, canvas, 300, 300);
        window.MouseDown(click, MouseButton.Left);
        window.MouseUp(click, MouseButton.Left);
        Assert.False(doc.Selection.HasSelection);

        vm.UndoCommand.Execute(null);
        Assert.Equal(new IntRect(10, 10, 50, 30), doc.Selection.Bounds);
        vm.UndoCommand.Execute(null);
        Assert.False(doc.Selection.HasSelection);
        vm.RedoCommand.Execute(null);
        Assert.True(doc.Selection.HasSelection);
    }

    [AvaloniaFact]
    public void RectSelect_ShiftAdds_AltSubtracts_ModeSettingApplies()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var sel = vm.Document!.Document.Selection;
        Select(vm, ToolKind.RectSelect);

        Drag(window, canvas, (10, 10), (50, 50));
        Drag(window, canvas, (100, 10), (140, 50), RawInputModifiers.Shift);
        Assert.Equal(255, sel.Coverage(20, 20));
        Assert.Equal(255, sel.Coverage(120, 20));
        Assert.Equal(0, sel.Coverage(75, 20));

        Drag(window, canvas, (0, 0), (30, 30), RawInputModifiers.Alt);
        Assert.Equal(0, sel.Coverage(20, 20));
        Assert.Equal(255, sel.Coverage(40, 40));

        vm.Settings.SelectionMode = SelectionMode.Add;
        Drag(window, canvas, (200, 200), (220, 220));
        Assert.Equal(255, sel.Coverage(210, 210));
        Assert.Equal(255, sel.Coverage(120, 20));

        vm.Settings.SelectionMode = SelectionMode.Replace;
        Drag(window, canvas, (300, 300), (320, 320));
        Assert.Equal(new IntRect(300, 300, 20, 20), sel.Bounds);
    }

    [AvaloniaFact]
    public void RectSelect_DragOutsideCanvas_IsClippedToCanvas()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        Select(vm, ToolKind.RectSelect);
        Drag(window, canvas, (doc.Width - 80, doc.Height - 20), (doc.Width + 120, doc.Height + 180));
        Assert.Equal(new IntRect(doc.Width - 80, doc.Height - 20, 80, 20), doc.Selection.Bounds);
    }

    [AvaloniaFact]
    public void MagicWand_SelectsConnectedColour_AndPaintingIsClippedToIt()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(100, 100, 30, 100), new Rgba32(0, 200, 0, 255));
        layer.Pixels.Fill(new IntRect(100, 170, 120, 30), new Rgba32(0, 200, 0, 255));

        vm.Settings.WandTolerancePercent = 0;
        Select(vm, ToolKind.MagicWand);
        var click = P(window, canvas, 110.5, 110.5);
        window.MouseDown(click, MouseButton.Left);
        window.MouseUp(click, MouseButton.Left);

        Assert.Equal(new IntRect(100, 100, 120, 100), doc.Selection.Bounds);
        Assert.Equal(255, doc.Selection.Coverage(105, 105));
        Assert.Equal(0, doc.Selection.Coverage(200, 120));
        Assert.Equal("Magic Wand", doc.History.UndoName);

        // Paint across everything with the pen; only the selected pixels change.
        vm.Settings.Foreground = Avalonia.Media.Colors.Red;
        vm.Settings.PenWidth = 20;
        Select(vm, ToolKind.Pen);
        Drag(window, canvas, (50, 120), (300, 120));

        Assert.Equal(new Rgba32(255, 0, 0, 255), layer.Pixels.GetPixel(110, 120));
        Assert.Equal(0, layer.Pixels.GetPixel(60, 120).A);
        Assert.Equal(0, layer.Pixels.GetPixel(250, 120).A);
        Assert.Equal(0, layer.Pixels.GetPixel(200, 115).A);
    }

    [AvaloniaFact]
    public void SelectAll_Deselect_Delete_Commands()
    {
        var (window, _) = Start();
        var vm = window.ViewModel;
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(0, 0, 50, 50), Rgba32.Black);

        vm.SelectAllCommand.Execute(null);
        Assert.Equal(doc.Bounds, doc.Selection.Bounds);
        vm.DeselectCommand.Execute(null);
        Assert.False(doc.Selection.HasSelection);

        doc.Selection.SetRect(new IntRect(10, 10, 10, 10));
        vm.DeleteCommand.Execute(null);
        Assert.Equal(0, layer.Pixels.GetPixel(15, 15).A);
        Assert.Equal(255, layer.Pixels.GetPixel(5, 5).A);
        Assert.Equal("Erase Selection", doc.History.UndoName);
        vm.UndoCommand.Execute(null);
        Assert.Equal(255, layer.Pixels.GetPixel(15, 15).A);
    }

    [AvaloniaFact]
    public void Delete_OnHiddenLayer_ShowsNoticeAndChangesNothing()
    {
        var (window, _) = Start();
        var vm = window.ViewModel;
        var layer = vm.Document!.Document.ActiveLayer!;
        layer.Pixels.Fill(new IntRect(0, 0, 10, 10), Rgba32.Black);
        layer.Visible = false;
        vm.DeleteCommand.Execute(null);
        Assert.Equal(255, layer.Pixels.GetPixel(5, 5).A);
        Assert.Contains("hidden", vm.Document.Notice);
    }

    [AvaloniaFact]
    public void MarchingAnts_AreDrawnOnTheSelectionEdge()
    {
        var (window, canvas) = Start();
        var vm = window.ViewModel;
        Dispatcher.UIThread.RunJobs();
        var before = window.CaptureRenderedFrame()!;

        vm.Document!.Document.ChangeSelection("Select", m => m.SetRect(new IntRect(100, 100, 200, 200)));
        Dispatcher.UIThread.RunJobs();
        var after = window.CaptureRenderedFrame()!;

        var edgeStart = canvas.TranslatePoint(canvas.ImageToView(new Point(100, 110)), window)!.Value;
        bool darkOnEdge = false;
        for (int dy = 0; dy < 60 && !darkOnEdge; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                var (r, g, b) = Pixel(after, (int)edgeStart.X + dx, (int)edgeStart.Y + dy);
                if (r < 170 && g < 170 && b < 170)
                {
                    darkOnEdge = true;
                }
            }
        }

        Assert.True(darkOnEdge, "expected dark dashes along the selection edge");
        var (br, bg, bb) = Pixel(before, (int)edgeStart.X, (int)edgeStart.Y);
        Assert.True(br > 150 && bg > 150 && bb > 150, "no ants before selecting");
    }

    [AvaloniaFact]
    public void SelectionModes_AreListed()
    {
        var s = new ToolSettingsViewModel();
        Assert.Equal([SelectionMode.Replace, SelectionMode.Add, SelectionMode.Subtract], s.SelectionModes);
        s.FillTolerancePercent = 150;
        Assert.Equal(100, s.FillTolerancePercent);
        s.WandTolerancePercent = -3;
        Assert.Equal(0, s.WandTolerancePercent);
    }

    [AvaloniaFact]
    public void HistoryBudget_ComesFromSettings()
    {
        var vm = new MainViewModel(new FakeDialogs(), new AppSettings { HistoryBudgetMb = 64 });
        vm.CreateDocument(new NewDocumentOptions(10, 10, BackgroundKind.White));
        Assert.Equal(64L * 1024 * 1024, vm.Document!.Document.History.MemoryBudgetBytes);
    }

    [Fact]
    public void AppSettings_RoundTrip_Clamp_AndMalformedFallback()
    {
        string path = Path.Combine(_dir, "sub", "settings.json");
        Assert.Equal(512, AppSettings.Load(path).HistoryBudgetMb);

        new AppSettings { HistoryBudgetMb = 256 }.Save(path);
        Assert.Equal(256, AppSettings.Load(path).HistoryBudgetMb);

        File.WriteAllText(path, "{ \"HistoryBudgetMb\": 99999999 }");
        Assert.Equal(AppSettings.MaxHistoryBudgetMb, AppSettings.Load(path).HistoryBudgetMb);

        File.WriteAllText(path, "not json");
        Assert.Equal(512, AppSettings.Load(path).HistoryBudgetMb);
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
