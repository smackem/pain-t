using Avalonia.Input;

namespace PainT.App.Services;

/// <summary>Keyboard shortcuts: Command on macOS, Control on Windows and Linux.</summary>
public static class ShortcutMap
{
    public static KeyModifiers Primary =>
        OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyGesture Gesture(Key key, KeyModifiers extra = KeyModifiers.None) => new(key, Primary | extra);

    public static KeyGesture New => Gesture(Key.N);

    public static KeyGesture Open => Gesture(Key.O);

    public static KeyGesture Save => Gesture(Key.S);

    public static KeyGesture SaveAs => Gesture(Key.S, KeyModifiers.Shift);

    public static KeyGesture Undo => Gesture(Key.Z);

    public static KeyGesture Redo => Gesture(Key.Y);

    public static KeyGesture RedoAlternate => Gesture(Key.Z, KeyModifiers.Shift);

    public static KeyGesture SelectAll => Gesture(Key.A);

    public static KeyGesture Deselect => Gesture(Key.D);

    public static KeyGesture Delete => new(Key.Delete);

    public static KeyGesture DeleteAlternate => new(Key.Back);

    public static KeyGesture FillForeground => new(Key.OemComma);

    public static KeyGesture FillBackground => new(Key.OemPeriod);

    public static KeyGesture SwapColors => new(Key.Oem2);

    public static KeyGesture Cut => Gesture(Key.X);

    public static KeyGesture Copy => Gesture(Key.C);

    public static KeyGesture Paste => Gesture(Key.V);

    public static KeyGesture PasteAsNewLayer => Gesture(Key.V, KeyModifiers.Shift);

    public static KeyGesture ZoomIn => Gesture(Key.OemPlus);

    public static KeyGesture ZoomOut => Gesture(Key.OemMinus);

    public static KeyGesture ActualSize => Gesture(Key.D1);

    public static KeyGesture FitToWindow => Gesture(Key.D0);
}
