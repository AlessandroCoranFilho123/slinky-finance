using System.Windows;
using System.Windows.Controls;
using SlinkyFinance.Themes;
using SlinkyFinance.Views;
using SlinkyFinance.Views.Dialogs;

namespace SlinkyFinance;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AtualizarIconesNav();
        AtualizarIndicadorTema();
        TemaManager.TemaAlterado += AtualizarIconesNav;
        TemaManager.TemaAlterado += AtualizarIndicadorTema;

        // SF-018: a janela principal também recebe a barra de título escura,
        // reaplicada quando o tema muda (liga e desliga).
        JanelaNativa.AoFonteInicializada(this);
        TemaManager.TemaAlterado += () => JanelaNativa.Aplicar(this);

        Loaded += (_, _) => VerificarAtualizacaoSeNecessario();

        AreaConteudo.Content = new DashboardView();
    }

    /// <summary>D-18: ícones da barra lateral monocromáticos por tema — brancos
    /// no escuro, pretos no claro (os PNGs originais roxos ficavam difíceis de
    /// enxergar nos dois planos de fundo).</summary>
    private void AtualizarIconesNav()
    {
        if (IconeNavInicio is null)
        {
            return; // parsing do XAML ainda em andamento
        }

        System.Windows.Media.Color cor = Views.Icones.CorIconeNav();
        IconeNavInicio.Source = Views.Icones.CarregarTintido("inicio.png", cor);
        IconeNavTransacoes.Source = Views.Icones.CarregarTintido("transacao.png", cor);
        IconeNavMetas.Source = Views.Icones.CarregarTintido("meta.png", cor);
        IconeNavCartoes.Source = Views.Icones.CarregarTintido("credito.png", cor);
        IconeNavAPagar.Source = Views.Icones.CarregarTintido("categoria/saida.png", cor);
        IconeNavEmprestimos.Source = Views.Icones.CarregarTintido("emprestimo.png", cor);
    }

    /// <summary>F5/F6: checagem diária de nova versão; se houver instalador
    /// publicado, oferece baixar e atualizar automaticamente.</summary>
    private async void VerificarAtualizacaoSeNecessario()
    {
        // banco isolado por variável de ambiente = execução de teste/automação:
        // não abre rede nem mostra diálogo modal que desabilitaria a janela.
        if (Environment.GetEnvironmentVariable("SLINKYFINANCE_DB_PATH") is not null
            || !Services.AtualizacaoService.DeveVerificarHoje())
        {
            return;
        }

        var informacao = await Services.AtualizacaoService.VerificarNovaVersaoAsync();
        Services.AtualizacaoService.MarcarVerificadoHoje();

        if (informacao is null)
        {
            return;
        }

        await Dispatcher.InvokeAsync(() => OferecerAtualizacao(informacao));
    }

    private async void OferecerAtualizacao(Services.InformacaoAtualizacao informacao)
    {
        // Sem hash publicado nas notas, o instalador não é verificado (SF-047):
        // nesse caso NÃO instala silenciosamente — só abre a página da release.
        bool comInstalador = !string.IsNullOrEmpty(informacao.UrlInstalador)
            && informacao.HashInstalador is not null;
        string pergunta = comInstalador
            ? $"Nova versão {informacao.VersaoNova} disponível (atual: {Services.AtualizacaoService.VersaoAtual.ToString(3)}).\n\nBaixar e instalar agora? O aplicativo será fechado e reaberto automaticamente."
            : $"Nova versão {informacao.VersaoNova} disponível (atual: {Services.AtualizacaoService.VersaoAtual.ToString(3)}).\n\nAbrir a página de download?";

        var resposta = MessageBox.Show(pergunta, "Atualização disponível",
            MessageBoxButton.YesNo, MessageBoxImage.Information);

        if (resposta != MessageBoxResult.Yes)
        {
            return;
        }

        if (!comInstalador)
        {
            Services.AtualizacaoService.AbrirPaginaDownload(informacao.UrlDownload);
            return;
        }

        // baixa com janela de progresso (com Owner e cancelamento — SF-055)
        using var cts = new CancellationTokenSource();
        var janelaBaixando = CriarJanelaBaixando(informacao.VersaoNova, cts);
        janelaBaixando.Show();
        string? caminhoSetup;
        try
        {
            caminhoSetup = await Services.AtualizacaoService
                .BaixarInstaladorAsync(informacao.UrlInstalador!, informacao.VersaoNova, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // cancelado pelo usuário (botão Cancelar ou fechar a janela)
            App.RegistrarLog("atualização cancelada pelo usuário durante o download");
            return;
        }
        catch (Exception ex)
        {
            janelaBaixando.Close();
            MessageBox.Show($"Falha ao baixar a atualização:\n{ex.Message}", "Atualização",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        janelaBaixando.Close();

        // integridade: se o hash do instalador foi publicado, confere antes de executar
        if (informacao.HashInstalador is not null
            && !Services.AtualizacaoService.VerificarIntegridade(caminhoSetup, informacao.HashInstalador))
        {
            MessageBox.Show("O arquivo baixado não confere com o hash publicado. A atualização foi cancelada.",
                "Atualização", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var instalar = MessageBox.Show(
            "Download concluído e verificado. Instalar agora?\n\nO instalador fechará e reabrirá o aplicativo automaticamente. Se a instalação for recusada ou falhar, o aplicativo continuará aberto.",
            "Atualização pronta", MessageBoxButton.OKCancel, MessageBoxImage.Question);

        if (instalar != MessageBoxResult.OK)
        {
            return;
        }

        // SF-041/054: NÃO fechar às cegas. Se o instalador falhar/recusar na partida,
        // o aplicativo permanece aberto e o usuário é informado. Se partir bem, o
        // próprio Inno (CloseApplications) fecha o app e [Run] o reabre ao final.
        var processo = Services.AtualizacaoService.IniciarInstalador(caminhoSetup);
        if (processo is null)
        {
            MessageBox.Show("Não foi possível iniciar o instalador. O aplicativo continuará aberto.",
                "Atualização", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var partida = await Services.AtualizacaoService.AguardarPartidaInstaladorAsync(
            processo, TimeSpan.FromSeconds(20));
        if (partida.Resultado == Services.AtualizacaoService.ResultadoPartidaInstalador.Falha)
        {
            App.RegistrarLog($"instalação não iniciou (exit code {partida.CodigoSaida}); app mantido aberto");
            MessageBox.Show(
                $"A instalação não foi concluída (código {partida.CodigoSaida}).\nO aplicativo continuará aberto. Você pode tentar novamente mais tarde.",
                "Atualização", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        // EmExecucao/Concluido: o instalador assume o fechamento e a reabertura do app.
    }

    private Window CriarJanelaBaixando(string versaoNova, CancellationTokenSource cancelamento)
    {
        var botaoCancelar = new System.Windows.Controls.Button
        {
            Content = "Cancelar",
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0),
            Padding = new Thickness(14, 6, 14, 6),
        };

        var janela = new Window
        {
            Title = "Atualização",
            Width = 380,
            Height = 150,
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Children =
                {
                    new System.Windows.Controls.TextBlock
                    {
                        Text = $"Baixando a versão {versaoNova}…",
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 13
                    },
                    botaoCancelar
                }
            }
        };

        botaoCancelar.Click += (_, _) =>
        {
            cancelamento.Cancel();
            janela.Close();
        };
        janela.Closing += (_, _) => cancelamento.Cancel();
        return janela;
    }

    private void AoNavegar(object sender, RoutedEventArgs e)
    {
        if (AreaConteudo is null)
        {
            // IsChecked="True" do NavInicio dispara este evento durante o parsing
            // do XAML, antes de AreaConteudo existir; o construtor já define o dashboard.
            return;
        }

        AreaConteudo.Content = sender switch
        {
            _ when sender == NavTransacoes => new TransacoesView(),
            _ when sender == NavMetas => new MetasView(),
            _ when sender == NavCartoes => new CartoesView(),
            _ when sender == NavAPagar => new APagarView(),
            _ when sender == NavEmprestimos => new EmprestimosView(),
            _ => new DashboardView()
        };
    }

    /// <summary>Recarrega os dados da visão ativa (após diálogos ou troca de tema).</summary>
    public void AtualizarVisaoAtual()
    {
        if (AreaConteudo.Content is IViewAtualizavel visao)
        {
            visao.Atualizar();
        }
    }

    private void AlternarTema(object sender, RoutedEventArgs e)
    {
        TemaManager.Aplicar(TemaManager.TemaEscuroAtivo ? TemaApp.Claro : TemaApp.Escuro);
        AtualizarVisaoAtual();
    }

    private void AtualizarIndicadorTema()
    {
        if (IconeTema is not null)
        {
            // D-18: mesma cor dos ícones de navegação (branco/preto por tema)
            IconeTema.Source = Icones.CarregarTintido(
                TemaManager.TemaEscuroAtivo ? "tema/claro.png" : "tema/escuro.png",
                Icones.CorIconeNav());
            TextoTema.Text = TemaManager.RotuloBotaoTema();
        }
    }
}
