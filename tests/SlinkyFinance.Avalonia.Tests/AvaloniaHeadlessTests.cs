using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using SlinkyFinance.Avalonia.Dialogos;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;
using Xunit;
using AppAvalonia = SlinkyFinance.Avalonia.App;

namespace SlinkyFinance.Avalonia.Tests;

[Collection("AvaloniaHeadless")]
public sealed class AvaloniaHeadlessTests(AvaloniaHeadlessFixture fixture)
{
    private HeadlessUnitTestSession Sessao => fixture.Sessao;

    private Task ExecutarNaUiAsync(Action acao) => Sessao.Dispatch(acao, CancellationToken.None);

    [Fact]
    public async Task Aplicativo_MontaPaletaEDesignTokensNosDoisTemas()
    {
        await ExecutarNaUiAsync(() =>
        {
            var app = MontarApp();

            Assert.Equal(13d, Assert.IsType<double>(app.Resources["FonteNormal"]));
            Assert.Equal(34d, Assert.IsType<double>(app.Resources["FonteHero"]));
            Assert.Equal(new CornerRadius(8), Assert.IsType<CornerRadius>(app.Resources["RaioCard"]));
            Assert.IsType<FontFamily>(app.Resources["FontePrincipal"]);

            AssertPaleta(app, ThemeVariant.Light, Paleta.Clara);
            AssertPaleta(app, ThemeVariant.Dark, Paleta.Escura);
        });
    }

    [Fact]
    public async Task Views_ConstroemEMostramDadosDoBanco()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            var hoje = DateOnly.FromDateTime(DateTime.Today);
            ambiente.Servicos.Transacoes.Registrar(
                TipoTransacao.Entrada, Categoria.Salario, 1234_56, null, "salário", hoje);

            var dashboard = new DashboardView(ambiente.Servicos);
            Assert.Equal(
                Formatacao.Moeda(1234_56),
                dashboard.FindControl<TextBlock>("TxtSaldo")!.Text);
            Assert.Equal(
                Formatacao.Moeda(1234_56),
                dashboard.FindControl<TextBlock>("TxtReceitas")!.Text);
            Assert.Single(
                Assert.IsAssignableFrom<IEnumerable<object>>(
                    dashboard.FindControl<ListBox>("ListaTransacoes")!.ItemsSource));

            UserControl[] views =
            [
                new TransacoesView(ambiente.Servicos),
                new MetasView(ambiente.Servicos),
                new CartoesView(ambiente.Servicos),
                new APagarView(ambiente.Servicos),
                new EmprestimosView(ambiente.Servicos)
            ];

            var transacoes = Assert.IsType<TransacoesView>(views[0]);
            Assert.Single(
                Assert.IsAssignableFrom<IEnumerable<object>>(
                    transacoes.FindControl<ListBox>("ListaTransacoes")!.ItemsSource));
            Assert.Contains("1 transa", transacoes.FindControl<TextBlock>("TxtTotal")!.Text);

            foreach (UserControl view in views)
            {
                ((IViewAtualizavel)view).Atualizar();
            }
        });
    }

    [Fact]
    public async Task ViewsSemDados_MostramEstadoVazioEAtualizamAoReceberDados()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();

            var dashboard = new DashboardView(ambiente.Servicos);
            Assert.True(dashboard.FindControl<StackPanel>("EstadoTransacoes")!.IsVisible);
            Assert.True(dashboard.FindControl<StackPanel>("EstadoMetas")!.IsVisible);

            var transacoes = new TransacoesView(ambiente.Servicos);
            Assert.True(transacoes.FindControl<StackPanel>("EstadoVazio")!.IsVisible);

            var metas = new MetasView(ambiente.Servicos);
            Assert.True(metas.FindControl<StackPanel>("EstadoVazio")!.IsVisible);

            var cartoes = new CartoesView(ambiente.Servicos);
            Assert.True(cartoes.FindControl<StackPanel>("EstadoVazio")!.IsVisible);

            var aPagar = new APagarView(ambiente.Servicos);
            Assert.True(aPagar.FindControl<StackPanel>("EstadoVazio")!.IsVisible);

            var emprestimos = new EmprestimosView(ambiente.Servicos);
            Assert.True(emprestimos.FindControl<StackPanel>("EstadoEmprestei")!.IsVisible);
            Assert.True(emprestimos.FindControl<StackPanel>("EstadoPedi")!.IsVisible);

            var hoje = DateOnly.FromDateTime(DateTime.Today);
            ambiente.Servicos.Transacoes.Registrar(
                TipoTransacao.Entrada, Categoria.Salario, 100_00, null, "salário", hoje);
            transacoes.Atualizar();
            dashboard.Atualizar();

            Assert.False(transacoes.FindControl<StackPanel>("EstadoVazio")!.IsVisible);
            Assert.False(dashboard.FindControl<StackPanel>("EstadoTransacoes")!.IsVisible);
            Assert.True(dashboard.FindControl<StackPanel>("EstadoMetas")!.IsVisible);
        });
    }

    [Fact]
    public async Task MainWindow_NavegaPorTodasAsTelasEAlternaTema()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            IsolarConfiguracoesDeAmbiente(
                out string temaOriginal,
                out string controleOriginal,
                out string caminhoTema,
                out string caminhoControle);
            try
            {
                TemaManager.CaminhoConfig = caminhoTema;
                AtualizacaoService.CaminhoControle = caminhoControle;
                AtualizacaoService.MarcarVerificadoHoje(caminhoControle);
                TemaManager.Aplicar(TemaApp.Claro);

                var janela = new MainWindow(ambiente.Servicos);
                janela.Show();
                try
                {
                    var area = janela.FindControl<ContentControl>("AreaConteudo")!;
                    (string Tela, Type Tipo)[] telas =
                    [
                        ("Início", typeof(DashboardView)),
                        ("Transações", typeof(TransacoesView)),
                        ("Metas", typeof(MetasView)),
                        ("Cartão", typeof(CartoesView)),
                        ("A pagar", typeof(APagarView)),
                        ("Empréstimos", typeof(EmprestimosView)),
                        ("Início", typeof(DashboardView))
                    ];

                    foreach (var (tela, tipo) in telas)
                    {
                        janela.NavegarPara(tela);
                        Assert.IsType(tipo, area.Content);
                    }

                    var botaoTema = janela.FindControl<Button>("BotaoTema")!;
                    var textoTema = janela.FindControl<TextBlock>("TextoTema")!;
                    Assert.False(TemaManager.TemaEscuroAtivo);
                    Assert.Equal(ThemeVariant.Light, Application.Current!.RequestedThemeVariant);

                    botaoTema.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.True(TemaManager.TemaEscuroAtivo);
                    Assert.Equal(ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);
                    Assert.Equal("Tema claro", textoTema.Text);

                    botaoTema.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.False(TemaManager.TemaEscuroAtivo);
                    Assert.Equal(ThemeVariant.Light, Application.Current!.RequestedThemeVariant);
                    Assert.Equal("Tema escuro", textoTema.Text);
                }
                finally
                {
                    janela.Close();
                }
            }
            finally
            {
                TemaManager.CaminhoConfig = temaOriginal;
                AtualizacaoService.CaminhoControle = controleOriginal;
                ApagarPastaTemp(Path.GetDirectoryName(caminhoTema));
            }
        });
    }

    [Fact]
    public async Task MetaDialog_ValidaESalvaMeta()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();

            var dialogo = new MetaDialog(ambiente.Servicos);
            dialogo.Configurar(null);
            dialogo.Show();
            try
            {
                var nome = dialogo.FindControl<TextBox>("CampoNome")!;
                var valor = dialogo.FindControl<TextBox>("CampoValor")!;
                var salvar = dialogo.FindControl<Button>("BotaoSalvar")!;

                valor.Text = "500,00";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Contains("vazio", dialogo.FindControl<TextBlock>("TxtErro")!.Text);
                Assert.Empty(ambiente.Servicos.Metas.ListarTodasMetas());

                nome.Text = "Viagem";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                Meta meta = Assert.Single(ambiente.Servicos.Metas.ListarTodasMetas());
                Assert.Equal("Viagem", meta.Nome);
                Assert.Equal(500_00, meta.AlvoCentavos);
                Assert.Equal(0, meta.AtualCentavos);
            }
            finally
            {
                if (dialogo.IsVisible)
                {
                    dialogo.Close();
                }
            }
        });
    }

    [Fact]
    public async Task Dialogos_ConstroemSemErro()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();

            Window[] dialogos =
            [
                new TransacaoDialog(ambiente.Servicos),
                new MetaDialog(ambiente.Servicos),
                new TransferenciaDialog(ambiente.Servicos),
                new CartaoDialog(ambiente.Servicos),
                new CarteirasDialog(ambiente.Servicos),
                new EmprestimoDialog(ambiente.Servicos),
                new PagamentoPessoalDialog(ambiente.Servicos),
                new TransacaoDialog(),
                new MetaDialog(),
                new TransferenciaDialog(),
                new CartaoDialog(),
                new CarteirasDialog(),
                new EmprestimoDialog(),
                new PagamentoPessoalDialog()
            ];

            Assert.All(dialogos, d => Assert.NotNull(d));
        });
    }

    [Fact]
    public async Task DialogoMensagem_BotoesEFechamentoDevolvemResultado()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();

            (DialogoBotoes Botoes, string NomeBotao, DialogoResultado Esperado, string? NomeOculto)[] casos =
            [
                (DialogoBotoes.Ok, "BotaoOk", DialogoResultado.Ok, "BotaoSim"),
                (DialogoBotoes.OkCancelar, "BotaoCancelar", DialogoResultado.Cancelar, "BotaoSim"),
                (DialogoBotoes.SimNao, "BotaoSim", DialogoResultado.Sim, "BotaoOk"),
                (DialogoBotoes.SimNao, "BotaoNao", DialogoResultado.Nao, "BotaoCancelar")
            ];

            foreach (var caso in casos)
            {
                var dialogo = new DialogoMensagem("Título", "Mensagem de teste", caso.Botoes);
                dialogo.Show();
                var tarefa = dialogo.ResultadoInterno;

                Assert.False(dialogo.FindControl<Button>(caso.NomeOculto!)!.IsVisible);
                var botao = dialogo.FindControl<Button>(caso.NomeBotao)!;
                Assert.True(botao.IsVisible);
                Assert.Equal("Mensagem de teste", dialogo.FindControl<TextBlock>("TxtMensagem")!.Text);

                botao.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(tarefa.IsCompletedSuccessfully);
                Assert.Equal(caso.Esperado, tarefa.Result);
                Assert.False(dialogo.IsVisible);
            }

            // fechar pela borda (sem clicar em botão) equivale a cancelar
            var semBotao = new DialogoMensagem("Título", "Fechada pela borda", DialogoBotoes.OkCancelar);
            semBotao.Show();
            var espera = semBotao.ResultadoInterno;
            semBotao.Close();
            Assert.True(espera.IsCompletedSuccessfully);
            Assert.Equal(DialogoResultado.Cancelar, espera.Result);
        });
    }

    [Fact]
    public async Task TransacaoDialog_ValidaESalvaTransacao()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            var hoje = DateOnly.FromDateTime(DateTime.Today);

            var dialogo = new TransacaoDialog(ambiente.Servicos);
            dialogo.Configurar(null);
            dialogo.Show();
            try
            {
                var valor = dialogo.FindControl<TextBox>("CampoValor")!;
                var erro = dialogo.FindControl<TextBlock>("TxtErro")!;
                var salvar = dialogo.FindControl<Button>("BotaoSalvar")!;

                // valor zero é recusado com mensagem e o diálogo permanece aberto
                valor.Text = "0";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Contains("maior que zero", erro.Text);
                Assert.Empty(ListarTodas(ambiente));

                // entrada válida: entrada + categoria padrão (Salário) + carteira padrão (Banco)
                valor.Text = "1234,56";
                dialogo.FindControl<TextBox>("CampoComentario")!.Text = "salário mensal";
                dialogo.FindControl<ComboBox>("ComboCategoria")!.SelectedIndex = 0;
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                Transacao salva = Assert.Single(ListarTodas(ambiente));
                Assert.Equal(TipoTransacao.Entrada, salva.Tipo);
                Assert.Equal(Categoria.Salario, salva.Categoria);
                Assert.Equal(1234_56, salva.ValorCentavos);
                Assert.Equal("salário mensal", salva.Comentario);
                Assert.Equal(hoje, salva.Data);
                Assert.Equal(Database.CarteiraBancoId, salva.CarteiraId);
            }
            finally
            {
                if (dialogo.IsVisible)
                {
                    dialogo.Close();
                }
            }
        });
    }

    [Fact]
    public async Task TemaManager_PersisteECarregaConfiguracaoComFallback()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            string original = TemaManager.CaminhoConfig;
            string caminho = Path.Combine(
                Path.GetTempPath(),
                "slinky-avalonia-tema-" + Guid.NewGuid().ToString("N"),
                "settings.json");
            try
            {
                TemaManager.CaminhoConfig = caminho;

                Assert.Equal(TemaApp.Sistema, TemaManager.Carregar());

                TemaManager.Aplicar(TemaApp.Escuro);
                Assert.True(TemaManager.TemaEscuroAtivo);
                Assert.Equal(ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);
                Assert.True(File.Exists(caminho));
                Assert.Contains("escuro", File.ReadAllText(caminho));
                Assert.Equal(TemaApp.Escuro, TemaManager.Carregar());

                File.WriteAllText(caminho, "{ json inválido");
                Assert.Equal(TemaApp.Sistema, TemaManager.Carregar());

                TemaManager.Aplicar(TemaApp.Claro);
                Assert.False(TemaManager.TemaEscuroAtivo);
                Assert.Equal(ThemeVariant.Light, Application.Current!.RequestedThemeVariant);
                Assert.Equal(TemaApp.Claro, TemaManager.Carregar());
            }
            finally
            {
                TemaManager.CaminhoConfig = original;
                ApagarPastaTemp(Path.GetDirectoryName(caminho));
            }
        });
    }

    [Fact]
    public async Task MascaraValor_FormataPadraoBrEIgnoraTextoInvalido()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            var campo = new TextBox { Text = "1234,5" };
            MascaraValor.Formatar(campo);
            Assert.Equal("1.234,50", campo.Text);

            campo.Text = "R$ 10,00";
            MascaraValor.Formatar(campo);
            Assert.Equal("10,00", campo.Text);

            campo.Text = "texto inválido";
            MascaraValor.Formatar(campo);
            Assert.Equal("texto inválido", campo.Text);

            campo.Text = "";
            MascaraValor.Formatar(campo);
            Assert.Equal("", campo.Text);
        });
    }

    private static AppAvalonia MontarApp()
    {
        Thread.CurrentThread.CurrentCulture = Formatacao.CulturaBr;
        Thread.CurrentThread.CurrentUICulture = Formatacao.CulturaBr;
        var app = Assert.IsType<AppAvalonia>(Application.Current);
        app.MontarTemas();
        return app;
    }

    private static void AssertPaleta(AppAvalonia app, ThemeVariant tema, IReadOnlyDictionary<string, string> paleta)
    {
        var dicionario = Assert.IsType<ResourceDictionary>(app.Resources.ThemeDictionaries[tema]);
        foreach (var (chave, hex) in paleta)
        {
            var brush = Assert.IsType<SolidColorBrush>(dicionario[chave]);
            Assert.Equal(Color.Parse(hex), brush.Color);
        }
    }

    private static void IsolarConfiguracoesDeAmbiente(
        out string temaOriginal,
        out string controleOriginal,
        out string caminhoTema,
        out string caminhoControle)
    {
        temaOriginal = TemaManager.CaminhoConfig;
        controleOriginal = AtualizacaoService.CaminhoControle;
        string pasta = Path.Combine(
            Path.GetTempPath(), "slinky-avalonia-config-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        caminhoTema = Path.Combine(pasta, "settings.json");
        caminhoControle = Path.Combine(pasta, "atualizacao.json");
    }

    private static List<Transacao> ListarTodas(AmbienteTeste ambiente) =>
        ambiente.Servicos.Transacoes.ListarPorFiltro(
            new TransacaoFiltro("", null, null, null, null));

    private static void ApagarPastaTemp(string? pasta)
    {
        if (string.IsNullOrEmpty(pasta))
        {
            return;
        }

        try
        {
            Directory.Delete(pasta, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class AmbienteTeste : IDisposable
    {
        private readonly string _dir;

        public Servicos Servicos { get; }

        public AmbienteTeste()
        {
            _dir = Path.Combine(
                Path.GetTempPath(), "slinky-avalonia-testes-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var banco = new Database(Path.Combine(_dir, "financas.db"));
            banco.Initialize();
            Servicos = ServicosFactory.Criar(banco);
        }

        public void Dispose()
        {
            Servicos.Db.Dispose();
            try
            {
                Directory.Delete(_dir, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
