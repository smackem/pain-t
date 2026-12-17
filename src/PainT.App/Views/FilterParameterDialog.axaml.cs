using Avalonia.Controls;
using Avalonia.Interactivity;
using PainT.App.ViewModels;

namespace PainT.App.Views;

public partial class FilterParameterDialog : Window
{
    private readonly FilterParameterOptions _options;

    public FilterParameterDialog()
        : this(new FilterParameterOptions("Filter Settings", "Amount", 10, 1, 100))
    {
    }

    public FilterParameterDialog(FilterParameterOptions options)
    {
        InitializeComponent();
        _options = options;
        Title = options.Title;
        ParameterLabel.Text = options.Label;
        ValueBox.Minimum = options.Minimum;
        ValueBox.Maximum = options.Maximum;
        ValueBox.Value = options.InitialValue;
    }

    private void OnApply(object? sender, RoutedEventArgs e)
    {
        int value = (int)(ValueBox.Value ?? 0);
        if (value < _options.Minimum || value > _options.Maximum)
        {
            ErrorText.Text = $"Enter a value between {_options.Minimum} and {_options.Maximum}.";
            ErrorText.IsVisible = true;
            return;
        }

        Close(value);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}