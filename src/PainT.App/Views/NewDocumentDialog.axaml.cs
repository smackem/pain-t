using Avalonia.Controls;
using Avalonia.Interactivity;
using PainT.App.ViewModels;
using PainT.Core.Persistence;

namespace PainT.App.Views;

public partial class NewDocumentDialog : Window
{
    public NewDocumentDialog()
        : this(NewDocumentOptions.DefaultWidth, NewDocumentOptions.DefaultHeight)
    {
    }

    public NewDocumentDialog(int width, int height)
    {
        InitializeComponent();
        WidthBox.Value = width;
        HeightBox.Value = height;
    }

    private void OnOk(object? sender, RoutedEventArgs e)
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

        var background = (BackgroundKind)Math.Max(0, BackgroundBox.SelectedIndex);
        Close(new NewDocumentOptions(width, height, background));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
