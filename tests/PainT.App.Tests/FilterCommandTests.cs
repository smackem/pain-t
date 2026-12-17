using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using PainT.App.ViewModels;
using PainT.App.Views;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.Tests;

public class FilterCommandTests
{
    [AvaloniaFact]
    public void DirectColorFilters_RespectSelectionAndLockedLayer()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(3, 1, BackgroundKind.Transparent));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, new Rgba32(10, 20, 30, 40));
        layer.Pixels.SetPixel(1, 0, new Rgba32(100, 50, 0, 200));
        doc.Selection.SetRect(new IntRect(0, 0, 1, 1));

        vm.InvertColorsCommand.Execute(null);

        Assert.Equal(new Rgba32(245, 235, 225, 40), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(new Rgba32(100, 50, 0, 200), layer.Pixels.GetPixel(1, 0));
        Assert.Equal("Invert Colors", doc.History.UndoName);
        vm.UndoCommand.Execute(null);
        Assert.Equal(new Rgba32(10, 20, 30, 40), layer.Pixels.GetPixel(0, 0));

        doc.Selection.Clear();
        vm.BlackAndWhiteCommand.Execute(null);
        Assert.Equal(new Rgba32(18, 18, 18, 40), layer.Pixels.GetPixel(0, 0));

        doc.History.Undo();
        layer.Locked = true;
        vm.InvertColorsCommand.Execute(null);
        Assert.Equal(new Rgba32(10, 20, 30, 40), layer.Pixels.GetPixel(0, 0));

        layer.Locked = false;
        layer.Visible = false;
        vm.InvertColorsCommand.Execute(null);
        Assert.Equal(new Rgba32(10, 20, 30, 40), layer.Pixels.GetPixel(0, 0));
    }

    [AvaloniaFact]
    public async Task BrightenAndDarkenCommands_UseParameterDialogAndCancellation()
    {
        var dialogs = new FakeDialogs { FilterParameterValue = 50 };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(1, 1, BackgroundKind.Transparent));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(0, 0, new Rgba32(100, 128, 0, 77));

        await ((IAsyncRelayCommand)vm.BrightenCommand).ExecuteAsync(null);

        Assert.Equal(new Rgba32(178, 192, 128, 77), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(new FilterParameterOptions("Brighten", "Amount (%)", 10, 1, 100), dialogs.LastFilterParameterOptions);
        vm.UndoCommand.Execute(null);
        dialogs.FilterParameterValue = null;

        await ((IAsyncRelayCommand)vm.DarkenCommand).ExecuteAsync(null);

        Assert.Equal("Darken", dialogs.LastFilterParameterOptions!.Title);
        Assert.Equal(new Rgba32(100, 128, 0, 77), layer.Pixels.GetPixel(0, 0));
        Assert.Equal(0, doc.History.UndoCount);

        dialogs.FilterParameterValue = 50;
        await ((IAsyncRelayCommand)vm.DarkenCommand).ExecuteAsync(null);
        Assert.Equal(new Rgba32(50, 64, 0, 77), layer.Pixels.GetPixel(0, 0));
    }

    [AvaloniaFact]
    public async Task BlurCommands_UseRadiusDialogAndRecordOneUndoStep()
    {
        var dialogs = new FakeDialogs { FilterParameterValue = 1 };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(3, 3, BackgroundKind.Black));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 1, Rgba32.White);
        doc.Selection.SetRect(new IntRect(1, 1, 1, 1));

        await ((IAsyncRelayCommand)vm.GaussianBlurCommand).ExecuteAsync(null);

        Assert.Equal("Gaussian Blur", dialogs.LastFilterParameterOptions!.Title);
        Assert.Equal("Radius (px)", dialogs.LastFilterParameterOptions.Label);
        Assert.InRange(layer.Pixels.GetPixel(1, 1).R, (byte)150, (byte)170);
        Assert.Equal("Gaussian Blur", doc.History.UndoName);
        vm.UndoCommand.Execute(null);

        await ((IAsyncRelayCommand)vm.MedianBlurCommand).ExecuteAsync(null);

        Assert.Equal("Median Blur", dialogs.LastFilterParameterOptions!.Title);
        Assert.Equal(Rgba32.Black, layer.Pixels.GetPixel(1, 1));
        Assert.Equal("Median Blur", doc.History.UndoName);
        Assert.Equal(1, doc.History.UndoCount);
    }

    [AvaloniaFact]
    public async Task BlurMemoryLimitShowsErrorWithoutEditingLayer()
    {
        var dialogs = new FakeDialogs { FilterParameterValue = 1 };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(3, 3, BackgroundKind.Black));
        var doc = vm.Document!.Document;
        var layer = doc.ActiveLayer!;
        layer.Pixels.SetPixel(1, 1, Rgba32.White);
        doc.MemoryLimitBytes = layer.Pixels.Data.LongLength;

        await ((IAsyncRelayCommand)vm.GaussianBlurCommand).ExecuteAsync(null);

        Assert.Equal(1, dialogs.ErrorCalls);
        Assert.Equal(Rgba32.White, layer.Pixels.GetPixel(1, 1));
        Assert.Equal(0, doc.History.UndoCount);
    }

    [AvaloniaFact]
    public void FilterParameterDialog_InitializesValidatedRangeAndValue()
    {
        var dialog = new FilterParameterDialog(new FilterParameterOptions("Gaussian Blur", "Radius (px)", 2, 1, 10));
        var value = dialog.FindControl<NumericUpDown>("ValueBox")!;

        Assert.Equal("Gaussian Blur", dialog.Title);
        Assert.Equal(2, value.Value);
        Assert.Equal(1, value.Minimum);
        Assert.Equal(10, value.Maximum);
    }
}