using PainT.App.ViewModels;
using PainT.Core.Raster;

namespace PainT.App.Tools;

public sealed class MagicWandTool(ToolSettingsViewModel settings) : ITool
{
    public ToolKind Kind => ToolKind.MagicWand;

    public bool PointerDown(DocumentViewModel document, ToolPointer pointer)
    {
        var doc = document.Document;
        var layer = doc.ActiveLayer;
        if (layer == null)
        {
            return false;
        }

        var (x, y) = ToolHelpers.ToPixel(pointer);
        if (!doc.Bounds.Contains(x, y))
        {
            return false;
        }

        var mode = ToolHelpers.ResolveMode(settings, pointer.Modifiers);
        var region = MagicWand.Select(layer.Pixels, x, y, FloodFill.ToleranceFromPercent(settings.WandTolerancePercent));
        doc.ChangeSelection("Magic Wand", mask => MaskOps.ApplyRegion(mask, region, mode));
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
