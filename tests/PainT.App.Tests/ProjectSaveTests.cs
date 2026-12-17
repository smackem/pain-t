using Avalonia.Headless.XUnit;
using PainT.App.Services;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.App.Tests;

public sealed class ProjectSaveTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("paint-app-save").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static MainViewModel NewVm(FakeDialogs dialogs)
    {
        var vm = new MainViewModel(dialogs);
        vm.CreateDocument(new NewDocumentOptions(40, 30, BackgroundKind.White));
        return vm;
    }

    private static Task Run(System.Windows.Input.ICommand command) =>
        ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)command).ExecuteAsync(null);

    [AvaloniaFact]
    public async Task SaveAs_ThenOpen_RoundTripsLayers()
    {
        string path = Path.Combine(_dir, "art");
        var dialogs = new FakeDialogs { SavePath = path };
        var vm = NewVm(dialogs);
        var d = vm.Document!;
        d.AddLayerCommand.Execute(null);
        d.Layers[0].Name = "Ink";
        d.Layers[0].OpacityPercent = 50;
        d.Layers[0].CommitOpacity();
        d.Document.ActiveLayer!.Pixels.SetPixel(3, 4, new Rgba32(1, 2, 3, 200));
        Assert.True(d.Document.IsDirty);

        await Run(vm.SaveAsCommand);

        Assert.True(File.Exists(path + ".s2d"));
        Assert.False(d.Document.IsDirty);
        Assert.Equal(path + ".s2d", d.Document.FilePath);

        var other = new FakeDialogs { OpenPath = path + ".s2d" };
        var vm2 = new MainViewModel(other);
        await Run(vm2.OpenCommand);
        var loaded = vm2.Document!.Document;
        Assert.Equal(2, loaded.Layers.Count);
        Assert.Equal("Ink", loaded.Layers[1].Name);
        Assert.Equal(0.5, loaded.Layers[1].Opacity);
        Assert.Equal(new Rgba32(1, 2, 3, 200), loaded.Layers[1].Pixels.GetPixel(3, 4));
        Assert.False(loaded.IsDirty);
    }

    [AvaloniaFact]
    public async Task Save_WithKnownPath_DoesNotAskAgain()
    {
        var dialogs = new FakeDialogs { SavePath = Path.Combine(_dir, "a.s2d") };
        var vm = NewVm(dialogs);
        await Run(vm.SaveCommand);
        Assert.Equal(1, dialogs.SavePickCalls);

        vm.Document!.Document.ActiveLayer!.Pixels.SetPixel(0, 0, new Rgba32(9, 9, 9, 255));
        vm.Document.Document.MarkDirty();
        await Run(vm.SaveCommand);
        Assert.Equal(1, dialogs.SavePickCalls);
        Assert.False(vm.Document.Document.IsDirty);
    }

    [AvaloniaFact]
    public async Task SaveAs_Cancelled_KeepsDocumentDirtyAndWritesNothing()
    {
        var dialogs = new FakeDialogs { SavePath = null };
        var vm = NewVm(dialogs);
        vm.Document!.Document.MarkDirty();
        await Run(vm.SaveCommand);
        Assert.True(vm.Document.Document.IsDirty);
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    [AvaloniaFact]
    public async Task FailedSave_ShowsError_KeepsOriginalFile_AndStaysDirty()
    {
        string path = Path.Combine(_dir, "keep.s2d");
        var dialogs = new FakeDialogs { SavePath = path };
        var vm = NewVm(dialogs);
        await Run(vm.SaveCommand);
        byte[] original = File.ReadAllBytes(path);

        // The destination now becomes unwritable because its parent folder disappears.
        string missing = Path.Combine(_dir, "gone", "x.s2d");
        dialogs.SavePath = missing;
        vm.Document!.Document.MarkDirty();
        await Run(vm.SaveAsCommand);

        Assert.Equal("Cannot save project", dialogs.LastErrorTitle);
        Assert.True(vm.Document.Document.IsDirty);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal(path, vm.Document.Document.FilePath);
    }

    [AvaloniaFact]
    public async Task UnsavedPrompt_OffersSave_AndSavesBeforeReplacing()
    {
        string path = Path.Combine(_dir, "pending.s2d");
        var dialogs = new FakeDialogs { SavePath = path, Choice = UnsavedChoice.Save };
        var vm = NewVm(dialogs);
        vm.Document!.Document.MarkDirty();

        bool proceed = await vm.ConfirmDiscardAsync();

        Assert.True(proceed);
        Assert.True(dialogs.LastCanSave);
        Assert.True(File.Exists(path));
    }

    [AvaloniaFact]
    public async Task UnsavedPrompt_SaveCancelled_BlocksTheAction()
    {
        var dialogs = new FakeDialogs { SavePath = null, Choice = UnsavedChoice.Save };
        var vm = NewVm(dialogs);
        vm.Document!.Document.MarkDirty();
        Assert.False(await vm.ConfirmDiscardAsync());
    }

    [AvaloniaFact]
    public async Task OpeningCorruptProject_ShowsError_AndKeepsCurrentDocument()
    {
        string bad = Path.Combine(_dir, "bad.s2d");
        File.WriteAllBytes(bad, [1, 2, 3, 4, 5, 6]);
        var dialogs = new FakeDialogs { OpenPath = bad };
        var vm = NewVm(dialogs);
        var before = vm.Document;

        await Run(vm.OpenCommand);

        Assert.Equal("Cannot open file", dialogs.LastErrorTitle);
        Assert.Same(before, vm.Document);
    }

    [AvaloniaFact]
    public void SingleKeyShortcuts_SelectTools()
    {
        var vm = NewVm(new FakeDialogs());
        Assert.True(vm.TrySelectToolByKey(Avalonia.Input.Key.B));
        Assert.Equal(ToolKind.Brush, vm.ActiveTool.Kind);
        Assert.True(vm.TrySelectToolByKey(Avalonia.Input.Key.G));
        Assert.Equal(ToolKind.Gradient, vm.ActiveTool.Kind);
        Assert.True(vm.TrySelectToolByKey(Avalonia.Input.Key.T));
        Assert.Equal(ToolKind.Transform, vm.ActiveTool.Kind);
        Assert.False(vm.TrySelectToolByKey(Avalonia.Input.Key.Q));
    }

    [Fact]
    public void CrashLog_AppendsAndNeverThrows()
    {
        string file = Path.Combine(_dir, "logs", "crash.log");
        Assert.Equal(file, CrashLog.Write(new InvalidOperationException("boom"), file));
        CrashLog.Write(new InvalidOperationException("again"), file);
        string text = File.ReadAllText(file);
        Assert.Contains("boom", text);
        Assert.Contains("again", text);
        Assert.Null(CrashLog.Write(new Exception("x"), Path.Combine(file, "nested", "no.log")));
    }
}
