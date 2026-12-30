using SlinkyFinance;

namespace SlinkyFinance.Tests;

/// <summary>
/// Isolamento da pasta de configuração: a variável de ambiente dedicada precisa
/// redirecionar a configuração sem tocar a pasta real do usuário.
/// </summary>
[Collection("ConfiguracaoAmbiente")]
public class PlatformPathsConfigTests
{
    [Fact]
    public void ConfigDirectory_UsaOverrideDeAmbiente()
    {
        string alvo = Path.Combine(Path.GetTempPath(), "slinky-configdir-" + Guid.NewGuid().ToString("N"));
        string? original = Environment.GetEnvironmentVariable("SLINKYFINANCE_CONFIG_DIR");
        try
        {
            Environment.SetEnvironmentVariable("SLINKYFINANCE_CONFIG_DIR", alvo);

            Assert.Equal(alvo, PlatformPaths.ConfigDirectory);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SLINKYFINANCE_CONFIG_DIR", original);
        }
    }
}
