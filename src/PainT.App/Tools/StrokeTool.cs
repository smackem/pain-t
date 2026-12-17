using Avalonia.Input;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.History;
using PainT.Core.Raster;

namespace PainT.App.Tools;

/// <summary>Shared behaviour of the pen and brush: one mouse-down to mouse-up is one undo step.</summary>
public abstract class StrokeTool(ToolSettingsViewModel settings) : ITool
{
    private const double SnapIncrementRadians = Math.PI / 36;

    private LayerTransaction? _transaction;
    private Stroker? _stroker;
    private DocumentViewModel? _document;
    private StrokeOptions _options;
    private bool _constrained;
    private double _anchorX;
    private double _anchorY;
    private double _previewX = double.NaN;
    private double _previewY = double.NaN;
    private IntRect _previewBounds;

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
        _options = CreateOptions(pointer.Secondary);
        _constrained = (pointer.Modifiers & KeyModifiers.Shift) != 0;
        if (_constrained)
        {
            _anchorX = pointer.X;
            _anchorY = pointer.Y;
            UpdateConstrainedPreview(pointer.X, pointer.Y);
        }
        else
        {
            _stroker = new Stroker(document.Document, _transaction, _options);
            _stroker.Begin(pointer.X, pointer.Y);
        }

        return true;
    }

    public void PointerMove(DocumentViewModel document, ToolPointer pointer)
    {
        if (_constrained)
        {
            UpdateConstrainedPreview(pointer.X, pointer.Y);
        }
        else
        {
            _stroker?.LineTo(pointer.X, pointer.Y);
        }
    }

    public void PointerUp(DocumentViewModel document, ToolPointer pointer)
    {
        if (_constrained)
        {
            UpdateConstrainedPreview(pointer.X, pointer.Y);
        }
        else
        {
            _stroker?.LineTo(pointer.X, pointer.Y);
        }

        FinishInteraction(document);
    }

    public void FinishInteraction(DocumentViewModel? document)
    {
        if (_transaction == null)
        {
            return;
        }

        _stroker?.End();
        _transaction.Commit();
        _stroker = null;
        _transaction = null;
        _document = null;
        _constrained = false;
        _previewBounds = IntRect.Empty;
        _previewX = double.NaN;
        _previewY = double.NaN;
    }

    internal static (double X, double Y) SnapEndpoint(double anchorX, double anchorY, double x, double y)
    {
        double dx = x - anchorX;
        double dy = y - anchorY;
        double distance = Math.Sqrt((dx * dx) + (dy * dy));
        if (distance == 0)
        {
            return (anchorX, anchorY);
        }

        double angle = Math.Atan2(dy, dx);
        double snappedAngle = Math.Round(angle / SnapIncrementRadians, MidpointRounding.AwayFromZero) * SnapIncrementRadians;
        return (
            anchorX + (Math.Cos(snappedAngle) * distance),
            anchorY + (Math.Sin(snappedAngle) * distance));
    }

    private void UpdateConstrainedPreview(double x, double y)
    {
        var endpoint = SnapEndpoint(_anchorX, _anchorY, x, y);
        if (endpoint.X == _previewX && endpoint.Y == _previewY)
        {
            return;
        }

        if (!_previewBounds.IsEmpty)
        {
            _transaction!.RestoreOriginal(_previewBounds);
        }

        var stroker = new Stroker(_document!.Document, _transaction!, _options);
        stroker.Begin(_anchorX, _anchorY);
        stroker.LineTo(endpoint.X, endpoint.Y);
        stroker.End();
        _stroker = stroker;
        _previewBounds = stroker.StrokeBounds;
        _previewX = endpoint.X;
        _previewY = endpoint.Y;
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
