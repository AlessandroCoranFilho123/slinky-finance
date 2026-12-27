using Avalonia.Headless;
using Avalonia.Media;
using SkiaSharp;
using SlinkyFinance.Avalonia;
using Xunit;

namespace SlinkyFinance.Avalonia.Tests;

/// <summary>
/// Valida o tint dos ícones (<see cref="Icones.TingirPng"/>): a cor alvo é aplicada preservando
/// o alpha do PNG original. Skia é CPU puro, então roda headless sem a plataforma de imagem do
/// Avalonia (que não decodifica assets no host de teste).
/// </summary>
[Collection("AvaloniaHeadless")]
public sealed class IconesTintTests(AvaloniaHeadlessFixture fixture)
{
    [Fact]
    public async Task TingirPng_AplicaCorAlvoEPreservaAlpha()
    {
        await fixture.Sessao.Dispatch(() =>
        {
            // PNG sintético 4x4: retângulo 2x2 opaco no canto superior-esquerdo, resto transparente.
            using SKBitmap origem = new(4, 4, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKCanvas canvas = new(origem))
            {
                canvas.Clear(SKColors.Transparent);
                using SKPaint paint = new() { Color = SKColors.Red };
                canvas.DrawRect(new SKRect(0, 0, 2, 2), paint);
            }

            byte[] png;
            using (SKImage img = SKImage.FromBitmap(origem))
            using (SKData dados = img.Encode(SKEncodedImageFormat.Png, 100)!)
            {
                png = dados.ToArray();
            }

            byte[] tingido = Icones.TingirPng(new MemoryStream(png), Color.Parse("#00FF00"));

            using SKBitmap saida = SKBitmap.Decode(new MemoryStream(tingido))!;
            SKColor dentro = saida.GetPixel(0, 0);   // era opaco (vermelho) → verde opaco
            SKColor fora = saida.GetPixel(3, 3);     // era transparente → continua transparente

            Assert.Equal(255, dentro.Alpha);
            Assert.True(dentro.Red < 30, $"vermelho deve cair: {dentro.Red}");
            Assert.True(dentro.Green > 225, $"verde deve dominar: {dentro.Green}");
            Assert.True(dentro.Blue < 30, $"azul deve cair: {dentro.Blue}");
            Assert.Equal(0, fora.Alpha);
        }, CancellationToken.None);
    }
}
