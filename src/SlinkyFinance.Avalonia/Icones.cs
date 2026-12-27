using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SlinkyFinance.Models;
using SkiaSharp;

namespace SlinkyFinance.Avalonia;

/// <summary>
/// Resolve os ícones de categoria/navegação (assets reutilizados da versão Java/WPF).
/// Replica o <c>Views/Icones.cs</c> WPF: ícones monocromáticos tingidos conforme o tema
/// (branco no escuro, preto no claro na navegação; accent nos chips de categoria),
/// preservando o canal alpha do PNG original.
///
/// As cores vem da paleta do Core (<see cref="Paleta"/>), a mesma fonte dos brushes da UI.
/// O tint é feito sobre o <see cref="WriteableBitmap"/> (decodificação + ajuste de pixels
/// via <see cref="Marshal"/>). Qualquer falha de plataforma devolve o ícone original sem
/// tint — nunca quebra a UI.
/// </summary>
public static class Icones
{
    private const string Base = "avares://SlinkyFinance/Assets/icons/";

    private static readonly Dictionary<string, IImage> Cache = new(StringComparer.Ordinal);

    public static IImage? DeCategoria(Categoria? categoria, TipoTransacao tipo)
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

    /// <summary>Carrega o PNG original (sem tint) a partir de <c>Assets/icons/</c>.</summary>
    public static IImage Carregar(string caminhoRelativo)
    {
        if (Cache.TryGetValue(caminhoRelativo, out var emCache))
        {
            return emCache;
        }

        IImage imagem;
        try
        {
            using Stream fluxo = AssetLoader.Open(new Uri(Base + caminhoRelativo));
            imagem = new Bitmap(fluxo);
        }
        catch
        {
            // asset ausente/corrompido: devolve um bitmap vazio para não derrubar a view
            imagem = new WriteableBitmap(new PixelSize(1, 1), new Vector(96, 96));
        }

        Cache[caminhoRelativo] = imagem;
        return imagem;
    }

    /// <summary>
    /// Ícone monocromático na cor pedida (D-18): preserva o alpha do PNG e troca a cor.
    /// O tint é "assado" com SkiaSharp (<see cref="SKColorFilter"/> SrcIn) e devolvido como
    /// <see cref="Bitmap"/> comum — o <see cref="WriteableBitmap"/> tingido via Lock/Marshal
    /// não refletia o tint no Win32 (a GPU não recebia os pixels). Em falha, devolve o original.
    /// </summary>
    public static IImage CarregarTintido(string caminhoRelativo, Color cor)
    {
        string chave = $"{caminhoRelativo}|{cor.ToString()}";
        if (Cache.TryGetValue(chave, out var emCache))
        {
            return emCache;
        }

        try
        {
            using Stream fluxo = AssetLoader.Open(new Uri(Base + caminhoRelativo));
            byte[] png = TingirPng(fluxo, cor);
            IImage bitmap = new Bitmap(new MemoryStream(png));
            Cache[chave] = bitmap;
            return bitmap;
        }
        catch
        {
            // sem plataforma de pixels (ou asset ausente): mantém o ícone original
            IImage original = Carregar(caminhoRelativo);
            Cache[chave] = original;
            return original;
        }
    }

    /// <summary>
    /// Tinge um PNG monocromático (preservando o alpha) na cor pedida via Skia e devolve os
    /// bytes do PNG. Isolado (internal) para ser testável headless sem a plataforma de imagem
    /// do Avalonia (SKBitmap é CPU puro; só o <c>new Bitmap</c> final depende da plataforma).
    /// </summary>
    internal static byte[] TingirPng(Stream pngStream, Color cor)
    {
        using SKBitmap? origem = SKBitmap.Decode(pngStream)
            ?? throw new InvalidDataException("PNG não decodificado.");

        using SKPaint pincel = new()
        {
            // SrcIn: mantém o alpha do ícone e troca a cor pela alvo (alvo é opaco).
            ColorFilter = SKColorFilter.CreateBlendMode(
                new SKColor(cor.R, cor.G, cor.B, cor.A), SKBlendMode.SrcIn)
        };

        using SKBitmap destino = new(origem.Width, origem.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (SKCanvas canvas = new(destino))
        {
            canvas.DrawBitmap(origem, 0, 0, pincel);
        }

        using SKImage imagem = SKImage.FromBitmap(destino);
        using SKData dados = imagem.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException("PNG não codificado.");
        return dados.ToArray();
    }

    /// <summary>Cor dos ícones da barra lateral conforme o tema ativo (D-18).</summary>
    public static Color CorIconeNav() =>
        TemaManager.TemaEscuroAtivo
            ? Color.Parse(Paleta.Escura["BrushBranco"])
            : Color.Parse("#000000");

    /// <summary>
    /// Cor dos ícones de categoria/chip (D-21): acompanha o BrushAccentTexto da paleta
    /// ativa (mesma fonte dos brushes da UI), garantindo coerência com o tema corrente.
    /// </summary>
    public static Color CorIconeCategoria() => Color.Parse(
        TemaManager.TemaEscuroAtivo
            ? Paleta.Escura["BrushAccentTexto"]
            : Paleta.Clara["BrushAccentTexto"]);

    /// <summary>
    /// Ícone de diálogo: branco no escuro (como os da barra lateral); no claro devolve a
    /// arte original. Diálogos são recriados a cada abertura, então a escolha acontece na
    /// construção.
    /// </summary>
    public static IImage CarregarDeDialogo(string caminhoRelativo) =>
        TemaManager.TemaEscuroAtivo
            ? CarregarTintido(caminhoRelativo, Color.Parse(Paleta.Escura["BrushBranco"]))
            : Carregar(caminhoRelativo);

    /// <summary>Brush semântico da paleta ativa (ex.: BrushEntrada/BrushSaida).</summary>
    public static IBrush BrushDeRecurso(string chave) => new SolidColorBrush(Color.Parse(
        TemaManager.TemaEscuroAtivo
            ? Paleta.Escura[chave]
            : Paleta.Clara[chave]));
}
