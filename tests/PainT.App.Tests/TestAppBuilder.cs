using Avalonia;
using Avalonia.Headless;
using PainT.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace PainT.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<PainT.App.App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
