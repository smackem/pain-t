using Avalonia.Input;
using PainT.App.ViewModels;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.Tools;

internal static class ToolHelpers
{
    /// <summary>Returns the active layer when it accepts edits; otherwise sets a status notice and returns null.</summary>
    public static Layer? GetEditableLayer(DocumentViewModel document)
    {
        var layer = document.Document.ActiveLayer;
        if (layer == null)
        {
            return null;
        }

        if (!layer.Visible)
        {
            document.Notice = $"Layer \"{layer.Name}\" is hidden. Show it to edit it.";
            return null;
        }

        if (layer.Locked)
        {
            document.Notice = $"Layer \"{layer.Name}\" is locked.";
            return null;
        }

        document.Notice = string.Empty;
        return layer;
    }

    /// <summary>Shift adds to the selection and Alt/Option subtracts; otherwise the mode from the tool settings applies.</summary>
    public static SelectionMode ResolveMode(ToolSettingsViewModel settings, KeyModifiers modifiers)
    {
        if ((modifiers & KeyModifiers.Alt) != 0)
        {
            return SelectionMode.Subtract;
        }

        if ((modifiers & KeyModifiers.Shift) != 0)
        {
            return SelectionMode.Add;
        }

        return settings.SelectionMode;
    }

    public static (int X, int Y) ToPixel(ToolPointer p) => ((int)Math.Floor(p.X), (int)Math.Floor(p.Y));
}
