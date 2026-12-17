namespace PainT.Core.Raster;

public static class MagicWand
{
    /// <summary>Selects the connected pixels of a layer that are similar in RGBA colour to the clicked pixel.</summary>
    public static FillRegion Select(PixelBuffer layer, int x, int y, int tolerance) =>
        FloodFill.Region(layer, x, y, tolerance);
}
