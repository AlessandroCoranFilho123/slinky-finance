using Avalonia.Headless;
using Xunit;

namespace SlinkyFinance.Avalonia.Tests;

/// <summary>Sessão headless única por assembly: evita corrida entre threads de UI
/// virtuais e garante descarte limpo do dispatcher ao fim da suíte.</summary>
public sealed class AvaloniaHeadlessFixture : IDisposable
{
    public HeadlessUnitTestSession Sessao { get; } =
        HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder), AvaloniaTestIsolationLevel.PerTest);

    public void Dispose() => Sessao.Dispose();
}

[CollectionDefinition("AvaloniaHeadless")]
public sealed class AvaloniaHeadlessCollection : ICollectionFixture<AvaloniaHeadlessFixture>
{
}
