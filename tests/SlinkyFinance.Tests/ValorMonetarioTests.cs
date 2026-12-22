using SlinkyFinance.Services;

namespace SlinkyFinance.Tests;

public class ValorMonetarioTests
{
    [Theory]
    [InlineData("1.234,56", 123456)]
    [InlineData("1234,56", 123456)]
    [InlineData("2500,0", 250000)]
    [InlineData("123456,78", 12345678)]
    [InlineData("10,50", 1050)]
    [InlineData("10", 1000)]
    [InlineData("10.50", 1050)]
    [InlineData("10,5", 1050)]
    [InlineData("R$ 1.234,56", 123456)]
    [InlineData("R$1.234,56", 123456)]
    [InlineData("0,05", 5)]
    [InlineData("1.005", 100500)]
    [InlineData("1.234.567", 123456700)]
    [InlineData(" 2,00 ", 200)]
    public void ParseCentavos_ConverteValoresBr(string texto, long esperado)
    {
        Assert.Equal(esperado, ValorMonetario.ParseCentavos(texto));
    }

    [Theory]
    [InlineData("1,234.56")]
    [InlineData("1.2.3,4")]
    [InlineData("1,005")]
    [InlineData("0.500")]
    [InlineData("10,123")]
    [InlineData("99999999999999999999")]
    [InlineData("9999999999999999999999999999,99")]
    public void ParseCentavos_EntradasAmbiguasOuEstouro_SaoRecusadas(string texto)
    {
        // D-03: valor errado gravado em silêncio é pior que recusar; teto de long (T-014).
        Assert.Throws<ArgumentException>(() => ValorMonetario.ParseCentavos(texto));
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("   ", 0)]
    public void ParseCentavos_TextoVazio_RetornaZero(string? texto, long esperado)
    {
        Assert.Equal(esperado, ValorMonetario.ParseCentavos(texto));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("10,5,0")]
    [InlineData("--10")]
    public void ParseCentavos_TextoInvalido_LancaArgumentException(string texto)
    {
        Assert.Throws<ArgumentException>(() => ValorMonetario.ParseCentavos(texto));
    }

    [Theory]
    [InlineData(123456, "1234.56")]
    [InlineData(5, "0.05")]
    [InlineData(0, "0.00")]
    [InlineData(1000000, "10000.00")]
    public void FormatarCentavos_FormataDuasCasas(long centavos, string esperado)
    {
        Assert.Equal(esperado, ValorMonetario.FormatarCentavos(centavos));
    }

    [Fact]
    public void ParseEFormatar_SaoInversos()
    {
        long centavos = ValorMonetario.ParseCentavos("1.234,56");
        Assert.Equal(123456L, centavos);
        Assert.Equal("1234.56", ValorMonetario.FormatarCentavos(centavos));
    }
}
