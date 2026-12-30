using System.Diagnostics;
using SlinkyFinance.Services;

namespace SlinkyFinance.Tests;

/// <summary>
/// Contrato da orquestração da atualização automática (SF-041/047/054/055):
/// só instala com URL + hash; confere integridade antes de confirmar/executar;
/// baixa cancelado/falho, hash inválido, recusa, falha ao iniciar e falha na
/// partida nunca tratam a instalação como concluída.
/// </summary>
public class AtualizacaoFluxoTests
{
    private const string HashValido = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0c1d2e3f4a5b6c7d8e9f0a1b2";

    private static InformacaoAtualizacao Info(
        string? urlInstalador = "https://exemplo/SlinkyFinance-Setup-9.0.0.exe",
        string? hash = HashValido) =>
        new("9.0.0", "https://exemplo/release", urlInstalador, hash);

    [Theory]
    [InlineData("https://exemplo/setup.exe", HashValido, true)]
    [InlineData("https://exemplo/setup.exe", null, false)]
    [InlineData(null, HashValido, false)]
    [InlineData("", HashValido, false)]
    public void PodeInstalar_ExigeUrlEHashPublicado(string? url, string? hash, bool esperado)
    {
        Assert.Equal(esperado, AtualizacaoFluxo.PodeInstalar(Info(url, hash)));
    }

    [Fact]
    public async Task Executar_SemInstaladorOuHash_RetornaAbrirPaginaSemExecutarEtapas()
    {
        foreach (var info in new[] { Info(urlInstalador: null), Info(hash: null) })
        {
            bool baixou = false, verificou = false, confirmou = false, iniciou = false;

            var resultado = await AtualizacaoFluxo.ExecutarAsync(
                info,
                _ => { baixou = true; return Task.FromResult("setup.exe"); },
                _ => { confirmou = true; return true; },
                (_, _) => { verificou = true; return true; },
                _ => { iniciou = true; return Process.GetCurrentProcess(); },
                _ => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                    AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)));

            Assert.Equal(StatusFluxoAtualizacao.AbrirPagina, resultado.Status);
            Assert.False(baixou);
            Assert.False(verificou);
            Assert.False(confirmou);
            Assert.False(iniciou);
        }
    }

    [Fact]
    public async Task Executar_DownloadCancelado_RetornaCanceladoSemVerificarNemInstalar()
    {
        bool verificou = false, confirmou = false, iniciou = false;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            ct => { ct.ThrowIfCancellationRequested(); return Task.FromResult("nunca"); },
            _ => { confirmou = true; return true; },
            (_, _) => { verificou = true; return true; },
            _ => { iniciou = true; return Process.GetCurrentProcess(); },
            _ => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)),
            cts.Token);

        Assert.Equal(StatusFluxoAtualizacao.DownloadCancelado, resultado.Status);
        Assert.Null(resultado.MensagemErro);
        Assert.False(verificou);
        Assert.False(confirmou);
        Assert.False(iniciou);
    }

    [Fact]
    public async Task Executar_DownloadFalha_RetornaMensagemSemVerificarNemInstalar()
    {
        bool verificou = false, confirmou = false, iniciou = false;

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            _ => throw new IOException("disco cheio"),
            _ => { confirmou = true; return true; },
            (_, _) => { verificou = true; return true; },
            _ => { iniciou = true; return Process.GetCurrentProcess(); },
            _ => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)));

        Assert.Equal(StatusFluxoAtualizacao.DownloadFalhou, resultado.Status);
        Assert.Equal("disco cheio", resultado.MensagemErro);
        Assert.False(verificou);
        Assert.False(confirmou);
        Assert.False(iniciou);
    }

    [Fact]
    public async Task Executar_HashInvalido_NaoConfirmaNemInstala()
    {
        bool confirmou = false, iniciou = false;
        string? caminhoVerificado = null;
        string? hashRecebido = null;

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            _ => Task.FromResult(@"C:\temp\setup.exe"),
            _ => { confirmou = true; return true; },
            (caminho, hash) => { caminhoVerificado = caminho; hashRecebido = hash; return false; },
            _ => { iniciou = true; return Process.GetCurrentProcess(); },
            _ => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)));

        Assert.Equal(StatusFluxoAtualizacao.HashInvalido, resultado.Status);
        Assert.Equal(@"C:\temp\setup.exe", caminhoVerificado);
        Assert.Equal(HashValido, hashRecebido);
        Assert.False(confirmou);
        Assert.False(iniciou);
    }

    [Fact]
    public async Task Executar_InstalacaoRecusada_NaoIniciaInstalador()
    {
        bool iniciou = false;

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            _ => Task.FromResult("setup.exe"),
            _ => false,
            (_, _) => true,
            _ => { iniciou = true; return Process.GetCurrentProcess(); },
            _ => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)));

        Assert.Equal(StatusFluxoAtualizacao.InstalacaoRecusada, resultado.Status);
        Assert.False(iniciou);
    }

    [Fact]
    public async Task Executar_InstaladorNaoIniciou_RetornaNaoIniciouSemAguardar()
    {
        bool aguardou = false;

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            _ => Task.FromResult("setup.exe"),
            _ => true,
            (_, _) => true,
            _ => null,
            _ => { aguardou = true; return Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)); });

        Assert.Equal(StatusFluxoAtualizacao.InstaladorNaoIniciou, resultado.Status);
        Assert.False(aguardou);
    }

    [Fact]
    public async Task Executar_PartidaFalha_RetornaCodigoDeSaida()
    {
        using var processo = Process.GetCurrentProcess();

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            _ => Task.FromResult("setup.exe"),
            _ => true,
            (_, _) => true,
            _ => processo,
            p => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Falha, 5)));

        Assert.Equal(StatusFluxoAtualizacao.InstaladorFalhou, resultado.Status);
        Assert.Equal(5, resultado.CodigoSaida);
    }

    [Fact]
    public async Task Executar_PartidaConcluida_RetornaConcluido()
    {
        using var processo = Process.GetCurrentProcess();

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            _ => Task.FromResult("setup.exe"),
            _ => true,
            (_, _) => true,
            _ => processo,
            p => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)));

        Assert.Equal(StatusFluxoAtualizacao.InstaladorConcluido, resultado.Status);
        Assert.Equal(0, resultado.CodigoSaida);
    }

    [Fact]
    public async Task Executar_PartidaEmExecucao_RetornaEmExecucao()
    {
        using var processo = Process.GetCurrentProcess();

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            Info(),
            _ => Task.FromResult("setup.exe"),
            _ => true,
            (_, _) => true,
            _ => processo,
            p => Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.EmExecucao, null)));

        Assert.Equal(StatusFluxoAtualizacao.InstaladorEmExecucao, resultado.Status);
        Assert.Null(resultado.CodigoSaida);
    }

    [Fact]
    public async Task Executar_FluxoCompleto_ConfereOrdemEArgumentos()
    {
        var ordem = new List<string>();
        var info = Info();
        using var processo = Process.GetCurrentProcess();

        var resultado = await AtualizacaoFluxo.ExecutarAsync(
            info,
            _ => { ordem.Add("baixar"); return Task.FromResult("setup-baixado.exe"); },
            caminho => { ordem.Add("confirmar:" + caminho); return true; },
            (caminho, hash) =>
            {
                ordem.Add($"verificar:{caminho}:{hash}");
                return true;
            },
            caminho => { ordem.Add("iniciar:" + caminho); return processo; },
            p => { ordem.Add("aguardar"); return Task.FromResult(new AtualizacaoService.ResultadoInstalacao(
                AtualizacaoService.ResultadoPartidaInstalador.Concluido, 0)); });

        Assert.Equal(StatusFluxoAtualizacao.InstaladorConcluido, resultado.Status);
        Assert.Equal(new[]
        {
            "baixar",
            $"verificar:setup-baixado.exe:{HashValido}",
            "confirmar:setup-baixado.exe",
            "iniciar:setup-baixado.exe",
            "aguardar",
        }, ordem);
    }
}
