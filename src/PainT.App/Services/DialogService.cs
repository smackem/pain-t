using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PainT.App.ViewModels;
using PainT.App.Views;
using PainT.Core;
using PainT.Core.Persistence;

namespace PainT.App.Services;

public sealed class DialogService(Window owner) : IDialogService
{
    private static readonly FilePickerFileType PngType = new("PNG image")
    {
        Patterns = ["*.png"],
        AppleUniformTypeIdentifiers = ["public.png"],
        MimeTypes = ["image/png"],
    };

    private static readonly FilePickerFileType JpegType = new("JPEG image")
    {
        Patterns = ["*.jpg", "*.jpeg"],
        AppleUniformTypeIdentifiers = ["public.jpeg"],
        MimeTypes = ["image/jpeg"],
    };

    private static readonly FilePickerFileType ProjectType = new("PainT project")
    {
        Patterns = ["*.s2d"],
    };

    private static readonly FilePickerFileType AnyOpenableType = new("Projects and images")
    {
        Patterns = ["*.s2d", "*.png", "*.jpg", "*.jpeg"],
    };

    public Task<NewDocumentOptions?> ShowNewDocumentAsync() =>
        new NewDocumentDialog(NewDocumentOptions.DefaultWidth, NewDocumentOptions.DefaultHeight)
            .ShowDialog<NewDocumentOptions?>(owner);

    public Task<ResizeImageOptions?> ShowResizeImageAsync(int width, int height) =>
        new ResizeImageDialog(width, height).ShowDialog<ResizeImageOptions?>(owner);

    public Task<ResizeCanvasOptions?> ShowResizeCanvasAsync(int width, int height) =>
        new ResizeCanvasDialog(width, height).ShowDialog<ResizeCanvasOptions?>(owner);

    public Task<int?> ShowFilterParameterAsync(FilterParameterOptions options) =>
        new FilterParameterDialog(options).ShowDialog<int?>(owner);

    public async Task<UnsavedChoice> ConfirmUnsavedAsync(string documentName, bool canSave)
    {
        if (canSave)
        {
            int result = await MessageDialog.ShowAsync(
                owner, "Unsaved changes", $"Do you want to save the changes to \"{documentName}\"?",
                ["Save", "Don't Save", "Cancel"], defaultIndex: 0, cancelIndex: 2);
            return result switch
            {
                0 => UnsavedChoice.Save,
                1 => UnsavedChoice.Discard,
                _ => UnsavedChoice.Cancel,
            };
        }

        int discard = await MessageDialog.ShowAsync(
            owner,
            "Unsaved changes",
            $"\"{documentName}\" has unsaved changes. Do you want to discard them?",
            ["Discard", "Cancel"],
            defaultIndex: 1,
            cancelIndex: 1);
        return discard == 0 ? UnsavedChoice.Discard : UnsavedChoice.Cancel;
    }

    public Task ShowErrorAsync(string title, string message) =>
        MessageDialog.ShowAsync(owner, title, message, ["OK"], defaultIndex: 0, cancelIndex: 0);

    public async Task<string?> PickOpenFileAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open",
            AllowMultiple = false,
            FileTypeFilter = [AnyOpenableType, ProjectType, PngType, JpegType],
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> PickSaveProjectPathAsync(string suggestedName)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Project",
            SuggestedFileName = suggestedName,
            DefaultExtension = "s2d",
            ShowOverwritePrompt = true,
            FileTypeChoices = [ProjectType],
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickExportPathAsync(string suggestedName, ImageFileFormat format)
    {
        bool png = format == ImageFileFormat.Png;
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = png ? "Export as PNG" : "Export as JPEG",
            SuggestedFileName = suggestedName,
            DefaultExtension = png ? "png" : "jpg",
            ShowOverwritePrompt = true,
            FileTypeChoices = [png ? PngType : JpegType],
        });
        return file?.TryGetLocalPath();
    }

    public Task<JpegExportOptions?> ShowJpegExportAsync(Rgba32 suggestedBackground) =>
        new JpegExportDialog(suggestedBackground).ShowDialog<JpegExportOptions?>(owner);

    public async Task<bool> ConfirmFlattenAsync(string formatName)
    {
        int result = await MessageDialog.ShowAsync(
            owner,
            $"Export as {formatName}",
            $"{formatName} files have a single layer. The visible layers will be flattened into the exported image. " +
            "Your document and its layers are not changed.",
            ["Export", "Cancel"],
            defaultIndex: 0,
            cancelIndex: 1);
        return result == 0;
    }
}
