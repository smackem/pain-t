using PainT.App.ViewModels;
using PainT.Core.Persistence;
using PainT.Core.Raster;

namespace PainT.App.Services;

public enum UnsavedChoice
{
    Save,
    Discard,
    Cancel,
}

public interface IDialogService
{
    Task<NewDocumentOptions?> ShowNewDocumentAsync();

    Task<ResizeImageOptions?> ShowResizeImageAsync(int width, int height);

    Task<ResizeCanvasOptions?> ShowResizeCanvasAsync(int width, int height);

    Task<int?> ShowFilterParameterAsync(FilterParameterOptions options);

    Task<UnsavedChoice> ConfirmUnsavedAsync(string documentName, bool canSave);

    Task ShowErrorAsync(string title, string message);

    /// <summary>Asks for a project (.s2d) or image (PNG/JPEG) file to open.</summary>
    Task<string?> PickOpenFileAsync();

    /// <summary>Asks where to save the layered project (.s2d).</summary>
    Task<string?> PickSaveProjectPathAsync(string suggestedName);

    Task<string?> PickExportPathAsync(string suggestedName, ImageFileFormat format);

    /// <summary>Shows the JPEG flattening warning and asks for background colour and quality.</summary>
    Task<JpegExportOptions?> ShowJpegExportAsync(PainT.Core.Rgba32 suggestedBackground);

    /// <summary>Asks the user to confirm that exporting flattens the visible layers.</summary>
    Task<bool> ConfirmFlattenAsync(string formatName);
}
