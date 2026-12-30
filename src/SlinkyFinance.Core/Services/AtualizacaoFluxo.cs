using System.Diagnostics;

namespace SlinkyFinance.Services;

public enum StatusFluxoAtualizacao
{
    /// <summary>Sem instalador ou sem hash publicado: só oferecer a página da release.</summary>
    AbrirPagina,
    DownloadCancelado,
    DownloadFalhou,
    HashInvalido,
    InstalacaoRecusada,
    InstaladorNaoIniciou,
    InstaladorFalhou,
    InstaladorEmExecucao,
    InstaladorConcluido,
}

public sealed record ResultadoFluxoAtualizacao(
    StatusFluxoAtualizacao Status,
    string? MensagemErro = null,
    int? CodigoSaida = null);

/// <summary>
/// Núcleo testável da atualização automática (SF-041/047/054/055): só instala
/// quando há URL de instalador e hash publicado; baixa, confere o SHA-256 antes
/// de executar e mantém o app aberto se a partida falhar. A UI injeta confirmação,
/// download e início do processo, preservando o comportamento observável.
/// </summary>
public static class AtualizacaoFluxo
{
    /// <summary>Instalação automática exige instalador e hash publicado (SF-047).</summary>
    public static bool PodeInstalar(InformacaoAtualizacao informacao) =>
        !string.IsNullOrEmpty(informacao.UrlInstalador) && informacao.HashInstalador is not null;

    public static async Task<ResultadoFluxoAtualizacao> ExecutarAsync(
        InformacaoAtualizacao informacao,
        Func<CancellationToken, Task<string>> baixar,
        Func<string, bool> confirmarInstalacao,
        Func<string, string, bool> verificarIntegridade,
        Func<string, Process?> iniciarInstalador,
        Func<Process, Task<AtualizacaoService.ResultadoInstalacao>> aguardarPartida,
        CancellationToken ct = default)
    {
        if (!PodeInstalar(informacao))
        {
            return new ResultadoFluxoAtualizacao(StatusFluxoAtualizacao.AbrirPagina);
        }

        string caminhoSetup;
        try
        {
            caminhoSetup = await baixar(ct);
        }
        catch (OperationCanceledException)
        {
            return new ResultadoFluxoAtualizacao(StatusFluxoAtualizacao.DownloadCancelado);
        }
        catch (Exception ex)
        {
            return new ResultadoFluxoAtualizacao(StatusFluxoAtualizacao.DownloadFalhou, ex.Message);
        }

        if (!verificarIntegridade(caminhoSetup, informacao.HashInstalador!))
        {
            return new ResultadoFluxoAtualizacao(StatusFluxoAtualizacao.HashInvalido);
        }

        if (!confirmarInstalacao(caminhoSetup))
        {
            return new ResultadoFluxoAtualizacao(StatusFluxoAtualizacao.InstalacaoRecusada);
        }

        Process? processo = iniciarInstalador(caminhoSetup);
        if (processo is null)
        {
            return new ResultadoFluxoAtualizacao(StatusFluxoAtualizacao.InstaladorNaoIniciou);
        }

        var partida = await aguardarPartida(processo);
        return partida.Resultado switch
        {
            AtualizacaoService.ResultadoPartidaInstalador.Falha => new ResultadoFluxoAtualizacao(
                StatusFluxoAtualizacao.InstaladorFalhou, CodigoSaida: partida.CodigoSaida),
            AtualizacaoService.ResultadoPartidaInstalador.Concluido => new ResultadoFluxoAtualizacao(
                StatusFluxoAtualizacao.InstaladorConcluido, CodigoSaida: partida.CodigoSaida),
            _ => new ResultadoFluxoAtualizacao(StatusFluxoAtualizacao.InstaladorEmExecucao),
        };
    }
}
