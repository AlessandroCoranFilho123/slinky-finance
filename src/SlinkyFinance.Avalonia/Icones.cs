using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SlinkyFinance.Models;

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
    /// Ícone monocromático na cor pedida (D-18): preserva o alpha do PNG e troca o RGB
    /// de cada pixel. Usa <see cref="WriteableBitmap.Lock()"/> + <see cref="Marshal"/> para
    /// acessar os pixels; em caso de qualquer falha, devolve o original sem tint.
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
            var bitmap = WriteableBitmap.Decode(fluxo);
            Tingir(bitmap, cor);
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

    private static void Tingir(WriteableBitmap bitmap, Color cor)
    {
        using ILockedFramebuffer bloqueado = bitmap.Lock();

        PixelFormat formato = bloqueado.Format;
        if (formato != PixelFormat.Rgba8888 && formato != PixelFormat.Bgra8888)
        {
            return; // formato inesperado: não tinge
        }

        bool bgra = formato == PixelFormat.Bgra8888;
        bool premultiplicado = bloqueado.AlphaFormat == AlphaFormat.Premul;
        bool forcaOpaco = bloqueado.AlphaFormat == AlphaFormat.Opaque;

        int largura = (int)bloqueado.Size.Width;
        int altura = (int)bloqueado.Size.Height;
        int stride = (int)bloqueado.RowBytes;
        int total = stride * altura;

        byte[] pixels = new byte[total];
        Marshal.Copy(bloqueado.Address, pixels, 0, total);

        byte r = cor.R, g = cor.G, b = cor.B;
        int offsetR = bgra ? 2 : 0;
        int offsetB = bgra ? 0 : 2;

        for (int y = 0; y < altura; y++)
        {
            int linha = y * stride;
            for (int x = 0; x < largura; x++)
            {
                int i = linha + (x * 4);
                byte alpha = pixels[i + 3];

                if (premultiplicado && alpha > 0 && alpha < 255)
                {
                    // reconstrói o RGB premultiplicado para a cor sólida pedida
                    pixels[i + offsetR] = (byte)(r * alpha / 255);
                    pixels[i + 1] = (byte)(g * alpha / 255);
                    pixels[i + offsetB] = (byte)(b * alpha / 255);
                }
                else
                {
                    pixels[i + offsetR] = r;
                    pixels[i + 1] = g;
                    pixels[i + offsetB] = b;
                }

                if (forcaOpaco)
                {
                    pixels[i + 3] = 255;
                }
            }
        }

        Marshal.Copy(pixels, 0, bloqueado.Address, total);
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
