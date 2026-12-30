using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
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

    [Fact]
    public async Task CartaoDialog_ValidaEntradaESalvaCompra()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
            var dialogo = new CartaoDialog(ambiente.Servicos);
            dialogo.Configurar(null);
            dialogo.Show();
            try
            {
                var nome = dialogo.FindControl<TextBox>("CampoNome")!;
                var valor = dialogo.FindControl<TextBox>("CampoValor")!;
                var entrada = dialogo.FindControl<TextBox>("CampoEntrada")!;
                var parcelas = dialogo.FindControl<TextBox>("CampoParcelas")!;
                var erro = dialogo.FindControl<TextBlock>("TxtErro")!;
                var salvar = dialogo.FindControl<Button>("BotaoSalvar")!;

                nome.Text = "Acordo";
                parcelas.Text = "16";
                valor.Text = "0";
                entrada.Text = "0";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.True(erro.IsVisible);
                Assert.Equal("Valor deve ser positivo", erro.Text);
                Assert.Empty(ambiente.Servicos.Cartao.ListarTodas());

                // entrada igual ao total zera o financiado e precisa ser recusada
                valor.Text = "1.386,56";
                entrada.Text = "1.386,56";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Equal("Entrada deve ser menor que o valor total", erro.Text);
                Assert.Empty(ambiente.Servicos.Cartao.ListarTodas());

                entrada.Text = "75,33";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                CompraCartaoCredito compra = Assert.Single(ambiente.Servicos.Cartao.ListarTodas());
                Assert.Equal("Acordo", compra.Nome);
                Assert.Equal(1386_56, compra.ValorTotalCentavos);
                Assert.Equal(75_33, compra.ValorEntradaCentavos);
                Assert.Equal(16, compra.Parcelas);
                Assert.Equal(0, compra.ParcelasPagas);
                Assert.Equal(Database.CarteiraBancoId, compra.CarteiraId);
                Assert.Equal(
                    DateOnly.FromDateTime(DateTime.Today.AddMonths(1)),
                    compra.Vencimento);
                Assert.Equal(1386_56 - 75_33, ambiente.Servicos.Cartao.CalcularTotalAbertoCentavos());
                Assert.Equal(500_00 - 75_33, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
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
    public async Task CartaoDialog_PagarParcela_AtualizaEstadoEDebitaCarteira()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
            var hoje = DateOnly.FromDateTime(DateTime.Today);
            ambiente.Servicos.Cartao.Salvar(
                null, "Curso", 100_00, 2, 0, hoje.AddMonths(1), Database.CarteiraBancoId);
            var compra = Assert.Single(ambiente.Servicos.Cartao.ListarTodas());

            var dialogo = new CartaoDialog(ambiente.Servicos);
            dialogo.Configurar(compra);
            dialogo.Show();
            try
            {
                var painel = dialogo.FindControl<Border>("PainelPagamento")!;
                var valorPagamento = dialogo.FindControl<TextBox>("CampoValorPagamento")!;
                var pagar = dialogo.FindControl<Button>("BotaoPagar")!;

                Assert.True(painel.IsVisible);
                Assert.Equal("50,00", valorPagamento.Text);

                pagar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(dialogo.IsVisible);
                var apos = ambiente.Servicos.Cartao.BuscarPorId(compra.Id)!;
                Assert.Equal(1, apos.ParcelasPagas);
                Assert.Equal("1", dialogo.FindControl<TextBox>("CampoPagas")!.Text);
                Assert.Equal(450_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

                pagar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(painel.IsVisible);
                Assert.Equal(2, ambiente.Servicos.Cartao.BuscarPorId(compra.Id)!.ParcelasPagas);
                Assert.Equal(400_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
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
    public async Task CarteirasDialog_SalvaAsDuasCarteirasOuNada()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();

            var dialogo = new CarteirasDialog(ambiente.Servicos);
            dialogo.Show();
            try
            {
                var banco = dialogo.FindControl<TextBox>("CampoBanco")!;
                var dinheiro = dialogo.FindControl<TextBox>("CampoDinheiro")!;
                var erro = dialogo.FindControl<TextBlock>("TxtErro")!;
                var salvar = BotaoComTexto(dialogo, "Salvar");

                // valor inválido na segunda carteira: a primeira não pode ficar aplicada
                banco.Text = "100,00";
                dinheiro.Text = "-1,00";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(dialogo.IsVisible);
                Assert.True(erro.IsVisible);
                Assert.Equal("Valor inválido", erro.Text);
                Assert.Equal(0, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
                Assert.Equal(0, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));

                dinheiro.Text = "50,00";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                Assert.Equal(100_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
                Assert.Equal(50_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));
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
    public async Task CarteirasDialog_Cancelar_NaoAlteraSaldos()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 50_00);

            var dialogo = new CarteirasDialog(ambiente.Servicos);
            dialogo.Show();
            try
            {
                dialogo.FindControl<TextBox>("CampoBanco")!.Text = "999,00";
                dialogo.FindControl<TextBox>("CampoDinheiro")!.Text = "888,00";
                BotaoComTexto(dialogo, "Cancelar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                Assert.Equal(100_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
                Assert.Equal(50_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));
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
    public async Task TransferenciaDialog_ValidaESalvaTransferencia()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 200_00);
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 50_00);

            var dialogo = new TransferenciaDialog(ambiente.Servicos);
            dialogo.Show();
            try
            {
                var valor = dialogo.FindControl<TextBox>("CampoValor")!;
                var erro = dialogo.FindControl<TextBlock>("TxtErro")!;
                var transferir = BotaoComTexto(dialogo, "Transferir");

                valor.Text = "0";
                transferir.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Equal("Valor deve ser positivo", erro.Text);
                Assert.Equal(200_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

                var origem = dialogo.FindControl<ComboBox>("ComboOrigem")!.SelectedItem;
                dialogo.FindControl<ComboBox>("ComboDestino")!.SelectedItem = origem;
                valor.Text = "75,00";
                transferir.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Equal("Escolha carteiras diferentes", erro.Text);

                dialogo.FindControl<ComboBox>("ComboDestino")!.SelectedIndex = 1;
                dialogo.FindControl<TextBox>("CampoComentario")!.Text = "guarda";
                transferir.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                Assert.Equal(125_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
                Assert.Equal(125_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));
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
    public async Task EmprestimoDialog_ValidaESalvaComESemMovimentacao()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

            var dialogo = new EmprestimoDialog(ambiente.Servicos);
            dialogo.Configurar(null);
            dialogo.Show();
            try
            {
                var nome = dialogo.FindControl<TextBox>("CampoNome")!;
                var valor = dialogo.FindControl<TextBox>("CampoValor")!;
                var erro = dialogo.FindControl<TextBlock>("TxtErro")!;
                var salvar = dialogo.FindControl<Button>("BotaoSalvar")!;

                valor.Text = "100,00";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Equal("Nome não pode estar vazio", erro.Text);

                nome.Text = "Ana";
                valor.Text = "0";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Equal("Valor deve ser positivo", erro.Text);
                Assert.Empty(ambiente.Servicos.Emprestimos.ListarTodas());

                valor.Text = "100,00";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                Emprestimo emprestimo = Assert.Single(ambiente.Servicos.Emprestimos.ListarTodas());
                Assert.Equal(TipoEmprestimo.Emprestei, emprestimo.Tipo);
                Assert.Equal("Ana", emprestimo.Nome);
                Assert.Equal(100_00, emprestimo.ValorCentavos);
                Assert.Equal(DateOnly.FromDateTime(DateTime.Today), emprestimo.DataPagamento);
                Assert.True(emprestimo.GerarMovimentacao);
                Assert.Equal(400_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
            }
            finally
            {
                if (dialogo.IsVisible)
                {
                    dialogo.Close();
                }
            }

            // "somente anotação" (D-30): registra a dívida sem mexer na carteira
            var dialogoAnotacao = new EmprestimoDialog(ambiente.Servicos);
            dialogoAnotacao.Configurar(null);
            dialogoAnotacao.Show();
            try
            {
                dialogoAnotacao.FindControl<TextBox>("CampoNome")!.Text = "Bia";
                dialogoAnotacao.FindControl<TextBox>("CampoValor")!.Text = "50,00";
                dialogoAnotacao.FindControl<CheckBox>("CheckSomenteAnotacao")!.IsChecked = true;
                dialogoAnotacao.FindControl<Button>("BotaoSalvar")!
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogoAnotacao.IsVisible);
                Emprestimo anotacao = ambiente.Servicos.Emprestimos.ListarTodas()
                    .Single(e => e.Nome == "Bia");
                Assert.False(anotacao.GerarMovimentacao);
                Assert.Null(anotacao.TransacaoId);
                Assert.Equal(400_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
            }
            finally
            {
                if (dialogoAnotacao.IsVisible)
                {
                    dialogoAnotacao.Close();
                }
            }
        });
    }

    [Fact]
    public async Task PagamentoPessoalDialog_SalvaEPagarAvancaVencimentoEDebita()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            ambiente.Servicos.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 200_00);

            var dialogo = new PagamentoPessoalDialog(ambiente.Servicos);
            dialogo.Configurar(null);
            dialogo.Show();
            try
            {
                var nome = dialogo.FindControl<TextBox>("CampoNome")!;
                var valor = dialogo.FindControl<TextBox>("CampoValor")!;
                var erro = dialogo.FindControl<TextBlock>("TxtErro")!;
                var salvar = dialogo.FindControl<Button>("BotaoSalvar")!;

                nome.Text = "Streaming";
                valor.Text = "0";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(dialogo.IsVisible);
                Assert.Equal("Valor deve ser positivo", erro.Text);
                Assert.Empty(ambiente.Servicos.PagamentosPessoais.ListarTodas());

                valor.Text = "55,00";
                dialogo.FindControl<TextBox>("CampoComentario")!.Text = "plano";
                salvar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                PagamentoPessoal salvo = Assert.Single(ambiente.Servicos.PagamentosPessoais.ListarTodas());
                Assert.Equal("Streaming", salvo.Nome);
                Assert.Equal(55_00, salvo.ValorCentavos);
                Assert.Equal("plano", salvo.Comentario);
                Assert.True(salvo.Ativo);
                Assert.Equal(
                    DateOnly.FromDateTime(DateTime.Today.AddMonths(1)),
                    salvo.ProximoVencimento);
            }
            finally
            {
                if (dialogo.IsVisible)
                {
                    dialogo.Close();
                }
            }

            var salvo2 = Assert.Single(ambiente.Servicos.PagamentosPessoais.ListarTodas());
            var edicao = new PagamentoPessoalDialog(ambiente.Servicos);
            edicao.Configurar(salvo2);
            edicao.Show();
            try
            {
                Assert.True(edicao.FindControl<Border>("PainelPagar")!.IsVisible);
                edicao.FindControl<Button>("BotaoPagar")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(edicao.IsVisible);
                PagamentoPessoal pago = Assert.Single(ambiente.Servicos.PagamentosPessoais.ListarTodas());
                Assert.Equal(
                    PagamentoPessoal.ProximoMes(salvo2.ProximoVencimento),
                    pago.ProximoVencimento);
                Assert.Equal(145_00, ambiente.Servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
                Transacao saida = Assert.Single(ListarTodas(ambiente));
                Assert.Equal(TipoTransacao.Saida, saida.Tipo);
                Assert.Equal(55_00, saida.ValorCentavos);
                Assert.Equal("A pagar: Streaming", saida.Descricao);
            }
            finally
            {
                if (edicao.IsVisible)
                {
                    edicao.Close();
                }
            }
        });
    }

    [Fact]
    public async Task PagamentoPessoalDialog_PagarSemSaldo_MostraErroENaoAvancaVencimento()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            var hoje = DateOnly.FromDateTime(DateTime.Today);
            ambiente.Servicos.PagamentosPessoais.Salvar(
                null, "Internet", 100_00, hoje.AddDays(5), true, "");
            var salvo = Assert.Single(ambiente.Servicos.PagamentosPessoais.ListarTodas());

            var dialogo = new PagamentoPessoalDialog(ambiente.Servicos);
            dialogo.Configurar(salvo);
            dialogo.Show();
            try
            {
                dialogo.FindControl<Button>("BotaoPagar")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(dialogo.IsVisible);
                Assert.Equal("Saldo insuficiente", dialogo.FindControl<TextBlock>("TxtErro")!.Text);
                var apos = Assert.Single(ambiente.Servicos.PagamentosPessoais.ListarTodas());
                Assert.Equal(hoje.AddDays(5), apos.ProximoVencimento);
                Assert.Empty(ListarTodas(ambiente));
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
    public async Task MetaDialog_EdicaoAtualizaMetaExistente()
    {
        await ExecutarNaUiAsync(() =>
        {
            MontarApp();
            using var ambiente = new AmbienteTeste();
            ambiente.Servicos.Metas.CriarMeta("Viagem", 300_00);
            Meta meta = Assert.Single(ambiente.Servicos.Metas.ListarTodasMetas());

            var dialogo = new MetaDialog(ambiente.Servicos);
            dialogo.Configurar(meta);
            dialogo.Show();
            try
            {
                Assert.True(dialogo.FindControl<StackPanel>("BoxProgresso")!.IsVisible);
                Assert.Equal("300,00", dialogo.FindControl<TextBox>("CampoValor")!.Text);
                Assert.Equal("Atualizar", dialogo.FindControl<Button>("BotaoSalvar")!.Content);

                dialogo.FindControl<TextBox>("CampoNome")!.Text = "Viagem Europa";
                dialogo.FindControl<TextBox>("CampoValor")!.Text = "450,00";
                dialogo.FindControl<Button>("BotaoSalvar")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.False(dialogo.IsVisible);
                Meta atualizada = Assert.Single(ambiente.Servicos.Metas.ListarTodasMetas());
                Assert.Equal(meta.Id, atualizada.Id);
                Assert.Equal("Viagem Europa", atualizada.Nome);
                Assert.Equal(450_00, atualizada.AlvoCentavos);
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

    private static Button BotaoComTexto(Window janela, string texto) =>
        janela.GetVisualDescendants()
            .OfType<Button>()
            .Single(b => string.Equals(b.Content as string, texto, StringComparison.Ordinal));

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
