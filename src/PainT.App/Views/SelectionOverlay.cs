using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.Views;

/// <summary>
/// Draws the animated selection outline ("marching ants") and the rubber band of a selection
/// being dragged, above the canvas and without touching any pixels.
/// </summary>
public sealed class SelectionOverlay : Control
{
    public static readonly StyledProperty<DocumentViewModel?> DocumentProperty =
        AvaloniaProperty.Register<SelectionOverlay, DocumentViewModel?>(nameof(Document));

    public static readonly StyledProperty<CanvasView?> CanvasProperty =
        AvaloniaProperty.Register<SelectionOverlay, CanvasView?>(nameof(Canvas));

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private StreamGeometry? _outline;
    private bool _outlineDirty = true;
    private bool _hasOutline;
    private double _dashOffset;

    static SelectionOverlay()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<SelectionOverlay>(false);
        ClipToBoundsProperty.OverrideDefaultValue<SelectionOverlay>(true);
    }

    public SelectionOverlay() => _timer.Tick += OnTick;

    public DocumentViewModel? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    public CanvasView? Canvas
    {
        get => GetValue(CanvasProperty);
        set => SetValue(CanvasProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var doc = Document;
        var canvas = Canvas;
        if (doc == null || canvas == null)
        {
            return;
        }

        if (_outlineDirty)
        {
            RebuildOutline(doc);
        }

        double scale = canvas.ViewScale;
        var origin = canvas.ViewOrigin;
        double thickness = 1.0 / scale;
        var solid = new Pen(Brushes.White, thickness);
        var dashed = new Pen(Brushes.Black, thickness) { DashStyle = new DashStyle([4, 4], _dashOffset) };

        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(origin.X, origin.Y)))
        {
            if (_outline != null)
            {
                context.DrawGeometry(null, solid, _outline);
                context.DrawGeometry(null, dashed, _outline);
            }

            if (doc.TransformBounds is { } frame)
            {
                DrawTransformFrame(context, frame, thickness, solid, dashed);
            }

            if (doc.PendingSelection is { } pending)
            {
                var rect = new Rect(pending.X, pending.Y, pending.Width, pending.Height);
                context.DrawRectangle(null, solid, rect);
                context.DrawRectangle(null, dashed, rect);
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DocumentProperty)
        {
            if (change.OldValue is DocumentViewModel oldDoc)
            {
                oldDoc.Document.SelectionChanged -= OnSelectionChanged;
                oldDoc.PropertyChanged -= OnDocumentPropertyChanged;
            }

            if (change.NewValue is DocumentViewModel newDoc)
            {
                newDoc.Document.SelectionChanged += OnSelectionChanged;
                newDoc.PropertyChanged += OnDocumentPropertyChanged;
            }

            _outlineDirty = true;
            InvalidateVisual();
        }
        else if (change.Property == CanvasProperty)
        {
            if (change.OldValue is CanvasView oldCanvas)
            {
                oldCanvas.ViewChanged -= OnViewChanged;
            }

            if (change.NewValue is CanvasView newCanvas)
            {
                newCanvas.ViewChanged += OnViewChanged;
            }

            InvalidateVisual();
        }
    }

    private static void DrawTransformFrame(DrawingContext context, IntRect frame, double thickness, Pen solid, Pen dashed)
    {
        var rect = new Rect(frame.X, frame.Y, frame.Width, frame.Height);
        context.DrawRectangle(null, solid, rect);
        context.DrawRectangle(null, dashed, rect);

        double size = 8 * thickness;
        var border = new Pen(Brushes.Black, thickness);
        double midX = rect.X + (rect.Width / 2);
        double midY = rect.Y + (rect.Height / 2);
        double[] xs = [rect.X, midX, rect.Right];
        double[] ys = [rect.Y, midY, rect.Bottom];
        for (int iy = 0; iy < 3; iy++)
        {
            for (int ix = 0; ix < 3; ix++)
            {
                if (ix == 1 && iy == 1)
                {
                    continue;
                }

                context.DrawRectangle(Brushes.White, border, new Rect(xs[ix] - (size / 2), ys[iy] - (size / 2), size, size));
            }
        }
    }

    private void RebuildOutline(DocumentViewModel doc)
    {
        _outlineDirty = false;
        var segments = SelectionOutline.Trace(doc.Document.Selection);
        _hasOutline = segments.Count > 0;
        if (!_hasOutline)
        {
            _outline = null;
            return;
        }

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            foreach (var s in segments)
            {
                ctx.BeginFigure(new Point(s.X1, s.Y1), false);
                ctx.LineTo(new Point(s.X2, s.Y2));
                ctx.EndFigure(false);
            }
        }

        _outline = geometry;
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        _outlineDirty = true;
        InvalidateVisual();
    }

    private void OnDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DocumentViewModel.PendingSelection) or nameof(DocumentViewModel.TransformBounds))
        {
            InvalidateVisual();
        }
    }

    private void OnViewChanged(object? sender, EventArgs e) => InvalidateVisual();

    private void OnTick(object? sender, EventArgs e)
    {
        if (!_hasOutline && Document?.PendingSelection == null)
        {
            return;
        }

        _dashOffset = (_dashOffset + 1) % 8;
        InvalidateVisual();
    }
}
