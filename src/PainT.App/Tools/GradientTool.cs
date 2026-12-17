using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.History;
using PainT.Core.Raster;

namespace PainT.App.Tools;

public sealed class GradientTool(ToolSettingsViewModel settings) : ITool
{
    private LayerTransaction? _transaction;
    private DocumentViewModel? _document;
    private Rgba32 _foreground;
    private Rgba32 _background;
    private double _startX;
    private double _startY;
    private double _previewX = double.NaN;
    private double _previewY = double.NaN;
    private IntRect _previewBounds;

    public ToolKind Kind => ToolKind.Gradient;

    public bool PointerDown(DocumentViewModel document, ToolPointer pointer)
    {
        FinishInteraction(document);
        var layer = ToolHelpers.GetEditableLayer(document);
        if (layer == null)
        {
            return false;
        }

        _document = document;
        _transaction = document.Document.History.BeginLayerEdit("Gradient", layer);
        _foreground = settings.ForegroundRgba;
        _background = settings.BackgroundRgba;
        _startX = pointer.X;
        _startY = pointer.Y;
        return true;
    }

    public void PointerMove(DocumentViewModel document, ToolPointer pointer) => UpdatePreview(pointer.X, pointer.Y);

    public void PointerUp(DocumentViewModel document, ToolPointer pointer)
    {
        UpdatePreview(pointer.X, pointer.Y);
        FinishInteraction(document);
    }

    public void FinishInteraction(DocumentViewModel? document)
    {
        if (_transaction == null)
        {
            return;
        }

        _transaction.Commit();
        _transaction = null;
        _document = null;
        _previewBounds = IntRect.Empty;
        _previewX = double.NaN;
        _previewY = double.NaN;
    }

    private void UpdatePreview(double endX, double endY)
    {
        if (_transaction == null || _document == null || (endX == _previewX && endY == _previewY))
        {
            return;
        }

        if (!_previewBounds.IsEmpty)
        {
            _transaction.RestoreOriginal(_previewBounds);
        }

        var coreDocument = _document.Document;
        GradientOps.DrawLinear(
            coreDocument,
            _transaction,
            _startX,
            _startY,
            endX,
            endY,
            _foreground,
            _background);
        _previewBounds = coreDocument.Selection.Bounds.Intersect(_transaction.Layer.Pixels.Bounds);
        _previewX = endX;
        _previewY = endY;
    }
}