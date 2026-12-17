using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.History;
using PainT.Core.Raster;

namespace PainT.App.Tools;

/// <summary>Shared behaviour of the pen and brush: one mouse-down to mouse-up is one undo step.</summary>
public abstract class StrokeTool(ToolSettingsViewModel settings) : ITool
{
    private LayerTransaction? _transaction;
    private Stroker? _stroker;
    private DocumentViewModel? _document;

    public abstract ToolKind Kind { get; }

    protected abstract string UndoName { get; }

    protected ToolSettingsViewModel Settings { get; } = settings;

    protected abstract StrokeOptions CreateOptions(bool secondary);

    public bool PointerDown(DocumentViewModel document, ToolPointer pointer)
    {
        FinishInteraction(document);
        var layer = ToolHelpers.GetEditableLayer(document);
        if (layer == null)
        {
            return false;
        }

        _document = document;
        _transaction = document.Document.History.BeginLayerEdit(UndoName, layer);
        _stroker = new Stroker(document.Document, _transaction, CreateOptions(pointer.Secondary));
        _stroker.Begin(pointer.X, pointer.Y);
        return true;
    }

    public void PointerMove(DocumentViewModel document, ToolPointer pointer) =>
        _stroker?.LineTo(pointer.X, pointer.Y);

    public void PointerUp(DocumentViewModel document, ToolPointer pointer)
    {
        _stroker?.LineTo(pointer.X, pointer.Y);
        FinishInteraction(document);
    }

    public void FinishInteraction(DocumentViewModel? document)
    {
        if (_stroker == null)
        {
            return;
        }

        _stroker.End();
        _transaction?.Commit();
        _stroker = null;
        _transaction = null;
        _document = null;
    }
}

public sealed class PenTool(ToolSettingsViewModel settings) : StrokeTool(settings)
{
    public override ToolKind Kind => ToolKind.Pen;

    protected override string UndoName => "Pen Stroke";

    protected override StrokeOptions CreateOptions(bool secondary) => new(
        secondary ? Settings.BackgroundRgba : Settings.ForegroundRgba,
        Settings.PenWidth,
        1.0,
        Hard: true);
}

public sealed class BrushTool(ToolSettingsViewModel settings) : StrokeTool(settings)
{
    public override ToolKind Kind => ToolKind.Brush;

    protected override string UndoName => "Brush Stroke";

    protected override StrokeOptions CreateOptions(bool secondary) => new(
        secondary ? Settings.BackgroundRgba : Settings.ForegroundRgba,
        Settings.BrushSize,
        Settings.BrushOpacityPercent / 100.0,
        Hard: false,
        BrushTip: Settings.BrushTip);
}
