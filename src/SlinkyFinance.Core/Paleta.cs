namespace SlinkyFinance;

/// <summary>
/// Fonte única de verdade da paleta visual do Slinky Finance (valores RGB em código
/// puro, sem dependência de UI). As duas interfaces — a WPF de referência e a Avalonia
/// multiplataforma — e os testes de contraste WCAG consomem estes valores, evitando
/// duplicação e divergência entre plataformas.
///
/// Cada chave é o nome estável de um brush (<c>Brush*</c>). Os valores são hex
/// <c>#RRGGBB</c> (sem canal alpha; todos os brushes são opacos).
/// </summary>
public static class Paleta
{
    /// <summary>Paleta clara (equivalente ao Palette.Light.xaml da UI WPF de referência).</summary>
    public static readonly IReadOnlyDictionary<string, string> Clara = Construir(new[]
    {
        ("BrushBg",                "#F4F6FB"),
        ("BrushSidebar",           "#FFFFFF"),
        ("BrushCard",              "#FFFFFF"),
        ("BrushCardBorder",        "#D4DBE7"),
        ("BrushDivider",           "#EDF0F7"),
        ("BrushTextPrimary",       "#17203A"),
        ("BrushTextSecondary",     "#5D6880"),
        ("BrushAccent",            "#3D5BE0"),
        ("BrushAccentHover",       "#3149C8"),
        ("BrushAccentTexto",       "#3D5BE0"),
        ("BrushAccentSoft",        "#E6EBFF"),
        ("BrushAccentForeground",  "#FFFFFF"),
        ("BrushBranco",            "#FFFFFF"),
        ("BrushEntrada",           "#15803D"),
        ("BrushSaida",             "#D13438"),
        ("BrushSaidaSuave",        "#FBE3E3"),
        ("BrushAviso",             "#B45309"),
        ("BrushErro",              "#D13438"),
        ("BrushFieldBg",           "#FFFFFF"),
        ("BrushFieldBorder",       "#C3CBDC"),
        ("BrushHover",             "#E1E5EE"),
        ("BrushTrack",             "#E9EDF5"),
        ("BrushNavSelecionado",    "#E6EBFF"),
        ("BrushNavSelecionadoTexto", "#3D5BE0"),
    });

    /// <summary>Paleta escura (equivalente ao Palette.Dark.xaml da UI WPF de referência).</summary>
    public static readonly IReadOnlyDictionary<string, string> Escura = Construir(new[]
    {
        ("BrushBg",                "#111214"),
        ("BrushSidebar",           "#16171A"),
        ("BrushCard",              "#1B1C20"),
        ("BrushCardBorder",        "#2C2E34"),
        ("BrushDivider",           "#25272C"),
        ("BrushHover",             "#212328"),
        ("BrushTrack",             "#26282D"),
        ("BrushTextPrimary",       "#ECEDEF"),
        ("BrushTextSecondary",     "#A3A7B0"),
        ("BrushAccent",            "#3B6FD4"),
        ("BrushAccentHover",       "#3563C0"),
        ("BrushAccentTexto",       "#8AB0FF"),
        ("BrushAccentSoft",        "#1F2A40"),
        ("BrushAccentForeground",  "#FFFFFF"),
        ("BrushBranco",            "#FFFFFF"),
        ("BrushEntrada",           "#4CC38A"),
        ("BrushSaida",             "#F0707A"),
        ("BrushSaidaSuave",        "#3B2328"),
        ("BrushAviso",             "#E5A93D"),
        ("BrushErro",              "#F0707A"),
        ("BrushFieldBg",           "#17181C"),
        ("BrushFieldBorder",       "#656973"),
        ("BrushNavSelecionado",    "#22304D"),
        ("BrushNavSelecionadoTexto", "#FFFFFF"),
    });

    private static IReadOnlyDictionary<string, string> Construir((string Chave, string Hex)[] pares)
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (chave, hex) in pares)
        {
            dict.Add(chave, hex);
        }

        return dict;
    }
}
