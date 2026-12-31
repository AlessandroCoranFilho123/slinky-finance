using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SlinkyFinance.Data;

namespace SlinkyFinance.Services;

/// <summary>Informação sobre uma versão mais recente disponível.</summary>
public sealed record InformacaoAtualizacao(
    string VersaoNova,
    string UrlDownload,
    string? UrlInstalador = null,
    string? HashInstalador = null);

/// <summary>
/// Verificação e instalação de atualizações via GitHub Releases (F5/F6):
/// checagem 1× por dia, silenciosa em qualquer falha, sem envio de dados.
/// Quando há versão nova com instalador publicado, baixa, confere o SHA-256
/// contra o hash das notas e reinstala silenciosamente (o instalador reabre
/// o aplicativo ao terminar).
/// </summary>
public static class AtualizacaoService
{
    private const string UrlLatest =
        "https://api.github.com/repos/AlessandroCoranFilho123/slinky-finance/releases/latest";

    // caminho padrão do controle diário; os testes usam as sobrecargas com caminho explícito
    // ou isolam este caminho para não tocar a configuração real nem disputar o estático
    internal static string CaminhoControle { get; set; } =
        Path.Combine(Database.PastaConfig, "atualizacao.json");

    /// <summary>
    /// Versão do aplicativo em execução (assembly de entrada), não a da biblioteca
    /// Core — que não recebe o Version do csproj do app e ficaria em 1.0.0.0,
    /// fazendo a checagem diária "encontrar" a própria release instalada.
    /// </summary>
    public static Version VersaoAtual =>
        (Assembly.GetEntryAssembly() ?? typeof(AtualizacaoService).Assembly).GetName().Version
        ?? new Version(0, 0, 0);

    public static bool EhMaisNova(string tag, Version atual)
    {
        return Version.TryParse(tag.TrimStart('v', 'V', ' '), out var versao) && versao > atual;
    }

    public static async Task<InformacaoAtualizacao?> VerificarNovaVersaoAsync()
    {
        using var http = new HttpClient();
        http.Timeout = TimeSpan.FromSeconds(5);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SlinkyFinance-Desktop");
        return await VerificarNovaVersaoAsync(http, UrlLatest, VersaoAtual);
    }

    /// <summary>Núcleo testável: consulta a release mais recente e extrai versão,
    /// página, instalador e hash. Qualquer falha de rede/parse retorna null.</summary>
    internal static async Task<InformacaoAtualizacao?> VerificarNovaVersaoAsync(
        HttpClient http, string urlLatest, Version versaoAtual)
    {
        try
        {
            using var resposta = await http.GetAsync(urlLatest);
            resposta.EnsureSuccessStatusCode();

            await using var fluxo = await resposta.Content.ReadAsStreamAsync();
            using var json = await JsonDocument.ParseAsync(fluxo);
            string tag = json.RootElement.GetProperty("tag_name").GetString() ?? string.Empty;
            string url = json.RootElement.TryGetProperty("html_url", out var u) ? u.GetString() ?? urlLatest : urlLatest;

            if (!EhMaisNova(tag, versaoAtual))
            {
                return null;
            }

            // instalador (setup) para a atualização automática + hash publicado nas notas
            string? urlInstalador = null;
            string? corpoNotas = json.RootElement.TryGetProperty("body", out var b) ? b.GetString() : null;
            if (json.RootElement.TryGetProperty("assets", out var assets) && assets.GetArrayLength() > 0)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string nome = asset.GetProperty("name").GetString() ?? "";
                    if (nome.StartsWith("SlinkyFinance-Setup-", StringComparison.OrdinalIgnoreCase))
                    {
                        urlInstalador = asset.GetProperty("browser_download_url").GetString();
                        break;
                    }
                }
            }

            return new InformacaoAtualizacao(
                tag.TrimStart('v', 'V', ' '),
                url,
                urlInstalador,
                ExtrairHashSetup(corpoNotas));
        }
        catch
        {
            // qualquer falha de rede/parse = checagem silenciosamente ignorada
            return null;
        }
    }

    /// <summary>Hash SHA-256 do instalador publicado nas notas (linha "SlinkyFinance-Setup").</summary>
    public static string? ExtrairHashSetup(string? corpoNotas)
    {
        if (string.IsNullOrEmpty(corpoNotas))
        {
            return null;
        }

        var m = Regex.Match(corpoNotas, @"SlinkyFinance-Setup[^`]*`: `([0-9a-f]{64})`");
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>Pasta de staging dos instaladores baixados.</summary>
    internal static string PastaAtualizacao => Path.Combine(Path.GetTempPath(), "SlinkyFinance-Update");

    /// <summary>Remove instaladores antigos acumulados na pasta de atualização.</summary>
    internal static void LimparInstaladoresAntigos(string? pasta = null)
    {
        string alvo = pasta ?? PastaAtualizacao;
        try
        {
            if (!Directory.Exists(alvo))
            {
                return;
            }

            foreach (string antigo in Directory.EnumerateFiles(alvo, "SlinkyFinance-Setup-*.exe"))
            {
                try { File.Delete(antigo); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* arquivo em uso: mantém */ }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* melhor esforço */ }
    }

    /// <summary>Baixa o instalador para a pasta de atualização; retorna o caminho baixado.</summary>
    public static Task<string> BaixarInstaladorAsync(string urlInstalador, string versaoNova, CancellationToken ct = default)
    {
        using var http = new HttpClient();
        http.Timeout = TimeSpan.FromMinutes(10);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SlinkyFinance-Desktop");
        return BaixarInstaladorAsync(http, PastaAtualizacao, urlInstalador, versaoNova, ct);
    }

    /// <summary>Núcleo testável: baixa para a pasta informada (limpando setups antigos).</summary>
    internal static async Task<string> BaixarInstaladorAsync(
        HttpClient http, string pasta, string urlInstalador, string versaoNova, CancellationToken ct = default)
    {
        Directory.CreateDirectory(pasta);
        LimparInstaladoresAntigos(pasta); // SF-048/056: não acumular instaladores velhos

        string destino = Path.Combine(pasta, $"SlinkyFinance-Setup-{Path.GetFileName(versaoNova)}.exe");

        using var resposta = await http.GetAsync(urlInstalador, HttpCompletionOption.ResponseHeadersRead, ct);
        resposta.EnsureSuccessStatusCode();
        await using var origem = await resposta.Content.ReadAsStreamAsync(ct);
        await using var destinoFs = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None);
        await origem.CopyToAsync(destinoFs, ct);

        return destino;
    }

    /// <summary>Confere o SHA-256 do instalador baixado contra o hash publicado.</summary>
    public static bool VerificarIntegridade(string caminhoArquivo, string hashEsperado)
    {
        using var sha = SHA256.Create();
        using var fluxo = File.OpenRead(caminhoArquivo);
        string calculado = Convert.ToHexString(sha.ComputeHash(fluxo)).ToLowerInvariant();
        return string.Equals(calculado, hashEsperado.ToLowerInvariant(), StringComparison.Ordinal);
    }

    /// <summary>Resultado da partida do instalador (ver SF-041/054).</summary>
    public enum ResultadoPartidaInstalador
    {
        /// <summary>Falhou silenciosamente na partida (ex.: UAC recusado / arquivo ausente) — o app NÃO deve fechar.</summary>
        Falha,
        /// <summary>Terminou sozinho com código 0 durante a janela de espera — instalação concluída.</summary>
        Concluido,
        /// <summary>Continua em execução ao fim da janela — o instalador fecha e reabre o app (CloseApplications/[Run] do Inno).</summary>
        EmExecucao,
    }

    public readonly record struct ResultadoInstalacao(ResultadoPartidaInstalador Resultado, int? CodigoSaida);

    /// <summary>Inicia o instalador silencioso. Retorna o processo (ou null se não foi possível).
    /// O chamador decide o que fazer aguardando a partida — ver AguardarPartidaInstaladorAsync.</summary>
    public static Process? IniciarInstalador(string caminhoSetup)
    {
        // Instalador Inno (.exe) só existe no Windows; em outras plataformas retorna null
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            return Process.Start(new ProcessStartInfo(caminhoSetup)
            {
                Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS",
                UseShellExecute = true
            });
        }
        catch
        {
            // erro comum: UAC recusado, arquivo bloqueado, acesso negado
            return null;
        }
    }

    /// <summary>Aguarda até `janela` pela saída prematura do instalador. Se ele sair
    /// rápido com código != 0, a instalação falhou e o app NÃO deve fechar (SF-041).
    /// Se ainda estiver de pé ao final da janela, o instalador segue e fecha/reabre
    /// o aplicativo sozinho (Inno CloseApplications + [Run]).</summary>
    public static async Task<ResultadoInstalacao> AguardarPartidaInstaladorAsync(
        Process processo, TimeSpan janela, CancellationToken ct = default)
    {
        long limite = Environment.TickCount64 + (long)janela.TotalMilliseconds;
        while (Environment.TickCount64 < limite)
        {
            ct.ThrowIfCancellationRequested();
            if (processo.HasExited)
            {
                return processo.ExitCode == 0
                    ? new ResultadoInstalacao(ResultadoPartidaInstalador.Concluido, processo.ExitCode)
                    : new ResultadoInstalacao(ResultadoPartidaInstalador.Falha, processo.ExitCode);
            }

            await Task.Delay(150, ct).ConfigureAwait(false);
        }

        return processo.HasExited
            ? (processo.ExitCode == 0
                ? new ResultadoInstalacao(ResultadoPartidaInstalador.Concluido, processo.ExitCode)
                : new ResultadoInstalacao(ResultadoPartidaInstalador.Falha, processo.ExitCode))
            : new ResultadoInstalacao(ResultadoPartidaInstalador.EmExecucao, null);
    }

    /// <summary>Deve verificar agora? (1× por dia)</summary>
    public static bool DeveVerificarHoje() => DeveVerificarHoje(CaminhoControle);

    internal static bool DeveVerificarHoje(string caminhoControle)
    {
        try
        {
            if (!File.Exists(caminhoControle))
            {
                return true;
            }

            using var json = JsonDocument.Parse(File.ReadAllText(caminhoControle));
            string ultima = json.RootElement.GetProperty("ultimaVerificacao").GetString() ?? "";
            return ultima != DateTime.Today.ToString("yyyy-MM-dd");
        }
        catch
        {
            return true;
        }
    }

    public static void MarcarVerificadoHoje() => MarcarVerificadoHoje(CaminhoControle);

    internal static void MarcarVerificadoHoje(string caminhoControle)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(caminhoControle)!);
            File.WriteAllText(caminhoControle,
                JsonSerializer.Serialize(new Controle(DateTime.Today.ToString("yyyy-MM-dd"))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Abre a página da release no navegador padrão.</summary>
    public static void AbrirPaginaDownload(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private sealed record Controle([property: JsonPropertyName("ultimaVerificacao")] string UltimaVerificacao);
}
