using PainT.Core.History;

namespace PainT.Core.Raster;

/// <summary>Copy, cut and paste-as-layer operations on the active layer (FR-11).</summary>
public static class ClipboardOps
{
    /// <summary>
    /// Returns the selected pixels of the layer cropped to the selection bounds (alpha scaled by coverage).
    /// With no selection the whole layer is copied. Returns null when the selection is empty.
    /// </summary>
    public static PixelBuffer? Copy(Document document, Layer layer) =>
        FloatingSelection.Extract(document, layer, out _, out _);

    /// <summary>Copies the selected pixels and clears them from the layer as one undo step.</summary>
    public static PixelBuffer? Cut(Document document, Layer layer)
    {
        var content = Copy(document, layer);
        if (content == null)
        {
            return null;
        }

        var transaction = document.History.BeginLayerEdit("Cut", layer);
        PixelOps.ClearSelected(document, transaction);
        transaction.Commit();
        return content;
    }

    /// <summary>Creates a new canvas-sized layer holding the pixels at (x, y) (clipped to the canvas), as one undo step.</summary>
    public static Layer PasteAsNewLayer(Document document, PixelBuffer content, int x, int y, string name = "Pasted Layer")
    {
        var layer = new Layer(name, new PixelBuffer(document.Width, document.Height));
        var target = new IntRect(x, y, content.Width, content.Height).Intersect(document.Bounds);
        for (int ty = target.Y; ty < target.Bottom; ty++)
        {
            Buffer.BlockCopy(
                content.Data,
                (((ty - y) * content.Width) + (target.X - x)) * 4,
                layer.Pixels.Data,
                ((ty * document.Width) + target.X) * 4,
                target.Width * 4);
        }

        return document.AddLayerWithHistory(layer, "Paste as New Layer");
    }
}
