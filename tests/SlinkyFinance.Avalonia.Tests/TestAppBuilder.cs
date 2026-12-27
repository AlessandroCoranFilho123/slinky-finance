using Avalonia;
using Avalonia.Headless;

namespace SlinkyFinance.Avalonia.Tests;

/// <summary>Fábrica do aplicativo Avalonia em modo headless para os testes de UI.</summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<SlinkyFinance.Avalonia.App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = true });
}
