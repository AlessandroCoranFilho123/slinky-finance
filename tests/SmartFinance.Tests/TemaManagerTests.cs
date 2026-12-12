namespace SmartFinance.Tests;

/// <summary>
/// Integridade da persistência de preferências (AUD-007 / SF-007): o caminho do
/// settings.json precisa ser isolável para não tocar no arquivo real do usuário
/// durante testes, e o parser precisa tolerar arquivos ausentes, corrompidos ou
/// com valores inesperados (cai no tema padrão em vez de derrubar o app).
/// </summary>
public class TemaManagerTests : IDisposable
{
    private readonly string _arquivo = Path.Combine(
        Path.Combine(Path.GetTempPath(), "sf-tema-test-" + Guid.NewGuid().ToString("N")), "settings.json");

    private readonly string _original = SmartFinance.Themes.TemaManager.CaminhoConfig;

    public TemaManagerTests()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_arquivo)!);
        SmartFinance.Themes.TemaManager.CaminhoConfig = _arquivo;
    }

    public void Dispose()
    {
        SmartFinance.Themes.TemaManager.CaminhoConfig = _original;
        try
        {
            Directory.Delete(Path.GetDirectoryName(_arquivo)!, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Carregar_SemArquivo_RetornaSistema()
    {
        Assert.Equal(SmartFinance.Themes.TemaApp.Sistema, SmartFinance.Themes.TemaManager.Carregar());
    }

    [Fact]
    public void Carregar_ArquivoCorrompido_RetornaSistemaSemLancar()
    {
        File.WriteAllText(_arquivo, "{ isso não é json válido ]");

        Assert.Equal(SmartFinance.Themes.TemaApp.Sistema, SmartFinance.Themes.TemaManager.Carregar());
    }

    [Fact]
    public void Carregar_ValorDesconhecido_RetornaSistema()
    {
        File.WriteAllText(_arquivo, """{"tema":"neon"}""");

        Assert.Equal(SmartFinance.Themes.TemaApp.Sistema, SmartFinance.Themes.TemaManager.Carregar());
    }

    [Theory]
    [InlineData("escuro", SmartFinance.Themes.TemaApp.Escuro)]
    [InlineData("claro", SmartFinance.Themes.TemaApp.Claro)]
    [InlineData("sistema", SmartFinance.Themes.TemaApp.Sistema)]
    public void Carregar_ValoresValidos_RetornaTemaCorrespondente(string json, SmartFinance.Themes.TemaApp esperado)
    {
        File.WriteAllText(_arquivo, $$"""{"tema":"{{json}}"}""");

        Assert.Equal(esperado, SmartFinance.Themes.TemaManager.Carregar());
    }

    [Fact]
    public void Carregar_JsonComCamposExtras_EhTolerado()
    {
        // convenção SF-050: propriedades desconhecidas são ignoradas
        File.WriteAllText(_arquivo, """{"tema":"escuro","versao":99,"futuro":{"aninhado":true}}""");

        Assert.Equal(SmartFinance.Themes.TemaApp.Escuro, SmartFinance.Themes.TemaManager.Carregar());
    }
}
