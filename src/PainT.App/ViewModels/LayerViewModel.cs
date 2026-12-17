using CommunityToolkit.Mvvm.ComponentModel;
using PainT.Core;

namespace PainT.App.ViewModels;

public sealed class LayerViewModel(DocumentViewModel owner, Layer layer) : ObservableObject
{
    private static readonly LayerBlendMode[] BlendModeValues = Enum.GetValues<LayerBlendMode>();
    private double? _opacityStart;

    public Layer Layer { get; } = layer;

    public string Name
    {
        get => Layer.Name;
        set
        {
            owner.PrepareForEdit?.Invoke();
            owner.Document.RenameLayer(Layer, value);
            Refresh();
        }
    }

    public IReadOnlyList<LayerBlendMode> BlendModes => BlendModeValues;

    public LayerBlendMode BlendMode
    {
        get => Layer.BlendMode;
        set
        {
            owner.PrepareForEdit?.Invoke();
            owner.Document.SetLayerBlendMode(Layer, value);
        }
    }

    public bool IsVisible
    {
        get => Layer.Visible;
        set
        {
            owner.PrepareForEdit?.Invoke();
            owner.Document.SetLayerVisible(Layer, value);
        }
    }

    public bool IsLocked
    {
        get => Layer.Locked;
        set
        {
            owner.PrepareForEdit?.Invoke();
            owner.Document.SetLayerLocked(Layer, value);
        }
    }

    /// <summary>Live opacity in percent. The change becomes one undo step when <see cref="CommitOpacity"/> is called.</summary>
    public double OpacityPercent
    {
        get => Math.Round(Layer.Opacity * 100);
        set
        {
            owner.PrepareForEdit?.Invoke();
            _opacityStart ??= Layer.Opacity;
            owner.Document.PreviewLayerOpacity(Layer, value / 100.0);
        }
    }

    public string OpacityText => $"Opacity: {OpacityPercent:0}%";

    public string VisibilityGlyph => Layer.Visible ? "●" : "○";

    public string LockGlyph => Layer.Locked ? "🔒" : string.Empty;

    public void CommitOpacity()
    {
        if (_opacityStart is { } start)
        {
            _opacityStart = null;
            owner.Document.CommitLayerOpacity(Layer, start);
        }
    }

    public void Refresh() => OnPropertyChanged(string.Empty);
}
