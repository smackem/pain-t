using System.Diagnostics;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.Core.Tests;

/// <summary>Coarse guards for NFR-02 and NFR-03. Budgets are generous so CI machines do not flake.</summary>
public class PerformanceTests
{
    [Fact]
    public void BrushPreview_On1080pWithFiveLayers_FitsThe30FpsFrameBudget()
    {
        var doc = Document.Create(1920, 1080, new Rgba32(255, 255, 255, 255));
        for (int i = 0; i < 4; i++)
        {
            var extra = doc.AddLayer($"Layer {i + 2}");
            extra.Opacity = 0.8;
            extra.Pixels.Fill(new IntRect(100 * i, 100 * i, 800, 600), new Rgba32((byte)(40 * i), 90, 200, 160));
        }

        Assert.Equal(5, doc.Layers.Count);
        using var compositor = new Compositor(doc);
        compositor.Refresh();

        var layer = doc.ActiveLayer!;
        var tx = doc.History.BeginLayerEdit("Stroke", layer);
        var stroker = new Stroker(doc, tx, new StrokeOptions(new Rgba32(255, 0, 0, 255), 40, 0.7, false));

        const int frames = 120;
        var frameTimes = new List<double>(frames);
        stroker.Begin(100, 500);
        for (int i = 1; i <= frames; i++)
        {
            var watch = Stopwatch.StartNew();
            // One pointer sample per frame, about 25 px apart, like a quick stroke.
            stroker.LineTo(100 + (i * 25 % 1700), 500 + (int)(300 * Math.Sin(i / 10.0)));
            compositor.Refresh();
            watch.Stop();
            frameTimes.Add(watch.Elapsed.TotalMilliseconds);
        }

        stroker.End();
        tx.Commit();

        frameTimes.Sort();
        double p95 = frameTimes[(int)(frames * 0.95)];
        // 30 fps = 33 ms per frame; the engine's share must stay well below that.
        Assert.True(p95 < 25, $"95th percentile frame cost was {p95:F2} ms");
    }

    [Fact]
    public void FullRecomposite_Of4096x4096WithTenLayers_Completes()
    {
        var doc = Document.Create(4096, 4096, Rgba32.Transparent);
        for (int i = 0; i < 9; i++)
        {
            doc.AddLayer($"L{i}");
        }

        Assert.Equal(10, doc.Layers.Count);
        using var compositor = new Compositor(doc);
        var watch = Stopwatch.StartNew();
        compositor.InvalidateAll();
        compositor.Refresh();
        watch.Stop();
        Assert.True(watch.Elapsed.TotalSeconds < 10, $"Full composite took {watch.Elapsed.TotalSeconds:F1} s");
    }
}
