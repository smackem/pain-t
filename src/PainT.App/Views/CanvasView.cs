using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Rendering;
using PainT.App.Tools;
using PainT.App.ViewModels;

namespace PainT.App.Views;

/// <summary>
/// Displays the composited document with a checkerboard behind it. Handles zoom, pan and the
/// mapping between view (DIP) coordinates and image pixel coordinates.
/// </summary>
public sealed class CanvasView : Control
{
    public static readonly StyledProperty<DocumentViewModel?> DocumentProperty =
        AvaloniaProperty.Register<CanvasView, DocumentViewModel?>(nameof(Document));

    public static readonly StyledProperty<ITool?> ToolProperty =
        AvaloniaProperty.Register<CanvasView, ITool?>(nameof(Tool));

    public const double MinZoom = 0.02;
    public const double MaxZoom = 64.0;

    private static readonly double[] ZoomSteps =
        [0.05, 0.1, 0.25, 0.33, 0.5, 0.67, 1, 1.5, 2, 3, 4, 6, 8, 12, 16, 24, 32, 48, 64];

    private static readonly IBrush WorkspaceBrush = new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5E));
    private static readonly IPen BorderPen = new Pen(new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)), 1);
    private static readonly IBrush CheckerBrush = CreateCheckerBrush();

    private WriteableBitmap? _bitmap;
    private Size _viewSize;
    private Point _origin;
    private double _zoom = 1.0;
    private bool _fitPending;
    private bool _panning;
    private bool _toolActive;
    private Point _lastHover;
    private readonly Dictionary<StandardCursorType, Cursor> _cursors = [];
    private bool _panModifierHeld;
    private Point _panStart;
    private Point _originStart;

    static CanvasView()
    {
        AffectsRender<CanvasView>(DocumentProperty);
        FocusableProperty.OverrideDefaultValue<CanvasView>(true);
        ClipToBoundsProperty.OverrideDefaultValue<CanvasView>(true);
    }

    public DocumentViewModel? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    /// <summary>The tool that receives pointer input on the canvas.</summary>
    public ITool? Tool
    {
        get => GetValue(ToolProperty);
        set => SetValue(ToolProperty, value);
    }

    /// <summary>True while the pan modifier (Space) is held; a left-drag then pans the view.</summary>
    public bool PanModifierHeld
    {
        get => _panModifierHeld;
        set
        {
            _panModifierHeld = value;
            UpdateCursor();
        }
    }

    public double Zoom => _zoom;

    /// <summary>View DIPs per image pixel.</summary>
    public double ViewScale => Scale;

    /// <summary>Top-left corner of the image in view coordinates.</summary>
    public Point ViewOrigin => _origin;

    /// <summary>Raised whenever zoom, pan or layout changed, so overlays can follow.</summary>
    public event EventHandler? ViewChanged;

    private double RenderScale => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;

    /// <summary>View DIPs per image pixel.</summary>
    private double Scale => _zoom / RenderScale;

    /// <summary>Maps a point in this control (DIPs) to fractional image pixel coordinates.</summary>
    public Point ViewToImage(Point p) => new((p.X - _origin.X) / Scale, (p.Y - _origin.Y) / Scale);

    public Point ImageToView(Point p) => new(_origin.X + (p.X * Scale), _origin.Y + (p.Y * Scale));

    public void ZoomToFit(double? maxZoom = null)
    {
        var vm = Document;
        if (vm == null || _viewSize.Width <= 0 || _viewSize.Height <= 0)
        {
            return;
        }

        const double margin = 16;
        double availW = Math.Max(1, _viewSize.Width - (margin * 2));
        double availH = Math.Max(1, _viewSize.Height - (margin * 2));
        double rs = RenderScale;
        double fit = Math.Min(availW * rs / vm.Document.Width, availH * rs / vm.Document.Height);
        _zoom = Math.Clamp(Math.Min(fit, maxZoom ?? MaxZoom), MinZoom, MaxZoom);
        _origin = default;
        ClampOrigin();
        PublishZoom();
        NotifyView();
    }

    public void ZoomAt(double newZoom, Point anchor)
    {
        if (Document == null)
        {
            return;
        }

        var imagePoint = ViewToImage(anchor);
        _zoom = Math.Clamp(newZoom, MinZoom, MaxZoom);
        double s = Scale;
        _origin = new Point(anchor.X - (imagePoint.X * s), anchor.Y - (imagePoint.Y * s));
        ClampOrigin();
        PublishZoom();
        NotifyView();
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(WorkspaceBrush, bounds);
        var vm = Document;
        if (vm == null)
        {
            return;
        }

        SyncBitmap(vm);
        double s = Scale;
        int w = vm.Document.Width;
        int h = vm.Document.Height;
        var dest = new Rect(_origin.X, _origin.Y, w * s, h * s);

        context.DrawRectangle(CheckerBrush, null, dest);
        if (_bitmap != null)
        {
            var mode = _zoom < 1.0 ? BitmapInterpolationMode.MediumQuality : BitmapInterpolationMode.None;
            using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = mode }))
            {
                context.DrawImage(_bitmap, new Rect(0, 0, w, h), dest);
            }
        }

        context.DrawRectangle(null, BorderPen, dest.Inflate(0.5));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var result = base.ArrangeOverride(finalSize);
        _viewSize = finalSize;
        if (Document != null && finalSize.Width > 0 && finalSize.Height > 0)
        {
            if (_fitPending)
            {
                _fitPending = false;
                ZoomToFit(1.0);
            }
            else
            {
                ClampOrigin();
                ViewChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        return result;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DocumentProperty)
        {
            Detach(change.OldValue as DocumentViewModel);
            Attach(change.NewValue as DocumentViewModel);
        }
        else if (change.Property == ToolProperty)
        {
            UpdateCursor();
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Document == null)
        {
            return;
        }

        bool zoomModifier = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        if (zoomModifier)
        {
            ZoomAt(_zoom * Math.Pow(1.15, e.Delta.Y), e.GetPosition(this));
        }
        else
        {
            var delta = e.Delta;
            if ((e.KeyModifiers & KeyModifiers.Shift) != 0 && delta.X == 0)
            {
                delta = new Vector(delta.Y, 0);
            }

            _origin += delta * 48;
            ClampOrigin();
            NotifyView();
        }

        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        bool leftPan = point.Properties.IsLeftButtonPressed && _panModifierHeld;
        if (Document != null && (leftPan || point.Properties.IsMiddleButtonPressed))
        {
            _panning = true;
            _panStart = point.Position;
            _originStart = _origin;
            e.Pointer.Capture(this);
            e.Handled = true;
            UpdateCursor();
            return;
        }

        bool primary = point.Properties.IsLeftButtonPressed;
        bool secondary = point.Properties.IsRightButtonPressed;
        if (Document != null && Tool != null && (primary || secondary))
        {
            var image = ViewToImage(point.Position);
            if (Tool.PointerDown(Document, new ToolPointer(image.X, image.Y, e.KeyModifiers, secondary, Scale)))
            {
                _toolActive = true;
                e.Pointer.Capture(this);
                e.Handled = true;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (_panning)
        {
            _origin = _originStart + (position - _panStart);
            ClampOrigin();
            NotifyView();
        }

        if (_toolActive && Document != null && Tool != null)
        {
            // Intermediate points keep fast pointer movement smooth even when events are coalesced.
            foreach (var sample in e.GetIntermediatePoints(this))
            {
                var image = ViewToImage(sample.Position);
                Tool.PointerMove(Document, new ToolPointer(image.X, image.Y, e.KeyModifiers, false, Scale));
            }
        }

        UpdateCursorPosition(position);
        if (!_toolActive && !_panning)
        {
            UpdateCursor(position);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_panning)
        {
            _panning = false;
            e.Pointer.Capture(null);
            UpdateCursor();
        }
        else if (_toolActive)
        {
            _toolActive = false;
            var image = ViewToImage(e.GetPosition(this));
            if (Document != null && Tool != null)
            {
                Tool.PointerUp(Document, new ToolPointer(image.X, image.Y, e.KeyModifiers, false, Scale));
            }

            e.Pointer.Capture(null);
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_toolActive)
        {
            _toolActive = false;
            Tool?.FinishInteraction(Document);
        }

        _panning = false;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Document?.SetCursor(null, null);
    }

    private void Attach(DocumentViewModel? vm)
    {
        _bitmap = null;
        if (vm == null)
        {
            return;
        }

        vm.Document.Invalidated += OnDocumentInvalidated;
        vm.Document.DimensionsChanged += OnDocumentDimensionsChanged;
        vm.ViewActionRequested += OnViewAction;
        UpdateCursor();
        if (_viewSize.Width > 0 && _viewSize.Height > 0)
        {
            ZoomToFit(1.0);
        }
        else
        {
            _fitPending = true;
        }
    }

    private void Detach(DocumentViewModel? vm)
    {
        if (vm == null)
        {
            return;
        }

        vm.Document.Invalidated -= OnDocumentInvalidated;
        vm.Document.DimensionsChanged -= OnDocumentDimensionsChanged;
        vm.ViewActionRequested -= OnViewAction;
    }

    private void OnDocumentInvalidated(Core.IntRect rect) => InvalidateVisual();

    private void OnDocumentDimensionsChanged(object? sender, EventArgs e)
    {
        if (_viewSize.Width > 0 && _viewSize.Height > 0)
        {
            ClampOrigin();
            NotifyView();
        }
        else
        {
            _fitPending = true;
        }
    }

    private void OnViewAction(ViewAction action)
    {
        var center = new Point(_viewSize.Width / 2, _viewSize.Height / 2);
        switch (action)
        {
            case ViewAction.ZoomIn:
                ZoomAt(ZoomSteps.FirstOrDefault(z => z > _zoom * 1.001, MaxZoom), center);
                break;
            case ViewAction.ZoomOut:
                ZoomAt(ZoomSteps.LastOrDefault(z => z < _zoom * 0.999, MinZoom), center);
                break;
            case ViewAction.ActualSize:
                ZoomAt(1.0, center);
                break;
            case ViewAction.FitToWindow:
                ZoomToFit();
                break;
        }
    }

    private void UpdateCursorPosition(Point viewPoint)
    {
        var vm = Document;
        if (vm == null)
        {
            return;
        }

        var p = ViewToImage(viewPoint);
        int x = (int)Math.Floor(p.X);
        int y = (int)Math.Floor(p.Y);
        if (vm.Document.Bounds.Contains(x, y))
        {
            vm.SetCursor(x, y);
        }
        else
        {
            vm.SetCursor(null, null);
        }
    }

    private void UpdateCursor(Point? hover = null)
    {
        if (Document == null)
        {
            Cursor = Cursor.Default;
            return;
        }

        if (hover is { } point)
        {
            _lastHover = point;
        }

        var type = StandardCursorType.Cross;
        if (_panModifierHeld || _panning)
        {
            type = StandardCursorType.Hand;
        }
        else if (Tool != null)
        {
            var image = ViewToImage(_lastHover);
            type = Tool.GetCursor(Document, new ToolPointer(image.X, image.Y, KeyModifiers.None, false, Scale));
        }

        if (!_cursors.TryGetValue(type, out var cursor))
        {
            cursor = new Cursor(type);
            _cursors[type] = cursor;
        }

        Cursor = cursor;
    }

    private void NotifyView()
    {
        if (Document != null)
        {
            var topLeft = ViewToImage(default);
            Document.ViewportOrigin = (Math.Max(0, (int)Math.Ceiling(topLeft.X)), Math.Max(0, (int)Math.Ceiling(topLeft.Y)));
        }

        ViewChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    private void PublishZoom()
    {
        if (Document != null)
        {
            Document.Zoom = _zoom;
        }
    }

    private void ClampOrigin()
    {
        var vm = Document;
        if (vm == null)
        {
            return;
        }

        double s = Scale;
        _origin = new Point(
            ClampAxis(_origin.X, vm.Document.Width * s, _viewSize.Width),
            ClampAxis(_origin.Y, vm.Document.Height * s, _viewSize.Height));
    }

    private static double ClampAxis(double origin, double content, double view)
    {
        if (content <= view)
        {
            return (view - content) / 2;
        }

        const double margin = 64;
        return Math.Clamp(origin, view - content - margin, margin);
    }

    private void SyncBitmap(DocumentViewModel vm)
    {
        var compositor = vm.Compositor;
        int w = compositor.Width;
        int h = compositor.Height;
        if (_bitmap == null || _bitmap.PixelSize.Width != w || _bitmap.PixelSize.Height != h)
        {
            _bitmap = new WriteableBitmap(
                new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            compositor.InvalidateAll();
        }

        var rect = compositor.Refresh();
        if (rect.IsEmpty)
        {
            return;
        }

        using var frame = _bitmap.Lock();
        for (int y = rect.Y; y < rect.Bottom; y++)
        {
            Marshal.Copy(
                compositor.Buffer,
                ((y * w) + rect.X) * 4,
                frame.Address + (y * frame.RowBytes) + (rect.X * 4),
                rect.Width * 4);
        }
    }

    private static IBrush CreateCheckerBrush()
    {
        var light = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
        var dark = new SolidColorBrush(Color.FromRgb(0xCC, 0xCC, 0xCC));
        var drawing = new DrawingGroup
        {
            Children =
            {
                new GeometryDrawing { Brush = light, Geometry = new RectangleGeometry(new Rect(0, 0, 16, 16)) },
                new GeometryDrawing
                {
                    Brush = dark,
                    Geometry = new GeometryGroup
                    {
                        Children =
                        {
                            new RectangleGeometry(new Rect(0, 0, 8, 8)),
                            new RectangleGeometry(new Rect(8, 8, 8, 8)),
                        },
                    },
                },
            },
        };
        return new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Stretch = Stretch.None,
            SourceRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute),
            DestinationRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute),
        };
    }
}
