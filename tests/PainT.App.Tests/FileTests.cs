using Avalonia.Headless.XUnit;
using CommunityToolkit.Mvvm.Input;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.App.Tests;

public sealed class FileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("paint-files").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static Task Run(System.Windows.Input.ICommand command) =>
        ((IAsyncRelayCommand)command).ExecuteAsync(null);

    private string WritePng(string name, int w, int h, Rgba32 fill)
    {
        var buf = new PixelBuffer(w, h);
        buf.Fill(fill);
        string path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, ImageCodec.EncodePng(buf));
        return path;
    }

    [AvaloniaFact]
    public async Task OpenPng_CreatesSingleLayerDocument()
    {
        string path = WritePng("photo.png", 40, 30, new Rgba32(10, 200, 30, 128));
        var dialogs = new FakeDialogs { OpenPath = path };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(5, 5, BackgroundKind.White));

        await Run(vm.OpenCommand);

        var doc = vm.Document!.Document;
        Assert.Equal((40, 30), (doc.Width, doc.Height));
        Assert.Single(doc.Layers);
        Assert.Equal("photo", doc.Name);
        Assert.False(doc.IsDirty);
        var px = doc.Layers[0].Pixels.GetPixel(3, 3);
        Assert.Equal(128, px.A);
        Assert.Equal(200, px.G);
    }

    [AvaloniaFact]
    public async Task OpenCorruptFile_ShowsErrorAndKeepsDocument()
    {
        string path = Path.Combine(_dir, "bad.png");
        File.WriteAllBytes(path, [1, 2, 3, 4, 5]);
        var dialogs = new FakeDialogs { OpenPath = path };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(5, 5, BackgroundKind.White));
        var before = vm.Document;

        await Run(vm.OpenCommand);

        Assert.Same(before, vm.Document);
        Assert.Equal(1, dialogs.ErrorCalls);
        Assert.Contains("bad.png", dialogs.LastError);
    }

    [AvaloniaFact]
    public async Task OpenPng_AsksBeforeDiscardingDirtyDocument()
    {
        string path = WritePng("a.png", 4, 4, Rgba32.White);
        var dialogs = new FakeDialogs { OpenPath = path, Choice = Services.UnsavedChoice.Cancel };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(5, 5, BackgroundKind.White));
        vm.Document!.Document.MarkDirty();
        var before = vm.Document;

        await Run(vm.OpenCommand);

        Assert.Equal(1, dialogs.ConfirmCalls);
        Assert.Same(before, vm.Document);
    }

    [AvaloniaFact]
    public async Task ExportPng_KeepsAlpha_AndFlattensLayers()
    {
        var dialogs = new FakeDialogs { ExportPath = Path.Combine(_dir, "out.png") };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(8, 8, BackgroundKind.Transparent));
        var doc = vm.Document!.Document;
        doc.Layers[0].Pixels.SetPixel(1, 1, new Rgba32(255, 0, 0, 255));
        doc.AddLayer("Top").Pixels.SetPixel(2, 2, new Rgba32(0, 0, 255, 128));

        await Run(vm.ExportPngCommand);

        Assert.Equal(1, dialogs.FlattenCalls);
        var decoded = ImageCodec.DecodeFile(dialogs.ExportPath!);
        Assert.Equal(new Rgba32(255, 0, 0, 255), decoded.GetPixel(1, 1));
        Assert.InRange(decoded.GetPixel(2, 2).A, 127, 129);
        Assert.Equal(0, decoded.GetPixel(5, 5).A);
        Assert.Equal(2, doc.Layers.Count);
    }

    [AvaloniaFact]
    public async Task ExportPng_Cancelled_WritesNothing()
    {
        var dialogs = new FakeDialogs { ExportPath = Path.Combine(_dir, "no.png"), AllowFlatten = false };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(8, 8, BackgroundKind.White));
        vm.Document!.Document.AddLayer("Top");

        await Run(vm.ExportPngCommand);

        Assert.False(File.Exists(dialogs.ExportPath));
    }

    [AvaloniaFact]
    public async Task ExportJpeg_FlattensOntoChosenBackground_AndAppendsExtension()
    {
        var dialogs = new FakeDialogs
        {
            ExportPath = Path.Combine(_dir, "out"),
            JpegOptions = new JpegExportOptions(new Rgba32(255, 255, 255, 255), 95),
        };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(32, 32, BackgroundKind.Transparent));
        vm.Document!.Document.ActiveLayer!.Pixels.Fill(new IntRect(0, 0, 16, 32), Rgba32.Black);

        await Run(vm.ExportJpegCommand);

        string path = Path.Combine(_dir, "out.jpg");
        Assert.True(File.Exists(path));
        var decoded = ImageCodec.DecodeFile(path);
        Assert.Equal(255, decoded.GetPixel(30, 5).A);
        Assert.InRange(decoded.GetPixel(30, 5).R, 240, 255);
        Assert.InRange(decoded.GetPixel(3, 5).R, 0, 15);
    }

    [AvaloniaFact]
    public async Task ExportJpeg_Cancelled_WritesNothing()
    {
        var dialogs = new FakeDialogs { ExportPath = Path.Combine(_dir, "c.jpg"), JpegOptions = null };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(8, 8, BackgroundKind.White));

        await Run(vm.ExportJpegCommand);

        Assert.False(File.Exists(dialogs.ExportPath));
    }

    [AvaloniaFact]
    public async Task ExportToMissingFolder_ShowsErrorWithoutCrashing()
    {
        var dialogs = new FakeDialogs { ExportPath = Path.Combine(_dir, "missing", "x.png") };
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(8, 8, BackgroundKind.White));

        await Run(vm.ExportPngCommand);

        Assert.Equal(1, dialogs.ErrorCalls);
    }
}
