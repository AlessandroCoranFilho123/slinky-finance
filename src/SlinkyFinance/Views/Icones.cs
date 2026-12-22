using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SlinkyFinance.Models;
using SlinkyFinance.Themes;

namespace SlinkyFinance.Views;

/// <summary>Resolve os ícones de categoria (assets reutilizados da versão Java).</summary>
public static class Icones
{
    private const string Base = "pack://application:,,,/Assets/icons/";
    private static readonly Dictionary<string, ImageSource> Cache = new();

    public static ImageSource? DeCategoria(Categoria? categoria, TipoTransacao tipo)
    {
        string arquivo = categoria switch
        {
            Categoria.Salario => "salario",
            Categoria.Emprestimo => "emprestimo",
            Categoria.Aluguel => "aluguel",
            Categoria.Alimentacao => "alimentacao",
            Categoria.Internet => "internet",
            Categoria.Agua => "agua",
            Categoria.Luz => "luz",
            Categoria.Compras => "compras",
            Categoria.Educacao => "educacao",
            Categoria.Transporte => "transporte",
            Categoria.AdicionarMeta or Categoria.RetirarMeta => "meta",
            _ => tipo == TipoTransacao.Entrada ? "entrada" : "saida"
        };

        return CarregarTintido($"categoria/{arquivo}.png", CorIconeCategoria());
    }

    public static ImageSource Carregar(string caminhoRelativo)
    {
        if (Cache.TryGetValue(caminhoRelativo, out var emCache))
        {
            return emCache;
        }

        var imagem = new BitmapImage(new Uri(Base + caminhoRelativo))
        {
            CacheOption = BitmapCacheOption.OnLoad
        };
        imagem.Freeze();
        Cache[caminhoRelativo] = imagem;
        return imagem;
    }

    /// <summary>Ícone monocromático na cor pedida (D-18): preserva o canal alpha
    /// do PNG original e troca o RGB de cada pixel — branco no tema escuro,
    /// preto no claro, para os ícones da barra lateral ficarem legíveis nos
    /// dois planos de fundo (eram roxos, ruins de enxergar).</summary>
    public static ImageSource CarregarTintido(string caminhoRelativo, Color cor)
    {
        string chave = $"{caminhoRelativo}|{cor.ToString()}";
        if (Cache.TryGetValue(chave, out var emCache))
        {
            return emCache;
        }

        var original = (BitmapSource)Carregar(caminhoRelativo); // Carregar sempre devolve BitmapImage congelada
        var convertido = new FormatConvertedBitmap(original, PixelFormats.Bgra32, null, 0);

        int largura = convertido.PixelWidth;
        int altura = convertido.PixelHeight;
        int stride = largura * 4;
        var pixels = new byte[stride * altura];
        convertido.CopyPixels(pixels, stride, 0);

        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = cor.B;     // B
            pixels[i + 1] = cor.G; // G
            pixels[i + 2] = cor.R; // R (alpha fica em i+3, intocado)
        }

        var tintido = BitmapSource.Create(largura, altura, convertido.DpiX, convertido.DpiY,
            PixelFormats.Bgra32, null, pixels, stride);
        tintido.Freeze();
        Cache[chave] = tintido;
        return tintido;
    }

    /// <summary>Cor dos ícones da barra lateral conforme o tema ativo (D-18).</summary>
    public static Color CorIconeNav() => TemaManager.TemaEscuroAtivo ? Colors.White : Colors.Black;

    /// <summary>Cor dos ícones de categoria/linha nos chips de lista (D-21):
    /// acompanha o BrushAccentTexto do tema ativo — os PNGs roxos originais
    /// destoavam da paleta grafite. Lê o recurso ao vivo (com fallback para as
    /// cores conhecidas da paleta) para sobreviver a troca de tema e a
    /// construção fora de um Application (testes).</summary>
    public static Color CorIconeCategoria()
    {
        if (Application.Current?.TryFindResource("BrushAccentTexto") is SolidColorBrush pincel)
        {
            return pincel.Color;
        }

        return TemaManager.TemaEscuroAtivo
            ? Color.FromRgb(0x8A, 0xB0, 0xFF)
            : Color.FromRgb(0x3D, 0x5B, 0xE0);
    }

    /// <summary>Ícone de diálogo: branco no escuro (como os da barra lateral —
    /// os PNGs roxos destoavam da paleta grafite); no claro devolve a arte
    /// original (o tema claro não muda). Diálogos são recriados a cada abertura,
    /// então a escolha é feita na construção.</summary>
    public static ImageSource CarregarDeDialogo(string caminhoRelativo)
    {
        return TemaManager.TemaEscuroAtivo
            ? CarregarTintido(caminhoRelativo, Colors.White)
            : Carregar(caminhoRelativo);
    }

    public static Brush BrushDeRecurso(string chave) =>
        (Brush)Application.Current.TryFindResource(chave)!;
}
