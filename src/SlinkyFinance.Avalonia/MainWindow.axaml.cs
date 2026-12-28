using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class MainWindow : Window
{
    private readonly Servicos _servicos;
    private Button[] _botoesNav = System.Array.Empty<Button>();
    private string _telaAtual = "Início";

    public MainWindow(Servicos servicos)
    {
        InitializeComponent();
        _servicos = servicos;
        _botoesNav = [NavInicio, NavTransacoes, NavMetas, NavCartoes, NavAPagar, NavEmprestimos];

        TemaManager.TemaAlterado += AoMudarTema;
        Closed += (_, _) => TemaManager.TemaAlterado -= AoMudarTema;
        AtualizarIconesNav();
        AtualizarIndicadorTema();
        MostrarTela("Início");

        Loaded += (_, _) => VerificarAtualizacaoSeNecessario();
    }

    /// <summary>Na troca de tema, ícones tingidos e views (que capturam brushes/cores)
    /// são recriados — espelha o <c>AtualizarVisaoAtual</c> + re-tint do WPF.</summary>
    private void AoMudarTema()
    {
        AtualizarIconesNav();
        AtualizarIndicadorTema();
        MostrarTela(_telaAtual);
    }

    private void Navegar(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tela })
        {
            NavegarPara(tela);
        }
    }

    /// <summary>Navega para uma tela pelo nome (usado também por "Ver todas" no dashboard),
    /// mantendo o estado selecionado da barra lateral.</summary>
    public void NavegarPara(string tela)
    {
        Button? botao = tela switch
        {
            "Início" => NavInicio,
            "Transações" => NavTransacoes,
            "Metas" => NavMetas,
            "Cartão" => NavCartoes,
            "A pagar" => NavAPagar,
            "Empréstimos" => NavEmprestimos,
            _ => null
        };

        foreach (Button b in _botoesNav)
        {
            b.Classes.Remove("selected");
        }

        botao?.Classes.Add("selected");
        MostrarTela(tela);
    }

    private void MostrarTela(string tela)
    {
        _telaAtual = tela;

        AreaConteudo.Content = tela switch
        {
            "Transações" => new TransacoesView(_servicos),
            "Metas" => new MetasView(_servicos),
            "Cartão" => new CartoesView(_servicos),
            "A pagar" => new APagarView(_servicos),
            "Empréstimos" => new EmprestimosView(_servicos),
            _ => new DashboardView(_servicos)
        };
    }

    private void AlternarTema(object? sender, RoutedEventArgs e)
    {
        TemaManager.Aplicar(TemaManager.TemaEscuroAtivo ? TemaApp.Claro : TemaApp.Escuro);
    }

    private void AtualizarIconesNav()
    {
        var cor = Icones.CorIconeNav();
        IconeNavInicio.Source = Icones.CarregarTintido("inicio.png", cor);
        IconeNavTransacoes.Source = Icones.CarregarTintido("transacao.png", cor);
        IconeNavMetas.Source = Icones.CarregarTintido("meta.png", cor);
        IconeNavCartoes.Source = Icones.CarregarTintido("credito.png", cor);
        IconeNavAPagar.Source = Icones.CarregarTintido("categoria/saida.png", cor);
        IconeNavEmprestimos.Source = Icones.CarregarTintido("emprestimo.png", cor);
    }

    private void AtualizarIndicadorTema()
    {
        IconeTema.Source = Icones.CarregarTintido(
            TemaManager.TemaEscuroAtivo ? "tema/claro.png" : "tema/escuro.png",
            Icones.CorIconeNav());
        TextoTema.Text = TemaManager.RotuloBotaoTema();
    }

    /// <summary>F5/F6: checagem diária de nova versão. Best-effort e sem instalação automática
    /// nesta plataforma — oferece abrir a página de download (o instalador Inno .exe é só
    /// Windows; o empacotamento/auto-update Linux fica para uma fatia própria).</summary>
    private async void VerificarAtualizacaoSeNecessario()
    {
        try
        {
            // banco isolado por variável de ambiente = execução de teste/automação:
            // não abre rede nem mostra diálogo de atualização.
            if (Environment.GetEnvironmentVariable("SLINKYFINANCE_DB_PATH") is not null
                || !AtualizacaoService.DeveVerificarHoje())
            {
                return;
            }

            InformacaoAtualizacao? informacao = await AtualizacaoService.VerificarNovaVersaoAsync();
            AtualizacaoService.MarcarVerificadoHoje();

            if (informacao is not null)
            {
                await OferecerAtualizacao(informacao);
            }
        }
        catch
        {
            // checagem de atualização nunca derruba o aplicativo
        }
    }

    private async Task OferecerAtualizacao(InformacaoAtualizacao informacao)
    {
        string pergunta =
            $"Nova versão {informacao.VersaoNova} disponível (atual: {AtualizacaoService.VersaoAtual.ToString(3)})." +
            "\n\nAbrir a página de download?";

        var resposta = await Dialogos.DialogoMensagem.MostrarAsync(
            this, pergunta, "Atualização disponível", Dialogos.DialogoBotoes.SimNao);

        if (resposta == Dialogos.DialogoResultado.Sim)
        {
            AtualizacaoService.AbrirPaginaDownload(informacao.UrlDownload);
        }
    }
}
