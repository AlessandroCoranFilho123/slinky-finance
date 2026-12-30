using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using Xunit;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Verifica os seletores de data da tela de transações (agora por calendário):
/// os dois SeletorData existem, o botão abre o popup de calendário, selecionar
/// um dia fecha o popup e atualiza o texto do botão. O FILTRO por datas é coberto
/// por teste unitário (DatabaseTests.FiltroCombinado); a digitação de datas via
/// UIA não dispara o parse do WPF DatePicker (SF-052).
/// </summary>
[Trait("Category", "GUI")]
public class DataTransacoesTests : IClassFixture<GuiTests.AppFixture>, IDisposable
{
    private readonly GuiTests.AppFixture _fx;

    public DataTransacoesTests(GuiTests.AppFixture fx) => _fx = fx;

    [Fact]
    public void SeletoresDeData_Existem_E_CalendarioAbre()
    {
        Navegar("NavTransacoes");
        CriarTransacoesViaUi(3);
        Assert.True(AguardarLinhas(3), $"lista deveria mostrar 3 transações criadas (atual: {ContarLinhas()})");

        var de = Buscar("DataInicio") ?? throw new InvalidOperationException("seletor 'De' não encontrado");
        var ate = Buscar("DataFim") ?? throw new InvalidOperationException("seletor 'Até' não encontrado");

        Assert.False(CalendarioAberto(), "calendário não deveria estar aberto antes do clique");

        string esperado = $"Data: {DateTime.Today:dd/MM/yyyy}";
        Assert.Equal("Data: Selecione uma data", NomeBotao(de));

        var botaoDe = CampoDeData(de);
        botaoDe.AsButton().Invoke();
        var calendarioDe = AguardarCalendario()
            ?? throw new InvalidOperationException("popup do calendário não abriu");
        SelecionarDia(calendarioDe, DateTime.Today);
        Assert.True(AguardarCalendarioFechar(), "popup do calendário não fechou ao selecionar o dia");
        Assert.Equal(esperado, NomeBotao(de));

        var botaoAte = CampoDeData(ate);
        botaoAte.AsButton().Invoke();
        var calendarioAte = AguardarCalendario()
            ?? throw new InvalidOperationException("popup do calendário (Até) não abriu");
        SelecionarDia(calendarioAte, DateTime.Today);
        Assert.True(AguardarCalendarioFechar(), "popup do calendário (Até) não fechou ao selecionar o dia");
        Assert.Equal(esperado, NomeBotao(ate));

        // a lista permanece funcional (3 transações criadas pela UI)
        Assert.True(AguardarLinhas(3), "lista deveria mostrar as 3 transações criadas");
    }

    // ── apoio ─────────────────────────────────────────────────────────────

    private void CriarTransacoesViaUi(int quantidade)
    {
        for (int i = 1; i <= quantidade; i++)
        {
            var botao = Retry.WhileNull(
                    () => _fx.Janela.FindFirstDescendant(cf => cf.ByName("+ Nova transação")),
                    TimeSpan.FromSeconds(10), ignoreException: true).Result
                ?? throw new InvalidOperationException("botão '+ Nova transação' não encontrado");
            botao.AsButton().Invoke();

            var dialogo = _fx.DialogoAtivo()
                ?? throw new InvalidOperationException("diálogo de nova transação não abriu");

            var valor = Retry.WhileNull(
                    () => dialogo.FindFirstDescendant(cf => cf.ByAutomationId("CampoValor")),
                    TimeSpan.FromSeconds(5), ignoreException: true).Result
                ?? throw new InvalidOperationException("campo de valor não encontrado");
            valor.AsTextBox().Text = $"{10 * i},00";
            string valorLido = valor.AsTextBox().Text;
            if (valorLido != $"{10 * i},00")
            {
                throw new InvalidOperationException(
                    $"CampoValor não aceitou o texto (esperado '{10 * i},00', lido '{valorLido}', " +
                    $"título janela '{dialogo.Title}')");
            }

            var categoria = Retry.WhileNull(
                    () => dialogo.FindFirstDescendant(cf => cf.ByAutomationId("ComboCategoria")),
                    TimeSpan.FromSeconds(5), ignoreException: true).Result!
                .AsComboBox();
            categoria.Expand();
            categoria.Select(0);
            string selecionada = categoria.SelectedItem?.ToString() ?? "(null)";
            if (selecionada == "(null)")
            {
                throw new InvalidOperationException(
                    $"ComboCategoria não selecionou item (itens: {categoria.Items.Length}, " +
                    $"título janela '{dialogo.Title}')");
            }

            var salvar = Retry.WhileNull(
                    () => dialogo.FindFirstDescendant(cf => cf.ByAutomationId("BotaoSalvar")),
                    TimeSpan.FromSeconds(5), ignoreException: true).Result!
                .AsButton();
            salvar.Invoke();
            if (!_fx.AguardarFecharDialogo())
            {
                var erro = dialogo.FindFirstDescendant(cf => cf.ByAutomationId("TxtErro"))?.Properties.Name.ValueOrDefault;
                var valorAtual = dialogo.FindFirstDescendant(cf => cf.ByAutomationId("CampoValor"))?.AsTextBox().Text;
                var combo = dialogo.FindFirstDescendant(cf => cf.ByAutomationId("ComboCategoria"))?.AsComboBox();
                throw new InvalidOperationException(
                    $"diálogo não fechou ao salvar transação {i}: erro='{erro}', valor='{valorAtual}', " +
                    $"categoria='{combo?.SelectedItem?.ToString() ?? "(null)"}'");
            }
        }
    }

    private void Navegar(string navId)
    {
        var botao = Retry.WhileNull(() => _fx.Janela.FindFirstDescendant(cf => cf.ByAutomationId(navId)),
            TimeSpan.FromSeconds(10), ignoreException: true).Result!;

        UiA.Invocar(botao);
        Retry.WhileNull(() => _fx.Janela.FindFirstDescendant(cf => cf.ByName("Todas as transações")),
            TimeSpan.FromSeconds(5), ignoreException: true);
    }

    private AutomationElement? Buscar(string automationId)
    {
        return Retry.WhileNull(() => _fx.Janela.FindFirstDescendant(cf => cf.ByAutomationId(automationId)),
            TimeSpan.FromSeconds(10), ignoreException: true).Result;
    }

    private AutomationElement CampoDeData(AutomationElement seletor)
    {
        return Retry.WhileNull(
            () => seletor.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button)),
            TimeSpan.FromSeconds(5), ignoreException: true).Result!;
    }

    /// <summary>Calendar visível (aberto) na árvore UIA do processo. O WPF mantém o
    /// Calendar do Popup na árvore mesmo fechado (offscreen/rect vazio); só a janela
    /// de topo não basta para distinguir aberto de fechado.</summary>
    private AutomationElement? CalendarioVisivel()
    {
        var app = FlaUI.Core.Application.Attach(_fx.Processo);
        foreach (var janela in app.GetAllTopLevelWindows(_fx.Automation))
        {
            try
            {
                var calendario = janela
                    .FindAllDescendants(cf => cf.ByControlType(ControlType.Calendar))
                    .FirstOrDefault(c => !c.Properties.IsOffscreen.ValueOrDefault
                        && !c.BoundingRectangle.IsEmpty);
                if (calendario is not null)
                {
                    return calendario;
                }
            }
            catch (Exception ex) when (ex is FlaUI.Core.Exceptions.PropertyNotSupportedException
                or System.Runtime.InteropServices.COMException)
            {
                // janela pode sumir durante a enumeração (ex.: popup fechando)
            }
        }

        return null;
    }

    private bool CalendarioAberto() => CalendarioVisivel() is not null;

    private AutomationElement? AguardarCalendario()
    {
        return Retry.WhileNull(CalendarioVisivel,
            TimeSpan.FromSeconds(8), ignoreException: true).Result;
    }

    private static string NomeBotao(AutomationElement seletor)
    {
        var botao = Retry.WhileNull(
            () => seletor.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button)),
            TimeSpan.FromSeconds(5), ignoreException: true).Result
            ?? throw new InvalidOperationException("botão do seletor não encontrado");
        return botao.Properties.Name.ValueOrDefault ?? "";
    }

    private static void SelecionarDia(AutomationElement calendario, DateTime dia)
    {
        // o peer do CalendarDayButton expõe a data completa
        // ("segunda-feira, 28 de dezembro de 2026"); o casamento é pela data
        // completa porque a grade também mostra os dias do mês anterior/seguinte
        var celula = Calendario.CelulaDoDia(calendario, dia)
            ?? throw new InvalidOperationException($"célula do dia {dia:dd/MM/yyyy} não encontrada no calendário");
        celula.AsButton().Invoke();
    }

    private bool AguardarCalendarioFechar()
    {
        Retry.WhileNull(() => CalendarioAberto() ? null : (bool?)true,
            TimeSpan.FromSeconds(5), ignoreException: true);
        return !CalendarioAberto();
    }

    private bool AguardarLinhas(int esperado)
    {
        Retry.WhileNull(() => ContarLinhas() == esperado ? (bool?)true : null,
            TimeSpan.FromSeconds(5), ignoreException: true);
        return ContarLinhas() == esperado;
    }

    private int ContarLinhas()
    {
        var lista = _fx.Janela.FindFirstDescendant(cf => cf.ByAutomationId("ListaTransacoes"));
        if (lista is null)
        {
            return 0;
        }

        return lista.FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem)).Length;
    }

    public void Dispose()
    {
        try
        {
            _fx.Janela.ModalWindows.FirstOrDefault()?.Close();
        }
        catch
        {
        }
    }
}
