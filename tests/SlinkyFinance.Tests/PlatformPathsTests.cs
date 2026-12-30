namespace SlinkyFinance.Tests;

public sealed class PlatformPathsTests
{
    [Fact]
    public void Windows_UsaApplicationDataEIdentidadeDoProduto()
    {
        string resultado = SlinkyFinance.PlatformPaths.ResolveDirectory(
            isWindows: true,
            applicationData: @"C:\Users\alessandro\AppData\Roaming",
            xdgHome: null,
            userProfile: @"C:\Users\alessandro",
            unixFallback: ".local/share");

        Assert.Equal(
            Path.Combine(@"C:\Users\alessandro\AppData\Roaming", "SlinkyFinance"),
            resultado);
    }

    [Fact]
    public void Windows_SemApplicationData_UsaPerfilAppDataRoaming()
    {
        string resultado = SlinkyFinance.PlatformPaths.ResolveDirectory(
            isWindows: true,
            applicationData: null,
            xdgHome: null,
            userProfile: @"C:\Users\alessandro",
            unixFallback: ".local/share");

        Assert.Equal(
            Path.Combine(@"C:\Users\alessandro", "AppData", "Roaming", "SlinkyFinance"),
            resultado);
    }

    [Fact]
    public void Linux_RespeitaXdgDataHome()
    {
        string resultado = SlinkyFinance.PlatformPaths.ResolveDirectory(
            isWindows: false,
            applicationData: null,
            xdgHome: "/mnt/config/data",
            userProfile: "/home/alessandro",
            unixFallback: ".local/share");

        Assert.Equal(Path.Combine("/mnt/config/data", "SlinkyFinance"), resultado);
    }

    [Fact]
    public void Linux_SemXdgUsaFallbackNoPerfil()
    {
        string resultado = SlinkyFinance.PlatformPaths.ResolveDirectory(
            isWindows: false,
            applicationData: null,
            xdgHome: null,
            userProfile: "/home/alessandro",
            unixFallback: ".config");

        Assert.Equal(Path.Combine("/home/alessandro", ".config", "SlinkyFinance"), resultado);
    }

    [Fact]
    public void Linux_IgnoraXdgRelativo()
    {
        string resultado = SlinkyFinance.PlatformPaths.ResolveDirectory(
            isWindows: false,
            applicationData: null,
            xdgHome: "config",
            userProfile: "/home/alessandro",
            unixFallback: ".config");

        Assert.Equal(Path.Combine("/home/alessandro", ".config", "SlinkyFinance"), resultado);
    }

    [Fact]
    public void Override_Definido_UsaDiretorioDaVariavel()
    {
        string nome = "SLINKY_TEST_OVERRIDE_" + Guid.NewGuid().ToString("N");
        string alvo = Path.Combine(Path.GetTempPath(), "slinky-override-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable(nome, alvo);
        try
        {
            Assert.Equal(alvo, SlinkyFinance.PlatformPaths.ResolveOverride(nome, () => "padrao"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(nome, null);
        }
    }

    [Fact]
    public void Override_AusenteOuVazio_UsaPadrao()
    {
        string nome = "SLINKY_TEST_OVERRIDE_" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.Equal("padrao", SlinkyFinance.PlatformPaths.ResolveOverride(nome, () => "padrao"));

            Environment.SetEnvironmentVariable(nome, "   ");
            Assert.Equal("padrao", SlinkyFinance.PlatformPaths.ResolveOverride(nome, () => "padrao"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(nome, null);
        }
    }
}
