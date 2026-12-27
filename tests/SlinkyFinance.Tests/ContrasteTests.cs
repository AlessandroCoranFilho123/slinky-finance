using System.Globalization;
using System.Text.RegularExpressions;
using SlinkyFinance;

namespace SlinkyFinance.Tests;

/// <summary>
/// Verificação objetiva de contraste WCAG 2.1 para a paleta do Core (<see cref="Paleta"/>):
/// calcula a taxa de cada par semântico texto/fundo usado pela interface. Texto normal
/// exige ≥ 4,5:1; elementos gráficos/bordas exigem ≥ 3:1. A UI Avalonia constrói seus
/// brushes a partir de <see cref="Paleta"/>, então validar a paleta do Core valida a paleta
/// efetivamente exibida. Um teste adicional garante que o XAML WPF de referência continua
/// idêntico à paleta do Core (evita divergência enquanto a UI WPF existe).
/// </summary>
public class ContrasteTests
{
    private static readonly Regex PadraoCor =
        new(@"x:Key=""(Brush\w+)""\s+Color=""#([0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})""", RegexOptions.Compiled);

    private static string EncontrarRaiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SlinkyFinance.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.True(dir is not null, "raiz do repositório (SlinkyFinance.slnx) não encontrada");
        return dir!.FullName;
    }

    private static Dictionary<string, string> CarregarPaletaWpf(string arquivo)
    {
        string caminho = Path.Combine(EncontrarRaiz(), "src", "SlinkyFinance", "Themes", arquivo);
        Assert.True(File.Exists(caminho), $"paleta não encontrada: {caminho}");

        var cores = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in PadraoCor.Matches(File.ReadAllText(caminho)))
        {
            string hex = m.Groups[2].Value;
            if (hex.Length == 8)
            {
                hex = hex[2..]; // remove alpha; brushes da paleta são opacos
            }

            cores[m.Groups[1].Value] = "#" + hex.ToUpperInvariant();
        }

        return cores;
    }

    private static (string Fore, string Back, double Minimo, string Uso)[] ParesTexto => new[]
    {
        ("BrushTextPrimary", "BrushBg", 4.5, "texto geral sobre fundo"),
        ("BrushTextPrimary", "BrushCard", 4.5, "texto sobre cartões"),
        ("BrushTextPrimary", "BrushSidebar", 4.5, "texto sobre barra lateral"),
        ("BrushTextSecondary", "BrushBg", 4.5, "texto secundário sobre fundo"),
        ("BrushTextSecondary", "BrushCard", 4.5, "texto secundário sobre cartões"),
        ("BrushTextSecondary", "BrushFieldBg", 4.5, "rótulos/placeholders sobre campos"),
        ("BrushAccentTexto", "BrushCard", 4.5, "links e percentuais sobre cartões"),
        ("BrushEntrada", "BrushCard", 4.5, "valores de entrada sobre cartões"),
        ("BrushSaida", "BrushCard", 4.5, "valores de saída sobre cartões"),
        ("BrushAviso", "BrushCard", 4.5, "avisos de vencimento sobre cartões"),
        ("BrushErro", "BrushCard", 4.5, "mensagens de erro sobre cartões"),
        ("BrushAccentForeground", "BrushAccent", 4.5, "texto sobre botões primários e navegação ativa"),
        ("BrushTextPrimary", "BrushAccentSoft", 4.5, "texto sobre destaques suaves"),
        ("BrushNavSelecionadoTexto", "BrushNavSelecionado", 4.5, "texto do item ativo da navegação (D-18: por paleta)"),
    };

    // Bordas de cartões/campos são decorativas (o cartão se distingue pelo fundo e
    // pela sombra, não pela borda) — reportadas sem reprovar (WCAG non-text
    // contrast aplica-se a componentes necessários para operar a interface).
    private static (string Fore, string Back, double Minimo, string Uso)[] ParesGraficos => new[]
    {
        ("BrushAccent", "BrushTrack", 3.0, "preenchimento da barra de progresso"),
        ("BrushAccent", "BrushBg", 3.0, "elementos de destaque contra o fundo"),
    };

    private static string VerificarPaleta(IReadOnlyDictionary<string, string> paleta, string nome)
    {
        var falhas = new List<string>();
        var relatorio = new List<string>();

        foreach (var (fore, back, minimo, uso) in ParesTexto.Concat(ParesGraficos))
        {
            Assert.True(paleta.ContainsKey(fore), $"cor ausente na paleta {nome}: {fore}");
            Assert.True(paleta.ContainsKey(back), $"cor ausente na paleta {nome}: {back}");

            double taxa = ContrasteCores.TaxaContraste(paleta[fore], paleta[back]);
            string linha = $"{fore} sobre {back} ({uso}): {taxa:F2}:1 (mín {minimo:0.0})";
            relatorio.Add(linha);
            if (taxa < minimo)
            {
                falhas.Add(linha);
            }
        }

        // bordas decorativas: reportadas, mas não reprovam (ver comentário acima)
        double bordaCartao = ContrasteCores.TaxaContraste(paleta["BrushCardBorder"], paleta["BrushBg"]);
        double bordaCampo = ContrasteCores.TaxaContraste(paleta["BrushFieldBorder"], paleta["BrushFieldBg"]);
        relatorio.Add($"[decorativo] BrushCardBorder sobre BrushBg: {bordaCartao:F2}:1");
        relatorio.Add($"[decorativo] BrushFieldBorder sobre BrushFieldBg: {bordaCampo:F2}:1");

        return falhas.Count == 0
            ? "OK — " + relatorio.Count + " pares verificados"
            : "FALHAS:\n" + string.Join("\n", falhas) + "\n--- relatório completo ---\n" + string.Join("\n", relatorio);
    }

    [Fact]
    public void PaletaClara_TodosOsParesAtendemContraste()
    {
        string resultado = VerificarPaleta(Paleta.Clara, "Clara");
        Assert.True(resultado.StartsWith("OK"), resultado);
    }

    [Fact]
    public void PaletaEscura_TodosOsParesAtendemContraste()
    {
        string resultado = VerificarPaleta(Paleta.Escura, "Escura");
        Assert.True(resultado.StartsWith("OK"), resultado);
    }

    [Fact]
    public void PaletaWpf_Cluara_IdenticaAoCore()
        => AssertWpfIgualAoCore("Palette.Light.xaml", Paleta.Clara);

    [Fact]
    public void PaletaWpf_Escura_IdenticaAoCore()
        => AssertWpfIgualAoCore("Palette.Dark.xaml", Paleta.Escura);

    private static void AssertWpfIgualAoCore(string arquivoWpf, IReadOnlyDictionary<string, string> core)
    {
        var wpf = CarregarPaletaWpf(arquivoWpf);

        // todo brush do Core precisa existir no XAML com o mesmo valor
        foreach (var (chave, hex) in core)
        {
            Assert.True(wpf.ContainsKey(chave), $"brush ausente no XAML WPF ({arquivoWpf}): {chave}");
            Assert.Equal(hex, wpf[chave]);
        }

        // e o XAML não pode ter brushes a mais (evita cores órfãs divergentes)
        foreach (var chave in wpf.Keys)
        {
            Assert.True(core.ContainsKey(chave), $"brush extra no XAML WPF ({arquivoWpf}): {chave}");
        }
    }
}
