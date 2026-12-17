using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.Tools;

public sealed class RectSelectTool(ToolSettingsViewModel settings) : ITool
{
    private DocumentViewModel? _document;
    private (double X, double Y) _start;
    private SelectionMode _mode;

    public ToolKind Kind => ToolKind.RectSelect;

    public bool PointerDown(DocumentViewModel document, ToolPointer pointer)
    {
        FinishInteraction(_document);
        _document = document;
        _start = (pointer.X, pointer.Y);
        _mode = ToolHelpers.ResolveMode(settings, pointer.Modifiers);
        document.PendingSelection = null;
        return true;
    }

    public void PointerMove(DocumentViewModel document, ToolPointer pointer)
    {
        if (_document == null)
        {
            return;
        }

        var rect = CurrentRect(document, pointer);
        document.PendingSelection = rect.IsEmpty ? null : rect;
    }

    public void PointerUp(DocumentViewModel document, ToolPointer pointer)
    {
        if (_document == null)
        {
            return;
        }

        var rect = CurrentRect(document, pointer);
        var mode = _mode;
        FinishInteraction(document);

        if (rect.IsEmpty)
        {
            // A plain click (no drag) deselects, like in most editors.
            if (mode == SelectionMode.Replace)
            {
                document.Document.ChangeSelection("Deselect", mask => mask.Clear());
            }

            return;
        }

        document.Document.ChangeSelection("Rectangle Select", mask => MaskOps.ApplyRect(mask, rect, mode));
    }

    public void FinishInteraction(DocumentViewModel? document)
    {
        if (_document != null)
        {
            _document.PendingSelection = null;
            _document = null;
        }
    }

    private IntRect CurrentRect(DocumentViewModel document, ToolPointer pointer)
    {
        int x0 = (int)Math.Round(Math.Min(_start.X, pointer.X));
        int y0 = (int)Math.Round(Math.Min(_start.Y, pointer.Y));
        int x1 = (int)Math.Round(Math.Max(_start.X, pointer.X));
        int y1 = (int)Math.Round(Math.Max(_start.Y, pointer.Y));
        return IntRect.FromLTRB(x0, y0, x1, y1).Intersect(document.Document.Bounds);
    }
}
