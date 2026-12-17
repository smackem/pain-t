using Avalonia.Headless.XUnit;
using CommunityToolkit.Mvvm.Input;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.Tests;

public class ResizeImageTests
{
    [AvaloniaFact]
    public async Task ResizeImageCommand_UsesDialogOptionsAndUndoHistory()
    {
        var dialogs = new FakeDialogs
        {
            ResizeImageOptions = new ResizeImageOptions(4, 3, ImageResamplingMode.Bilinear),
        };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(2, 2, BackgroundKind.Transparent));
        var document = vm.Document!;
        var compositor = document.Compositor;

        await ((IAsyncRelayCommand)vm.ResizeImageCommand).ExecuteAsync(null);

        Assert.Equal((4, 3), (document.Document.Width, document.Document.Height));
        Assert.NotSame(compositor, document.Compositor);
        Assert.Equal((4, 3), (document.Compositor.Width, document.Compositor.Height));
        Assert.Equal("Resize Image", document.Document.History.UndoName);

        vm.UndoCommand.Execute(null);
        Assert.Equal((2, 2), (document.Document.Width, document.Document.Height));
        vm.RedoCommand.Execute(null);
        Assert.Equal((4, 3), (document.Document.Width, document.Document.Height));
    }

    [AvaloniaFact]
    public async Task ResizeImageCommand_CancellationDoesNotChangeDocument()
    {
        var vm = new MainViewModel(new FakeDialogs());
        vm.CreateDocument(new NewDocumentOptions(2, 2, BackgroundKind.Transparent));
        var document = vm.Document!.Document;

        await ((IAsyncRelayCommand)vm.ResizeImageCommand).ExecuteAsync(null);

        Assert.Equal((2, 2), (document.Width, document.Height));
        Assert.Equal(0, document.History.UndoCount);
    }

    [AvaloniaFact]
    public async Task ResizeCanvasCommand_RefreshesCompositorAndUsesUndoHistory()
    {
        var dialogs = new FakeDialogs
        {
            ResizeCanvasOptions = new ResizeCanvasOptions(4, 3),
        };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(2, 2, BackgroundKind.Transparent));
        var document = vm.Document!;
        var compositor = document.Compositor;

        await ((IAsyncRelayCommand)vm.ResizeCanvasCommand).ExecuteAsync(null);

        Assert.Equal((4, 3), (document.Document.Width, document.Document.Height));
        Assert.NotSame(compositor, document.Compositor);
        Assert.Equal((4, 3), (document.Compositor.Width, document.Compositor.Height));
        Assert.Equal("4 × 3 px", document.SizeText);
        Assert.Equal("Resize Canvas", document.Document.History.UndoName);

        vm.UndoCommand.Execute(null);
        Assert.Equal((2, 2), (document.Document.Width, document.Document.Height));
        vm.RedoCommand.Execute(null);
        Assert.Equal((4, 3), (document.Document.Width, document.Document.Height));
    }
}