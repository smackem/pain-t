using System.Windows.Input;
using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PainT.App.Tools;

namespace PainT.App.ViewModels;

public enum ToolKind
{
    Pen,
    Brush,
    Gradient,
    Fill,
    RectSelect,
    MagicWand,
    MoveSelection,
    Transform,
}

public sealed class ToolViewModel : ObservableObject
{
    private bool _isActive;

    public ToolViewModel(ToolKind kind, string name, string label, string glyph, Key shortcut, ITool? implementation, Action<ToolViewModel> select)
    {
        Kind = kind;
        Name = name;
        Label = label;
        Glyph = glyph;
        Shortcut = shortcut;
        Implementation = implementation;
        SelectCommand = new RelayCommand(
            () =>
            {
                if (IsAvailable)
                {
                    select(this);
                }
            },
            () => IsAvailable);
    }

    public ToolKind Kind { get; }

    public ITool? Implementation { get; }

    public string Name { get; }

    public string Label { get; }

    public string Glyph { get; }

    public Key Shortcut { get; }

    public string Tooltip => $"{Name} ({Shortcut})";

    public ICommand SelectCommand { get; }

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }

    public bool IsAvailable => Implementation != null;
}
