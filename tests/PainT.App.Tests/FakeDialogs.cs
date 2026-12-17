using PainT.App.Services;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.App.Tests;

internal sealed class FakeDialogs : IDialogService
{
    public UnsavedChoice Choice { get; set; } = UnsavedChoice.Discard;

    public NewDocumentOptions? NewOptions { get; set; }

    public ResizeImageOptions? ResizeImageOptions { get; set; }

    public ResizeCanvasOptions? ResizeCanvasOptions { get; set; }

    public int? FilterParameterValue { get; set; }

    public FilterParameterOptions? LastFilterParameterOptions { get; private set; }

    public string? OpenPath { get; set; }

    public string? ExportPath { get; set; }

    public string? SavePath { get; set; }

    public int SavePickCalls { get; private set; }

    public bool? LastCanSave { get; private set; }

    public JpegExportOptions? JpegOptions { get; set; }

    public bool AllowFlatten { get; set; } = true;

    public int ConfirmCalls { get; private set; }

    public int ErrorCalls { get; private set; }

    public int FlattenCalls { get; private set; }

    public string? LastError { get; private set; }

    public string? LastErrorTitle { get; private set; }

    public Task<NewDocumentOptions?> ShowNewDocumentAsync() => Task.FromResult(NewOptions);

    public Task<ResizeImageOptions?> ShowResizeImageAsync(int width, int height) => Task.FromResult(ResizeImageOptions);

    public Task<ResizeCanvasOptions?> ShowResizeCanvasAsync(int width, int height) => Task.FromResult(ResizeCanvasOptions);

    public Task<int?> ShowFilterParameterAsync(FilterParameterOptions options)
    {
        LastFilterParameterOptions = options;
        return Task.FromResult(FilterParameterValue);
    }

    public Task<UnsavedChoice> ConfirmUnsavedAsync(string documentName, bool canSave)
    {
        ConfirmCalls++;
        LastCanSave = canSave;
        return Task.FromResult(Choice);
    }

    public Task ShowErrorAsync(string title, string message)
    {
        ErrorCalls++;
        LastError = message;
        LastErrorTitle = title;
        return Task.CompletedTask;
    }

    public Task<string?> PickOpenFileAsync() => Task.FromResult(OpenPath);

    public Task<string?> PickSaveProjectPathAsync(string suggestedName)
    {
        SavePickCalls++;
        return Task.FromResult(SavePath);
    }

    public Task<string?> PickExportPathAsync(string suggestedName, ImageFileFormat format) => Task.FromResult(ExportPath);

    public Task<JpegExportOptions?> ShowJpegExportAsync(Rgba32 suggestedBackground) => Task.FromResult(JpegOptions);

    public Task<bool> ConfirmFlattenAsync(string formatName)
    {
        FlattenCalls++;
        return Task.FromResult(AllowFlatten);
    }
}
