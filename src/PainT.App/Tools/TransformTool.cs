using Avalonia.Input;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Raster;
using CoreDocument = PainT.Core.Document;

namespace PainT.App.Tools;

/// <summary>
/// Moves and resizes the selected pixels of the active layer (FR-09). The pixels float until the user
/// presses Enter, clicks outside or switches tools; Escape cancels.
/// </summary>
public sealed class TransformTool : ITool
{
    private enum Handle
    {
        None,
        Move,
        NW,
        N,
        NE,
        E,
        SE,
        S,
        SW,
        W,
    }

    private const double HandleRadiusDips = 7;

    private FloatingSelection? _floating;
    private DocumentViewModel? _document;
    private CoreDocument? _observed;
    private Handle _drag;
    private double _startX;
    private double _startY;
    private IntRect _startDest;

    public ToolKind Kind => ToolKind.Transform;

    public bool IsFloating => _floating != null;

    public StandardCursorType Cursor => StandardCursorType.Arrow;

    public StandardCursorType GetCursor(DocumentViewModel document, ToolPointer pointer)
    {
        var bounds = _floating?.Dest ?? DefaultBounds(document);
        return HitTest(bounds, pointer) switch
        {
            Handle.Move => StandardCursorType.SizeAll,
            Handle.N or Handle.S => StandardCursorType.SizeNorthSouth,
            Handle.E or Handle.W => StandardCursorType.SizeWestEast,
            Handle.NW => StandardCursorType.TopLeftCorner,
            Handle.SE => StandardCursorType.BottomRightCorner,
            Handle.NE => StandardCursorType.TopRightCorner,
            Handle.SW => StandardCursorType.BottomLeftCorner,
            _ => StandardCursorType.Arrow,
        };
    }

    public void Activated(DocumentViewModel? document)
    {
        if (document == null)
        {
            return;
        }

        _document = document;
        _observed = document.Document;
        _observed.SelectionChanged += OnSelectionChanged;
        UpdateBounds();
    }

    public void Deactivated(DocumentViewModel? document)
    {
        if (_observed != null)
        {
            _observed.SelectionChanged -= OnSelectionChanged;
            _observed = null;
        }

        if (document != null)
        {
            document.TransformBounds = null;
            document.IsFloating = false;
        }
    }

    /// <summary>Starts a floating session with pixels that were not lifted from the layer (paste).</summary>
    public void BeginFloating(DocumentViewModel document, FloatingSelection floating)
    {
        FinishInteraction(_document);
        _document = document;
        _floating = floating;
        UpdateBounds();
    }

    public bool PointerDown(DocumentViewModel document, ToolPointer pointer)
    {
        if (_floating != null && !ReferenceEquals(_document, document))
        {
            FinishInteraction(_document);
        }

        var bounds = _floating?.Dest ?? DefaultBounds(document);
        var handle = HitTest(bounds, pointer);
        if (handle == Handle.None)
        {
            // Clicking outside applies the floating pixels.
            if (_floating != null)
            {
                FinishInteraction(document);
            }

            return false;
        }

        if (_floating == null)
        {
            var layer = ToolHelpers.GetEditableLayer(document);
            if (layer == null)
            {
                return false;
            }

            var floating = FloatingSelection.Lift(document.Document, layer);
            if (floating == null)
            {
                document.Notice = "Nothing to transform.";
                return false;
            }

            _floating = floating;
            _document = document;
        }

        _drag = handle;
        _startX = pointer.X;
        _startY = pointer.Y;
        _startDest = _floating.Dest;
        UpdateBounds();
        return true;
    }

    public void PointerMove(DocumentViewModel document, ToolPointer pointer)
    {
        if (_floating == null || _drag == Handle.None)
        {
            return;
        }

        int dx = (int)Math.Round(pointer.X - _startX);
        int dy = (int)Math.Round(pointer.Y - _startY);
        if (_drag == Handle.Move)
        {
            _floating.MoveTo(_startDest.X + dx, _startDest.Y + dy);
        }
        else
        {
            _floating.SetDest(Resize(_startDest, _drag, dx, dy, (pointer.Modifiers & KeyModifiers.Shift) != 0));
        }

        UpdateBounds();
    }

    public void PointerUp(DocumentViewModel document, ToolPointer pointer)
    {
        PointerMove(document, pointer);
        _drag = Handle.None;
    }

    public void FinishInteraction(DocumentViewModel? document)
    {
        if (_floating == null)
        {
            return;
        }

        _floating.Commit();
        Clear();
    }

    public bool KeyDown(DocumentViewModel document, Key key, KeyModifiers modifiers)
    {
        if (_floating == null)
        {
            return false;
        }

        switch (key)
        {
            case Key.Enter:
                FinishInteraction(document);
                return true;
            case Key.Escape:
                _floating.Cancel();
                Clear();
                return true;
        }

        var (dx, dy) = MoveSelectionTool.ArrowDelta(key, modifiers);
        if (dx == 0 && dy == 0)
        {
            return false;
        }

        _floating.MoveTo(_floating.Dest.X + dx, _floating.Dest.Y + dy);
        UpdateBounds();
        return true;
    }

    private static IntRect DefaultBounds(DocumentViewModel document) =>
        document.Document.Selection.HasSelection ? document.Document.Selection.Bounds : document.Document.Bounds;

    private static IntRect Resize(IntRect start, Handle handle, int dx, int dy, bool keepAspect)
    {
        int l = start.X, t = start.Y, r = start.Right, b = start.Bottom;
        bool moveL = handle is Handle.NW or Handle.W or Handle.SW;
        bool moveR = handle is Handle.NE or Handle.E or Handle.SE;
        bool moveT = handle is Handle.NW or Handle.N or Handle.NE;
        bool moveB = handle is Handle.SW or Handle.S or Handle.SE;
        if (moveL)
        {
            l += dx;
        }

        if (moveR)
        {
            r += dx;
        }

        if (moveT)
        {
            t += dy;
        }

        if (moveB)
        {
            b += dy;
        }

        bool corner = (moveL || moveR) && (moveT || moveB);
        if (keepAspect && corner)
        {
            int newW = Math.Max(1, r - l);
            int newH = Math.Max(1, b - t);
            double factor = Math.Max((double)newW / start.Width, (double)newH / start.Height);
            newW = Math.Max(1, (int)Math.Round(start.Width * factor));
            newH = Math.Max(1, (int)Math.Round(start.Height * factor));
            if (moveL)
            {
                l = r - newW;
            }
            else
            {
                r = l + newW;
            }

            if (moveT)
            {
                t = b - newH;
            }
            else
            {
                b = t + newH;
            }
        }

        if (r - l < 1)
        {
            if (moveL)
            {
                l = r - 1;
            }
            else
            {
                r = l + 1;
            }
        }

        if (b - t < 1)
        {
            if (moveT)
            {
                t = b - 1;
            }
            else
            {
                b = t + 1;
            }
        }

        return IntRect.FromLTRB(l, t, r, b);
    }

    private static Handle HitTest(IntRect bounds, ToolPointer p)
    {
        double radius = HandleRadiusDips / Math.Max(p.ViewScale, 1e-6);
        double midX = bounds.X + (bounds.Width / 2.0);
        double midY = bounds.Y + (bounds.Height / 2.0);
        (Handle Handle, double X, double Y)[] handles =
        [
            (Handle.NW, bounds.X, bounds.Y),
            (Handle.NE, bounds.Right, bounds.Y),
            (Handle.SE, bounds.Right, bounds.Bottom),
            (Handle.SW, bounds.X, bounds.Bottom),
            (Handle.N, midX, bounds.Y),
            (Handle.S, midX, bounds.Bottom),
            (Handle.W, bounds.X, midY),
            (Handle.E, bounds.Right, midY),
        ];
        foreach (var (handle, hx, hy) in handles)
        {
            if (Math.Abs(p.X - hx) <= radius && Math.Abs(p.Y - hy) <= radius)
            {
                return handle;
            }
        }

        bool inside = p.X >= bounds.X && p.X < bounds.Right && p.Y >= bounds.Y && p.Y < bounds.Bottom;
        return inside ? Handle.Move : Handle.None;
    }

    private void Clear()
    {
        _floating = null;
        _drag = Handle.None;
        UpdateBounds();
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        if (_floating == null)
        {
            UpdateBounds();
        }
    }

    private void UpdateBounds()
    {
        if (_document == null)
        {
            return;
        }

        _document.IsFloating = _floating != null;
        _document.TransformBounds = _floating?.Dest ?? DefaultBounds(_document);
    }
}
