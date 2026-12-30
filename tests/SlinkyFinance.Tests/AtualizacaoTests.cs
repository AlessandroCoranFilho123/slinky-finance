using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using SlinkyFinance.Data;
using SlinkyFinance.Services;

namespace SlinkyFinance.Tests;

/// <summary>
/// Integridade da atualização automática (SF-041/054 e SF-048): o app não pode
/// fechar se o instalador falhar no arranque; a espera precisa distinguir
/// instalador concluído, em execução e com falha; e a checagem diária/staging
/// não pode deixar lixo acumulado.
/// </summary>
[Collection("ConfiguracaoAmbiente")]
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
    public async Task AguardarPartida_JanelaZeroProcessoJaEncerradoComSucesso_RetornaConcluido()
    {
        using var processo = IniciarShell("exit 0");
        processo.WaitForExit();

        var resultado = await AtualizacaoService.AguardarPartidaInstaladorAsync(processo, TimeSpan.Zero);

        Assert.Equal(AtualizacaoService.ResultadoPartidaInstalador.Concluido, resultado.Resultado);
        Assert.Equal(0, resultado.CodigoSaida);
    }

    [Fact]
    public async Task AguardarPartida_JanelaZeroProcessoJaEncerradoComErro_RetornaFalha()
    {
        using var processo = IniciarShell("exit 7");
        processo.WaitForExit();

        var resultado = await AtualizacaoService.AguardarPartidaInstaladorAsync(processo, TimeSpan.Zero);

        Assert.Equal(AtualizacaoService.ResultadoPartidaInstalador.Falha, resultado.Resultado);
        Assert.Equal(7, resultado.CodigoSaida);
    }

    [Fact]
    public async Task AguardarPartida_JanelaZeroProcessoVivo_RetornaEmExecucao()
    {
        using var processo = IniciarEsperaLonga();

        var resultado = await AtualizacaoService.AguardarPartidaInstaladorAsync(processo, TimeSpan.Zero);

        Assert.Equal(AtualizacaoService.ResultadoPartidaInstalador.EmExecucao, resultado.Resultado);
        Assert.Null(resultado.CodigoSaida);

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
    public void LimparInstaladoresAntigos_PastaInexistente_NaoLancaNemCriaPasta()
    {
        string inexistente = Path.Combine(_dirTemp, "inexistente");

        AtualizacaoService.LimparInstaladoresAntigos(inexistente);

        Assert.False(Directory.Exists(inexistente));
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

    [Fact]
    public void VerificacaoDiaria_ControleComJsonInvalido_RetornaTrue()
    {
        string controle = Path.Combine(_dirTemp, "controle-invalido.json");
        File.WriteAllText(controle, "{ isso nao e json");

        Assert.True(AtualizacaoService.DeveVerificarHoje(controle));
    }

    [Fact]
    public void VerificacaoDiaria_ControleSemCampoUltimaVerificacao_RetornaTrue()
    {
        string controle = Path.Combine(_dirTemp, "controle-sem-campo.json");
        File.WriteAllText(controle, "{}");

        Assert.True(AtualizacaoService.DeveVerificarHoje(controle));
    }

    // ── Verificação via HTTP (núcleo testável com handler fake) ──────────────

    private static HttpClient ClienteJson(HttpStatusCode status, string corpo,
        Action<HttpRequestMessage>? aoReceber = null)
    {
        return new HttpClient(new StubHandler(req =>
        {
            aoReceber?.Invoke(req);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(corpo, Encoding.UTF8, "application/json")
            };
        }));
    }

    [Fact]
    public async Task VerificarNovaVersao_ComSetupEHash_ExtraiTodosOsCampos()
    {
        const string hash = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2";
        const string json = $$"""
            {
              "tag_name": "v9.9.9",
              "html_url": "https://github.com/exemplo/releases/v9.9.9",
              "body": "`SlinkyFinance-Setup-9.9.9.exe`: `{{hash}}`",
              "assets": [
                { "name": "notas.txt", "browser_download_url": "https://exemplo/notas.txt" },
                { "name": "SlinkyFinance-Setup-9.9.9.exe", "browser_download_url": "https://exemplo/setup.exe" }
              ]
            }
            """;
        Uri? requisitada = null;
        string? metodo = null;
        using var http = ClienteJson(HttpStatusCode.OK, json, req =>
        {
            requisitada = req.RequestUri;
            metodo = req.Method.Method;
        });

        var info = await AtualizacaoService.VerificarNovaVersaoAsync(
            http, "https://api.exemplo/releases/latest", new Version(3, 6, 0));

        Assert.NotNull(info);
        Assert.Equal("9.9.9", info!.VersaoNova);
        Assert.Equal("https://github.com/exemplo/releases/v9.9.9", info.UrlDownload);
        Assert.Equal("https://exemplo/setup.exe", info.UrlInstalador);
        Assert.Equal(hash, info.HashInstalador);
        Assert.Equal(new Uri("https://api.exemplo/releases/latest"), requisitada);
        Assert.Equal("GET", metodo);
    }

    [Fact]
    public async Task VerificarNovaVersao_SemAssetSetup_RetornaSemInstalador()
    {
        const string json = """
            {
              "tag_name": "v9.9.9",
              "html_url": "https://exemplo/release",
              "assets": [ { "name": "SlinkyFinance-Portable.zip", "browser_download_url": "https://exemplo/portable.zip" } ]
            }
            """;
        using var http = ClienteJson(HttpStatusCode.OK, json);

        var info = await AtualizacaoService.VerificarNovaVersaoAsync(
            http, "https://api.exemplo/latest", new Version(3, 6, 0));

        Assert.NotNull(info);
        Assert.Equal("9.9.9", info!.VersaoNova);
        Assert.Null(info.UrlInstalador);
        Assert.Null(info.HashInstalador);
        Assert.False(AtualizacaoFluxo.PodeInstalar(info));
    }

    [Fact]
    public async Task VerificarNovaVersao_SemHtmlUrl_UsaUrlConsultaComoPagina()
    {
        using var http = ClienteJson(HttpStatusCode.OK, """{"tag_name":"v9.9.9"}""");

        var info = await AtualizacaoService.VerificarNovaVersaoAsync(
            http, "https://api.exemplo/latest", new Version(3, 6, 0));

        Assert.NotNull(info);
        Assert.Equal("9.9.9", info!.VersaoNova);
        Assert.Equal("https://api.exemplo/latest", info.UrlDownload);
        Assert.Null(info.UrlInstalador);
    }

    [Theory]
    [InlineData("v3.6.0")]
    [InlineData("v3.5.9")]
    public async Task VerificarNovaVersao_NaoMaisNova_RetornaNull(string tag)
    {
        using var http = ClienteJson(HttpStatusCode.OK, $$"""{"tag_name":"{{tag}}"}""");

        var info = await AtualizacaoService.VerificarNovaVersaoAsync(
            http, "https://api.exemplo/latest", new Version(3, 6, 0));

        Assert.Null(info);
    }

    [Fact]
    public async Task VerificarNovaVersao_HttpErroJsonInvalidoOuSemTag_RetornaNull()
    {
        using var httpErro = ClienteJson(HttpStatusCode.InternalServerError, """{"tag_name":"v9.9.9"}""");
        using var httpJsonInvalido = ClienteJson(HttpStatusCode.OK, "{ isso não é json");
        using var httpSemTag = ClienteJson(HttpStatusCode.OK, """{"assets":[]}""");

        Assert.Null(await AtualizacaoService.VerificarNovaVersaoAsync(
            httpErro, "https://api.exemplo/latest", new Version(3, 6, 0)));
        Assert.Null(await AtualizacaoService.VerificarNovaVersaoAsync(
            httpJsonInvalido, "https://api.exemplo/latest", new Version(3, 6, 0)));
        Assert.Null(await AtualizacaoService.VerificarNovaVersaoAsync(
            httpSemTag, "https://api.exemplo/latest", new Version(3, 6, 0)));
    }

    // ── Download do instalador ───────────────────────────────────────────────

    private static HttpClient ClienteDownload(byte[] conteudo, HttpStatusCode status = HttpStatusCode.OK,
        Action<HttpRequestMessage>? aoReceber = null)
    {
        return new HttpClient(new StubHandler(req =>
        {
            aoReceber?.Invoke(req);
            return new HttpResponseMessage(status)
            {
                Content = new ByteArrayContent(conteudo)
            };
        }));
    }

    [Fact]
    public async Task BaixarInstalador_SalvaConteudoELimpaSetupsAntigos()
    {
        string pasta = Path.Combine(_dirTemp, "staging");
        Directory.CreateDirectory(pasta);
        string antigo = Path.Combine(pasta, "SlinkyFinance-Setup-3.0.0.exe");
        string notas = Path.Combine(pasta, "notas.txt");
        File.WriteAllText(antigo, "velho");
        File.WriteAllText(notas, "manter");
        byte[] conteudo = [0x4D, 0x5A, 0x90, 0x00, 0xFF];
        Uri? requisitada = null;
        using var http = ClienteDownload(conteudo, aoReceber: req => requisitada = req.RequestUri);

        string destino = await AtualizacaoService.BaixarInstaladorAsync(
            http, pasta, "https://exemplo/SlinkyFinance-Setup-3.9.0.exe", "3.9.0");

        Assert.Equal(Path.Combine(pasta, "SlinkyFinance-Setup-3.9.0.exe"), destino);
        Assert.Equal(conteudo, File.ReadAllBytes(destino));
        Assert.False(File.Exists(antigo));
        Assert.True(File.Exists(notas));
        Assert.Equal(new Uri("https://exemplo/SlinkyFinance-Setup-3.9.0.exe"), requisitada);
    }

    [Fact]
    public async Task BaixarInstalador_HttpNaoSucesso_LancaENaoCriaDestino()
    {
        string pasta = Path.Combine(_dirTemp, "staging-erro");
        using var http = ClienteDownload([], HttpStatusCode.NotFound);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            AtualizacaoService.BaixarInstaladorAsync(
                http, pasta, "https://exemplo/setup.exe", "3.9.0"));

        Assert.False(File.Exists(Path.Combine(pasta, "SlinkyFinance-Setup-3.9.0.exe")));
    }

    [Fact]
    public async Task BaixarInstalador_PastaInexistente_CriaEPopula()
    {
        string pasta = Path.Combine(_dirTemp, "staging-novo", "aninhado");
        byte[] conteudo = [0x4D, 0x5A];
        using var http = ClienteDownload(conteudo);

        string destino = await AtualizacaoService.BaixarInstaladorAsync(
            http, pasta, "https://exemplo/SlinkyFinance-Setup-3.9.0.exe", "3.9.0");

        Assert.Equal(Path.Combine(pasta, "SlinkyFinance-Setup-3.9.0.exe"), destino);
        Assert.Equal(conteudo, File.ReadAllBytes(destino));
    }

    [Fact]
    public void MarcarVerificadoHoje_PastaInexistente_CriaControle()
    {
        string controle = Path.Combine(_dirTemp, "sub", "pasta", "atualizacao.json");

        AtualizacaoService.MarcarVerificadoHoje(controle);

        Assert.True(File.Exists(controle));
        Assert.False(AtualizacaoService.DeveVerificarHoje(controle));
    }

    [Fact]
    public async Task BaixarInstalador_Cancelado_LancaOperacaoCanceladaSemCriarDestino()
    {
        string pasta = Path.Combine(_dirTemp, "staging-cancelado");
        using var http = ClienteDownload([1, 2, 3]);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AtualizacaoService.BaixarInstaladorAsync(
                http, pasta, "https://exemplo/setup.exe", "3.9.0", cts.Token));

        Assert.False(File.Exists(Path.Combine(pasta, "SlinkyFinance-Setup-3.9.0.exe")));
    }

    [Fact]
    public void CaminhoControle_Padrao_FicaNaPastaDeConfiguracao()
    {
        Assert.Equal(
            Path.Combine(Database.PastaConfig, "atualizacao.json"),
            AtualizacaoService.CaminhoControle);
    }

    [Fact]
    public void MarcarVerificadoHoje_CaminhoComPaiArquivo_NaoLanca()
    {
        string arquivo = Path.Combine(_dirTemp, "pai-que-e-arquivo");
        File.WriteAllText(arquivo, "nao e pasta");
        string controle = Path.Combine(arquivo, "atualizacao.json");

        Assert.Null(Record.Exception(() => AtualizacaoService.MarcarVerificadoHoje(controle)));
    }

    [Fact]
    public void PastaAtualizacao_FicaEmTempComNomeFixo()
    {
        Assert.Equal(
            Path.Combine(Path.GetTempPath(), "SlinkyFinance-Update"),
            AtualizacaoService.PastaAtualizacao);
    }

    [Fact]
    public void IniciarInstalador_ArquivoInexistente_RetornaNull()
    {
        string caminho = Path.Combine(_dirTemp, "Setup-Inexistente.exe");

        Assert.Null(AtualizacaoService.IniciarInstalador(caminho));
    }

    [Fact]
    public async Task VerificarNovaVersao_MultiplosSetups_UsaPrimeiroAsset()
    {
        const string json = """
            {
              "tag_name": "v9.9.9",
              "html_url": "https://exemplo/release",
              "assets": [
                { "name": "SlinkyFinance-Setup-9.9.9.exe", "browser_download_url": "https://exemplo/primeiro.exe" },
                { "name": "SlinkyFinance-Setup-9.9.9-extra.exe", "browser_download_url": "https://exemplo/segundo.exe" }
              ]
            }
            """;
        using var http = ClienteJson(HttpStatusCode.OK, json);

        var info = await AtualizacaoService.VerificarNovaVersaoAsync(
            http, "https://api.exemplo/latest", new Version(3, 6, 0));

        Assert.NotNull(info);
        Assert.Equal("https://exemplo/primeiro.exe", info!.UrlInstalador);
    }

    [Fact]
    public async Task AguardarPartida_ProcessoJaEncerradoComTokenCancelado_LancaCancelamento()
    {
        using var processo = IniciarShell("exit 0");
        while (!processo.HasExited)
        {
            await Task.Delay(10);
        }

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AtualizacaoService.AguardarPartidaInstaladorAsync(processo, TimeSpan.FromSeconds(20), cts.Token));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(responder(request));
        }
    }
}
