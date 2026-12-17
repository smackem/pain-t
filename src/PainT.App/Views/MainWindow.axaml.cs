using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PainT.App.Services;
using PainT.App.ViewModels;

namespace PainT.App.Views;

public partial class MainWindow : Window
{
    private bool _closeConfirmed;

    public MainWindow()
    {
        InitializeComponent();
        ViewModel = new MainViewModel(new DialogService(this), AppSettings.Load(), new AvaloniaClipboardService(this));
        DataContext = ViewModel;
        ViewModel.CreateDocument(new NewDocumentOptions(
            NewDocumentOptions.DefaultWidth,
            NewDocumentOptions.DefaultHeight,
            BackgroundKind.Transparent));

        Bind(NewMenuItem, ShortcutMap.New);
        Bind(OpenMenuItem, ShortcutMap.Open);
        Bind(SaveMenuItem, ShortcutMap.Save);
        Bind(SaveAsMenuItem, ShortcutMap.SaveAs);
        Bind(CutMenuItem, ShortcutMap.Cut);
        Bind(CopyMenuItem, ShortcutMap.Copy);
        Bind(PasteMenuItem, ShortcutMap.Paste);
        Bind(PasteLayerMenuItem, ShortcutMap.PasteAsNewLayer);
        Bind(SelectAllMenuItem, ShortcutMap.SelectAll);
        Bind(DeselectMenuItem, ShortcutMap.Deselect);
        Bind(DeleteMenuItem, ShortcutMap.Delete);
        Bind(FillForegroundMenuItem, ShortcutMap.FillForeground);
        Bind(FillBackgroundMenuItem, ShortcutMap.FillBackground);
        KeyBindings.Add(new KeyBinding { Gesture = ShortcutMap.SwapColors, Command = ViewModel.Settings.SwapColorsCommand });
        KeyBindings.Add(new KeyBinding { Gesture = ShortcutMap.DeleteAlternate, Command = ViewModel.DeleteCommand });
        Bind(UndoMenuItem, ShortcutMap.Undo);
        Bind(RedoMenuItem, ShortcutMap.Redo);
        KeyBindings.Add(new KeyBinding { Gesture = ShortcutMap.RedoAlternate, Command = ViewModel.RedoCommand });
        Bind(ZoomInMenuItem, ShortcutMap.ZoomIn);
        Bind(ZoomOutMenuItem, ShortcutMap.ZoomOut);
        Bind(ActualSizeMenuItem, ShortcutMap.ActualSize);
        Bind(FitMenuItem, ShortcutMap.FitToWindow);

        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnPreviewKeyUp, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => CanvasHost.PanModifierHeld = false;
        Closing += OnClosing;
    }

    public MainViewModel ViewModel { get; }

    private void Bind(MenuItem item, KeyGesture gesture)
    {
        item.HotKey = gesture;
        item.InputGesture = gesture;
        if (item.Command is { } command)
        {
            KeyBindings.Add(new KeyBinding { Gesture = gesture, Command = command });
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        var focused = FocusManager?.GetFocusedElement();
        if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.None && focused is not TextBox)
        {
            CanvasHost.PanModifierHeld = true;
            e.Handled = true;
            return;
        }

        bool toolKey = e.Key is Key.Enter or Key.Escape or Key.Left or Key.Right or Key.Up or Key.Down;
        bool inputHasFocus = focused is TextBox or Slider or ListBox or ListBoxItem or ComboBox or ComboBoxItem or MenuItem;
        if (toolKey && !inputHasFocus && ViewModel.HandleKey(e.Key, e.KeyModifiers))
        {
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers == KeyModifiers.None && !inputHasFocus && ViewModel.TrySelectToolByKey(e.Key))
        {
            e.Handled = true;
        }
    }

    private void OnPreviewKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && CanvasHost.PanModifierHeld)
        {
            CanvasHost.PanModifierHeld = false;
            e.Handled = true;
        }
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed || ViewModel.Document is not { IsDirty: true })
        {
            return;
        }

        e.Cancel = true;
        if (await ViewModel.ConfirmDiscardAsync())
        {
            _closeConfirmed = true;
            Close();
        }
    }

    private void OnExit(object? sender, RoutedEventArgs e) => Close();
}
