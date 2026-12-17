using Avalonia.Controls;
using Avalonia.Interactivity;
using PainT.App.ViewModels;
using PainT.Core.Persistence;
using PainT.Core.Raster;

namespace PainT.App.Views;

public partial class ResizeImageDialog : Window
{
    public ResizeImageDialog()
        : this(NewDocumentOptions.DefaultWidth, NewDocumentOptions.DefaultHeight)
    {
    }

    public ResizeImageDialog(int width, int height)
    {
        InitializeComponent();
        WidthBox.Value = width;
        HeightBox.Value = height;
    }

    private void OnResize(object? sender, RoutedEventArgs e)
    {
        int width = (int)(WidthBox.Value ?? 0);
        int height = (int)(HeightBox.Value ?? 0);
        try
        {
            Limits.ValidateDimensions(width, height);
        }
        catch (LimitExceededException ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.IsVisible = true;
            return;
        }

        var interpolation = InterpolationBox.SelectedIndex switch
        {
            1 => ImageResamplingMode.Bilinear,
            2 => ImageResamplingMode.Bicubic,
            _ => ImageResamplingMode.NearestNeighbour,
        };
        Close(new ResizeImageOptions(width, height, interpolation));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}