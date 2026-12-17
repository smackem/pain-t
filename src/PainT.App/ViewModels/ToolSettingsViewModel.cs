using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PainT.Core;
using PainT.Core.Raster;

namespace PainT.App.ViewModels;

/// <summary>Colours and per-tool options shared by all tools (FR-03, FR-04, FR-15).</summary>
public sealed class ToolSettingsViewModel : ObservableObject
{
    private Color _foreground = Colors.Black;
    private Color _background = Colors.White;
    private double _penWidth = 3;
    private double _brushSize = 20;
    private double _brushOpacityPercent = 100;
    private double _fillTolerancePercent = 10;
    private double _wandTolerancePercent = 10;
    private SelectionMode _selectionMode = SelectionMode.Replace;
    private BrushTipPreset _selectedBrushTipPreset = BrushTips.Round;

    public ToolSettingsViewModel() => SwapColorsCommand = new RelayCommand(SwapColors);

    public RelayCommand SwapColorsCommand { get; }

    public IReadOnlyList<BrushTipPreset> BrushTipPresets => BrushTips.Presets;

    public BrushTipPreset SelectedBrushTipPreset
    {
        get => _selectedBrushTipPreset;
        set
        {
            if (SetProperty(ref _selectedBrushTipPreset, value))
            {
                OnPropertyChanged(nameof(BrushTip));
                OnPropertyChanged(nameof(ShowBrushSize));
                OnPropertyChanged(nameof(ShowBrushTipSize));
                OnPropertyChanged(nameof(BrushTipSizeText));
            }
        }
    }

    public BrushTipKind BrushTip => SelectedBrushTipPreset.Kind;

    public bool ShowBrushSize => SelectedBrushTipPreset.Kind == BrushTipKind.Round;

    public bool ShowBrushTipSize => !ShowBrushSize;

    public string BrushTipSizeText => $"Tip: {SelectedBrushTipPreset.Width} × {SelectedBrushTipPreset.Height} px";

    public Color Foreground
    {
        get => _foreground;
        set => SetProperty(ref _foreground, value);
    }

    public Color Background
    {
        get => _background;
        set => SetProperty(ref _background, value);
    }

    /// <summary>Pen width in pixels, 1..100.</summary>
    public double PenWidth
    {
        get => _penWidth;
        set
        {
            if (SetProperty(ref _penWidth, Math.Clamp(Math.Round(value), 1, 100)))
            {
                OnPropertyChanged(nameof(PenWidthText));
            }
        }
    }

    /// <summary>Brush diameter in pixels, 1..100.</summary>
    public double BrushSize
    {
        get => _brushSize;
        set
        {
            if (SetProperty(ref _brushSize, Math.Clamp(Math.Round(value), 1, 100)))
            {
                OnPropertyChanged(nameof(BrushSizeText));
            }
        }
    }

    /// <summary>Brush opacity in percent, 1..100.</summary>
    public double BrushOpacityPercent
    {
        get => _brushOpacityPercent;
        set
        {
            if (SetProperty(ref _brushOpacityPercent, Math.Clamp(Math.Round(value), 1, 100)))
            {
                OnPropertyChanged(nameof(BrushOpacityText));
            }
        }
    }

    public IReadOnlyList<SelectionMode> SelectionModes { get; } = Enum.GetValues<SelectionMode>();

    public SelectionMode SelectionMode
    {
        get => _selectionMode;
        set => SetProperty(ref _selectionMode, value);
    }

    /// <summary>Flood-fill colour tolerance in percent, 0..100 (0 matches only identical colours).</summary>
    public double FillTolerancePercent
    {
        get => _fillTolerancePercent;
        set
        {
            if (SetProperty(ref _fillTolerancePercent, Math.Clamp(Math.Round(value), 0, 100)))
            {
                OnPropertyChanged(nameof(FillToleranceText));
            }
        }
    }

    /// <summary>Magic-wand colour tolerance in percent, 0..100.</summary>
    public double WandTolerancePercent
    {
        get => _wandTolerancePercent;
        set
        {
            if (SetProperty(ref _wandTolerancePercent, Math.Clamp(Math.Round(value), 0, 100)))
            {
                OnPropertyChanged(nameof(WandToleranceText));
            }
        }
    }

    public string FillToleranceText => $"Tolerance: {FillTolerancePercent:0}%";

    public string WandToleranceText => $"Tolerance: {WandTolerancePercent:0}%";

    public string PenWidthText => $"Width: {PenWidth:0} px";

    public string BrushSizeText => $"Size: {BrushSize:0} px";

    public string BrushOpacityText => $"Opacity: {BrushOpacityPercent:0}%";

    public Rgba32 ForegroundRgba => ToRgba(Foreground);

    public Rgba32 BackgroundRgba => ToRgba(Background);

    public static Rgba32 ToRgba(Color c) => new(c.R, c.G, c.B, c.A);

    private void SwapColors() => (Foreground, Background) = (Background, Foreground);
}
