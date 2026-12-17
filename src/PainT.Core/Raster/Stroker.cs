using PainT.Core.History;

namespace PainT.Core.Raster;

/// <param name="Color">Stroke colour (its alpha is multiplied with <paramref name="Opacity"/>).</param>
/// <param name="Diameter">Pen width or brush size in pixels.</param>
/// <param name="Opacity">Overall stroke opacity 0..1; overlapping stamps in one stroke do not accumulate.</param>
/// <param name="Hard">True for the pixel-exact aliased pen; false for the anti-aliased circular brush.</param>
/// <param name="BrushTip">Optional brush preset; the round tip uses <paramref name="Diameter"/>.</param>
public readonly record struct StrokeOptions(
    Rgba32 Color,
    double Diameter,
    double Opacity,
    bool Hard,
    BrushTipKind BrushTip = BrushTipKind.Round);

/// <summary>
/// Paints interpolated circular stamps onto a layer. Edits are clipped by the selection mask and
/// recorded through a <see cref="LayerTransaction"/> by the caller.
/// </summary>
public sealed class Stroker
{
    private const int Tile = LayerTransaction.TileSize;

    private readonly Document _document;
    private readonly PixelBuffer _pixels;
    private readonly SelectionMask _mask;
    private readonly LayerTransaction _transaction;
    private readonly StrokeOptions _options;
    private readonly BrushTipMask? _brushTipMask;
    private readonly Dictionary<int, byte[]> _coverage = [];
    private readonly int _tilesX;
    private readonly double _radius;
    private readonly bool _oddWidth;
    private double _lastX;
    private double _lastY;
    private bool _started;
    private IntRect _dirty;
    private IntRect _strokeBounds;

    public Stroker(Document document, LayerTransaction transaction, StrokeOptions options)
    {
        _document = document;
        _transaction = transaction;
        _pixels = transaction.Layer.Pixels;
        _mask = document.Selection;
        _options = options with
        {
            Diameter = Math.Max(1, options.Diameter),
            Opacity = Math.Clamp(options.Opacity, 0, 1),
        };
        _brushTipMask = _options.BrushTip == BrushTipKind.Round ? null : BrushTips.GetMask(_options.BrushTip);
        _radius = _options.Diameter / 2.0;
        _oddWidth = ((int)Math.Round(_options.Diameter) & 1) == 1;
        _tilesX = (_pixels.Width + Tile - 1) / Tile;
    }

    public IntRect StrokeBounds => _strokeBounds;

    public void Begin(double x, double y)
    {
        _started = true;
        _lastX = x;
        _lastY = y;
        Stamp(x, y);
        Flush();
    }

    /// <summary>Draws from the previous point to (x, y) with dense interpolation so fast moves leave no gaps.</summary>
    public void LineTo(double x, double y)
    {
        if (!_started)
        {
            Begin(x, y);
            return;
        }

        double dx = x - _lastX;
        double dy = y - _lastY;
        double distance = Math.Sqrt((dx * dx) + (dy * dy));
        double spacing = _brushTipMask is { } mask
            ? Math.Max(0.5, Math.Max(mask.Width, mask.Height) * 0.05)
            : _options.Hard ? 0.5 : Math.Clamp(_options.Diameter * 0.05, 0.5, 2.0);
        int steps = Math.Max(1, (int)Math.Ceiling(distance / spacing));
        for (int i = 1; i <= steps; i++)
        {
            double t = (double)i / steps;
            Stamp(_lastX + (dx * t), _lastY + (dy * t));
        }

        _lastX = x;
        _lastY = y;
        Flush();
    }

    public void End() => Flush();

    private void Stamp(double x, double y)
    {
        if (_brushTipMask is { } mask)
        {
            StampMask(x, y, mask);
            return;
        }

        double cx = x;
        double cy = y;
        if (_options.Hard)
        {
            cx = _oddWidth ? Math.Floor(x) + 0.5 : Math.Round(x);
            cy = _oddWidth ? Math.Floor(y) + 0.5 : Math.Round(y);
        }

        int x0 = (int)Math.Floor(cx - _radius - 1);
        int x1 = (int)Math.Ceiling(cx + _radius + 1);
        int y0 = (int)Math.Floor(cy - _radius - 1);
        int y1 = (int)Math.Ceiling(cy + _radius + 1);
        var box = IntRect.FromLTRB(x0, y0, x1, y1).Intersect(_pixels.Bounds);
        if (box.IsEmpty)
        {
            return;
        }

        _transaction.Touch(box);
        double r2 = (_radius * _radius) + 1e-9;
        for (int py = box.Y; py < box.Bottom; py++)
        {
            double dy = py + 0.5 - cy;
            double dy2 = dy * dy;
            for (int px = box.X; px < box.Right; px++)
            {
                double dx = px + 0.5 - cx;
                double d2 = (dx * dx) + dy2;
                byte coverage;
                if (_options.Hard)
                {
                    coverage = d2 <= r2 ? (byte)255 : (byte)0;
                }
                else
                {
                    double c = Math.Clamp(_radius + 0.5 - Math.Sqrt(d2), 0, 1);
                    coverage = (byte)((c * 255) + 0.5);
                }

                if (coverage != 0)
                {
                    Apply(px, py, coverage);
                }
            }
        }

        _dirty = _dirty.Union(box);
        _strokeBounds = _strokeBounds.Union(box);
    }

    private void StampMask(double x, double y, BrushTipMask mask)
    {
        int x0 = (int)Math.Floor(x - (mask.Width / 2.0));
        int y0 = (int)Math.Floor(y - (mask.Height / 2.0));
        var box = new IntRect(x0, y0, mask.Width, mask.Height).Intersect(_pixels.Bounds);
        if (box.IsEmpty)
        {
            return;
        }

        _transaction.Touch(box);
        for (int py = box.Y; py < box.Bottom; py++)
        {
            for (int px = box.X; px < box.Right; px++)
            {
                byte coverage = mask.CoverageAt(px - x0, py - y0);
                if (coverage != 0 && _options.BrushTip == BrushTipKind.Chalk)
                {
                    coverage = (byte)((coverage * BrushTips.ChalkGrainAt(px, py)) / byte.MaxValue);
                }

                if (coverage != 0)
                {
                    Apply(px, py, coverage);
                }
            }
        }

        _dirty = _dirty.Union(box);
        _strokeBounds = _strokeBounds.Union(box);
    }

    private void Apply(int x, int y, byte coverage)
    {
        int tile = ((y / Tile) * _tilesX) + (x / Tile);
        if (!_coverage.TryGetValue(tile, out var cov))
        {
            cov = new byte[Tile * Tile];
            _coverage[tile] = cov;
        }

        int ci = ((y % Tile) * Tile) + (x % Tile);
        if (coverage <= cov[ci])
        {
            return;
        }

        cov[ci] = coverage;
        int selection = _mask.Coverage(x, y);
        if (selection == 0)
        {
            return;
        }

        double alpha = _options.Color.A * _options.Opacity * (coverage / 255.0) * (selection / 255.0);
        var original = _transaction.Original(x, y);
        var result = Blend.Over(original, _options.Color.WithAlpha((byte)Math.Round(alpha)));
        _pixels.SetPixel(x, y, result);
    }

    private void Flush()
    {
        if (!_dirty.IsEmpty)
        {
            _document.Invalidate(_dirty);
            _dirty = IntRect.Empty;
        }
    }
}
