using Avalonia.Controls;
using Avalonia.Interactivity;
using PainT.App.ViewModels;

namespace PainT.App.Views;

public partial class LayerPanel : UserControl
{
    public LayerPanel() => InitializeComponent();

    private void OnOpacityCommit(object? sender, RoutedEventArgs e) =>
        (DataContext as DocumentViewModel)?.ActiveLayer?.CommitOpacity();
}
