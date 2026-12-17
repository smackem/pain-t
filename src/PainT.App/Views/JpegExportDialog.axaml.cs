using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using PainT.App.ViewModels;
using PainT.Core;

namespace PainT.App.Views;

public partial class JpegExportDialog : Window
{
    public JpegExportDialog()
        : this(Rgba32.White)
    {
    }

    public JpegExportDialog(Rgba32 suggestedBackground)
    {
        InitializeComponent();
        BackgroundPicker.Color = Color.FromRgb(suggestedBackground.R, suggestedBackground.G, suggestedBackground.B);
        QualitySlider.ValueChanged += (_, _) => UpdateLabel();
        UpdateLabel();
    }

    private void UpdateLabel() => QualityLabel.Text = $"Quality: {QualitySlider.Value:0}";

    private void OnExport(object? sender, RoutedEventArgs e)
    {
        var c = BackgroundPicker.Color;
        Close(new JpegExportOptions(new Rgba32(c.R, c.G, c.B, 255), (int)Math.Round(QualitySlider.Value)));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
