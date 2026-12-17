using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PainT.App.Services;
using PainT.App.Views;

namespace PainT.App;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                // Keep the editor alive after an unexpected error: log it and tell the user.
                e.Handled = true;
                string? log = CrashLog.Write(e.Exception);
                string where = log == null ? string.Empty : $"\n\nDetails were written to {log}.";
                if (desktop.MainWindow is { } owner)
                {
                    _ = MessageDialog.ShowAsync(
                        owner,
                        "Unexpected error",
                        $"Something went wrong: {e.Exception.Message}\n\nSave your work (File > Save As) and restart if the problem continues.{where}",
                        ["OK"],
                        0,
                        0);
                }
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                {
                    CrashLog.Write(ex);
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
