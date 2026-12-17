using PainT.App.ViewModels;
using PainT.Core.Raster;

namespace PainT.App.Tools;

public sealed class FillTool(ToolSettingsViewModel settings) : ITool
{
    public ToolKind Kind => ToolKind.Fill;

    public bool PointerDown(DocumentViewModel document, ToolPointer pointer)
    {
        var layer = ToolHelpers.GetEditableLayer(document);
        if (layer == null)
        {
            return false;
        }

        var doc = document.Document;
        var (x, y) = ToolHelpers.ToPixel(pointer);
        int tolerance = FloodFill.ToleranceFromPercent(settings.FillTolerancePercent);
        var region = FloodFill.Region(layer.Pixels, x, y, tolerance, doc.Selection);
        if (region.IsEmpty)
        {
            return false;
        }

        var transaction = doc.History.BeginLayerEdit("Fill", layer);
        PixelOps.Fill(doc, transaction, region, pointer.Secondary ? settings.BackgroundRgba : settings.ForegroundRgba);
        transaction.Commit();
        return false;
    }

    public void PointerMove(DocumentViewModel document, ToolPointer pointer)
    {
    }

    public void PointerUp(DocumentViewModel document, ToolPointer pointer)
    {
    }

    public void FinishInteraction(DocumentViewModel? document)
    {
    }
}
