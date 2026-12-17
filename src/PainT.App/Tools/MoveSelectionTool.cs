using Avalonia.Input;
using PainT.App.ViewModels;
using PainT.Core.History;
using PainT.Core.Raster;

namespace PainT.App.Tools;

/// <summary>Moves the selection outline (the mask) without touching any pixels (FR-08).</summary>
public sealed class MoveSelectionTool : ITool
{
    private SelectionEdit? _edit;
    private double _startX;
    private double _startY;

    public ToolKind Kind => ToolKind.MoveSelection;

    public StandardCursorType Cursor => StandardCursorType.SizeAll;

    public StandardCursorType GetCursor(DocumentViewModel document, ToolPointer pointer) => Cursor;

    public bool PointerDown(DocumentViewModel document, ToolPointer pointer)
    {
        FinishInteraction(document);
        if (!document.Document.Selection.HasSelection)
        {
            document.Notice = "Make a selection first.";
            return false;
        }

        document.Notice = string.Empty;
        _edit = document.Document.BeginSelectionEdit();
        _startX = pointer.X;
        _startY = pointer.Y;
        return true;
    }

    public void PointerMove(DocumentViewModel document, ToolPointer pointer)
    {
        if (_edit == null)
        {
            return;
        }

        int dx = (int)Math.Round(pointer.X - _startX);
        int dy = (int)Math.Round(pointer.Y - _startY);
        _edit.Preview(mask => MaskOps.Translate(mask, dx, dy));
    }

    public void PointerUp(DocumentViewModel document, ToolPointer pointer)
    {
        PointerMove(document, pointer);
        FinishInteraction(document);
    }

    public void FinishInteraction(DocumentViewModel? document)
    {
        if (_edit != null)
        {
            _edit.Commit("Move Selection");
            _edit = null;
        }
    }

    public bool KeyDown(DocumentViewModel document, Key key, KeyModifiers modifiers)
    {
        var (dx, dy) = ArrowDelta(key, modifiers);
        if ((dx == 0 && dy == 0) || !document.Document.Selection.HasSelection)
        {
            return false;
        }

        document.Document.ChangeSelection("Nudge Selection", mask => MaskOps.Translate(mask, dx, dy));
        return true;
    }

    internal static (int Dx, int Dy) ArrowDelta(Key key, KeyModifiers modifiers)
    {
        int step = (modifiers & KeyModifiers.Shift) != 0 ? 10 : 1;
        return key switch
        {
            Key.Left => (-step, 0),
            Key.Right => (step, 0),
            Key.Up => (0, -step),
            Key.Down => (0, step),
            _ => (0, 0),
        };
    }
}
