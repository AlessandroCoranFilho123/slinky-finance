using System.Diagnostics;
using SlinkyFinance.Services;

namespace SlinkyFinance.Tests;

/// <summary>
/// Integridade da atualização automática (SF-041/054 e SF-048): o app não pode
/// fechar se o instalador falhar no arranque; a espera precisa distinguir
/// instalador concluído, em execução e com falha; e a checagem diária/staging
/// não pode deixar lixo acumulado.
/// </summary>
public class AtualizacaoTests : IDisposable
{
    private readonly string _dirTemp = Path.Combine(Path.GetTempPath(), "slinky-atualizacao-test-" + Guid.NewGuid().ToString("N"));

    public AtualizacaoTests()
    {
        Directory.CreateDirectory(_dirTemp);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dirTemp, recursive: true); } catch (IOException) { }
    }

    private static Process IniciarShell(string comando)
    {
        var inicio = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", $"/c {comando}") { UseShellExecute = false }
            : new ProcessStartInfo("/bin/sh", $"-c \"{comando}\"") { UseShellExecute = false };
        return Process.Start(inicio)!;
    }

    private static Process IniciarEsperaLonga() => OperatingSystem.IsWindows()
        ? IniciarShell("ping -n 30 127.0.0.1 >NUL")
        : IniciarShell("sleep 30");

    [Fact]
    public async Task AguardarPartida_InstaladorFalhaImediatamente_RetornaFalha()
    {
        using var processo = IniciarShell("exit 3");

        var resultado = await AtualizacaoService.AguardarPartidaInstaladorAsync(
            processo, TimeSpan.FromSeconds(20));

        Assert.Equal(AtualizacaoService.ResultadoPartidaInstalador.Falha, resultado.Resultado);
        Assert.Equal(3, resultado.CodigoSaida);
    }

    [Fact]
    public async Task AguardarPartida_InstaladorConcluiRapido_RetornaConcluido()
    {
        using var processo = IniciarShell("exit 0");

        var resultado = await AtualizacaoService.AguardarPartidaInstaladorAsync(
            processo, TimeSpan.FromSeconds(20));

        Assert.Equal(AtualizacaoService.ResultadoPartidaInstalador.Concluido, resultado.Resultado);
        Assert.Equal(0, resultado.CodigoSaida);
    }

    [Fact]
    public async Task AguardarPartida_InstaladorDemorado_RetornaEmExecucao()
    {
        // ping de ~30s: continua vivo muito além da janela de espera de 1s
        using var processo = IniciarEsperaLonga();

        var resultado = await AtualizacaoService.AguardarPartidaInstaladorAsync(
            processo, TimeSpan.FromSeconds(1));

        Assert.Equal(AtualizacaoService.ResultadoPartidaInstalador.EmExecucao, resultado.Resultado);
        Assert.Null(resultado.CodigoSaida);

        processo.Kill(entireProcessTree: true);
    }

    [Fact]
    public async Task AguardarPartida_Cancelado_LancaOperacaoCancelada()
    {
        using var processo = IniciarEsperaLonga();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AtualizacaoService.AguardarPartidaInstaladorAsync(processo, TimeSpan.FromMinutes(5), cts.Token));

        processo.Kill(entireProcessTree: true);
    }

    [Fact]
    public void LimparInstaladoresAntigos_RemoveApenasSetups()
    {
        string antigo = Path.Combine(_dirTemp, "SlinkyFinance-Setup-3.0.0.exe");
        string recente = Path.Combine(_dirTemp, "SlinkyFinance-Setup-3.6.0.exe");
        string outro = Path.Combine(_dirTemp, "notas.txt");
        File.WriteAllText(antigo, "velho");
        File.WriteAllText(recente, "novo");
        File.WriteAllText(outro, "manter");

        AtualizacaoService.LimparInstaladoresAntigos(_dirTemp);

        Assert.False(File.Exists(antigo));
        Assert.False(File.Exists(recente));
        Assert.True(File.Exists(outro));
    }

    [Fact]
    public void LimparInstaladoresAntigos_PastaInexistente_NaoLanca()
    {
        AtualizacaoService.LimparInstaladoresAntigos(Path.Combine(_dirTemp, "inexistente"));
    }

    [Fact]
    public void VerificarIntegridade_ConfereHashSha256()
    {
        string arquivo = Path.Combine(_dirTemp, "setup.exe");
        File.WriteAllText(arquivo, "conteudo de teste");

        string hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(arquivo))).ToLowerInvariant();

        Assert.True(AtualizacaoService.VerificarIntegridade(arquivo, hash));
        Assert.True(AtualizacaoService.VerificarIntegridade(arquivo, hash.ToUpperInvariant()));
        Assert.False(AtualizacaoService.VerificarIntegridade(arquivo, new string('0', 64)));
    }

    [Fact]
    public void ExtrairHashSetup_EncontraHashNasNotas()
    {
        const string notas = """
            ## Instalação
            `SlinkyFinance-Setup-3.6.0.exe`: `a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2`
            """;

        Assert.Equal("a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2",
            AtualizacaoService.ExtrairHashSetup(notas));
        Assert.Null(AtualizacaoService.ExtrairHashSetup("sem hash aqui"));
        Assert.Null(AtualizacaoService.ExtrairHashSetup(null));
    }

    [Fact]
    public void EhMaisNova_ComparaVersoesCorretamente()
    {
        var atual = new Version(3, 6, 0);
        Assert.True(AtualizacaoService.EhMaisNova("v3.7.0", atual));
        Assert.True(AtualizacaoService.EhMaisNova("3.6.1", atual));
        Assert.False(AtualizacaoService.EhMaisNova("v3.6.0", atual));
        Assert.False(AtualizacaoService.EhMaisNova("v3.5.9", atual));
        Assert.False(AtualizacaoService.EhMaisNova("lixo", atual));
    }

    [Fact]
    public void VersaoAtual_VemDoExecutavel_NaoDaBibliotecaCore()
    {
        var entrada = System.Reflection.Assembly.GetEntryAssembly();
        Assert.NotNull(entrada);
        Assert.Equal(entrada!.GetName().Version, AtualizacaoService.VersaoAtual);
        Assert.NotEqual(typeof(AtualizacaoService).Assembly.GetName().Version, AtualizacaoService.VersaoAtual);
    }

    [Fact]
    public void VerificacaoDiaria_ControleEmDisco_RespeitaMarcacao()
    {
        string controle = Path.Combine(_dirTemp, "atualizacao.json");

        Assert.True(AtualizacaoService.DeveVerificarHoje(controle)); // não existe → deve checar

        AtualizacaoService.MarcarVerificadoHoje(controle);

        Assert.False(AtualizacaoService.DeveVerificarHoje(controle)); // marcado hoje → não recheca

        // simula controle de ontem
        File.WriteAllText(controle, """{"ultimaVerificacao":"2000-01-01"}""");
        Assert.True(AtualizacaoService.DeveVerificarHoje(controle));
    }
}
