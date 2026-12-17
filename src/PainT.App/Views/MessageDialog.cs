using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace PainT.App.Views;

/// <summary>A small modal message box with custom buttons.</summary>
public sealed class MessageDialog : Window
{
    private MessageDialog(string title, string message, IReadOnlyList<string> buttons, int defaultIndex, int cancelIndex)
    {
        Title = title;
        CanResize = false;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        MaxWidth = 480;
        MinWidth = 320;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var buttonRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };
        for (int i = 0; i < buttons.Count; i++)
        {
            int index = i;
            var button = new Button
            {
                Content = buttons[i],
                MinWidth = 80,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsDefault = i == defaultIndex,
                IsCancel = i == cancelIndex,
            };
            button.Click += (_, _) => Close(index);
            buttonRow.Children.Add(button);
        }

        Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 20,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                buttonRow,
            },
        };
    }

    public static async Task<int> ShowAsync(
        Window owner, string title, string message, IReadOnlyList<string> buttons, int defaultIndex, int cancelIndex)
    {
        var dialog = new MessageDialog(title, message, buttons, defaultIndex, cancelIndex);
        int? result = await dialog.ShowDialog<int?>(owner);
        return result ?? cancelIndex;
    }
}
