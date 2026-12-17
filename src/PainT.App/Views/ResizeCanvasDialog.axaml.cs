using Avalonia.Controls;
using Avalonia.Interactivity;
using PainT.App.ViewModels;
using PainT.Core.Persistence;

namespace PainT.App.Views;

public partial class ResizeCanvasDialog : Window
{
    public ResizeCanvasDialog()
        : this(NewDocumentOptions.DefaultWidth, NewDocumentOptions.DefaultHeight)
    {
    }

    public ResizeCanvasDialog(int width, int height)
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

        Close(new ResizeCanvasOptions(width, height));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}