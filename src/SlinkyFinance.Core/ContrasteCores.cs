using System.Globalization;

namespace SlinkyFinance;

/// <summary>
/// Cálculo de contraste WCAG 2.1 em código puro (sem dependência de UI), para que as
/// paletas <see cref="Paleta"/> possam ser validadas nos testes. Texto normal exige
/// taxa ≥ 4,5:1; elementos gráficos/bordas exigem ≥ 3:1.
/// </summary>
public static class ContrasteCores
{
    /// <summary>Converte um hex <c>#RRGGBB</c> ou <c>#AARRGGBB</c> em componentes RGB (0-255).</summary>
    public static (byte R, byte G, byte B) ParseRgb(string hex)
    {
        ArgumentException.ThrowIfNullOrEmpty(hex);
        string valor = hex.Trim();
        if (valor.StartsWith('#'))
        {
            valor = valor[1..];
        }

        if (valor.Length == 6)
        {
            return (
                byte.Parse(valor.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(valor.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(valor.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        if (valor.Length == 8)
        {
            // #AARRGGBB: ignora o alpha (brushes da paleta são opacos)
            return (
                byte.Parse(valor.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(valor.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(valor.AsSpan(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        throw new FormatException($"Hex de cor inválido: {hex}");
    }

    /// <summary>Luminância relativa WCAG de uma cor RGB.</summary>
    public static double Luminancia(byte r, byte g, byte b)
    {
        double Canal(byte valor)
        {
            double v = valor / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Canal(r) + 0.7152 * Canal(g) + 0.0722 * Canal(b);
    }

    /// <summary>Taxa de contraste WCAG entre duas cores hex (>= 1).</summary>
    public static double TaxaContraste(string hexA, string hexB)
        => TaxaContraste(ParseRgb(hexA), ParseRgb(hexB));

    /// <summary>Taxa de contraste WCAG entre duas cores RGB (>= 1).</summary>
    public static double TaxaContraste((byte R, byte G, byte B) a, (byte R, byte G, byte B) b)
    {
        double l1 = Luminancia(a.R, a.G, a.B);
        double l2 = Luminancia(b.R, b.G, b.B);
        double maisClara = Math.Max(l1, l2);
        double maisEscura = Math.Min(l1, l2);
        return (maisClara + 0.05) / (maisEscura + 0.05);
    }
}
